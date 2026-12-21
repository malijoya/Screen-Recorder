# AGENTS.md — Instructions for AI Coding Agents

This file defines permanent engineering rules for any AI coding agent working in the **ScreenForge** repository.

## 1. Before You Edit
- **Inspect the repository first.** Read [ARCHITECTURE.md](ARCHITECTURE.md), [PROJECT_STRUCTURE.md](PROJECT_STRUCTURE.md), [CODING_STANDARDS.md](CODING_STANDARDS.md), and [RECORDING_PIPELINE.md](RECORDING_PIPELINE.md) before making changes.
- **Check the current milestone** in [ROADMAP.md](ROADMAP.md) so you do not jump ahead or build unrequested abstractions.

## 2. Architecture & Dependency Boundaries
- **Respect Clean Architecture:**
  - `ScreenForge.Core` must NEVER depend on WPF, `ScreenForge.Infrastructure`, or `ScreenForge.App`.
  - `ScreenForge.App` (Views/ViewModels) must NEVER directly call Windows capture, audio, or FFmpeg APIs. All recording operations go through `IRecordingService`.
- **Do not bypass interfaces.** Program against `ScreenForge.Core.Interfaces` and wire implementations via `Microsoft.Extensions.DependencyInjection`.
- **Do not create unnecessary dependencies.** Avoid adding NuGet packages unless justified and documented.

## 3. Code Quality & Correctness
- **Do not invent APIs.** Verify Windows SDK (`Windows.Graphics.Capture`, Direct3D 11, WASAPI) and NuGet package APIs before using them.
- **Write maintainable C#.** Keep classes focused and small; do not generate giant files with unrelated responsibilities.
- **Use `async`/`await` properly.** Never block the UI thread; pass and honor `CancellationToken` on all async operations.
- **Dispose unmanaged resources.** Capture sessions, Direct3D surfaces, audio clients, and FFmpeg handles/processes must implement `IDisposable` or `IAsyncDisposable` and be disposed deterministically.
- **Do not rewrite existing functionality** without a clear, documented reason.

## 4. Verification & Honesty
- **Add tests** in `ScreenForge.Tests` for business logic, state transitions, validation, and storage rules.
- **Build after meaningful changes** (`dotnet build ScreenForge.sln` and `dotnet test ScreenForge.sln`).
- **Update documentation** when architecture, interfaces, or decisions change.
- **Never claim a feature works** unless you have verified it end-to-end. An interface or stub is not a working feature.
- **Explain important design decisions** in your final summary and update [DECISIONS.md](DECISIONS.md) when appropriate.
