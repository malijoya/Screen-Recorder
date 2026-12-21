# Implementation Roadmap

## Milestone 1: Environment and Solution Initialization (Current)
- **Objectives:** Establish Clean Architecture solution, core interfaces, configuration models, and engineering documentation.
- **Deliverables:** `ScreenForge.sln`, 4 projects, core interfaces/enums, and all root `.md` documentation.
- **Acceptance Criteria:** Solution structure matches `PROJECT_STRUCTURE.md` and compiles cleanly on Windows with .NET 10 SDK.

## Milestone 2: WPF UI Foundation
- **Objectives:** Build the dark-themed WPF shell, navigation between the 5 sections, DI composition root, and settings persistence (`settings.json`).
- **Dependencies:** Milestone 1.
- **Acceptance Criteria:** App launches, navigates cleanly, and persists `RecordingSettings` to `%AppData%/ScreenForge/settings.json`.

## Milestone 3: Screen Capture (`Windows.Graphics.Capture` + D3D11)
- **Objectives:** Implement `IDeviceEnumerationService` (displays/windows) and `IScreenCaptureService` with bounded frame buffering.
- **Dependencies:** Milestone 2.
- **Acceptance Criteria:** Captures display, window, or region frames with cursor toggle and monotonic timestamps.

## Milestone 4: Basic Video Encoding (H.264 -> MP4)
- **Objectives:** Implement `IVideoEncoder` and `IMediaMuxer` with hardware detection and software fallback.
- **Dependencies:** Milestone 3.
- **Acceptance Criteria:** Produces playable MP4 files with valid `moov` atoms and accurate duration.

## Milestone 5: Microphone Capture (WASAPI)
- **Objectives:** Implement microphone enumeration and `IAudioCaptureService` via `NAudio` WASAPI.
- **Dependencies:** Milestone 2.
- **Acceptance Criteria:** Captures PCM microphone audio with timestamps and handles device disconnection gracefully.

## Milestone 6: System Audio Capture (WASAPI Loopback)
- **Objectives:** Implement system audio loopback capture via `NAudio` `WasapiLoopbackCapture`.
- **Dependencies:** Milestone 5.
- **Acceptance Criteria:** Captures desktop audio without virtual audio cables.

## Milestone 7: Audio Mixing and Synchronization
- **Objectives:** Implement `IAudioMixer` (resampling, channel conversion, mixing) and `IAudioEncoder` (AAC).
- **Dependencies:** Milestones 4, 5, 6.
- **Acceptance Criteria:** Simultaneous system + mic audio stays in sync with video over 30+ minute recordings.

## Milestone 8: Recording Controls & State Machine
- **Objectives:** Complete `IRecordingService` state machine (Start, Pause, Resume, Stop, Cancel) and global hotkeys.
- **Dependencies:** Milestone 7.
- **Acceptance Criteria:** Pause/Resume produces seamless MP4 timelines; UI never freezes.

## Milestone 9: Recording Library
- **Objectives:** Implement `IRecordingStorage` listing, built-in playback, rename, delete, and folder management.
- **Dependencies:** Milestone 8.
- **Acceptance Criteria:** Users can browse, play, rename, and delete local recordings.

## Milestone 10: Advanced Recording Features
- **Objectives:** Region selection overlay, audio-only/video-only edge cases, and disk-space monitoring.
- **Dependencies:** Milestone 9.
- **Acceptance Criteria:** Custom region capture and low-disk-space graceful stop work reliably.

## Milestone 11: Testing and Optimization
- **Objectives:** Full unit/integration test suite, memory/CPU profiling, and long-recording soak tests.
- **Dependencies:** Milestone 10.
- **Acceptance Criteria:** Zero memory leaks over 1-hour+ recordings; all tests pass.

## Milestone 12: Windows Packaging and Release
- **Objectives:** Self-contained `win-x64` publish and Inno Setup / WiX installer.
- **Dependencies:** Milestone 11.
- **Acceptance Criteria:** Clean install/uninstall on a fresh Windows 10/11 machine without pre-installed .NET.
