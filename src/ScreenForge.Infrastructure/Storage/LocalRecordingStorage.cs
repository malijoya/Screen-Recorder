using ScreenForge.Core.Interfaces;

namespace ScreenForge.Infrastructure.Storage;

/// <summary>
/// Manages local recording output directories, temporary files, and final MP4 paths.
/// </summary>
public sealed class LocalRecordingStorage : IRecordingStorage
{
    public string GetDefaultOutputDirectory()
    {
        string videos = Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);
        string dir = Path.Combine(videos, "ScreenForge");
        Directory.CreateDirectory(dir);
        return dir;
    }

    public string CreateTemporaryRecordingPath(string outputDirectory)
    {
        Directory.CreateDirectory(outputDirectory);
        string name = $".tmp_{DateTimeOffset.UtcNow:yyyyMMdd_HHmmss_fff}.mp4.tmp";
        return Path.Combine(outputDirectory, name);
    }

    public string CreateFinalRecordingPath(string outputDirectory, DateTimeOffset timestamp)
    {
        Directory.CreateDirectory(outputDirectory);
        string name = $"ScreenForge_{timestamp:yyyy-MM-dd_HH-mm-ss}.mp4";
        return Path.Combine(outputDirectory, name);
    }
}
