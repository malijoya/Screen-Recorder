using ScreenForge.Core.Configuration;
using ScreenForge.Core.Enums;

namespace ScreenForge.Core.Interfaces;

/// <summary>
/// Coordinates capture, encoding, muxing, and state transitions for a recording session.
/// </summary>
public interface IRecordingService
{
    RecordingState CurrentState { get; }
    event EventHandler<RecordingState>? StateChanged;

    Task StartAsync(RecordingSettings settings, CancellationToken cancellationToken = default);
    Task PauseAsync(CancellationToken cancellationToken = default);
    Task ResumeAsync(CancellationToken cancellationToken = default);
    Task StopAsync(CancellationToken cancellationToken = default);
    Task CancelAsync(CancellationToken cancellationToken = default);
}
