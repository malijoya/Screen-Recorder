using CommunityToolkit.Mvvm.ComponentModel;

namespace ScreenForge.App.ViewModels;

public sealed class AboutViewModel : ObservableObject
{
    public string ProductName => "ScreenForge";
    public string Version => "0.1.0-alpha (UI Foundation)";
    public string Description => "A lightweight, local-first native Windows screen recorder built with .NET 10, WPF, Windows.Graphics.Capture, WASAPI, and FFmpeg.";
    public string LicensingSummary => "NAudio (MIT) • CommunityToolkit.Mvvm (MIT) • FFmpeg (LGPL/GPL depending on build configuration)";
}
