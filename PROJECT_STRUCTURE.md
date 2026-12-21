# Project Structure

```text
ScreenForge/
├── ScreenForge.sln
├── .gitignore
├── README.md
├── ARCHITECTURE.md
├── AGENTS.md
├── ROADMAP.md
├── TECH_STACK.md
├── PROJECT_STRUCTURE.md
├── RECORDING_PIPELINE.md
├── CODING_STANDARDS.md
├── TESTING.md
├── DECISIONS.md
├── src/
│   ├── ScreenForge.App/           # WPF UI, ViewModels, DI composition root
│   │   ├── Views/
│   │   ├── ViewModels/
│   │   ├── Controls/
│   │   ├── Converters/
│   │   ├── Resources/
│   │   ├── Styles/
│   │   └── Services/
│   ├── ScreenForge.Core/          # Domain models, enums, interfaces, state machine
│   │   ├── Models/
│   │   ├── Interfaces/
│   │   ├── Enums/
│   │   ├── Services/
│   │   ├── Exceptions/
│   │   └── Configuration/
│   └── ScreenForge.Infrastructure/# WGC, D3D11, WASAPI, FFmpeg, storage, logging
│       ├── Capture/
│       ├── Audio/
│       ├── Encoding/
│       ├── Media/
│       ├── Storage/
│       ├── Devices/
│       ├── Configuration/
│       └── Logging/
├── tests/
│   └── ScreenForge.Tests/         # xUnit unit & integration tests
├── docs/                          # Additional technical specs & diagrams
├── assets/                        # App icons, branding, static resources
└── scripts/                       # Build, packaging, and utility scripts
```

## Dependency Direction
```text
ScreenForge.App  ──▶  ScreenForge.Core  ◀──  ScreenForge.Infrastructure
       │                                              ▲
       └──────────────────────────────────────────────┘ (DI registration only)
```
- `ScreenForge.Core` has **zero** project references.
- `ScreenForge.Infrastructure` references `ScreenForge.Core`.
- `ScreenForge.App` references `ScreenForge.Core` and `ScreenForge.Infrastructure` (solely for DI registration in `App.xaml.cs`).
- `ScreenForge.Tests` references `ScreenForge.Core` (and `ScreenForge.Infrastructure` only for integration tests).
