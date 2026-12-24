using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ScreenForge.Core.Configuration;
using ScreenForge.Core.Enums;
using ScreenForge.Core.Interfaces;
using ScreenForge.Core.Models;
using ScreenForge.Core.Services;
using ScreenForge.Infrastructure.Capture;
using ScreenForge.Infrastructure.Devices;
using ScreenForge.Infrastructure.Encoding;
using ScreenForge.Infrastructure.Storage;
using Xunit;
using Xunit.Abstractions;

namespace ScreenForge.IntegrationTests;

/// <summary>
/// Diagnostic test: uses display capture to verify frame flow works end-to-end.
/// </summary>
public sealed class DisplayCaptureTest
{
    private readonly IServiceProvider _provider;
    private readonly ITestOutputHelper _output;

    public DisplayCaptureTest(ITestOutputHelper output)
    {
        _output = output;
        var services = new ServiceCollection();
        services.AddLogging(b => b.AddConsole().SetMinimumLevel(LogLevel.Debug));
        services.AddSingleton<IRecordingClock, RecordingClock>();
        services.AddSingleton<IRecordingStorage, LocalRecordingStorage>();
        services.AddSingleton<IDeviceEnumerationService, WindowsDeviceEnumerationService>();
        services.AddTransient<IScreenCaptureService, WgcScreenCaptureService>();
        services.AddTransient<IVideoEncoder, FfmpegVideoEncoder>();
        services.AddSingleton<IRecordingService, RecordingService>();
        _provider = services.BuildServiceProvider();
    }

    [Fact]
    public async Task DisplayCapture_ProducesValidMP4()
    {
        // Get first display
        var deviceSvc = _provider.GetRequiredService<IDeviceEnumerationService>();
        var displays = await deviceSvc.GetDisplaysAsync();
        Assert.NotEmpty(displays);
        var display = displays.First();
        _output.WriteLine($"Target display: {display.DisplayLabel}");

        // Configure recording for display - disable hardware encoding to use libx264 software encoder
        var outputDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),
            "ScreenForge");

        var settings = new RecordingSettings
        {
            CaptureMode = CaptureMode.Display,
            DisplayId = display.DeviceId,
            Width = 1280,
            Height = 720,
            Fps = 30,
            VideoQuality = VideoQuality.High,
            PreferHardwareEncoding = false,
            ShowCursor = true,
            OutputDirectory = outputDir
        };

        // Start recording
        var recorder = _provider.GetRequiredService<IRecordingService>();
        var errors = new List<string>();
        var states = new List<RecordingState>();
        recorder.StateChanged += (_, s) => { states.Add(s); _output.WriteLine($"State: {s}"); };
        if (recorder is RecordingService concrete)
            concrete.ErrorOccurred += (_, m) => { errors.Add(m); _output.WriteLine($"Error: {m}"); };

        await recorder.StartAsync(settings);
        await Task.Delay(TimeSpan.FromSeconds(3));
        await recorder.StopAsync();

        // Check output
        var storage = _provider.GetRequiredService<IRecordingStorage>();
        var recordings = await storage.GetRecordingsAsync(outputDir);
        var latest = recordings.OrderByDescending(r => r.CreatedAt).FirstOrDefault();

        Assert.NotNull(latest);
        var size = new FileInfo(latest.FilePath).Length;
        _output.WriteLine($"Output: {latest.FilePath} ({size} bytes)");
        Assert.True(size > 1000, "File too small");
        Assert.Empty(errors);
    }
}
