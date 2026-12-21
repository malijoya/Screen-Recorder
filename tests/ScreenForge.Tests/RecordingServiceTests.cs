using System.Threading.Channels;
using Moq;
using ScreenForge.Core.Configuration;
using ScreenForge.Core.Enums;
using ScreenForge.Core.Interfaces;
using ScreenForge.Core.Models;
using ScreenForge.Core.Services;
using Xunit;

namespace ScreenForge.Tests;

public sealed class RecordingServiceTests
{
    private static RecordingService CreateService(
        out Mock<IScreenCaptureService> captureMock,
        out Mock<IVideoEncoder> encoderMock)
    {
        captureMock = new Mock<IScreenCaptureService>();
        var channel = Channel.CreateBounded<CapturedVideoFrame>(4);
        captureMock.SetupGet(c => c.Frames).Returns(channel.Reader);

        encoderMock = new Mock<IVideoEncoder>();
        var clock = new RecordingClock();
        var storage = new Mock<IRecordingStorage>();
        storage.Setup(s => s.GetDefaultOutputDirectory()).Returns(Path.GetTempPath());
        storage.Setup(s => s.CreateTemporaryRecordingPath(It.IsAny<string>()))
            .Returns(() => Path.Combine(Path.GetTempPath(), $"test_{Guid.NewGuid():N}.tmp"));
        storage.Setup(s => s.CreateFinalRecordingPath(It.IsAny<string>(), It.IsAny<DateTimeOffset>()))
            .Returns(() => Path.Combine(Path.GetTempPath(), $"test_{Guid.NewGuid():N}.mp4"));

        return new RecordingService(captureMock.Object, encoderMock.Object, clock, storage.Object);
    }

    [Fact]
    public async Task StartPauseResumeStop_TransitionsThroughExpectedStates()
    {
        await using var service = CreateService(out _, out _);
        var states = new List<RecordingState>();
        service.StateChanged += (_, s) => states.Add(s);

        await service.StartAsync(new RecordingSettings());
        Assert.Equal(RecordingState.Recording, service.CurrentState);

        await service.PauseAsync();
        Assert.Equal(RecordingState.Paused, service.CurrentState);

        await service.ResumeAsync();
        Assert.Equal(RecordingState.Recording, service.CurrentState);

        await service.StopAsync();
        Assert.Equal(RecordingState.Completed, service.CurrentState);

        Assert.Equal(
            [RecordingState.Preparing, RecordingState.Recording, RecordingState.Paused, RecordingState.Recording, RecordingState.Finalizing, RecordingState.Completed],
            states);
    }

    [Fact]
    public async Task PauseFromIdle_ThrowsInvalidOperationException()
    {
        await using var service = CreateService(out _, out _);
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.PauseAsync());
    }

    [Fact]
    public async Task CancelFromRecording_ReturnsToIdle()
    {
        await using var service = CreateService(out _, out _);
        await service.StartAsync(new RecordingSettings());
        await service.CancelAsync();

        Assert.Equal(RecordingState.Idle, service.CurrentState);
    }

    [Fact]
    public async Task EncoderFailureOnStart_TransitionsToError()
    {
        await using var service = CreateService(out _, out var encoderMock);
        encoderMock
            .Setup(e => e.InitializeAsync(It.IsAny<VideoEncoderSettings>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Encoder init failed"));

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.StartAsync(new RecordingSettings()));
        Assert.Equal(RecordingState.Error, service.CurrentState);
    }
}
