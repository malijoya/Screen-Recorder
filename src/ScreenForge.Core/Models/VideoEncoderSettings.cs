using ScreenForge.Core.Enums;

namespace ScreenForge.Core.Models;

/// <summary>
/// Configuration parameters for video encoding.
/// </summary>
public sealed record VideoEncoderSettings(
    int Width = 1280,
    int Height = 720,
    int Fps = 30,
    VideoQuality Quality = VideoQuality.Medium,
    bool PreferHardwareEncoding = true);
