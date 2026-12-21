# Technology Stack

## Core Platform
| Technology | Purpose | Rationale |
|---|---|---|
| **C# / .NET 10 LTS** | Primary language & runtime | Long-term support, high performance, strong async/await, native Windows interop. |
| **WPF (XAML)** | Desktop UI | Mature, hardware-accelerated Windows UI framework with low memory overhead compared to Electron/WebView2. |
| **CommunityToolkit.Mvvm** | MVVM helpers | Source-generated `[ObservableProperty]` and `[RelayCommand]` reduce boilerplate. |
| **Microsoft.Extensions.DependencyInjection** | IoC container | Standard, lightweight DI for decoupling Core, Infrastructure, and App. |
| **Microsoft.Extensions.Logging** | Structured logging | Unified logging abstraction with file/debug sinks. |
| **System.Text.Json** | Configuration persistence | Built-in, fast, zero-dependency JSON serialization for `settings.json`. |

## Screen & Audio Capture
| Technology | Purpose | Rationale |
|---|---|---|
| **Windows.Graphics.Capture (WGC)** | Display, window, and region capture | Official modern Windows 10/11 capture API; hardware-accelerated, supports per-window capture and cursor toggle. |
| **Direct3D 11 / DirectX Interop** | Frame surface handling | Required by WGC to receive `IDirect3D11CaptureFrame` textures and copy/convert frames. |
| **WASAPI (via NAudio)** | System loopback & mic capture | Low-latency native Windows audio API; `WasapiLoopbackCapture` captures system audio without virtual audio cables. |

## Media Processing: FFmpeg Integration Evaluation
We evaluated two approaches for integrating FFmpeg (H.264 video + AAC audio -> MP4):

1. **FFmpeg.AutoGen (Native P/Invoke bindings to `avcodec`/`avformat`/`swscale`/`swresample`)**
   - *Pros:* Direct in-process memory access, zero pipe overhead, fine-grained timestamp (`pts`/`dts`) control per packet, no subprocess lifecycle issues.
   - *Cons:* Complex unsafe C# interop, manual memory/struct management, must bundle exact matching FFmpeg shared DLLs.
2. **FFmpeg Subprocess with Named Pipes**
   - *Pros:* Simpler process isolation, easier to debug, avoids unsafe P/Invoke crashes.
   - *Cons:* Two-stream synchronization (video pipe + audio pipe) is fragile, pipe backpressure can deadlock, and CLI argument construction is brittle.

**Recommendation:** Use **FFmpeg.AutoGen** (or a thin C++/CLI / P/Invoke wrapper around `libav*`) as the primary target architecture so that `IVideoEncoder`, `IAudioEncoder`, and `IMediaMuxer` operate on explicit `pts`/`dts` timestamps without arbitrary command-line strings. If a subprocess is ever used during early prototyping, it must remain hidden behind `IMediaMuxer` and use named pipes with explicit lifecycle management—never exposed to `Core` or `App`.

## Testing & Packaging
- **Testing:** `xUnit`, `Moq`, `Microsoft.Extensions.DependencyInjection`
- **Packaging:** `.NET self-contained` publish (`win-x64`) + **Inno Setup** (or **WiX Toolset** for MSI) so end users do not need to install .NET separately.

## Licensing Considerations
- **ScreenForge:** Proprietary or chosen OSS license.
- **NAudio:** MIT License (permissive).
- **FFmpeg:** LGPL v2.1+ (when built without `--enable-gpl` / `libx264`). Note: `libx264` is GPL. To distribute ScreenForge without GPL obligations, either use LGPL-compatible builds with hardware encoders (NVENC/QSV/AMF) or OpenH264, or comply with GPL if bundling `libx264`.
