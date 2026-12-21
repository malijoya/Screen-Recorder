using Moq;
using ScreenForge.Core.Interfaces;
using ScreenForge.Core.Models;
using Xunit;

namespace ScreenForge.Tests;

public sealed class DeviceEnumerationTests
{
    [Fact]
    public void DisplayInfo_FormatsPrimaryLabel()
    {
        var primary = new DisplayInfo(@"\\.\DISPLAY1", @"\\.\DISPLAY1", 1920, 1080, IsPrimary: true);
        var secondary = new DisplayInfo(@"\\.\DISPLAY2", @"\\.\DISPLAY2", 1280, 720, IsPrimary: false);

        Assert.Equal(@"\\.\DISPLAY1 (1920×1080) [Primary]", primary.DisplayLabel);
        Assert.Equal(@"\\.\DISPLAY2 (1280×720)", secondary.DisplayLabel);
    }

    [Fact]
    public void WindowInfo_FormatsMinimizedLabel()
    {
        var active = new WindowInfo(101, "Notepad", "notepad", IsMinimized: false);
        var minimized = new WindowInfo(102, "Calculator", "calc", IsMinimized: true);

        Assert.Equal("Notepad (notepad)", active.DisplayLabel);
        Assert.Equal("Calculator (calc) [Minimized]", minimized.DisplayLabel);
    }

    [Fact]
    public async Task DeviceEnumerationService_MockReturnsExpectedDevices()
    {
        var mock = new Mock<IDeviceEnumerationService>();
        mock.Setup(s => s.GetDisplaysAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([new DisplayInfo("DISPLAY1", "DISPLAY1", 1920, 1080, true)]);
        mock.Setup(s => s.GetMicrophonesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([new AudioDeviceInfo("mic-1", "USB Mic", IsDefault: true)]);
        mock.Setup(s => s.GetDefaultPlaybackDeviceAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AudioDeviceInfo("spk-1", "Speakers", IsDefault: true, SupportsLoopback: true));

        var displays = await mock.Object.GetDisplaysAsync();
        var mics = await mock.Object.GetMicrophonesAsync();
        var playback = await mock.Object.GetDefaultPlaybackDeviceAsync();

        Assert.Single(displays);
        Assert.True(displays[0].IsPrimary);
        Assert.Single(mics);
        Assert.True(mics[0].IsDefault);
        Assert.NotNull(playback);
        Assert.True(playback!.SupportsLoopback);
    }
}
