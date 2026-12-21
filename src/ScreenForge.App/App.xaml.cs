using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using ScreenForge.App.ViewModels;
using ScreenForge.Core.Interfaces;
using ScreenForge.Core.Services;
using ScreenForge.Infrastructure.Audio;
using ScreenForge.Infrastructure.Capture;
using ScreenForge.Infrastructure.Devices;
using ScreenForge.Infrastructure.Encoding;
using ScreenForge.Infrastructure.Storage;

namespace ScreenForge.App;

/// <summary>
/// Interaction logic for App.xaml.
/// </summary>
public partial class App : Application
{
    private ServiceProvider? _serviceProvider;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var services = new ServiceCollection();
        ConfigureServices(services);
        _serviceProvider = services.BuildServiceProvider();

        var mainWindow = _serviceProvider.GetRequiredService<MainWindow>();
        mainWindow.DataContext = _serviceProvider.GetRequiredService<MainViewModel>();
        mainWindow.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _serviceProvider?.Dispose();
        base.OnExit(e);
    }

    private static void ConfigureServices(IServiceCollection services)
    {
        services.AddLogging();

        services.AddSingleton<IRecordingClock, RecordingClock>();
        services.AddSingleton<IRecordingStorage, LocalRecordingStorage>();
        services.AddSingleton<IDeviceEnumerationService, WindowsDeviceEnumerationService>();
        services.AddTransient<IScreenCaptureService, WgcScreenCaptureService>();
        services.AddTransient<IAudioCaptureService, WasapiAudioCaptureService>();
        services.AddTransient<IAudioMixer, AudioMixer>();
        services.AddTransient<IVideoEncoder, FfmpegVideoEncoder>();
        services.AddSingleton<IRecordingService, RecordingService>();

        services.AddSingleton<DashboardViewModel>();
        services.AddSingleton<RecordingViewModel>();
        services.AddSingleton<LibraryViewModel>();
        services.AddSingleton<SettingsViewModel>();
        services.AddSingleton<AboutViewModel>();
        services.AddSingleton<MainViewModel>();

        services.AddSingleton<MainWindow>();
    }
}
