using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ScreenForge.Core.Enums;
using ScreenForge.Core.Interfaces;
using ScreenForge.Core.Models;

namespace ScreenForge.App.ViewModels;

public sealed partial class RecordingViewModel : ObservableObject
{
    private readonly IDeviceEnumerationService _deviceService;

    [ObservableProperty]
    private CaptureMode _captureMode = CaptureMode.Display;

    [ObservableProperty]
    private DisplayInfo? _selectedDisplay;

    [ObservableProperty]
    private WindowInfo? _selectedWindow;

    [ObservableProperty]
    private bool _captureSystemAudio = true;

    [ObservableProperty]
    private bool _captureMicrophone;

    [ObservableProperty]
    private AudioDeviceInfo? _selectedMicrophone;

    [ObservableProperty]
    private string _systemAudioStatus = "Checking playback device...";

    [ObservableProperty]
    private string _deviceStatusMessage = string.Empty;

    [ObservableProperty]
    private bool _isRefreshing;

    public ObservableCollection<DisplayInfo> Displays { get; } = new();
    public ObservableCollection<WindowInfo> Windows { get; } = new();
    public ObservableCollection<AudioDeviceInfo> Microphones { get; } = new();

    public string ConfigurationSummary => "1280×720 • 30 FPS • H.264 + AAC • Software Fallback";
    public string EngineStatusNotice => "Recording engine not yet implemented (planned for Milestones 3–8).";

    public RecordingViewModel(IDeviceEnumerationService deviceService)
    {
        _deviceService = deviceService;
        _ = RefreshDevicesAsync();
    }

    [RelayCommand]
    public async Task RefreshDevicesAsync(CancellationToken cancellationToken = default)
    {
        if (IsRefreshing)
            return;

        IsRefreshing = true;
        DeviceStatusMessage = string.Empty;

        try
        {
            var displays = await _deviceService.GetDisplaysAsync(cancellationToken);
            var windows = await _deviceService.GetWindowsAsync(cancellationToken);
            var mics = await _deviceService.GetMicrophonesAsync(cancellationToken);
            var playback = await _deviceService.GetDefaultPlaybackDeviceAsync(cancellationToken);

            Displays.Clear();
            foreach (var d in displays) Displays.Add(d);
            SelectedDisplay = Displays.FirstOrDefault(d => d.IsPrimary) ?? Displays.FirstOrDefault();

            Windows.Clear();
            foreach (var w in windows) Windows.Add(w);
            SelectedWindow = Windows.FirstOrDefault();

            Microphones.Clear();
            foreach (var m in mics) Microphones.Add(m);
            SelectedMicrophone = Microphones.FirstOrDefault(m => m.IsDefault) ?? Microphones.FirstOrDefault();

            SystemAudioStatus = playback is not null
                ? $"WASAPI Loopback available ({playback.Name})"
                : "No default playback device found";

            if (Displays.Count == 0 && Windows.Count == 0)
                DeviceStatusMessage = "No displays or windows detected.";
        }
        catch (OperationCanceledException)
        {
            // Cancelled cleanly.
        }
        catch (Exception ex)
        {
            DeviceStatusMessage = $"Device enumeration error: {ex.Message}";
        }
        finally
        {
            IsRefreshing = false;
        }
    }
}
