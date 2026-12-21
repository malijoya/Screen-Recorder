using CommunityToolkit.Mvvm.ComponentModel;

namespace ScreenForge.App.ViewModels;

public sealed partial class SettingsViewModel : ObservableObject
{
    [ObservableProperty]
    private string _selectedResolution = "1280×720 (HD)";

    [ObservableProperty]
    private int _selectedFps = 30;

    [ObservableProperty]
    private string _selectedQuality = "Medium";

    [ObservableProperty]
    private bool _preferHardwareEncoding = true;

    [ObservableProperty]
    private bool _showCursor = true;

    [ObservableProperty]
    private string _outputDirectory = @"%UserProfile%\Videos\ScreenForge";

    [ObservableProperty]
    private string _selectedTheme = "Dark (Default)";

    public IReadOnlyList<string> Resolutions { get; } = ["1280×720 (HD)", "1920×1080 (FHD)", "2560×1440 (QHD)"];
    public IReadOnlyList<int> FpsOptions { get; } = [24, 30, 60];
    public IReadOnlyList<string> QualityPresets { get; } = ["Low", "Medium", "High"];
    public IReadOnlyList<string> Themes { get; } = ["Dark (Default)", "Light"];
}
