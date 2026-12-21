using ScreenForge.Core.Interfaces;
using ScreenForge.Core.Models;
using Xunit;

namespace ScreenForge.Tests;

public sealed class LocalRecordingStorageTests
{
    [Fact]
    public void RecordingMetadata_FormatsSizesCorrectly()
    {
        var kb = new RecordingMetadata("a.mp4", "a.mp4", DateTimeOffset.UtcNow, 2048);
        var mb = new RecordingMetadata("b.mp4", "b.mp4", DateTimeOffset.UtcNow, 5 * 1024 * 1024);

        Assert.Equal("2.0 KB", kb.FormattedSize);
        Assert.Equal("5.0 MB", mb.FormattedSize);
    }
}
