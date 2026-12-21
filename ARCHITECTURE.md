# System Architecture

## 1. Overview
ScreenForge follows **Clean Architecture** combined with **MVVM** for the WPF presentation layer. All recording orchestration, state management, and domain rules live in `ScreenForge.Core`, while Windows-specific capture, audio, encoding, and storage live in `ScreenForge.Infrastructure`.

## 2. Layered Architecture

```mermaid
flowchart TB
    App["ScreenForge.App (WPF / XAML / ViewModels)"]
    Core["ScreenForge.Core (Interfaces / Models / State Machine)"]
    Infra["ScreenForge.Infrastructure (WGC / WASAPI / FFmpeg / Storage)"]

    App --> Core
    Infra --> Core
    App -.->|"DI Composition Root only"| Infra
```

### Project Responsibilities
- **ScreenForge.App:** Views, ViewModels (`CommunityToolkit.Mvvm`), UI state, dark theme styles, navigation, global hotkeys, and DI composition root. Never calls WGC, WASAPI, or FFmpeg directly.
- **ScreenForge.Core:** `RecordingSettings`, `RecordingState`, `IRecordingService`, `IRecordingClock`, pipeline interfaces, validation rules, and domain exceptions.
- **ScreenForge.Infrastructure:** `Windows.Graphics.Capture` + D3D11, WASAPI loopback/mic via `NAudio`, `IAudioMixer`, FFmpeg encoding/muxing, hardware encoder detection, JSON settings persistence, and file logging.

## 3. Recording State Machine

```mermaid
stateDiagram-v2
    [*] --> Idle
    Idle --> Preparing : StartAsync()
    Preparing --> Recording : Pipeline Ready
    Preparing --> Error : Init Failure / Cancelled
    Recording --> Paused : PauseAsync()
    Paused --> Recording : ResumeAsync()
    Recording --> Finalizing : StopAsync()
    Paused --> Finalizing : StopAsync()
    Recording --> Error : Fatal Capture/Encoder/Disk Error
    Paused --> Error : Fatal Error
    Finalizing --> Completed : Muxer Finalized
    Finalizing --> Error : Finalize Failure
    Completed --> Idle : Reset()
    Error --> Idle : Recover / Reset()
```

- **Invalid Transitions:** e.g., calling `PauseAsync()` from `Idle` or `StartAsync()` while `Recording` throws `InvalidOperationException` (or a domain-specific state exception).
- **Cancellation & Shutdown:** If the application closes or `CancelAsync()` is called during `Recording` or `Paused`, the service transitions to `Finalizing` (to flush/close handles safely) or aborts and cleans up temporary `.tmp` files before disposing all resources.

## 4. UI Architecture
Minimal, dark-theme-first Windows desktop UI with five main sections:
1. **Dashboard:** Quick-start capture target selector (Display / Window / Region), audio toggles, and recent recordings list.
2. **Recording:** Active session status indicator, live elapsed timer, Pause/Resume, Stop, and Cancel controls.
3. **Recordings Library:** Local MP4 list from `Videos/ScreenForge/`, built-in playback, rename, delete, and open-in-Explorer.
4. **Settings:** Resolution, FPS, quality preset, hardware/software encoding preference, microphone/system audio devices, cursor visibility, output directory.
5. **About:** Application version, FFmpeg/NAudio licensing notices, and local log folder link.
