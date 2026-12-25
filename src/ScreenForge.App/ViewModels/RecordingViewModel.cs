using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ScreenForge.Core.Configuration;
using ScreenForge.Core.Enums;
using ScreenForge.Core.Interfaces;
using ScreenForge.Core.Models;

namespace ScreenForge.App.ViewModels;

public sealed partial class RecordingViewModel : ObservableObject
{
    private readonly IDeviceEnumerationService _deviceService;
    private readonly IScreenCaptureService _captureService;
    private readonly IRecordingService _recordingService;
    private readonly IRecordingClock _clock;
    private readonly DispatcherTimer _timer;
    private CancellationTokenSource? _previewCts;

    [ObservableProperty]
    private CaptureMode _captureMode = CaptureMode.Display;

    [ObservableProperty]
    private CaptureRegion _selectedRegion = new(0, 0, 1280, 720);

    public string RegionSummary => $"{SelectedRegion.Width}×{SelectedRegion.Height} at ({SelectedRegion.X}, {SelectedRegion.Y})";
    public bool IsRegionMode => CaptureMode == CaptureMode.Region;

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

    [ObservableProperty]
    private bool _isPreviewRunning;

    [ObservableProperty]
    private WriteableBitmap? _previewImage;

    [ObservableProperty]
    private RecordingState _currentState = RecordingState.Idle;

    [ObservableProperty]
    private string _elapsedText = "00:00:00";

    public ObservableCollection<DisplayInfo> Displays { get; } = new();
    public ObservableCollection<WindowInfo> Windows { get; } = new();
    public ObservableCollection<AudioDeviceInfo> Microphones { get; } = new();

    public string ConfigurationSummary => "1280×720 • 30 FPS • H.264 (MP4)";
    public string PauseResumeLabel => CurrentState == RecordingState.Paused ? "Resume" : "Pause";
    public bool CanStart => CurrentState is RecordingState.Idle or RecordingState.Completed or RecordingState.Error;
    public bool CanPauseResume => CurrentState is RecordingState.Recording or RecordingState.Paused;
    public bool CanStop => CurrentState is RecordingState.Recording or RecordingState.Paused;

    public RecordingViewModel(
        IDeviceEnumerationService deviceService,
        IScreenCaptureService captureService,
        IRecordingService recordingService,
        IRecordingClock clock)
    {
        _deviceService = deviceService;
        _captureService = captureService;
        _recordingService = recordingService;
        _clock = clock;

        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _timer.Tick += (_, _) => ElapsedText = _clock.GetElapsed().ToString(@"hh\:mm\:ss");

        _recordingService.StateChanged += (_, state) =>
        {
            Application.Current?.Dispatcher.Invoke(() =>
            {
                CurrentState = state;
                OnPropertyChanged(nameof(PauseResumeLabel));
                OnPropertyChanged(nameof(CanStart));
                OnPropertyChanged(nameof(CanPauseResume));
                OnPropertyChanged(nameof(CanStop));

                if (state == RecordingState.Recording) _timer.Start();
                else if (state is RecordingState.Idle or RecordingState.Completed or RecordingState.Error)
                {
                    _timer.Stop();
                    if (state != RecordingState.Completed)
                        ElapsedText = "00:00:00";
                }
            });
        };

        if (_recordingService is Core.Services.RecordingService concreteService)
        {
            concreteService.ErrorOccurred += (_, msg) =>
            {
                Application.Current?.Dispatcher.Invoke(() =>
                {
                    DeviceStatusMessage = $"Recording error: {msg}";
                });
            };
        }

        _ = RefreshDevicesAsync();
    }

    [RelayCommand]
    public async Task RefreshDevicesAsync(CancellationToken cancellationToken = default)
    {
        if (IsRefreshing) return;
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

    partial void OnCaptureModeChanged(CaptureMode value) => OnPropertyChanged(nameof(IsRegionMode));
    partial void OnSelectedRegionChanged(CaptureRegion value) => OnPropertyChanged(nameof(RegionSummary));

    [RelayCommand]
    private void SetCaptureMode(string mode)
    {
        CaptureMode = Enum.TryParse<CaptureMode>(mode, out var parsed) ? parsed : CaptureMode.Display;
    }

    [RelayCommand]
    private void SelectArea()
    {
        var selector = new Views.RegionSelectorWindow();
        if (selector.ShowDialog() == true && selector.SelectedRegion is not null)
        {
            SelectedRegion = selector.SelectedRegion;
            CaptureMode = CaptureMode.Region;
        }
    }

    [RelayCommand]
    private void SetRegionPreset(string preset)
    {
        CaptureMode = CaptureMode.Region;
        SelectedRegion = preset switch
        {
            "Full" when SelectedDisplay is not null => new CaptureRegion(0, 0, SelectedDisplay.Width, SelectedDisplay.Height),
            "720p" => new CaptureRegion(0, 0, 1280, 720),
            "800x600" => new CaptureRegion(0, 0, 800, 600),
            _ => new CaptureRegion(0, 0, 1280, 720)
        };
    }

    [RelayCommand]
    private async Task StartRecordingAsync()
    {
        try
        {
            DeviceStatusMessage = string.Empty;
            var settings = new RecordingSettings
            {
                CaptureMode = CaptureMode,
                DisplayId = SelectedDisplay?.DeviceId,
                WindowHandle = SelectedWindow?.Handle,
                Region = CaptureMode == CaptureMode.Region ? SelectedRegion : null,
                CaptureSystemAudio = CaptureSystemAudio,
                CaptureMicrophone = CaptureMicrophone,
                MicrophoneDeviceId = SelectedMicrophone?.DeviceId
            };
            await _recordingService.StartAsync(settings);
        }
        catch (Exception ex)
        {
            DeviceStatusMessage = $"Recording failed: {ex.Message}";
        }
    }

    [RelayCommand]
    private async Task PauseResumeAsync()
    {
        if (CurrentState == RecordingState.Recording)
            await _recordingService.PauseAsync();
        else if (CurrentState == RecordingState.Paused)
            await _recordingService.ResumeAsync();
    }

    [RelayCommand]
    private async Task StopRecordingAsync()
    {
        try
        {
            await _recordingService.StopAsync();
        }
        catch (Exception ex)
        {
            DeviceStatusMessage = $"Stop failed: {ex.Message}";
        }
    }

    [RelayCommand]
    private async Task CancelRecordingAsync()
    {
        await _recordingService.CancelAsync();
    }

    [RelayCommand]
    private async Task TogglePreviewAsync()
    {
        if (IsPreviewRunning)
        {
            _previewCts?.Cancel();
            await _captureService.StopAsync();
            _previewCts?.Dispose();
            _previewCts = null;
            _clock.Reset();
            IsPreviewRunning = false;
            return;
        }

        try
        {
            var request = new CaptureRequest(
                CaptureMode,
                SelectedDisplay?.DeviceId,
                SelectedWindow?.Handle,
                CaptureMode == CaptureMode.Region ? SelectedRegion : null,
                TargetFps: 30,
                ShowCursor: true);

            _clock.Start();
            await _captureService.InitializeAsync(request);
            await _captureService.StartAsync();

            // Drain any stale frames left in the channel from a previous preview session.
            while (_captureService.Frames.TryRead(out _)) { }

            _previewCts = new CancellationTokenSource();
            IsPreviewRunning = true;
            _ = RenderPreviewLoopAsync(_previewCts.Token);
        }
        catch (Exception ex)
        {
            DeviceStatusMessage = $"Preview failed: {ex.Message}";
            IsPreviewRunning = false;
        }
    }

    private async Task RenderPreviewLoopAsync(CancellationToken ct)
    {
        try
        {
            await foreach (var frame in _captureService.Frames.ReadAllAsync(ct))
            {
                await Application.Current.Dispatcher.InvokeAsync(() =>
                {
                    if (PreviewImage is null ||
                        PreviewImage.PixelWidth != frame.Width ||
                        PreviewImage.PixelHeight != frame.Height)
                    {
                        PreviewImage = new WriteableBitmap(
                            frame.Width, frame.Height, 96, 96, PixelFormats.Bgra32, null);
                    }

                    PreviewImage.WritePixels(
                        new Int32Rect(0, 0, frame.Width, frame.Height),
                        frame.BgraPixels,
                        frame.Width * 4,
                        0);
                });
            }
        }
        catch (OperationCanceledException)
        {
        }
    }
}
