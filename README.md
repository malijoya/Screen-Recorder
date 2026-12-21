# ScreenForge

ScreenForge is a native Windows desktop screen recording application built with C#, .NET 10 LTS, and WPF. It is designed to be lightweight, reliable, and 100% local-first—requiring no internet connection, user accounts, or cloud services.

> **Project Status:** Architecture & Initialization Phase.  
> The solution structure, core domain contracts, and engineering specifications are in place. The recording engine, audio capture, FFmpeg encoding pipeline, and WPF UI are **not yet implemented**.

---

## Planned Features

- **Capture Modes:** Entire desktop/display, individual application windows, or custom screen regions.
- **Audio Capture:** System audio (WASAPI loopback), microphone audio (WASAPI capture), or both simultaneously.
- **Recording Controls:** Start, stop, pause, resume, live recording timer, and configurable keyboard shortcuts.
- **Configuration:** FPS, resolution, video quality presets, cursor visibility, output directory, and device selection.
- **Encoding:** H.264 video + AAC audio in MP4 containers, with hardware encoder detection and automatic software fallback.
- **Library & Playback:** Local recording history, playback, renaming, and file management.

---

## Technology Stack

- **Language & Runtime:** C# on .NET 10 LTS
- **UI Framework:** WPF (XAML) with `CommunityToolkit.Mvvm`
- **DI & Logging:** `Microsoft.Extensions.DependencyInjection`, `Microsoft.Extensions.Logging`
- **Screen Capture:** `Windows.Graphics.Capture` + Direct3D 11
- **Audio Capture:** WASAPI via `NAudio`
- **Media Processing:** FFmpeg (H.264 / AAC / MP4)
- **Testing:** xUnit + Moq

---

## Prerequisites

- Windows 10 (version 1903 / Build 18362 or later; recommended 2004 / Build 19041+) or Windows 11
- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- Windows 10/11 SDK (10.0.19041.0 or later)
- Visual Studio 2022/2025 or JetBrains Rider (with .NET Desktop Development workload)
- Git

---

## Development Setup

```powershell
git clone <repository-url>
cd "Personal Screenrecorder"
dotnet restore ScreenForge.sln
```

## Build, Test & Packaging Instructions

```powershell
# Build the solution
dotnet build ScreenForge.sln

# Run unit tests
dotnet test ScreenForge.sln

# Run the WPF application
dotnet run --project src/ScreenForge.App/ScreenForge.App.csproj

# Publish self-contained win-x64 build
./scripts/publish.ps1
```

## Usage & Troubleshooting

- **Capture Modes:** Display, Window, or Region (`Windows.Graphics.Capture` + D3D11).
- **Audio:** WASAPI microphone capture and system audio loopback (48 kHz stereo internal format).
- **Output Files:** Saved to `%UserProfile%\Videos\ScreenForge\ScreenForge_YYYY-MM-DD_HH-mm-ss.mp4`.
- **FFmpeg Requirement:** `ffmpeg.exe` must be available on `PATH` for H.264 MP4 encoding.
- **Known Limitations:** Live A/V muxing into a single FFmpeg pass and hardware soak testing on physical multi-monitor setups require end-to-end verification on the target Windows machine.

---

## Documentation Index

- [ARCHITECTURE.md](ARCHITECTURE.md) — System architecture, state machine, and component responsibilities
- [RECORDING_PIPELINE.md](RECORDING_PIPELINE.md) — Detailed audio/video capture, sync, buffering, and muxing design
- [ROADMAP.md](ROADMAP.md) — Incremental 12-milestone implementation plan
- [TECH_STACK.md](TECH_STACK.md) — Technology choices, tradeoffs, and licensing
- [PROJECT_STRUCTURE.md](PROJECT_STRUCTURE.md) — Folder layout and dependency boundaries
- [CODING_STANDARDS.md](CODING_STANDARDS.md) — C#, async, MVVM, and logging conventions
- [TESTING.md](TESTING.md) — Unit, integration, sync, and performance testing strategy
- [DECISIONS.md](DECISIONS.md) — Architecture Decision Records (ADRs)
- [AGENTS.md](AGENTS.md) — Permanent instructions for AI coding agents
