using System.Threading.Channels;
using ScreenForge.Core.Models;

namespace ScreenForge.Core.Interfaces;

/// <summary>
/// Captures video frames from a display, window, or region.
/// </summary>
public interface IScreenCaptureService : IAsyncDisposable
{
    ChannelReader<CapturedVideoFrame> Frames { get; }
    event EventHandler<string>? CaptureError;

    Task InitializeAsync(CaptureRequest request, CancellationToken cancellationToken = default);
    Task StartAsync(CancellationToken cancellationToken = default);
    Task StopAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Captures PCM audio samples from a system loopback or microphone device.
/// </summary>
public interface IAudioCaptureService : IAsyncDisposable
{
    ChannelReader<AudioChunk> Chunks { get; }
    event EventHandler<string>? CaptureError;

    Task InitializeAsync(AudioCaptureRequest request, CancellationToken cancellationToken = default);
    Task StartAsync(CancellationToken cancellationToken = default);
    Task StopAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Mixes independent audio streams onto a unified timeline without clipping.
/// </summary>
public interface IAudioMixer : IDisposable
{
    void Mix(
        ReadOnlySpan<float> systemSamples,
        float systemVolume,
        ReadOnlySpan<float> micSamples,
        float micVolume,
        Span<float> output);

    void Reset();
}

/// <summary>
/// Encodes raw video frames into compressed elementary packets or MP4 output.
/// </summary>
public interface IVideoEncoder : IAsyncDisposable
{
    string ActiveEncoderName { get; }
    Task InitializeAsync(VideoEncoderSettings settings, string outputPath, CancellationToken cancellationToken = default);
    Task EncodeFrameAsync(CapturedVideoFrame frame, CancellationToken cancellationToken = default);
    Task FlushAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Encodes mixed PCM audio into compressed elementary packets.
/// </summary>
public interface IAudioEncoder : IAsyncDisposable
{
    Task InitializeAsync(CancellationToken cancellationToken = default);
    Task FlushAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Muxes encoded video and audio packets into a finalized MP4 container.
/// </summary>
public interface IMediaMuxer : IAsyncDisposable
{
    Task InitializeAsync(string outputPath, CancellationToken cancellationToken = default);
    Task FinalizeAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Manages local recording files, temporary files, and output directories.
/// </summary>
public interface IRecordingStorage
{
    string GetDefaultOutputDirectory();
    string CreateTemporaryRecordingPath(string outputDirectory);
    string CreateFinalRecordingPath(string outputDirectory, DateTimeOffset timestamp);
    Task<IReadOnlyList<RecordingMetadata>> GetRecordingsAsync(string outputDirectory, CancellationToken cancellationToken = default);
    Task<RecordingMetadata> RenameRecordingAsync(string filePath, string newFileName, CancellationToken cancellationToken = default);
    Task DeleteRecordingAsync(string filePath, CancellationToken cancellationToken = default);
}

/// <summary>
/// Enumerates available displays, windows, and audio capture devices.
/// </summary>
public interface IDeviceEnumerationService
{
    Task<IReadOnlyList<DisplayInfo>> GetDisplaysAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<WindowInfo>> GetWindowsAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AudioDeviceInfo>> GetMicrophonesAsync(CancellationToken cancellationToken = default);
    Task<AudioDeviceInfo?> GetDefaultPlaybackDeviceAsync(CancellationToken cancellationToken = default);
}
