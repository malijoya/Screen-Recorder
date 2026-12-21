using System.Diagnostics;
using Microsoft.Extensions.Logging;
using ScreenForge.Core.Enums;
using ScreenForge.Core.Interfaces;
using ScreenForge.Core.Models;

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

        await _stdin.WriteAsync(frame.BgraPixels, cancellationToken).ConfigureAwait(false);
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

    private void StartFfmpegProcess(VideoEncoderSettings settings, string outputPath, int inWidth, int inHeight)
    {
        string qualityArgs = GetQualityArgs(ActiveEncoderName, settings.Quality);
        string scaleFilter = (inWidth != settings.Width || inHeight != settings.Height)
            ? $"-vf scale={settings.Width}:{settings.Height} "
            : string.Empty;

        string args =
            $"-y -f rawvideo -pix_fmt bgra -s {inWidth}x{inHeight} -r {settings.Fps} -i pipe:0 " +
            $"{scaleFilter}-c:v {ActiveEncoderName} {qualityArgs} -pix_fmt yuv420p -movflags +faststart \"{outputPath}\"";

        var psi = new ProcessStartInfo
        {
            FileName = "ffmpeg",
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
                _logger.LogDebug("FFmpeg: {Line}", e.Data);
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
            using var proc = Process.Start(new ProcessStartInfo
            {
                FileName = "ffmpeg",
                Arguments = "-hide_banner -encoders",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true
            });

            if (proc is null)
                return "libx264";

            string output = await proc.StandardOutput.ReadToEndAsync(ct).ConfigureAwait(false);
            await proc.WaitForExitAsync(ct).ConfigureAwait(false);

            if (output.Contains("h264_nvenc", StringComparison.OrdinalIgnoreCase)) return "h264_nvenc";
            if (output.Contains("h264_qsv", StringComparison.OrdinalIgnoreCase)) return "h264_qsv";
            if (output.Contains("h264_amf", StringComparison.OrdinalIgnoreCase)) return "h264_amf";
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Hardware encoder detection failed; falling back to libx264.");
        }

        return "libx264";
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
