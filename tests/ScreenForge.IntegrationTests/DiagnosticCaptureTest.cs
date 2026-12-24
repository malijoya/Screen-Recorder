using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ScreenForge.Core.Configuration;
using ScreenForge.Core.Enums;
using ScreenForge.Core.Interfaces;
using ScreenForge.Core.Services;
using ScreenForge.Infrastructure.Capture;
using ScreenForge.Infrastructure.Devices;
using ScreenForge.Infrastructure.Encoding;
using ScreenForge.Infrastructure.Storage;
using Xunit;

namespace ScreenForge.IntegrationTests;

/// <summary>
/// Diagnostic test: lists windows and tries to initialize WGC capture on a live window.
/// </summary>
public sealed class DiagnosticCaptureTest
{
    [Fact]
    public async Task ListWindowsAndAttemptCapture_WithErrorDetail()
    {
        // 1. Enumerate windows
        var services = new ServiceCollection();
        services.AddLogging(b => b.AddConsole().SetMinimumLevel(LogLevel.Debug));
        services.AddSingleton<IRecordingClock, RecordingClock>();
        services.AddSingleton<IRecordingStorage, LocalRecordingStorage>();
        services.AddSingleton<IDeviceEnumerationService, WindowsDeviceEnumerationService>();
        services.AddTransient<IScreenCaptureService, WgcScreenCaptureService>();
        services.AddTransient<IVideoEncoder, FfmpegVideoEncoder>();
        services.AddSingleton<IRecordingService, RecordingService>();
        var provider = services.BuildServiceProvider();

        var deviceSvc = provider.GetRequiredService<IDeviceEnumerationService>();
        var windows = await deviceSvc.GetWindowsAsync();

        Console.WriteLine($"Total windows enumerated: {windows.Count}");

        // 2. Try Window capture on Antigravity IDE or any visible window
        var targetWindow = windows.FirstOrDefault(w =>
            w.Title.Contains("Antigravity", StringComparison.OrdinalIgnoreCase) ||
            w.Title.Contains("VS Code", StringComparison.OrdinalIgnoreCase) ||
            w.ProcessName.Contains("Antigravity", StringComparison.OrdinalIgnoreCase) ||
            w.ProcessName.Contains("Code", StringComparison.OrdinalIgnoreCase));

        if (targetWindow is null)
        {
            targetWindow = windows.FirstOrDefault(w => !w.IsMinimized);
        }

        if (targetWindow is null)
        {
            Assert.Fail("No windows found to capture.");
        }

        Console.WriteLine($"Target window: [{targetWindow.ProcessName}] '{targetWindow.Title}' (handle={targetWindow.Handle})");

        // 3. Try to start recording on this window
        var recorder = provider.GetRequiredService<IRecordingService>();
        var startErrors = new List<string>();
        var stateChanges = new List<RecordingState>();
        recorder.StateChanged += (_, s) => 
        { 
            stateChanges.Add(s);
            Console.WriteLine($"State changed to: {s}"); 
        };

        if (recorder is RecordingService concreteRecorder)
        {
            concreteRecorder.ErrorOccurred += (_, msg) => 
            { 
                startErrors.Add(msg);
                Console.WriteLine($"Error event: {msg}"); 
            };
        }

        var outputDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),
            "ScreenForge");
        Directory.CreateDirectory(outputDirectory);

        var settings = new RecordingSettings
        {
            CaptureMode = CaptureMode.Window,
            WindowHandle = targetWindow.Handle,
            Width = 1280,
            Height = 720,
            Fps = 30,
            VideoQuality = VideoQuality.High,
            PreferHardwareEncoding = true,
            ShowCursor = true,
            OutputDirectory = outputDirectory
        };

        try
        {
            Console.WriteLine("Calling StartAsync...");
            await recorder.StartAsync(settings);
            Console.WriteLine($"State after Start: {recorder.CurrentState}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"*** StartAsync threw: {ex.Message}");
            Console.WriteLine($"Start errors captured: {string.Join("; ", startErrors)}");
            Console.WriteLine($"State changes: {string.Join(", ", stateChanges)}");
        }

        // 4. Stop - defensive, even if in error
        Console.WriteLine("Stopping...");
        var stopErrors = new List<string>();
        if (recorder is RecordingService concreteRecorder2)
        {
            concreteRecorder2.ErrorOccurred += (_, msg) => stopErrors.Add(msg);
        }

        try
        {
            await recorder.StopAsync();
            Console.WriteLine($"Final state: {recorder.CurrentState}");
        }
        catch (InvalidOperationException ioex)
        {
            Console.WriteLine($"*** InvalidOperationException during StopAsync: {ioex.Message}");
            Console.WriteLine($"Stop errors captured: {string.Join("; ", stopErrors)}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"*** Exception during StopAsync: {ex.Message}");
            Console.WriteLine($"Stop errors captured: {string.Join("; ", stopErrors)}");
        }

        // 5. Verify output
        var storage = provider.GetRequiredService<IRecordingStorage>();
        var recordings = await storage.GetRecordingsAsync(outputDirectory);
        var latest = recordings.OrderByDescending(r => r.CreatedAt).FirstOrDefault();

        Console.WriteLine($"Start errors: {string.Join("; ", startErrors)}");
        Console.WriteLine($"Stop errors: {string.Join("; ", stopErrors)}");
        Console.WriteLine($"State changes: {string.Join(", ", stateChanges)}");
        Console.WriteLine($"Recordings found: {recordings.Count}");

        if (latest != null)
        {
            var fileSize = new FileInfo(latest.FilePath).Length;
            Console.WriteLine($"Output file: {latest.FilePath} ({fileSize} bytes)");
            Assert.True(fileSize > 1024 * 100, "Output file too small");
        }
        else
        {
            Console.WriteLine("No recordings found.");
            Assert.True(false, "No recording output file was produced.");
        }
    }
}
