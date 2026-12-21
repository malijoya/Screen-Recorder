using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ScreenForge.Core.Enums;

namespace ScreenForge.App.ViewModels;

public sealed partial class DashboardViewModel : ObservableObject
{
    [ObservableProperty]
    private CaptureMode _selectedCaptureMode = CaptureMode.Display;

    [ObservableProperty]
    private bool _captureSystemAudio = true;

    [ObservableProperty]
    private bool _captureMicrophone;

    public string QualitySummary => "1280×720 • 30 FPS • H.264 / AAC (MP4)";

    public ObservableCollection<RecordingItemSample> RecentRecordings { get; } = new();

    public bool HasRecentRecordings => RecentRecordings.Count > 0;

    [RelayCommand]
    private void SetCaptureMode(CaptureMode mode)
    {
        SelectedCaptureMode = mode;
    }
}

/// <summary>
/// UI-only sample model for visual layout development.
/// </summary>
public sealed record RecordingItemSample(
    string FileName,
    string DateText,
    string DurationText,
    string FileSizeText);
