# Testing Strategy

## 1. Unit Testing (`ScreenForge.Tests`)
- **Framework:** `xUnit` + `Moq`.
- **Scope:**
  - `IRecordingService` state machine transitions (valid, invalid, error recovery, cancellation).
  - `IRecordingClock` monotonic timing and pause/resume offset math.
  - `RecordingSettings` validation rules and JSON serialization/deserialization.
  - `IRecordingStorage` filename generation, temp-to-final naming, and directory creation.
- **Rule:** Never call hardware-dependent Windows APIs (WGC, D3D11, WASAPI) in unit tests; mock `Core` interfaces instead.

## 2. Integration Testing
- Use `Microsoft.Extensions.DependencyInjection` to verify service wiring and configuration loading.
- Test `IAudioMixer` with synthetic PCM buffers (e.g., 44.1 kHz mono + 48 kHz stereo) to verify resampling and mixing math.

## 3. Hardware-Dependent & Manual Verification
- **A/V Synchronization:** Record a 60-second video of an on-screen audio/visual sync test (clapper/beep) and verify A/V drift is < 40 ms.
- **Long-Recording Soak Test:** Run a 60+ minute recording and monitor private bytes / working set to confirm bounded memory usage (no leaks).
- **Device Disconnect:** Unplug a USB microphone mid-recording and verify graceful continuation.
