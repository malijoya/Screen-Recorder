using ScreenForge.Core.Enums;
using ScreenForge.Core.Models;
using Xunit;

namespace ScreenForge.Tests;

public sealed class StorageAndEncoderTests
{
    [Fact]
    public void VideoEncoderSettings_HasExpectedDefaults()
    {
        var settings = new VideoEncoderSettings();

        Assert.Equal(1280, settings.Width);
        Assert.Equal(720, settings.Height);
        Assert.Equal(30, settings.Fps);
        Assert.Equal(VideoQuality.Medium, settings.Quality);
        Assert.True(settings.PreferHardwareEncoding);
    }
}
