# Recording Pipeline Architecture

## 1. Conceptual Data Flow

```mermaid
flowchart LR
    WGC["Screen Capture (WGC + D3D11)"] --> VBuf["Bounded Video Frame Buffer"]
    VBuf --> VEnc["Video Encoder (H.264)"]
    VEnc --> Mux["Media Muxer (MP4)"]

    Sys["System Audio (WASAPI Loopback)"] --> ABuf1["Audio Buffer (System)"]
    Mic["Microphone (WASAPI Capture)"] --> ABuf2["Audio Buffer (Mic)"]
    ABuf1 --> Mix["Audio Mixer (Resample + Mix)"]
    ABuf2 --> Mix
    Mix --> AEnc["Audio Encoder (AAC)"]
    AEnc --> Mux

    Clock["IRecordingClock (Monotonic, Pause-Aware)"] -.->|"Timestamps"| VBuf
    Clock -.->|"Timestamps"| ABuf1
    Clock -.->|"Timestamps"| ABuf2
```

## 2. Synchronization & Timestamps
- **Shared Clock (`IRecordingClock`):** A single monotonic `Stopwatch`-backed clock starts at `00:00:00` when recording begins.
- **Pause & Resume:** When `Pause()` is called, the clock stops accumulating active time. When `Resume()` is called, the paused duration is subtracted from all subsequent timestamps so the output MP4 timeline remains continuous without gaps or A/V drift.
- **Independent Streams:** Video frames and audio buffers arrive asynchronously. Every frame and audio chunk is stamped with `IRecordingClock.GetElapsed()` upon arrival.

## 3. Buffering, Backpressure & Frame Dropping
- **Bounded Channels:** Both video and audio pipelines use bounded `System.Threading.Channels.Channel<T>` buffers to prevent unbounded memory growth during long recordings.
- **Video Frame Dropping:** If the video encoder falls behind and the bounded video channel is full, the oldest unencoded frame is dropped (or the incoming frame is dropped with a logged warning) rather than blocking the WGC capture callback or exhausting RAM.
- **Audio Resampling & Mixing:** System audio and microphone audio may have different sample rates (e.g., 44.1 kHz vs 48 kHz) and channel counts (stereo vs mono). `IAudioMixer` resamples and converts both streams to a unified format (e.g., 48000 Hz, Stereo, 32-bit float) before mixing and encoding to AAC.

## 4. Hardware Encoding Detection & Fallback
- During `Preparing`, the encoder probes for hardware H.264 encoders (NVENC, Intel QSV, AMD AMF) if `PreferHardwareEncoding` is enabled.
- If no hardware encoder is available or initialization fails, it automatically falls back to software H.264 encoding.

## 5. Finalization & Failure Handling
- **Temp Files:** Recordings write to `<outputDir>/.tmp_<timestamp>.mp4.tmp` and are atomically renamed to `ScreenForge_YYYY-MM-DD_HH-mm-ss.mp4` only after `IMediaMuxer.FinalizeAsync()` succeeds (writing the MP4 `moov` atom).
- **Device Disconnection:** If a microphone disconnects mid-recording, audio capture logs the event and continues with silence for that track rather than crashing the video recording.
- **Insufficient Disk Space:** Periodic disk-space checks trigger a graceful stop and finalization before the drive fills completely.
- **Resource Disposal:** All capture sessions, D3D11 textures, audio clients, and encoder contexts implement `IAsyncDisposable`/`IDisposable` and are disposed in reverse initialization order.
