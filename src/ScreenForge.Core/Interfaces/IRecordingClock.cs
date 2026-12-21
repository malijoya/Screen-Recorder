namespace ScreenForge.Core.Interfaces;

/// <summary>
/// Provides a monotonic, pause-aware timeline clock for synchronizing audio and video streams.
/// </summary>
public interface IRecordingClock
{
    void Start();
    void Pause();
    void Resume();
    void Reset();

    /// <summary>
    /// Returns the current active recording timestamp, excluding paused durations.
    /// </summary>
    TimeSpan GetElapsed();
}
