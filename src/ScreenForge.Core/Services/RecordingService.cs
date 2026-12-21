using ScreenForge.Core.Configuration;
using ScreenForge.Core.Enums;
using ScreenForge.Core.Interfaces;
using ScreenForge.Core.Models;

namespace ScreenForge.Core.Services;

/// <summary>
/// Coordinates capture, encoding, clock, storage, and state transitions for a recording session.
/// </summary>
public sealed class RecordingService : IRecordingService, IAsyncDisposable
{
    private readonly IScreenCaptureService _screenCapture;
    private readonly IVideoEncoder _videoEncoder;
    private readonly IRecordingClock _clock;
    private readonly IRecordingStorage _storage;
    private readonly SemaphoreSlim _stateLock = new(1, 1);

    private CancellationTokenSource? _sessionCts;
    private Task? _encodeLoopTask;
    private string? _tempPath;
    private string? _finalPath;

    public RecordingState CurrentState { get; private set; } = RecordingState.Idle;
    public event EventHandler<RecordingState>? StateChanged;
    public event EventHandler<string>? ErrorOccurred;

    public RecordingService(
        IScreenCaptureService screenCapture,
        IVideoEncoder videoEncoder,
        IRecordingClock clock,
        IRecordingStorage storage)
    {
        _screenCapture = screenCapture;
        _videoEncoder = videoEncoder;
        _clock = clock;
        _storage = storage;
        _screenCapture.CaptureError += OnCaptureError;
    }

    public async Task StartAsync(RecordingSettings settings, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settings);

        await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (CurrentState is not (RecordingState.Idle or RecordingState.Completed or RecordingState.Error))
                throw new InvalidOperationException($"Cannot start recording from state {CurrentState}.");

            SetState(RecordingState.Preparing);

            string outputDir = string.IsNullOrWhiteSpace(settings.OutputDirectory)
                ? _storage.GetDefaultOutputDirectory()
                : settings.OutputDirectory;

            _tempPath = _storage.CreateTemporaryRecordingPath(outputDir);
            _finalPath = _storage.CreateFinalRecordingPath(outputDir, DateTimeOffset.Now);

            var captureRequest = new CaptureRequest(
                settings.CaptureMode,
                settings.DisplayId,
                settings.WindowHandle,
                settings.Region,
                settings.Fps,
                settings.ShowCursor);

            var encoderSettings = new VideoEncoderSettings(
                settings.Width,
                settings.Height,
                settings.Fps,
                settings.VideoQuality,
                settings.PreferHardwareEncoding);

            await _screenCapture.InitializeAsync(captureRequest, cancellationToken).ConfigureAwait(false);
            await _videoEncoder.InitializeAsync(encoderSettings, _tempPath, cancellationToken).ConfigureAwait(false);

            _sessionCts = new CancellationTokenSource();
            _clock.Start();
            await _screenCapture.StartAsync(cancellationToken).ConfigureAwait(false);

            _encodeLoopTask = Task.Run(() => EncodeVideoLoopAsync(_sessionCts.Token), _sessionCts.Token);
            SetState(RecordingState.Recording);
        }
        catch (Exception ex)
        {
            await CleanupFailedSessionAsync().ConfigureAwait(false);
            SetState(RecordingState.Error);
            ErrorOccurred?.Invoke(this, ex.Message);
            throw;
        }
        finally
        {
            _stateLock.Release();
        }
    }

    public async Task PauseAsync(CancellationToken cancellationToken = default)
    {
        await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (CurrentState != RecordingState.Recording)
                throw new InvalidOperationException($"Cannot pause from state {CurrentState}.");

            _clock.Pause();
            SetState(RecordingState.Paused);
        }
        finally
        {
            _stateLock.Release();
        }
    }

    public async Task ResumeAsync(CancellationToken cancellationToken = default)
    {
        await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (CurrentState != RecordingState.Paused)
                throw new InvalidOperationException($"Cannot resume from state {CurrentState}.");

            _clock.Resume();
            SetState(RecordingState.Recording);
        }
        finally
        {
            _stateLock.Release();
        }
    }

    public async Task StopAsync(CancellationToken cancellationToken = default)
    {
        await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (CurrentState is not (RecordingState.Recording or RecordingState.Paused))
                throw new InvalidOperationException($"Cannot stop from state {CurrentState}.");

            SetState(RecordingState.Finalizing);

            await _screenCapture.StopAsync(cancellationToken).ConfigureAwait(false);
            _sessionCts?.Cancel();

            if (_encodeLoopTask is not null)
            {
                try { await _encodeLoopTask.ConfigureAwait(false); }
                catch (OperationCanceledException) { }
            }

            await _videoEncoder.FlushAsync(cancellationToken).ConfigureAwait(false);

            if (_tempPath is not null && _finalPath is not null && File.Exists(_tempPath))
            {
                File.Move(_tempPath, _finalPath, overwrite: true);
            }

            _clock.Reset();
            SetState(RecordingState.Completed);
        }
        catch (Exception ex)
        {
            await CleanupFailedSessionAsync().ConfigureAwait(false);
            SetState(RecordingState.Error);
            ErrorOccurred?.Invoke(this, ex.Message);
            throw;
        }
        finally
        {
            _stateLock.Release();
        }
    }

    public async Task CancelAsync(CancellationToken cancellationToken = default)
    {
        await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (CurrentState is RecordingState.Idle or RecordingState.Completed)
                return;

            await CleanupFailedSessionAsync().ConfigureAwait(false);
            SetState(RecordingState.Idle);
        }
        finally
        {
            _stateLock.Release();
        }
    }

    private async Task EncodeVideoLoopAsync(CancellationToken ct)
    {
        try
        {
            await foreach (var frame in _screenCapture.Frames.ReadAllAsync(ct).ConfigureAwait(false))
            {
                if (CurrentState == RecordingState.Paused)
                    continue;

                await _videoEncoder.EncodeFrameAsync(frame, ct).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            SetState(RecordingState.Error);
            ErrorOccurred?.Invoke(this, $"Encoding error: {ex.Message}");
        }
    }

    private void OnCaptureError(object? sender, string message)
    {
        SetState(RecordingState.Error);
        ErrorOccurred?.Invoke(this, message);
    }

    private async Task CleanupFailedSessionAsync()
    {
        _sessionCts?.Cancel();
        _sessionCts?.Dispose();
        _sessionCts = null;

        try { await _screenCapture.StopAsync().ConfigureAwait(false); } catch { }
        _clock.Reset();

        if (!string.IsNullOrWhiteSpace(_tempPath) && File.Exists(_tempPath))
        {
            try { File.Delete(_tempPath); } catch { }
        }
    }

    private void SetState(RecordingState newState)
    {
        CurrentState = newState;
        StateChanged?.Invoke(this, newState);
    }

    public async ValueTask DisposeAsync()
    {
        _screenCapture.CaptureError -= OnCaptureError;
        await CleanupFailedSessionAsync().ConfigureAwait(false);
        await _screenCapture.DisposeAsync().ConfigureAwait(false);
        await _videoEncoder.DisposeAsync().ConfigureAwait(false);
        _stateLock.Dispose();
    }
}
