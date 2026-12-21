using ScreenForge.Core.Services;
using Xunit;

namespace ScreenForge.Tests;

public sealed class RecordingClockTests
{
    [Fact]
    public async Task RecordingClock_StartAndElapsed_AdvancesMonotonically()
    {
        var clock = new RecordingClock();
        clock.Start();
        await Task.Delay(30);
        var elapsed = clock.GetElapsed();
        Assert.True(elapsed > TimeSpan.Zero);
    }

    [Fact]
    public async Task RecordingClock_PauseAndResume_ExcludesPausedDuration()
    {
        var clock = new RecordingClock();
        clock.Start();
        await Task.Delay(25);
        clock.Pause();
        var atPause = clock.GetElapsed();

        await Task.Delay(60);
        var duringPause = clock.GetElapsed();
        Assert.Equal(atPause, duringPause);

        clock.Resume();
        await Task.Delay(25);
        var afterResume = clock.GetElapsed();
        Assert.True(afterResume > atPause);
    }
}
