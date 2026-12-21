# Coding Standards

## 1. C# Naming Conventions
- **Types, Methods, Properties, Events:** `PascalCase`
- **Local Variables, Parameters:** `camelCase`
- **Private Fields:** `_camelCase`
- **Interfaces:** `IPascalCase`
- **Async Methods:** Suffix with `Async` (e.g., `StartAsync`, `FinalizeAsync`).

## 2. Async/Await & Cancellation
- Never use `.Result`, `.Wait()`, or `Task.Run` wrappers around synchronous UI-blocking work without justification.
- Every `async` method in `Core` and `Infrastructure` must accept `CancellationToken cancellationToken = default` and honor it.
- Use `ConfigureAwait(false)` in `ScreenForge.Core` and `ScreenForge.Infrastructure` library code.

## 3. Dependency Injection & Interfaces
- Register services in `ScreenForge.App` composition root.
- Constructor-inject interfaces; never instantiate `Infrastructure` classes inside `ViewModels`.

## 4. Exception Handling & Logging
- Use `ILogger<T>` for structured logging; never swallow exceptions silently.
- Catch specific exceptions at subsystem boundaries (capture, encoder, storage) and surface user-friendly messages to `App`.

## 5. XML Documentation & Comments
- Add concise XML doc comments (`/// <summary>`) to all public interfaces, models, and service methods.
- Comment *why* a non-obvious decision (e.g., timestamp offset or D3D11 flag) is made, not *what* the code literally does.

## 6. MVVM Rules
- ViewModels inherit from `ObservableObject` (`CommunityToolkit.Mvvm.ComponentModel`).
- Commands use `[RelayCommand]`.
- Zero `System.Windows` / UI types in `ScreenForge.Core`.
