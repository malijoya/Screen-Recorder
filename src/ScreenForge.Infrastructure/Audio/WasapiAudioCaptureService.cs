using System.Threading.Channels;
using Microsoft.Extensions.Logging;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;
using ScreenForge.Core.Interfaces;
using ScreenForge.Core.Models;

namespace ScreenForge.Infrastructure.Audio;

/// <summary>
/// Captures microphone or system loopback audio via WASAPI (NAudio) and converts it
/// to a unified 32-bit float internal format (default 48 kHz, stereo).
/// </summary>
public sealed class WasapiAudioCaptureService : IAudioCaptureService
{
    private readonly IRecordingClock _clock;
    private readonly ILogger<WasapiAudioCaptureService> _logger;
    private readonly Channel<AudioChunk> _chunkChannel;

    private MMDevice? _device;
    private IWaveIn? _capture;
    private BufferedWaveProvider? _resampleBuffer;
    private ISampleProvider? _sampleProvider;
    private AudioCaptureRequest? _request;
    private bool _isRunning;
    private bool _disposed;

    public ChannelReader<AudioChunk> Chunks => _chunkChannel.Reader;
    public event EventHandler<string>? CaptureError;

    public WasapiAudioCaptureService(IRecordingClock clock, ILogger<WasapiAudioCaptureService> logger)
    {
        _clock = clock;
        _logger = logger;
        _chunkChannel = Channel.CreateBounded<AudioChunk>(new BoundedChannelOptions(32)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = false,
            SingleWriter = true
        });
    }

    public Task InitializeAsync(AudioCaptureRequest request, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        cancellationToken.ThrowIfCancellationRequested();

        _request = request;
        using var enumerator = new MMDeviceEnumerator();

        _device = !string.IsNullOrWhiteSpace(request.DeviceId)
            ? enumerator.GetDevice(request.DeviceId)
            : enumerator.GetDefaultAudioEndpoint(
                request.IsLoopback ? DataFlow.Render : DataFlow.Capture,
                Role.Multimedia);

        _capture = request.IsLoopback
            ? new WasapiLoopbackCapture(_device)
            : new WasapiCapture(_device);

        var sourceFormat = _capture.WaveFormat;
        _resampleBuffer = new BufferedWaveProvider(sourceFormat)
        {
            DiscardOnBufferOverflow = true,
            ReadFully = false
        };

        ISampleProvider provider = _resampleBuffer.ToSampleProvider();
        if (sourceFormat.Channels == 1 && request.TargetChannels == 2)
        {
            provider = new MonoToStereoSampleProvider(provider);
        }
        else if (sourceFormat.Channels > 2 && request.TargetChannels == 2)
        {
            var mux = new MultiplexingSampleProvider(new[] { provider }, 2);
            mux.ConnectInputToOutput(0, 0);
            mux.ConnectInputToOutput(1, 1);
            provider = mux;
        }

        if (sourceFormat.SampleRate != request.TargetSampleRate)
        {
            provider = new WdlResamplingSampleProvider(provider, request.TargetSampleRate);
        }

        _sampleProvider = provider;
        _capture.DataAvailable += OnDataAvailable;
        _capture.RecordingStopped += OnRecordingStopped;

        return Task.CompletedTask;
    }

    public Task StartAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        cancellationToken.ThrowIfCancellationRequested();

        if (_capture is null)
            throw new InvalidOperationException("Audio capture must be initialized before starting.");

        _isRunning = true;
        _capture.StartRecording();
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken = default)
    {
        _isRunning = false;
        _capture?.StopRecording();
        return Task.CompletedTask;
    }

    public ValueTask DisposeAsync()
    {
        if (_disposed)
            return ValueTask.CompletedTask;

        _disposed = true;
        _isRunning = false;

        if (_capture is not null)
        {
            _capture.DataAvailable -= OnDataAvailable;
            _capture.RecordingStopped -= OnRecordingStopped;
            _capture.Dispose();
            _capture = null;
        }

        _device?.Dispose();
        _device = null;
        _resampleBuffer = null;
        _sampleProvider = null;
        _chunkChannel.Writer.TryComplete();

        return ValueTask.CompletedTask;
    }

    private void OnDataAvailable(object? sender, WaveInEventArgs e)
    {
        if (!_isRunning || _disposed || e.BytesRecorded == 0 ||
            _resampleBuffer is null || _sampleProvider is null || _request is null)
        {
            return;
        }

        _resampleBuffer.AddSamples(e.Buffer, 0, e.BytesRecorded);

        // Read converted float samples
        int maxFloats = (_request.TargetSampleRate * _request.TargetChannels) / 10; // up to 100ms
        var temp = new float[maxFloats];
        int read = _sampleProvider.Read(temp, 0, temp.Length);
        if (read > 0)
        {
            var chunk = new float[read];
            Array.Copy(temp, chunk, read);
            _chunkChannel.Writer.TryWrite(new AudioChunk(
                chunk,
                _request.TargetSampleRate,
                _request.TargetChannels,
                _clock.GetElapsed()));
        }
    }

    private void OnRecordingStopped(object? sender, StoppedEventArgs e)
    {
        _isRunning = false;
        if (e.Exception is not null)
        {
            _logger.LogWarning(e.Exception, "WASAPI audio capture stopped due to device error or disconnection.");
            CaptureError?.Invoke(this, $"Audio device disconnected or failed: {e.Exception.Message}");
        }
    }
}
