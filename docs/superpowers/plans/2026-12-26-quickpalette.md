# QuickPalette — implementation plan (approved 2026-12-26)

## Goal

A fast, minimal Windows 11 command-palette launcher: a global hotkey opens a centered window; 2–3 letters filter projects, scripts, folders and apps; Enter launches; web search opens in the default browser only after it is explicitly enabled in settings.

## Hard constraints

- Windows 11 x64 only. C# 14 / .NET 10 LTS / WPF. WinForms `NotifyIcon` for tray only. `System.Text.Json`, xUnit. No third-party UI packages.
- Base OpenCode Go ($10/month) only; `Use balance`/`Extra Usage` disabled. Implementation model: DeepSeek V4.1 Flash 1214 (not Fast), `low` for boilerplate, `high` for hard parts, `max` only after two failed attempts. Budget checkpoints: start ≤10%, Task 2 ≤15%, Task 5 ≤30%, Task 7 ≤42%, finish ≤45%, hard stop 50%.
- Scope priorities if budget is tight: core palette/search/launch/web settings first; UWP discovery, hidden script mode, extra themes are secondary.
- No HTTP client in the launcher. Web search only builds a URL from a validated settings template and opens it in the system default browser after the user selects the web row.
- Data: `%APPDATA%\QuickPalette\{catalog,settings,usage}.json`; logs: `%LOCALAPPDATA%\QuickPalette\logs\app.log`. Atomic writes; corrupt JSON is renamed `.corrupt` and the app starts with defaults.
- UI Ukrainian. Working name QuickPalette.
- TDD: every production behaviour starts with a failing test that is observed failing. Every task ends with green tests and a commit on `feature/quickpalette`.

## UX decisions

- Default hotkey `Ctrl+Alt+Space`, configurable. Range parser supports Ctrl/Alt/Shift/Win + non-modifier key.
- Window: borderless, topmost, not in taskbar/Alt+Tab, fixed 660×440 DIP, centered in the work area of the monitor containing the cursor, DPI-aware. Hidden window is created at startup. Hotkey only toggles visibility. Second launch shows the existing instance.
- `Esc`, deactivation, or pressing the hotkey again hides. Input is focused and selected on show. `↑/↓` select. `Enter` launches selected item. Web row is always below local results and never steals selection when local matches exist. If no local matches and web search is enabled, the web row is selected.
- Empty query: most-used/recently-used first. Search matches name, aliases, keywords, initials and fuzzy subsequence; case-insensitive, Cyrillic-aware. Ranking tiers: exact > prefix > initials/word-start > substring > subsequence; a small usage/recency boost cannot promote a weaker tier above a stronger one. Top 9 results.
- Local items: App (exe, `.lnk`, packaged app AUMID), Project (folder + opener template), Folder, Script. Project opener default: Explorer. Other openers: VS Code (`code "{path}"`), Windows Terminal (`wt -d "{path}"`), or custom command template with `{path}`. Scripts visible console by default (PowerShell/CMD/Python/Node), optional hidden.
- Settings window (`Ctrl+,` and tray): Каталог / Джерела / Загальні.
  - Каталог: add/edit/delete/enable; file/folder pickers; aliases/keywords; opener; script visibility.
  - Джерела: Start Menu + packaged apps toggle; scan roots with depth and opener; rescan.
  - Загальні: hotkey capture with conflict handling, autostart via HKCU Run, theme System/Light/Dark, Web search toggle (default OFF), provider (Google/Bing/DuckDuckGo/custom https template with `{query}`), data folder, logs.
- Tray: Show, Manage, Rescan, Autostart, Exit.
- Performance: warm hotkey→visible ≤150 ms; search update ≤50 ms for 5,000 items. No disk I/O in hotkey handler.

## Architecture

- `src/QuickPalette.Core` (`net10.0-windows`): Models, CatalogStore, SettingsStore, UsageStore, SearchEngine, LaunchSpec/LaunchService/CommandLine/ScriptCommandBuilder, discovery scanners, AppPaths.
- `src/QuickPalette.App` (`net10.0-windows`, WPF + WinForms tray): App bootstrap, MainWindow, ManagerWindow, ViewModels, HotkeyService, TrayService, IconService, ThemeService, StartupRegistration, SingleInstance, Dpi/window placement.
- `tests/QuickPalette.Tests`: unit tests for Core and ViewModels; temp directories for I/O; fake launcher hooks for ViewModel tests.

### Core interfaces

- `CatalogItem { string Id; ItemKind Kind; string Name; List<string> Aliases; List<string> Keywords; string Target; string Arguments; string WorkingDirectory; ProjectOpener? Opener; bool RunInConsole; string? Source; bool Enabled; string? IconPath; }`
- `CatalogStore.Load() -> CatalogLoadResult(Catalog, Warning?)`, `Save(Catalog)` atomic.
- `SettingsStore.Load()/Save(AppSettings)`, `UsageStore.Load()/Save(UsageData)`.
- `SearchEngine.Search(IReadOnlyList<CatalogItem>, string query, UsageData usage, int limit) -> IReadOnlyList<SearchResult>`; `SearchResult(Item, Score, Tier, MatchedIndices)`.
- `LaunchSpec Build(CatalogItem item)`; `LaunchService.Launch(item) -> LaunchResult(bool Success, string? Error)`.
- `AppScanner`, `ProjectScanner`, `ScriptScanner`, `CatalogRefreshService.RefreshAsync(settings, ct) -> Catalog`.
- ViewModels expose observable properties/commands without UI dependencies where practical.

## Tasks

### Task 1 — Scaffold (done when green build + tests + commit)
- Install .NET 10 SDK; git init; branch `feature/quickpalette`.
- Solution `QuickPalette.sln`; Core, App, Tests projects; app manifest PerMonitorV2; `.gitignore`; plan + ledger; xUnit smoke test.
- Verify `dotnet test QuickPalette.sln`.

### Task 2 — Palette window and lifecycle
- Models/Services: HotkeyGesture parse/format/validation (unit tests).
- App: single instance (mutex + named event/pipe wake-up), tray, RegisterHotKey, hidden pre-created window, toggle, hide on deactivate/Esc, center in cursor monitor work area, input focus, footer, topmost/toolwindow, no taskbar.
- Manual acceptance: hotkey shows centered; second instance shows same window; tray exit.

### Task 3 — Catalog, settings, usage stores
- TDD tests: JSON round-trip; defaults; atomic write (no temp left); corrupt file → `.corrupt` backup + warning; schema version unsupported → backup/default; usage/last-used; web settings default OFF; custom template validation (https, `{query}`).
- Implementation in `Catalog/`, `Settings/`.

### Task 4 — Search and PaletteViewModel
- TDD tests: exact/alias/prefix/initials/substring/subsequence; multi-token; Cyrillic and case-insensitivity; usage/recency tie-break but never across tiers; empty query top used/recent; top-9 limit; no matches.
- ViewModel tests: query updates results, best selected, selection resets/clamps, empty state, web row disabled when OFF, web row last when ON, web row selected only when no local matches, Enter invokes launch/web, Esc hides.
- Search performance test/target for 5,000 items.

### Task 5 — Launch service and web search
- TDD tests: `CommandLine.Quote` for spaces, Cyrillic, quotes, trailing backslash; `BuildLaunchSpec` for App/Folder/Project/Script; templates `{path}` and `{query}`; script builders for `.ps1/.cmd/.bat/.py/.js` visible and hidden; validation errors for empty/bad template.
- Web URL builder: provider URLs and UTF-8 percent-encoding of Cyrillic, spaces, `&`, `?`, `#`; no network code.
- `LaunchService`: shell execute, working dir, missing target error, usage recorded only on success; `OpenUrl` in default browser.

### Task 6 — Discovery and refresh
- Tests with temp trees: project markers, depth, excluded dirs; script extensions; stable IDs; manual/disabled entries preserved; scanner removal of stale discovered items.
- Start Menu `.lnk` resolution (COM WScript.Shell), packaged apps via `shell:AppsFolder` enumeration; skip obvious uninstall/help entries; failures are non-fatal. All scanner APIs injectable/fakeable for tests.
- Async background refresh with cache-first startup and cancellation.

### Task 7 — Management UI and settings
- ManagerWindow sections Каталог/Джерела/Загальні; ViewModels + validation tests: required name, existing target, alias parsing, depth bounds, opener template validation, hotkey parse.
- Hotkey capture/re-register with conflict error and rollback; autostart HKCU Run; theme switching via merged dictionaries; open data/log folder; rescan command.

### Task 8 — Polish, packaging, release verification
- Light/dark/system styles; system icon extraction with type-glyph fallback; empty/error/loading states; rolling log file + global exception handlers; README; publish self-contained single-file win-x64 to `dist/`.
- Manual acceptance checklist: hotkey conflict, multi-monitor DPI, autostart, launch each item kind incl. UWP, web off/on + default browser, corrupt store, Explorer/Start Menu basics. Run `dotnet test`, smoke launch app, record results.

## Review focus

1. Hotkey already registered by another process → clear error, old hotkey stays usable.
2. Target moved/deleted or opener command missing → palette stays open with readable error.
3. Script paths with spaces/Cyrillic/quotes and visible console behavior.
4. Web search OFF → no web row, no URL ever; ON → default browser only, custom template cannot use non-https or lack `{query}`.
5. Multi-monitor + mixed DPI centering and window not shifting when results change.
6. Corrupt/partially written JSON must not crash startup or lose unrelated valid data.

## Done criteria

- `dotnet test QuickPalette.sln` green.
- Published exe launches, hotkey opens centered palette, 2–3 letters + Enter launches each kind.
- Warm summon ≤150 ms; search ≤50 ms on 5,000 items (measured and recorded).
- Error cases above handled.
- No third-party UI/runtime packages; no network client code.
