using ScreenForge.Core.Enums;

namespace ScreenForge.Core.Configuration;

/// <summary>
/// Persistent user configuration for ScreenForge recording sessions.
/// </summary>
public sealed class RecordingSettings
{
    public CaptureMode CaptureMode { get; set; } = CaptureMode.Display;
    public string? DisplayId { get; set; }
    public long? WindowHandle { get; set; }
    public CaptureRegion? Region { get; set; }

    public int Width { get; set; } = 1280;
    public int Height { get; set; } = 720;
    public int Fps { get; set; } = 30;

    public VideoCodec VideoCodec { get; set; } = VideoCodec.H264;
    public VideoQuality VideoQuality { get; set; } = VideoQuality.Medium;
    public bool PreferHardwareEncoding { get; set; } = true;

    public AudioCodec AudioCodec { get; set; } = AudioCodec.Aac;
    public int AudioSampleRate { get; set; } = 48000;
    public bool CaptureSystemAudio { get; set; } = true;
    public bool CaptureMicrophone { get; set; } = false;
    public string? MicrophoneDeviceId { get; set; }

    public bool ShowCursor { get; set; } = true;
    public string OutputDirectory { get; set; } = string.Empty;
}

/// <summary>
/// Defines a rectangular screen region in physical pixels.
/// </summary>
public sealed record CaptureRegion(int X, int Y, int Width, int Height);
