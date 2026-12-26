# Liquid Glass Windows — design

## Intent

Create a Windows 11 desktop utility that applies a coordinated Liquid Glass
theme across the desktop and supported shell surfaces. The user can preview,
apply, disable, and restore the theme without replacing the Windows shell or
patching system files.

The desired impression is a cohesive glass-like desktop, not a promise that
every Windows or third-party window can be restyled. Windows does not expose a
supported API for globally changing the rendering of arbitrary shell surfaces.

## Goals

- One-click apply and restore, with a preview before changes are made.
- Coordinate wallpaper, desktop icon assets, supported Windows appearance
  settings, and optional companion visual components.
- Give each surface a clear status: fully supported, best-effort, or unavailable.
- Keep changes user-scoped, reversible, and safe across Windows updates.
- Provide sensible defaults for transparency, blur, borders, shadows, and
  readable contrast.

## Non-goals

- Replacing Explorer, Start, or the Windows taskbar.
- Injecting code into Explorer or other processes, patching system binaries,
  or depending on undocumented hooks.
- Forcing Liquid Glass styling on arbitrary third-party apps, legacy dialogs,
  or every system flyout.
- Reproducing Apple's proprietary implementation; Liquid Glass is the visual
  direction, not a claim of platform equivalence.

## Approaches considered

1. **Only supported Windows personalization.** Safest and simplest, but the
   visual effect is limited and cannot make every requested surface glass-like.
2. **Hybrid theme and companion components — selected.** Use supported
   personalization and theme assets for native surfaces; use optional,
   independently managed glass components for gaps. This best balances visual
   cohesion, update resilience, and reversibility.
3. **Patch or replace shell components.** Could offer deeper changes, but is
   fragile, elevated-risk, and conflicts with keeping the native shell.

## Product behavior

- The main window has **Preview**, **Apply**, **Restore**, and **Settings**
  actions, plus a per-surface support/status list.
- Preview is non-persistent and does not change Windows settings.
- Apply first captures the current supported user-level settings and chosen
  icon resources, then applies the selected theme. If an operation fails, the
  app reports which surfaces succeeded and offers rollback.
- Restore returns captured values and user-selected icon resources to their
  prior state. The app never removes or replaces user files without explicit
  confirmation.
- A theme can offer light/dark glass variants, accent color, blur/transparency
  strength, corner/border treatment, wallpaper, and icon pack.
- Reduced transparency/high-contrast settings and battery/performance
  preferences take precedence over decorative effects.
- UI and user-facing documentation are Ukrainian. The product targets Windows
  11 x64, with a fixed minimum of version 25H2 (OS build 26200); newer
  compatible releases are supported.

## Surface support boundaries

- **Desktop and wallpaper:** theme wallpaper and optional desktop decoration
  rendered in the app's own window.
- **Icons:** provide an icon pack and a reversible workflow for desktop
  shortcuts and supported user-level icon settings. Do not overwrite original
  icon files.
- **Taskbar:** retain the native taskbar. Offer an optional glass companion
  dock/decoration window; label it as a companion, not a replacement or a
  system-wide taskbar skin. It must not block taskbar interaction.
- **File Explorer:** use only supported Windows personalization and compatible
  assets. Explorer's full window surface cannot be reliably recolored by an
  external theme app; mark it best-effort and do not claim a complete glass
  effect.
- **Other Windows/app windows:** style only windows owned by this app.
  Arbitrary app windows and system dialogs remain under their own rendering.

## Architecture and implementation calls

- Standalone, user-mode Windows 11 x64 application; no administrator rights
  required for the normal apply/restore path.
- Use the workspace's Windows app conventions where applicable:
  C# 14 / .NET 10 / WPF for the settings UI, with Win32/DWM APIs limited to
  windows owned by the app. Avoid third-party UI packages.
- Separate modules:
  - `ThemeCatalog`: theme metadata, assets, validation, versioning.
  - `WindowsAppearanceAdapter`: supported user-level appearance operations.
  - `IconPackService`: stage, apply, and restore selected icon resources.
  - `GlassOverlay`: optional companion visual components, isolated from the
    settings UI and native shell.
  - `SnapshotStore`: atomic persistence of pre-apply values and app-owned
    assets under the user's profile.
  - `ApplyCoordinator`: ordered apply, progress, partial failure reporting,
    rollback, and restore.
- Store settings/snapshots under `%APPDATA%`; stage app-owned assets under
  `%LOCALAPPDATA%`. Do not modify machine-wide policy or protected system
  locations.
- Install per-user without elevation. The uninstaller first offers to restore
  the captured appearance. If restoration fails, cancel removal and keep the
  app and recovery data available; do not silently delete the only rollback
  snapshot.
- Use documented APIs and supported theme mechanisms. If a desired setting
  requires undocumented registry behavior, process injection, or elevated
  privileges, omit it from the initial release and disclose the limitation.

## Safety and failure handling

- Snapshot the current value before each mutation and persist the snapshot
  atomically before continuing.
- Apply operations are idempotent. A repeated Apply does not create nested
  overlays or lose the original snapshot.
- Restore only app-managed changes. Do not silently overwrite a value the user
  changed after applying the theme; detect the conflict and offer to keep the
  current value or restore the captured one.
- On crash/restart, detect an incomplete apply and offer recovery or rollback.
- Disable overlays and reduce effects when accessibility settings request
  reduced motion/transparency or high contrast.
- No telemetry or network dependency in the initial release.

## Acceptance criteria

- A user can preview the theme without persistent changes.
- Apply and Restore round-trip every supported setting and icon asset in a
  clean test profile.
- A forced failure partway through Apply is reported and can be rolled back.
- Repeated Apply/Restore cycles do not accumulate files or overlays.
- The companion component does not prevent normal taskbar interaction,
  keyboard navigation, or screen-reader use.
- Unsupported surfaces, especially Explorer internals and third-party apps,
  are clearly identified rather than presented as fully transformed.
- The app runs without elevation on Windows 11 25H2 (build 26200) or newer and
  leaves protected Windows files untouched.

## Left to the implementation plan

- Exact visual design, theme asset format, and final list of supported
  personalization settings.
- Overlay placement, monitor/DPI behavior, keyboard/accessibility interaction,
  and startup policy.
- Test strategy for clean profiles, mixed-DPI displays, Windows updates, and
  partial failures.
