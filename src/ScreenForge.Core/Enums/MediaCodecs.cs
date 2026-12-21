namespace ScreenForge.Core.Enums;

/// <summary>
/// Supported video codecs for encoding.
/// </summary>
public enum VideoCodec
{
    H264 = 0
}

/// <summary>
/// Supported audio codecs for encoding.
/// </summary>
public enum AudioCodec
{
    Aac = 0
}

/// <summary>
/// Video quality presets mapped to encoder rate-control settings.
/// </summary>
public enum VideoQuality
{
    Low = 0,
    Medium = 1,
    High = 2
}
