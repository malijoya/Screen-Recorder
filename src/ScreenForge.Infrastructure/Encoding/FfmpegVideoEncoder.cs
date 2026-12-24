using System.Diagnostics;
using Microsoft.Extensions.Logging;
using ScreenForge.Core.Enums;
using ScreenForge.Core.Interfaces;
using ScreenForge.Core.Models;
using System.IO;
using System.Threading.Tasks;

namespace ScreenForge.Infrastructure.Encoding;

/// <summary>
/// Encodes raw BGRA frames to H.264 MP4 using a managed FFmpeg subprocess.
/// Probes hardware encoders (NVENC, QSV, AMF) and falls back to software libx264.
/// </summary>
public sealed class FfmpegVideoEncoder : IVideoEncoder
{
    private readonly ILogger<FfmpegVideoEncoder> _logger;
    private Process? _process;
    private Stream? _stdin;
    private string? _outputPath;
    private VideoEncoderSettings? _settings;
    private int _inputWidth;
    private int _inputHeight;
    private bool _finalized;
    private bool _disposed;
    private readonly System.Text.StringBuilder _stderrTail = new();

    public string ActiveEncoderName { get; private set; } = "libx264";

    public FfmpegVideoEncoder(ILogger<FfmpegVideoEncoder> logger)
    {
        _logger = logger;
    }

    public async Task InitializeAsync(VideoEncoderSettings settings, string outputPath, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        cancellationToken.ThrowIfCancellationRequested();

        _settings = settings;
        _outputPath = outputPath;
        _finalized = false;

        ActiveEncoderName = settings.PreferHardwareEncoding
            ? await DetectBestEncoderAsync(cancellationToken).ConfigureAwait(false)
            : "libx264";

        _logger.LogInformation("Selected H.264 encoder: {Encoder}", ActiveEncoderName);
    }

    public async Task EncodeFrameAsync(CapturedVideoFrame frame, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        cancellationToken.ThrowIfCancellationRequested();

        if (_settings is null || _outputPath is null)
            throw new InvalidOperationException("Encoder must be initialized before encoding frames.");

        if (_process is null)
        {
            _inputWidth = frame.Width;
            _inputHeight = frame.Height;
            StartFfmpegProcess(_settings, _outputPath, _inputWidth, _inputHeight);
        }

        if (_process is null || _process.HasExited || _stdin is null)
            throw new InvalidOperationException("FFmpeg encoder process is not running.");

        // Guard against writing to a closed/broken pipe — if FFmpeg already exited,
        // the write will throw "The pipe has been ended" which we surface as a clear error.
        try
        {
            await _stdin.WriteAsync(frame.BgraPixels, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (IOException ex)
        {
            // "The pipe has been ended" / "The pipe is being closed" — FFmpeg already exited.
            throw new InvalidOperationException(
                $"FFmpeg exited while recording: {ex.Message}." + StderrTail(), ex);
        }
        catch (ObjectDisposedException)
        {
            throw new InvalidOperationException(
                "FFmpeg encoder disposed unexpectedly — the recording pipe was closed." + StderrTail());
        }
        catch (InvalidOperationException)
        {
            // Re-throw if it's already a meaningful error
            throw;
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException($"Failed to write frame to FFmpeg encoder: {ex.Message}" + StderrTail(), ex);
        }
    }

    public async Task FlushAsync(CancellationToken cancellationToken = default)
    {
        if (_process is null)
            return;

        try
        {
            if (_stdin is not null)
            {
                await _stdin.FlushAsync(cancellationToken).ConfigureAwait(false);
                _stdin.Close();
                _stdin = null;
            }

            await _process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);

            if (_process.ExitCode != 0)
            {
                throw new InvalidOperationException($"FFmpeg exited with code {_process.ExitCode}.");
            }

            _finalized = true;
        }
        finally
        {
            if (!_finalized)
            {
                CleanupTempFile();
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
            return;

        _disposed = true;

        try
        {
            _stdin?.Dispose();
            _stdin = null;

            if (_process is not null)
            {
                if (!_process.HasExited)
                {
                    _process.Kill(entireProcessTree: true);
                    await _process.WaitForExitAsync().ConfigureAwait(false);
                }
                _process.Dispose();
                _process = null;
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Error disposing FFmpeg process.");
        }

        if (!_finalized)
        {
            CleanupTempFile();
        }
    }

    private static readonly string FFmpegPath = TryLocateFfmpeg();

    private static string TryLocateFfmpeg()
    {
        // Check common locations
        var possiblePaths = new[]
        {
            @"C:\Users\alijo\bin\ffmpeg.exe",
            @"C:\Program Files\ffmpeg\bin\ffmpeg.exe",
            @"C:\Program Files (x86)\ffmpeg\bin\ffmpeg.exe",
        };

        foreach (var path in possiblePaths)
        {
            if (File.Exists(path))
                return path;
        }

        // Fall back to PATH lookup
        var psi = new ProcessStartInfo { FileName = "ffmpeg", UseShellExecute = true };
        try
        {
            using var proc = Process.Start(psi);
            if (proc?.HasExited ?? true) return "ffmpeg";
            proc.Kill();
            proc.WaitForExit(1000);
        }
        catch { }

        return "ffmpeg";
    }

    private void StartFfmpegProcess(VideoEncoderSettings settings, string outputPath, int inWidth, int inHeight)
    {
        string qualityArgs = GetQualityArgs(ActiveEncoderName, settings.Quality);
        string scaleFilter = (inWidth != settings.Width || inHeight != settings.Height)
            ? $"-vf scale={settings.Width}:{settings.Height} "
            : string.Empty;

        string args =
            $"-y -f rawvideo -pix_fmt bgra -s {inWidth}x{inHeight} -r {settings.Fps} -i pipe:0 " +
            $"{scaleFilter}-c:v {ActiveEncoderName} {qualityArgs} -pix_fmt yuv420p -movflags +faststart -f mp4 \"{outputPath}\"";

        var psi = new ProcessStartInfo
        {
            FileName = FFmpegPath,
            Arguments = args,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardError = true
        };

        _process = Process.Start(psi) ?? throw new InvalidOperationException("Failed to start ffmpeg.exe.");
        _stdin = _process.StandardInput.BaseStream;
        _process.ErrorDataReceived += (_, e) =>
        {
            if (!string.IsNullOrWhiteSpace(e.Data))
            {
                _logger.LogDebug("FFmpeg stderr: {Line}", e.Data);
                _stderrTail.AppendLine(e.Data);
            }
        };
        _process.BeginErrorReadLine();
    }

    private static string GetQualityArgs(string encoder, VideoQuality quality)
    {
        if (encoder == "libx264")
        {
            string crf = quality switch
            {
                VideoQuality.Low => "28",
                VideoQuality.High => "18",
                _ => "23"
            };
            return $"-preset veryfast -crf {crf}";
        }

        // Hardware encoders (NVENC / QSV / AMF)
        string bitrate = quality switch
        {
            VideoQuality.Low => "2500k",
            VideoQuality.High => "8000k",
            _ => "4500k"
        };
        return $"-b:v {bitrate}";
    }

    private async Task<string> DetectBestEncoderAsync(CancellationToken ct)
    {
        try
        {
            // Test each hardware encoder by actually trying to encode a short test stream
            // NVENC (h264_nvenc)
            if (await TryEncodeTestStream("h264_nvenc", ct)) return "h264_nvenc";

            // QSV (h264_qsv)
            if (await TryEncodeTestStream("h264_qsv", ct)) return "h264_qsv";

            // AMF (h264_amf)
            if (await TryEncodeTestStream("h264_amf", ct)) return "h264_amf";
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Hardware encoder detection failed; falling back to libx264.");
        }

        return "libx264";
    }

    private async Task<bool> TryEncodeTestStream(string encoderName, CancellationToken ct)
    {
        try
        {
            // Create a temporary test input file with a short video stream
            string testFile = Path.GetTempFileName();
            string testArgs = $"-y -f lavfi -i testsrc=duration=1:size=640x480:rate=30 " +
                $"-c:v {encoderName} -b:v 1000k -f null -";

            var psi = new ProcessStartInfo
            {
                FileName = FFmpegPath,
                Arguments = testArgs,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };

            using var proc = Process.Start(psi) ?? throw new InvalidOperationException("Failed to start ffmpeg for test encoding");
            proc.BeginErrorReadLine();

            await proc.WaitForExitAsync(ct).ConfigureAwait(false);

            // Check exit code and error output
            if (proc.ExitCode == 0)
            {
                // Check stderr for "Invalid argument" or "Operation not permitted" which indicate encoder failure
                // We'll read stderr to see if NVENC actually initialized
                string errorOutput = await proc.StandardError.ReadToEndAsync(ct).ConfigureAwait(false);
                if (!errorOutput.Contains("Invalid argument", StringComparison.OrdinalIgnoreCase) &&
                    !errorOutput.Contains("Operation not permitted", StringComparison.OrdinalIgnoreCase) &&
                    !errorOutput.Contains("Could not open encoder", StringComparison.OrdinalIgnoreCase) &&
                    !errorOutput.Contains("Cannot load nvcuda.dll", StringComparison.OrdinalIgnoreCase))
                {
                    // Success: encoder initialized and processed frames
                    return true;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Test encoding for {Encoder} failed", encoderName);
        }

        return false;
    }

    private string StderrTail()
    {
        if (_stderrTail.Length > 0)
        {
            var tail = _stderrTail.ToString();
            _stderrTail.Clear();
            return " FFmpeg output: " + tail;
        }
        return string.Empty;
    }

    private void CleanupTempFile()
    {
        if (string.IsNullOrWhiteSpace(_outputPath))
            return;

        try
        {
            if (File.Exists(_outputPath))
                File.Delete(_outputPath);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to delete temporary recording file {Path}", _outputPath);
        }
    }
}