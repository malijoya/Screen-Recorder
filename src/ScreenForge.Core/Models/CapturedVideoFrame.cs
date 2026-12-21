using ScreenForge.Core.Configuration;
using ScreenForge.Core.Enums;

namespace ScreenForge.Core.Models;

/// <summary>
/// Parameters required to initialize a screen capture session.
/// </summary>
public sealed record CaptureRequest(
    CaptureMode Mode,
    string? DisplayId,
    long? WindowHandle,
    CaptureRegion? Region,
    int TargetFps = 30,
    bool ShowCursor = true);

/// <summary>
/// Represents a single captured BGRA video frame with a monotonic recording timestamp.
/// </summary>
public sealed record CapturedVideoFrame(
    int Width,
    int Height,
    TimeSpan Timestamp,
    byte[] BgraPixels);
