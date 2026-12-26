# Liquid Glass Windows Core Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Build the independently testable core that loads validated Liquid Glass themes and coordinates snapshot-first apply, partial-failure recovery, conflict-aware restore, and rollback without touching the real Windows shell.

**Architecture:** A new `LiquidGlass.sln` keeps this product separate from QuickPalette. `LiquidGlass.Core` owns theme manifests, typed snapshots, and apply orchestration; Windows, WPF, icons, overlays, and installation are later modules that consume these interfaces. All I/O is local and replaceable in tests.

**Tech Stack:** Windows 11 x64, C# 14, .NET 10, `net10.0-windows`, `System.Text.Json`, xUnit; no third-party UI/runtime packages.

**Spec:** `docs/superpowers/specs/2026-12-26-liquid-glass-windows-design.md`

## Global Constraints

- Windows 11 x64; minimum version 25H2 (OS build 26200), with newer compatible releases supported.
- C# 14 / .NET 10; use the workspace's SDK defaults and nullable reference types.
- No administrator rights, process injection, shell replacement, undocumented hooks, or protected-system-file changes.
- Normal settings/snapshot location is `%APPDATA%\LiquidGlass`; staged assets will be `%LOCALAPPDATA%\LiquidGlass`; tests use temporary directories instead.
- Apply is snapshot-first, idempotent, and reports partial failures; restore never silently overwrites a later user change.
- UI copy will be Ukrainian; core exception messages are diagnostic only.
- No telemetry or network dependency.
- Every production behavior begins with a failing test observed failing; finish each task with a focused green run and a commit.

## Review Focus

- A crash after capture but before an operation runs must not apply a theme or lose the original snapshot (Task 3/4 recovery tests).
- An invalid asset path containing `..`, a rooted path, or escaping the theme directory must be rejected (Task 2 validation tests).
- A second Apply must not replace the original snapshot or duplicate operation effects (Task 4 idempotency test).
- Restore after an externally changed value must stop with a conflict, not overwrite it (Task 4 conflict test).
- Corrupt or unsupported-version JSON must be quarantined and surfaced without silently treating it as a valid restore point (Task 3 persistence tests).

## Planned File Structure

- `src/LiquidGlass.Core/Themes/ThemeModels.cs` — manifest and immutable theme models.
- `src/LiquidGlass.Core/Themes/ThemeValidator.cs` — schema, values, and asset-boundary validation.
- `src/LiquidGlass.Core/Themes/ThemeCatalog.cs` — manifest loading and theme lookup.
- `src/LiquidGlass.Core/Storage/AtomicJsonFile.cs` — shared atomic JSON read/write/quarantine helper.
- `src/LiquidGlass.Core/Application/ApplicationModels.cs` — snapshot, status, operation result, and recovery records.
- `src/LiquidGlass.Core/Application/SnapshotStore.cs` — persistence and incomplete-apply detection.
- `src/LiquidGlass.Core/Application/IApplyOperation.cs` — adapter boundary for later modules.
- `src/LiquidGlass.Core/Application/ApplyCoordinator.cs` — ordered apply, rollback, restore, and conflict handling.
- `tests/LiquidGlass.Tests/TestSupport/TempDirectory.cs` — isolated filesystem fixture.
- The remaining test files mirror the owning core component.

---

### Task 1: Independent Core Scaffold

**Files:**
- Create: `LiquidGlass.sln`
- Create: `src/LiquidGlass.Core/LiquidGlass.Core.csproj`
- Create: `tests/LiquidGlass.Tests/LiquidGlass.Tests.csproj`
- Create: `tests/LiquidGlass.Tests/ScaffoldTests.cs`

**Interfaces:**
- Produces: assembly `LiquidGlass.Core`, namespace `LiquidGlass.Core`, and xUnit test assembly `LiquidGlass.Tests`.

- [ ] **Step 1: Write the failing smoke test**

`ScaffoldTests.CoreAssembly_UsesExpectedProductName` imports `LiquidGlass.Core.Themes` and asserts `typeof(ThemeCatalog).Assembly.GetName().Name == "LiquidGlass.Core"`; add the project references before running so the observed failure is the missing `ThemeCatalog` type rather than an unrelated solution error.

- [ ] **Step 2: Run the test to verify it fails**

Run: `dotnet test LiquidGlass.sln --filter ScaffoldTests`
Expected: FAIL with `ThemeCatalog` not found.

- [ ] **Step 3: Add the minimal projects and marker**

Target `net10.0-windows`; enable implicit usings and nullable reference types. Reference `LiquidGlass.Core` from the tests and use the same xUnit/test-SDK versions as `tests/QuickPalette.Tests/QuickPalette.Tests.csproj`. Add an empty public `ThemeCatalog` in `src/LiquidGlass.Core/Themes/ThemeCatalog.cs` only to make the scaffold compile.

- [ ] **Step 4: Run the focused test and commit**

Run: `dotnet test LiquidGlass.sln --filter ScaffoldTests`
Expected: PASS, then commit only the new solution/projects/tests with `git commit -m "scaffold liquid glass core"`.

### Task 2: Validated Theme Catalog

**Files:**
- Create: `src/LiquidGlass.Core/Themes/ThemeModels.cs`
- Create: `src/LiquidGlass.Core/Themes/ThemeValidator.cs`
- Modify: `src/LiquidGlass.Core/Themes/ThemeCatalog.cs`
- Create: `src/LiquidGlass.Core/Storage/AtomicJsonFile.cs`
- Create: `tests/LiquidGlass.Tests/TestSupport/TempDirectory.cs`
- Create: `tests/LiquidGlass.Tests/ThemeCatalogTests.cs`

**Interfaces:**
- Produces: `ThemeManifest(string Id, string DisplayName, int SchemaVersion, string Mode, string AccentColor, double BlurStrength, double Opacity, string Wallpaper, IReadOnlyList<string> Icons)`.
- Produces: `ThemeDefinition(string Id, string RootPath, ThemeManifest Manifest)`.
- Produces: `ThemeCatalog(string themesRoot)` with `IReadOnlyList<ThemeDefinition> Load()` and `ThemeDefinition Get(string id)`.
- Produces: `InvalidThemeException(string message)` for invalid manifests; JSON remains camelCase with string enum support in the shared helper.

- [ ] **Step 1: Write catalog failure tests**

Tests create a temporary theme directory with `theme.json`, `wallpaper.png`, and `icons/folder.ico`, then assert: a valid manifest loads by case-insensitive id; missing/empty required text fails; `SchemaVersion != 1`, `Mode` outside `Light`/`Dark`, blur outside `0..100`, opacity outside `0.2..1`, or non-`#RRGGBB` accent fails; missing/non-PNG wallpaper and missing/non-ICO icons fail; rooted, absolute, `..`, or escaping paths fail; malformed JSON quarantines the manifest to `.corrupt` and skips that theme.

- [ ] **Step 2: Run the catalog tests to verify they fail**

Run: `dotnet test LiquidGlass.sln --filter ThemeCatalogTests`
Expected: FAIL because manifest/validation APIs do not exist.

- [ ] **Step 3: Implement manifest validation and loading**

Implement the interfaces above. `ThemeCatalog.Load()` reads only direct child `theme.json` files, sorts valid themes by `Id` using `StringComparer.OrdinalIgnoreCase`, and skips invalid/corrupt themes rather than aborting the entire catalog. Resolve assets with `Path.GetFullPath` and require them to remain beneath the canonical theme root; never follow a supplied path outside it. `Get` throws `InvalidThemeException` for an unknown id. `AtomicJsonFile` provides atomic writes and `.corrupt` quarantine using unique temporary names and disk flush.

- [ ] **Step 4: Run tests, review path cases, and commit**

Run: `dotnet test LiquidGlass.sln --filter ThemeCatalogTests`
Expected: PASS including rooted, traversal, malformed JSON, and duplicate-id cases; add a duplicate-id test if not already present and reject both duplicates deterministically. Commit the catalog and tests with `git commit -m "add validated liquid glass theme catalog"`.

### Task 3: Atomic Apply Snapshots

**Files:**
- Create: `src/LiquidGlass.Core/Application/ApplicationModels.cs`
- Create: `src/LiquidGlass.Core/Application/SnapshotStore.cs`
- Modify: `src/LiquidGlass.Core/Storage/AtomicJsonFile.cs` only if reuse requires a visibility change
- Create: `tests/LiquidGlass.Tests/SnapshotStoreTests.cs`

**Interfaces:**
- Produces: `enum ApplyState { Idle, Applying, Applied, PartiallyApplied, RollingBack, Restoring }`.
- Produces: `OperationSnapshot(string Key, string CapturedValue, string AppliedValue, string Status)` where status is `Captured`, `Applied`, `Failed`, `RolledBack`, or `Restored`.
- Produces: `ApplySnapshot(int SchemaVersion, string ThemeId, ApplyState State, DateTimeOffset StartedUtc, IReadOnlyList<OperationSnapshot> Operations)`.
- Produces: `InvalidSnapshotException(string message)` and `SnapshotStore(string snapshotPath)` with `ApplySnapshot? Load()`, `void Save(ApplySnapshot snapshot)`, `bool HasIncompleteApply()`, and `void Delete()`.

- [ ] **Step 1: Write persistence failure tests**

Tests assert JSON round-trip preserves every state/value; `Save` overwrites atomically and leaves no `.tmp` files; malformed JSON and `SchemaVersion != 1` are quarantined and `Load` throws `InvalidSnapshotException`; missing file returns null; `Applying`, `RollingBack`, and `Restoring` report incomplete apply; `Applied` and `PartiallyApplied` remain restorable; delete is idempotent.

- [ ] **Step 2: Run the snapshot tests to verify they fail**

Run: `dotnet test LiquidGlass.sln --filter SnapshotStoreTests`
Expected: FAIL because snapshot APIs do not exist.

- [ ] **Step 3: Implement snapshot persistence**

Store camelCase JSON with `SchemaVersion = 1`, UTC timestamps, and string states. Reuse the atomic helper; never deserialize an invalid snapshot as defaults. A corrupt/unsupported snapshot is preserved as `.corrupt` (unique suffix if needed) and its error is explicit so no later apply silently overwrites the only recovery point.

- [ ] **Step 4: Run tests and commit**

Run: `dotnet test LiquidGlass.sln --filter SnapshotStoreTests`
Expected: PASS, including interruption states and corrupt/unsupported JSON. Commit with `git commit -m "add atomic apply snapshots"`.

### Task 4: Snapshot-First Apply Coordinator

**Files:**
- Create: `src/LiquidGlass.Core/Application/IApplyOperation.cs`
- Create: `src/LiquidGlass.Core/Application/ApplyCoordinator.cs`
- Create: `tests/LiquidGlass.Tests/ApplyCoordinatorTests.cs`

**Interfaces:**
- Consumes: `SnapshotStore` and `ApplySnapshot` from Task 3; `ThemeDefinition` from Task 2.
- Produces: `IApplyOperation` with `string Key { get; }`, `Task<string> CaptureAsync(CancellationToken ct)`, `Task<string> ApplyAsync(ThemeDefinition theme, string capturedValue, CancellationToken ct)`, and `Task RestoreAsync(string capturedValue, string expectedAppliedValue, CancellationToken ct)`.
- Produces: `ApplyResult(ApplyState State, IReadOnlyList<OperationSnapshot> Operations, string? FailedKey)` and `RestoreResult(IReadOnlyList<string> RestoredKeys, IReadOnlyList<string> ConflictKeys)`.
- Produces: `ApplyCoordinator(SnapshotStore store, IReadOnlyList<IApplyOperation> operations)` with `Task<ApplyResult> ApplyAsync(ThemeDefinition theme, CancellationToken ct)`, `Task<RestoreResult> RestoreAsync(CancellationToken ct)`, and `Task<ApplyResult> RollbackAsync(CancellationToken ct)`.
- Produces: `ThemeConflictException(string operationKey)` for restore conflicts.

- [ ] **Step 1: Write orchestration failure tests**

Use fake operations with an event log and controllable failures. Assert capture and persistence happen before the first Apply; operations run in input order; a failure stops later operations and returns `PartiallyApplied` with the failed key; completed steps remain captured; rollback restores completed steps in reverse order; restore runs in reverse order and removes the snapshot only after all operations succeed; external change causes `ThemeConflictException`, preserves the snapshot, and lists the conflict; a repeated apply in `Applied` state is a no-op and does not recapture; incomplete/corrupt snapshots block a new apply; cancellation leaves an explicit recoverable state.

- [ ] **Step 2: Run the coordinator tests to verify they fail**

Run: `dotnet test LiquidGlass.sln --filter ApplyCoordinatorTests`
Expected: FAIL because operation/coordinator APIs do not exist.

- [ ] **Step 3: Implement the coordinator**

For a fresh apply, capture each operation and persist it as `Captured` before applying it; persist `Applied` immediately after success. On failure persist `PartiallyApplied`, return completed/failed records, and never apply later operations. `RollbackAsync` restores only operations marked `Applied`, in reverse order, and preserves a snapshot if any restore fails. `RestoreAsync` passes the original and expected applied values to each adapter; adapters detect current-value conflicts. Do not delete the snapshot on conflict/failure. Return a no-op `Applied` result when the same valid theme is already applied; reject a different active theme until restore/rollback.

- [ ] **Step 4: Run all core tests and commit**

Run: `dotnet test LiquidGlass.sln`
Expected: PASS, including partial failure, rollback ordering, conflict preservation, cancellation, and repeated Apply. Commit with `git commit -m "add reversible theme apply coordinator"`.

## Next Subsystem Plans

1. **Windows appearance adapter:** supported appearance capabilities, per-user adapter, accessibility precedence, and capability tests on build 26200+.
2. **Icon pack service:** reversible per-user shortcut/icon staging, original-file preservation, and conflict tests.
3. **Glass companion:** WPF-owned glass visuals, placement, mixed-DPI behavior, accessibility fallbacks, and noninterference checks.
4. **Application UI and packaging:** Ukrainian preview/apply/restore/settings UI, recovery flows, per-user installer/update/uninstall lifecycle, and clean-profile acceptance tests.

Each later plan must consume the core interfaces above and produce its own testable deliverable before the next integration layer.
