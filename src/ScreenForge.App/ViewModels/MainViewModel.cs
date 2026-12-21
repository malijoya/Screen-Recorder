using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ScreenForge.App.ViewModels;

public sealed partial class MainViewModel : ObservableObject
{
    public DashboardViewModel Dashboard { get; }
    public RecordingViewModel Recording { get; }
    public LibraryViewModel Library { get; }
    public SettingsViewModel Settings { get; }
    public AboutViewModel About { get; }

    [ObservableProperty]
    private ObservableObject _currentViewModel;

    [ObservableProperty]
    private string _activeSection = "Dashboard";

    public string AppTitle => "ScreenForge";
    public string AppVersion => "v0.1.0-alpha";

    public MainViewModel(
        DashboardViewModel dashboard,
        RecordingViewModel recording,
        LibraryViewModel library,
        SettingsViewModel settings,
        AboutViewModel about)
    {
        Dashboard = dashboard;
        Recording = recording;
        Library = library;
        Settings = settings;
        About = about;
        _currentViewModel = Dashboard;
    }

    [RelayCommand]
    private void Navigate(string section)
    {
        ActiveSection = section;
        CurrentViewModel = section switch
        {
            "Dashboard" => Dashboard,
            "Recording" => Recording,
            "Library" => Library,
            "Settings" => Settings,
            "About" => About,
            _ => Dashboard
        };
    }
}
