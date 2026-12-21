using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Extensions.Logging;
using NAudio.CoreAudioApi;
using ScreenForge.Core.Interfaces;
using ScreenForge.Core.Models;

namespace ScreenForge.Infrastructure.Devices;

/// <summary>
/// Enumerates Windows displays, visible application windows, and WASAPI audio endpoints.
/// </summary>
public sealed class WindowsDeviceEnumerationService : IDeviceEnumerationService
{
    private readonly ILogger<WindowsDeviceEnumerationService> _logger;

    public WindowsDeviceEnumerationService(ILogger<WindowsDeviceEnumerationService> logger)
    {
        _logger = logger;
    }

    public Task<IReadOnlyList<DisplayInfo>> GetDisplaysAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var displays = new List<DisplayInfo>();
        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr hMonitor, IntPtr hdcMonitor, ref Rect lprcMonitor, IntPtr dwData) =>
        {
            var info = new MonitorInfoEx { cbSize = Marshal.SizeOf<MonitorInfoEx>() };
            if (GetMonitorInfo(hMonitor, ref info))
            {
                int width = info.rcMonitor.Right - info.rcMonitor.Left;
                int height = info.rcMonitor.Bottom - info.rcMonitor.Top;
                bool isPrimary = (info.dwFlags & MonitorInfoPrimaryFlag) != 0;
                string name = info.szDevice.TrimEnd('\0');
                displays.Add(new DisplayInfo(name, name, width, height, isPrimary));
            }
            return true;
        }, IntPtr.Zero);

        return Task.FromResult<IReadOnlyList<DisplayInfo>>(displays);
    }

    public Task<IReadOnlyList<WindowInfo>> GetWindowsAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        uint currentPid = (uint)Environment.ProcessId;
        var windows = new List<WindowInfo>();

        EnumWindows((hWnd, _) =>
        {
            if (!IsWindowVisible(hWnd))
                return true;

            int length = GetWindowTextLength(hWnd);
            if (length == 0)
                return true;

            var sb = new StringBuilder(length + 1);
            _ = GetWindowText(hWnd, sb, sb.Capacity);
            string title = sb.ToString();
            if (string.IsNullOrWhiteSpace(title))
                return true;

            GetWindowThreadProcessId(hWnd, out uint pid);
            if (pid == (uint)currentPid)
                return true;

            string processName = "Unknown";
            try
            {
                using var proc = Process.GetProcessById((int)pid);
                processName = proc.ProcessName;
            }
            catch
            {
                // Process may have exited between enumeration and lookup.
            }

            bool isMinimized = IsIconic(hWnd);
            windows.Add(new WindowInfo(hWnd.ToInt64(), title, processName, isMinimized));
            return true;
        }, IntPtr.Zero);

        return Task.FromResult<IReadOnlyList<WindowInfo>>(windows);
    }

    public Task<IReadOnlyList<AudioDeviceInfo>> GetMicrophonesAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var result = new List<AudioDeviceInfo>();
        try
        {
            using var enumerator = new MMDeviceEnumerator();
            string? defaultId = null;
            try
            {
                using var defaultDevice = enumerator.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Multimedia);
                defaultId = defaultDevice.ID;
            }
            catch (COMException ex)
            {
                _logger.LogDebug(ex, "No default capture audio endpoint found.");
            }

            foreach (var device in enumerator.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active))
            {
                using (device)
                {
                    result.Add(new AudioDeviceInfo(
                        device.ID,
                        device.FriendlyName,
                        device.ID == defaultId,
                        SupportsLoopback: false));
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to enumerate microphone devices.");
        }

        return Task.FromResult<IReadOnlyList<AudioDeviceInfo>>(result);
    }

    public Task<AudioDeviceInfo?> GetDefaultPlaybackDeviceAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            using var enumerator = new MMDeviceEnumerator();
            using var device = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
            var info = new AudioDeviceInfo(
                device.ID,
                device.FriendlyName,
                IsDefault: true,
                SupportsLoopback: true);
            return Task.FromResult<AudioDeviceInfo?>(info);
        }
        catch (COMException ex)
        {
            _logger.LogDebug(ex, "No default playback audio endpoint found for WASAPI loopback.");
            return Task.FromResult<AudioDeviceInfo?>(null);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to query default playback device.");
            return Task.FromResult<AudioDeviceInfo?>(null);
        }
    }

    #region Win32 Interop

    private const int MonitorInfoPrimaryFlag = 1;

    private delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdcMonitor, ref Rect lprcMonitor, IntPtr dwData);
    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr lprcClip, MonitorEnumProc lpfnEnum, IntPtr dwData);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MonitorInfoEx lpmi);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool IsIconic(IntPtr hWnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowTextLength(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct MonitorInfoEx
    {
        public int cbSize;
        public Rect rcMonitor;
        public Rect rcWork;
        public int dwFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string szDevice;
    }

    #endregion
}
