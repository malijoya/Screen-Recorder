using System.Diagnostics;
using ScreenForge.Core.Interfaces;

namespace ScreenForge.Core.Services;

/// <summary>
/// Monotonic, pause-aware recording clock backed by <see cref="Stopwatch"/>.
/// </summary>
public sealed class RecordingClock : IRecordingClock
{
    private readonly Stopwatch _stopwatch = new();
    private TimeSpan _accumulatedActive = TimeSpan.Zero;

    public void Start()
    {
        _accumulatedActive = TimeSpan.Zero;
        _stopwatch.Restart();
    }

    public void Pause()
    {
        if (_stopwatch.IsRunning)
        {
            _stopwatch.Stop();
            _accumulatedActive += _stopwatch.Elapsed;
            _stopwatch.Reset();
        }
    }

    public void Resume()
    {
        if (!_stopwatch.IsRunning)
        {
            _stopwatch.Restart();
        }
    }

    public void Reset()
    {
        _stopwatch.Reset();
        _accumulatedActive = TimeSpan.Zero;
    }

    public TimeSpan GetElapsed()
    {
        return _stopwatch.IsRunning
            ? _accumulatedActive + _stopwatch.Elapsed
            : _accumulatedActive;
    }
}
