# QuickPalette

**A fast, minimal command-palette launcher for Windows 11.** Press one hotkey, type 2–3 letters, and open apps, projects, folders, scripts, images and documents — with Enter or a single click.

![Platform](https://img.shields.io/badge/platform-Windows%2011%20x64-0078D6?logo=windows11&logoColor=white)
![.NET](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white)
![C#](https://img.shields.io/badge/C%23-14-239120?logo=csharp&logoColor=white)
![Tests](https://img.shields.io/badge/tests-222%20passing-brightgreen)
![License](https://img.shields.io/badge/license-MIT-green)

QuickPalette lives in the system tray and stays out of your way. A global hotkey (`Ctrl+Alt+Space` by default) opens a centered, borderless palette. Everything is local: web search is opt-in, off by default, and opens only in your default browser — there is no built-in HTTP client.

> The application UI is available in **Ukrainian** (default) and **English**. This README documents the project in English.

<p align="center">
  <img src="docs/screenshots/palette-aqua.png" alt="QuickPalette palette with the Aqua theme" width="620">
</p>
<p align="center">
  <img src="docs/screenshots/manager-aqua.png" alt="QuickPalette settings window with the Aqua theme" width="760">
</p>

## Highlights

- **Forgiving local search** — exact match → prefix → word initials → substring → subsequence → typo. Automatically retries in the other keyboard layout (Latin ↔ Ukrainian), understands common Latin transliterations (e.g. `providnyk`, `proekt`, `zakhid`), and finds files by their parent folder name. Usage and recency only break ties within the same tier.
- **Finds everything you launch** — apps and Microsoft Store apps, projects, folders, scripts, and common images/documents.
- **Single-click launch** — press `Enter` or click a result to open it; the palette hides on success and stays open with a readable error if a launch fails.
- **Project openers** — File Explorer by default, or VS Code, Windows Terminal, or your own command template containing `{path}`.
- **Scripts** — `.ps1`, `.cmd`/`.bat`, `.py`, `.js`, with optional hidden console mode.
- **Colors & styles, chosen separately** — 8 colors (System, Light, Dark, Aqua, Sunset, Forest, Rose, **Transparent**) and 2 styles (**Standard**, **Glass**). Glass turns the palette into a translucent glass capsule with rounded icon tiles and a search pill, inspired by the macOS Dock; pairing Glass with Transparent gives the dark glass look.
- **English & Ukrainian UI** — switch interface language in Settings → General → Interface language; the palette, management window, tray menu and messages update immediately.
- **Background discovery** — cache-first catalog refresh; scanners keep their previous items if a scan fails, and your edits/disabled flags survive rescans.
- **Autostart** — optional per-user registration via `HKCU\...\Run` with `--background`.
- **Tiny footprint** — C# 14, .NET 10 LTS, WPF + WinForms tray only, `System.Text.Json`, xUnit; no third-party runtime packages.
- **Robust by design** — atomic UTF-8 storage, corrupted JSON quarantined to `*.corrupt`, rolling file log, global exception handlers.

## Run

Build the self-contained, single-file executable:

```powershell
powershell -ExecutionPolicy Bypass -File tools\publish.ps1
```

This produces `dist\QuickPalette.exe` (win-x64, ~72 MB). .NET does not need to be installed on the target machine.

> `dist/` is git-ignored; build it locally with the command above.

Run it, and QuickPalette appears in the system tray:

- Press **`Ctrl+Alt+Space`** to open the palette.
- Running `QuickPalette.exe` again does not start a second copy — it shows the existing palette.
- Use the gear button or `Ctrl+,` to open settings.

### Command-line flags

| Flag | Effect |
|---|---|
| `--background` | Start in the tray without showing the palette (used by autostart). |
| `--manage` | Open the settings/management window immediately. |

## Usage

| Action | Input |
|---|---|
| Show / hide palette | `Ctrl+Alt+Space` (configurable) |
| Move selection | `↑` / `↓`, mouse hover, or click |
| Launch selected item | `Enter` or click the row |
| Close palette | `Esc` or click outside the window |
| Open settings | `Ctrl+,` or the gear button (⚙) in the bottom-right corner of the palette |

An empty query shows your most-used and recent items. Up to **9 local results** are displayed. Matching is case-insensitive and Cyrillic-aware; names, aliases, keywords and a file's parent folder are searched, and file extensions are indexed as keywords (try `docx` or `pdf`).

Search is forgiving:

- **Wrong keyboard layout** — type `ghjdslybr` on the Latin layout and QuickPalette finds «Провідник»; type `сщву` on the Ukrainian layout and it finds “Code”. The fallback only kicks in when it improves on a weak or missing direct match.
- **Latin transliteration** — `providnyk`, `proekt`, `zakhid` find «Провідник», «Проєкт», «Захід» (both simple and digraph spellings are tried).
- **Typos** — small mistakes (1 edit for 4–7 letters, 2 edits for 8+) match as the lowest-priority tier, after all normal matches.
- **Parent folder** — a file is found by the folder that contains it, e.g. searching `робота` finds `...\Робота\Звіт Q4.docx`.

## Files and File Explorer

QuickPalette indexes common images and documents automatically, and launches them in whatever app Windows associates with that file type (Word, Excel, Photos, etc.).

- **Images:** `.jpg`, `.jpeg`, `.png`, `.gif`, `.bmp`, `.webp`, `.tif`, `.tiff`, `.svg`, `.ico`, `.heic`, `.heif`
- **Documents:** `.doc`, `.docx`, `.docm`, `.xls`, `.xlsx`, `.xlsm`, `.ppt`, `.pptx`, `.pptm`, `.pdf`, `.txt`, `.rtf`, `.csv`, `.md`, `.one`, `.odt`, `.ods`, `.odp`, `.epub`
- **Default locations:** Documents, Desktop, Downloads, Pictures (and their OneDrive equivalents), to depth 3–4. Any folder added on the **Sources** tab is scanned to its configured depth (0–6).
- **Limits:** up to 2,500 files; noisy folders (`node_modules`, `.git`, `bin`, `obj`, etc.) and Office lock/temp files are skipped.
- **Built-in Explorer entry:** search `Провідник`, `explorer`, `файли`, `папки`, `files`, or `folders` to open “This PC”. You can rename or disable it in the catalog.
- **Manual files:** Catalog → New → type **File** → Browse….

## Management window

Open it with `Ctrl+,`, the palette gear button, or the tray menu.

- **Catalog** — add, edit, delete, enable/disable items. Types: app (`.exe`, `.lnk`, AppUserModelID, `shell:` target), project (folder + opener), folder, script, file. Fields include name, target, arguments, working directory, aliases, keywords, and per-project opener. Editing a scanner-discovered item converts it to a manual item while keeping its ID; failed saves roll back in-memory edits.
- **Sources** — toggle Start Menu / Microsoft Store scanning; add scan folders with depth 0–6 and a project opener; “Save and rescan”.
- **General** — interface language (Українська / English), hotkey capture (Ctrl/Alt/Shift/Win + key), autostart toggle, independent **Style** and **Color** pickers, opt-in web search (Google, Bing, DuckDuckGo, or a custom `https` template containing `{query}`), and buttons to open data/log folders.

### Colors and styles

**Color** and **Style** are separate settings in **Settings → General → Appearance**, so any color works with either style. Both are saved in `settings.json` (`theme` and `style`). New installs default to the **Glass** style with the **Transparent** color; legacy `"style": "Apple"` values are migrated to `"Glass"` automatically.

Colors:

| Color | Look |
|---|---|
| **System** | Follows Windows light/dark |
| **Light / Dark** | Clean light or dark surfaces |
| **Aqua** | Blue-cyan gradient with cyan accents |
| **Sunset** | Violet-rose gradient with warm coral accents |
| **Forest** | Deep green gradient with emerald accents |
| **Rose** | Burgundy gradient with pink accents |
| **Transparent** | Dark translucent glass with bright hairline border and vivid blue accent |

Styles:

| Style | Look |
|---|---|
| **Standard** | Classic compact command palette |
| **Glass** | macOS Dock-inspired glass capsule: large rounded corners, glossy overlay, pill-shaped search field, rounded translucent icon tiles, rounded selected rows and inset border |

The selected color and style restyle the palette and the management window immediately.

### Languages

- **Українська** (default) and **English**.
- Choose **Settings → General → Interface language** and save; the language is stored in `settings.json` under `language` (`Ukrainian` or `English`).
- All visible UI text is localized: palette placeholder/footer/kind labels, management window tabs and hints, theme and item-type names, validation/launch errors, tray menu, and startup/background notifications.
- Switching language does not change your catalog data (item names stay as you entered them) or restart the app.

## Launch behavior

| Item type | How it opens |
|---|---|
| App (`.exe`, `.lnk`, file association) | Windows shell (`UseShellExecute`) |
| Store app / AppUserModelID | `explorer.exe shell:AppsFolder\<AUMID>` |
| Project | File Explorer by default; `code.cmd "{path}"` (VS Code); `wt.exe -d "{path}"` (Windows Terminal); or a custom `{path}` template |
| Folder | File Explorer (`explorer.exe "<path>"`) |
| File (image/document) | Default associated app via `UseShellExecute` |
| Script `.ps1` / `.cmd`, `.bat` / `.py` / `.js` | `powershell.exe` / `cmd.exe /d /s /c` / `python.exe` / `node.exe`; hidden console when configured |

Targets and working directories are validated before launch. Usage history is recorded only after the process starts successfully; history-save failures never fail an already successful launch.

## Web search (off by default)

When disabled, no web row is shown and no URL is constructed. When enabled in settings, a web-search row appears below local results and is selected only when there are no local matches. Enter/click opens it in your default browser via `Process.Start` with `UseShellExecute=true` — there is no in-app HTTP client. A custom template must be an absolute `https` URL containing the literal `{query}`; the query is UTF-8 encoded.

## Data, logs and recovery

| Path | Purpose |
|---|---|
| `%APPDATA%\QuickPalette\catalog.json` | Catalog |
| `%APPDATA%\QuickPalette\settings.json` | Settings |
| `%APPDATA%\QuickPalette\usage.json` | Usage history |
| `%LOCALAPPDATA%\QuickPalette\logs\app.log` | Rolling log (~1 MB; previous file kept as `app.log.old`) |

Writes are atomic (temp file + rename). Corrupted or incompatible JSON is renamed to `*.corrupt`, defaults are loaded, and a warning is shown. On startup the palette appears immediately from the cached catalog while discovery continues in the background; a failed scanner keeps that source's cached items.

## Build, test and project layout

Requirements: .NET 10 SDK and Windows 11 x64.

```powershell
dotnet test QuickPalette.sln --nologo -v q
dotnet run --project src\QuickPalette.App\QuickPalette.App.csproj
powershell -ExecutionPolicy Bypass -File tools\make-icon.ps1   # regenerate Assets\QuickPalette.ico/.png
powershell -ExecutionPolicy Bypass -File tools\publish.ps1    # self-contained single-file exe in dist\
```

```text
src/
  QuickPalette.Core/     models, stores, search, launchers, scanners, validation, autostart
  QuickPalette.App/      WPF windows, tray, hotkey, themes, ViewModels, icon
tests/
  QuickPalette.Tests/    xUnit test suite (222 tests)
tools/
  make-icon.ps1          generates the app icon from the neon glyph design
  publish.ps1            builds dist\QuickPalette.exe (win-x64, self-contained, single file)
docs/
  screenshots/           README screenshots
  superpowers/plans/     implementation plan
```

## Verified behavior & known limitations

- Hotkey shows a centered 660×440 palette on the cursor's monitor; second launch reveals the same instance; `Esc` hides it.
- A hotkey conflict registers a candidate under a second ID first, so the previous hotkey stays usable if the new one is taken.
- Autostart adds/removes `"<exe>" --background` under `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` (`QuickPalette`).
- Click/Enter launch was smoke-tested with Windows Calculator, Word, Notepad, File Explorer and a `.ps1` path containing Cyrillic and spaces.
- **Requires Windows 11 x64.**
- Palette item icons are typed glyphs (no per-app icon extraction yet).
- UI languages: Ukrainian (default) and English.
- The palette is a fixed-size overlay and does not support tabbed browsing, plugins, or cloud sync.

## License

Licensed under the **MIT License** — see [LICENSE](LICENSE).
