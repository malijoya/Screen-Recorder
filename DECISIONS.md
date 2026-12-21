# Architecture Decision Records (ADRs)

## ADR-001: WPF over Electron / WebView2
- **Context:** ScreenForge is a native Windows screen recorder requiring low idle memory, high-FPS capture, and direct Windows SDK / Direct3D 11 access.
- **Decision:** Use WPF (.NET 10 LTS).
- **Alternatives:** Electron, Tauri, WinUI 3.
- **Consequences:** Minimal memory footprint, direct WinRT/COM interop, mature tooling. Windows-only (acceptable, as WGC and WASAPI are Windows-only).

## ADR-002: C# / .NET 10 LTS over JavaScript Desktop Frameworks
- **Context:** Real-time video/audio buffering and synchronization require predictable memory management, strong typing, and native thread control.
- **Decision:** Use C# on .NET 10 LTS.
- **Alternatives:** Node.js/TypeScript, C++ (Qt/Win32).
- **Consequences:** Much faster UI and business-logic development than pure C++, while retaining `Span<T>`, `Channel<T>`, and P/Invoke performance.

## ADR-003: MVVM with CommunityToolkit.Mvvm
- **Context:** UI state must remain decoupled from recording logic.
- **Decision:** Use MVVM with `CommunityToolkit.Mvvm`.
- **Alternatives:** Code-behind, ReactiveUI.
- **Consequences:** Clean separation of concerns, testable ViewModels, minimal boilerplate.

## ADR-004: Windows.Graphics.Capture (WGC) for Screen Capture
- **Context:** Need to capture displays, individual windows (even when occluded), and custom regions on Windows 10/11.
- **Decision:** Use `Windows.Graphics.Capture` with Direct3D 11 interop.
- **Alternatives:** GDI BitBlt (slow, no hardware acceleration), DXGI Desktop Duplication (display-only, no per-window capture).
- **Consequences:** Modern, hardware-accelerated capture; requires Windows 10 1903+.

## ADR-005: WASAPI (via NAudio) for Audio Capture
- **Context:** Need both system audio loopback and microphone capture without requiring users to install virtual audio cables.
- **Decision:** Use WASAPI Loopback and WASAPI Capture via `NAudio`.
- **Alternatives:** DirectSound, WaveIn.
- **Consequences:** Low-latency, per-device capture; requires resampling/mixing because system and mic devices may use different sample rates and clocks.

## ADR-006: FFmpeg for Encoding and MP4 Muxing
- **Context:** Need reliable H.264 + AAC encoding into MP4 with hardware acceleration detection and software fallback.
- **Decision:** Use FFmpeg (targeting `FFmpeg.AutoGen` behind `IVideoEncoder`/`IAudioEncoder`/`IMediaMuxer`).
- **Alternatives:** Windows Media Foundation (`IMFSinkWriter`), GStreamer.
- **Consequences:** Industry-standard codec support and container finalization; requires careful FFmpeg licensing review.

## ADR-007: Local-First Storage (JSON + File System)
- **Context:** ScreenForge must work 100% offline with no accounts or cloud services.
- **Decision:** Store settings in `%AppData%/ScreenForge/settings.json` and recordings in `Videos/ScreenForge/`. Avoid SQLite unless metadata querying later demands it.
- **Alternatives:** SQLite, cloud storage.
- **Consequences:** Zero database setup, human-readable config, simple backup/cleanup.

## ADR-008: Interface-Based Recording Services
- **Context:** Hardware-dependent Windows APIs cannot be unit-tested directly.
- **Decision:** Define all pipeline contracts (`IRecordingService`, `IScreenCaptureService`, `IAudioCaptureService`, `IVideoEncoder`, `IAudioEncoder`, `IMediaMuxer`, `IRecordingClock`) in `ScreenForge.Core`.
- **Alternatives:** Direct concrete classes in Infrastructure.
- **Consequences:** Full unit testability of state machine, clock, and orchestration via mocks.

## ADR-009: Managed FFmpeg Subprocess with Stdin Pipe for Milestone 4
- **Context:** Milestone 4 requires reliable H.264 -> MP4 encoding with hardware detection (`h264_nvenc`, `h264_qsv`, `h264_amf`) and software fallback (`libx264`), without destabilizing the .NET process with `unsafe` `FFmpeg.AutoGen` native pointers.
- **Decision:** Implement `FfmpegVideoEncoder` using a managed `ffmpeg.exe` subprocess with `StandardInput` rawvideo (`bgra`) pipe, explicit process lifecycle management, and `.tmp` -> `.mp4` atomic finalization.
- **Alternatives:** `FFmpeg.AutoGen` (higher `unsafe` complexity), named pipes (more complex setup for single-stream video).
- **Consequences:** Process-isolated, easy to debug, and replaceable behind `IVideoEncoder`. **Licensing note:** `libx264` is GPL; before public distribution, either comply with GPL or ship an LGPL FFmpeg build using hardware encoders / `libopenh264`.
