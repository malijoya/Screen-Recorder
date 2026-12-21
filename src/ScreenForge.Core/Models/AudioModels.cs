namespace ScreenForge.Core.Models;

/// <summary>
/// Parameters required to initialize a WASAPI audio capture session.
/// </summary>
public sealed record AudioCaptureRequest(
    bool IsLoopback,
    string? DeviceId,
    int TargetSampleRate = 48000,
    int TargetChannels = 2);

/// <summary>
/// Represents a chunk of 32-bit floating-point PCM audio samples in the unified internal format.
/// </summary>
public sealed record AudioChunk(
    float[] Samples,
    int SampleRate,
    int Channels,
    TimeSpan Timestamp);
