namespace ScreenForge.Core.Models;

/// <summary>
/// Represents a connected physical or virtual display monitor.
/// </summary>
public sealed record DisplayInfo(
    string DeviceId,
    string Name,
    int Width,
    int Height,
    bool IsPrimary)
{
    public string DisplayLabel => IsPrimary
        ? $"{Name} ({Width}×{Height}) [Primary]"
        : $"{Name} ({Width}×{Height})";
}

/// <summary>
/// Represents an eligible visible application window for capture.
/// </summary>
public sealed record WindowInfo(
    long Handle,
    string Title,
    string ProcessName,
    bool IsMinimized)
{
    public string DisplayLabel => IsMinimized
        ? $"{Title} ({ProcessName}) [Minimized]"
        : $"{Title} ({ProcessName})";
}

/// <summary>
/// Represents an audio capture or playback endpoint.
/// </summary>
public sealed record AudioDeviceInfo(
    string DeviceId,
    string Name,
    bool IsDefault,
    bool SupportsLoopback = false)
{
    public string DisplayLabel => IsDefault ? $"{Name} [Default]" : Name;
}
