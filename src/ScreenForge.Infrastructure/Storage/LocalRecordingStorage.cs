using ScreenForge.Core.Interfaces;
using ScreenForge.Core.Models;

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

    public Task<IReadOnlyList<RecordingMetadata>> GetRecordingsAsync(
        string outputDirectory,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!Directory.Exists(outputDirectory))
            return Task.FromResult<IReadOnlyList<RecordingMetadata>>([]);

        var items = new List<RecordingMetadata>();
        foreach (string path in Directory.EnumerateFiles(outputDirectory, "*.mp4", SearchOption.TopDirectoryOnly))
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                var info = new FileInfo(path);
                if (!info.Exists) continue;

                items.Add(new RecordingMetadata(
                    info.FullName,
                    info.Name,
                    new DateTimeOffset(info.CreationTimeUtc, TimeSpan.Zero),
                    info.Length,
                    "MP4"));
            }
            catch
            {
                // Skip inaccessible or transient files.
            }
        }

        return Task.FromResult<IReadOnlyList<RecordingMetadata>>(items);
    }

    public Task<RecordingMetadata> RenameRecordingAsync(
        string filePath,
        string newFileName,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!File.Exists(filePath))
            throw new FileNotFoundException("Recording file not found.", filePath);

        string sanitized = string.Concat(newFileName.Split(Path.GetInvalidFileNameChars())).Trim();
        if (string.IsNullOrWhiteSpace(sanitized))
            throw new ArgumentException("Invalid file name.", nameof(newFileName));

        if (!sanitized.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase))
            sanitized += ".mp4";

        string dir = Path.GetDirectoryName(filePath)!;
        string targetPath = Path.Combine(dir, sanitized);

        if (File.Exists(targetPath))
            throw new IOException($"A file named '{sanitized}' already exists.");

        File.Move(filePath, targetPath);
        var info = new FileInfo(targetPath);

        return Task.FromResult(new RecordingMetadata(
            info.FullName,
            info.Name,
            new DateTimeOffset(info.CreationTimeUtc, TimeSpan.Zero),
            info.Length,
            "MP4"));
    }

    public Task DeleteRecordingAsync(string filePath, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (File.Exists(filePath))
            File.Delete(filePath);

        return Task.CompletedTask;
    }
}
