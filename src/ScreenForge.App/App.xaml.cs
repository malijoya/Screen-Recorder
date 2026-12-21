using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using ScreenForge.App.ViewModels;
using ScreenForge.Core.Interfaces;
using ScreenForge.Core.Services;
using ScreenForge.Infrastructure.Capture;
using ScreenForge.Infrastructure.Devices;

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
        services.AddSingleton<IDeviceEnumerationService, WindowsDeviceEnumerationService>();
        services.AddTransient<IScreenCaptureService, WgcScreenCaptureService>();

        services.AddSingleton<DashboardViewModel>();
        services.AddSingleton<RecordingViewModel>();
        services.AddSingleton<LibraryViewModel>();
        services.AddSingleton<SettingsViewModel>();
        services.AddSingleton<AboutViewModel>();
        services.AddSingleton<MainViewModel>();

        services.AddSingleton<MainWindow>();
    }
}
