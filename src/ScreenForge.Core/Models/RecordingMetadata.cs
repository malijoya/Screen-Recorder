namespace ScreenForge.Core.Models;

/// <summary>
/// Represents metadata for a completed local recording file.
/// </summary>
public sealed record RecordingMetadata(
    string FilePath,
    string FileName,
    DateTimeOffset CreatedAt,
    long FileSizeBytes,
    string Format = "MP4")
{
    public string FormattedDate => CreatedAt.ToLocalTime().ToString("yyyy-MM-dd HH:mm");

    public string FormattedSize => FileSizeBytes switch
    {
        < 1024 => $"{FileSizeBytes} B",
        < 1024 * 1024 => $"{FileSizeBytes / 1024.0:F1} KB",
        < 1024 * 1024 * 1024 => $"{FileSizeBytes / (1024.0 * 1024.0):F1} MB",
        _ => $"{FileSizeBytes / (1024.0 * 1024.0 * 1024.0):F2} GB"
    };
}
