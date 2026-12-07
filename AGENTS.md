# Repository Guidelines

## Project Overview

NOTED is a Final Fantasy XIV plugin for the Dalamud modding framework (C#, .NET 10). It displays duty-specific notes as ImGui overlays: each note is bound to one duty (or "No Duty"), optionally filtered by job, and shows automatically when you enter that duty. Single project, no web tooling, no JS — everything lives under `NOTED/`. License: AGPL-3.0.

## Architecture & Data Flow

- Entry point: `NOTED/Plugin.cs` (`Plugin : IDalamudPlugin`). Dalamud injects services via the constructor (`IClientState`, `IObjectTable`, `ICommandManager`, `ICondition`, `IDalamudPluginInterface`, `IFramework`, `IDataManager`, `IGameGui`, `IKeyState`, `IPluginLog`), which are then re-exposed as `public static` properties on `Plugin` — the de-facto service locator used by all helpers and windows.
- Per frame:
  1. `Draw()` detects territory change (`ClientState.TerritoryType`; sentinel `ushort.MaxValue` for "No Duty" via `Plugin.NoDutyID()`), gated by `IsInDuty()` (BoundByDuty condition flags), and resolves the active duty from `Settings.Duties` (dictionary keyed by territory type).
  2. `Duty.GetActiveNote()` (`NOTED/Models/Duty.cs`) returns the first enabled note matching the player's job; a job-agnostic note is the fallback.
  3. `NoteWindow` renders the note; optional auto-copy to clipboard.
- `Update()` ticks `KeyboardHelper` and each `KeyBind` (edge-triggered with release-wait; suppressed while chat input is active).
- Persistence: `Settings.Load()`/`Settings.Save()` (Newtonsoft.Json, `TypeNameHandling.Objects`) to `Settings.json` in the Dalamud config directory. Windows call `Settings.Save(Settings)` explicitly after mutations — there is no auto-save hook.
- Commands: `/noted` (config window), `/noted toggle`.

## Key Directories

- `NOTED/` — the entire plugin source:
  - `Plugin.cs`, `Settings.cs` — entry point and settings model + JSON load/save.
  - `Models/` — `Note`, `Duty`, `JobsData` (per-job enable flags), `KeyBind`.
  - `Windows/` — ImGui windows extending `Dalamud.Interface.Windowing.Window`: `NoteWindow` (overlay), `SettingsWindow` (tabbed config; duty list built from Lumina `ExcelSheet<TerritoryType>`), `JobsDataWindow` (job filter picker).
  - `Helpers/` — `KeyboardHelper` (singleton; P/Invoke `GetKeyboardState` for raw key polling), `Keys` (Win32 virtual-key codes), `JobsHelper` (static job metadata), `ChatHelper` (unsafe FFXIVClientStructs interop: builds a `Macro` in unmanaged memory to send text to chat), `DrawHelper` (ImGui utilities), `ImportExportHelper` (notes as `id|name|base64(deflate(json))` strings).
  - `Media/icon.png` — plugin icon (excluded from Compile, copied to output).

## Development Commands

```sh
dotnet build NOTED.sln                # Debug
dotnet build NOTED.sln -c Release     # Release (Deterministic)
```

- No scripts, no CI, no test runner. Verification is a successful build.
- Debugging loop (Dalamud ecosystem standard): build, then point Dalamud dev settings at the plugin output (`NOTED/bin/...` contains `NOTED.dll` + `NOTED.json`).

## Code Conventions & Common Patterns

- **Formatting** (`.editorconfig`, ReSharper rules): Allman braces, 4 spaces, max line 180, explicit types preferred over `var`, accessibility modifiers required on non-interface members, no `this.` qualification.
- **Naming**: PascalCase types/members; private fields `_camelCase`; constants `kPascalCase` (`kSize`, `kMaxLineCount`). ImGui widget IDs use `##` suffixes (`"Notes##NOTED_Notes"`).
- **Nullable**: `Nullable=enable` with `WarningsAsErrors=Nullable`. Static service fields initialize with `null!` and are guarded at runtime (`if (Settings == null || ObjectTable.LocalPlayer == null) return;`).
- **Unsafe**: `AllowUnsafeBlocks=true`; used for P/Invoke and FFXIVClientStructs memory work (`ChatHelper`). Keep unsafe code confined to helpers.
- **Async**: none. Everything is synchronous and frame-driven (`Framework.Update`, `UiBuilder.Draw` delegates). Do not introduce task-based code into the draw path.
- **Errors**: no exceptions propagate; wrap I/O and interop in broad `try/catch` and log via `Plugin.Logger.Error(...)` / structured logging.
- **Static access from windows**: `private Settings Settings => Plugin.Settings;` pattern; cross-window actions via statics `Plugin.ShowJobsDataWindow(Note)`, `Plugin.EditNote(Note)`, `Plugin.ForceUpdate()`.
- Models are plain public-field bags serialized wholesale; keep new fields JSON-friendly.

## Important Files

- `NOTED/NOTED.csproj` — SDK `Dalamud.NET.Sdk/15.0.0`, TFM `net10.0-windows`, x64 only, `OutputType=Library`, version `1.8.0.0`, package lock file enforced.
- `NOTED/NOTED.json` — Dalamud plugin manifest (name, author, repo, tags, `Changelog` field).
- `NOTED/packages.lock.json` — committed lock file (`DalamudPackager 15.0.0`, `DotNet.ReproducibleBuilds 1.2.39`, pulled via the SDK).
- `NOTED/changelog.md` — release history.
- `NOTED.sln` — single project (internally still named "InventorySearchBar" — template leftover; harmless).
- `.editorconfig` — the only style enforcement.

## Runtime/Tooling Preferences

- **.NET 10 SDK on Windows x64** — required; the SDK itself (`Dalamud.NET.Sdk`) resolves from the Dalamud NuGet feed (no `nuget.config` in repo; standard Dalamud dev setup supplies it).
- No Node/Bun, no package manager beyond NuGet, no linter CLI — `.editorconfig` only.
- **Version bumps** touch three places per Dalamud API/patch update: `AssemblyVersion`/`FileVersion`/`InformationalVersion` in `NOTED.csproj`, the `Changelog` field in `NOTED.json`, and `changelog.md`. Keep all three in sync (see history: each patch bump updates API 13→14→15).

## Testing & QA

- No test framework, test projects, coverage config, or CI workflows exist. Any new code is verified by `dotnet build` plus manual testing in-game via the Dalamud dev plugin loader.
- If a test project is ever added, create a sibling `*.Tests` project; nothing in-repo constrains the choice (xUnit is the .NET convention).
- Manual QA checklist for behavior changes: `/noted` opens config; entering a bound duty shows its note; job filters and note cycling (Next/Previous keybinds) behave; settings persist across plugin reload.