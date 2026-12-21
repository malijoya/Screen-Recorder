namespace ScreenForge.Core.Enums;

/// <summary>
/// Represents the lifecycle states of a recording session.
/// </summary>
public enum RecordingState
{
    Idle = 0,
    Preparing = 1,
    Recording = 2,
    Paused = 3,
    Finalizing = 4,
    Completed = 5,
    Error = 6
}
