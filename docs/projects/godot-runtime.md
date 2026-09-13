---
title: Godot Runtime
summary: Overview of the primary implementation path built on Godot 4 and C# at the repository root.
kind: project
status: active
audience: both
last_verified: 2026-04-14
source_paths:
  - OpenTP.csproj
  - scripts/App
  - scripts/Runtime
  - scenes/main.tscn
related:
  - ../concepts/rendering-order.md
  - ../concepts/level-loading.md
  - simulation-core.md
---

# Godot Runtime

## Purpose

`OpenTP.csproj` is the primary runtime for this repo. It is the preferred place for rendering, level loading, runtime animation, sign work, and gameplay-facing implementation.

## Responsibilities

- Bootstrap the original game data through `TpiLoader`.
- Load theme levels and spawn scene geometry.
- Bind animations, signs, camera limits, skybox, and UI overlays.
- Expose stable runtime module contracts so post-load systems do not depend on the full loader type.
- Route load-time category/WAD installation and post-load interactor binding through dedicated helper services.
- Consume `OpenTP.Files` parsers without duplicating format logic.
- Connect player actions to `OpenTP.Simulation` only after their original executable call chains have parity tests.

## Entry Points

- `scripts/App/Main.cs`
- `scripts/Runtime/Loading/LevelLoader.cs`
- `scripts/Runtime/Loading/Installers`
- `scripts/Runtime/Modules/LevelRuntimeContracts.cs`
- `scenes/main.tscn`

## Dependencies

- `source/OpenTP.Files/OpenTP.Files.csproj`
- `source/OpenTP.Simulation/OpenTP.Simulation.csproj`
- original game data under `OGData/Data` or `OPENTPI_DATA`

## Build / Test

```bash
dotnet build OpenTP.csproj
dotnet test source/OpenTP.Simulation.Tests/OpenTP.Simulation.Tests.csproj
```

## UI SubViewport / MD2 Rendering Rules

All UI dialogs that embed 3D MD2 assets use `UiViewportHelper` (in `scripts/Runtime/UI/General/`). These rules apply everywhere, not just in the debug builder.

### FrameToMeshBounds — must always reset position first

`FrameToMeshBounds` resets `backdropNode.Position = Vector3.Zero` before computing bounds. Removing this breaks repeated calls: `TryGetMergedMeshBounds` applies `root.Transform.AffineInverse()` which includes the position set by the previous call, doubling the offset each time and pushing the mesh off-screen.

### SyncViewportToControl — must be called deferred

Call via `Callable.From(Sync).CallDeferred()` in `_Ready()`. Godot does not propagate layout synchronously; calling `SyncViewportToControl` before layout runs gives `control.Size = (0,0)` and a 1×1 viewport with a broken camera.

### Aspect ratio lock for MD2 items

`FrameToMeshBounds` returns the natural W/H aspect ratio of the mesh. Store it and enforce it during item resize (dominant-axis-drives-other). Free resize distorts 3D meshes.

### b_ button MD2s — 6-state filmstrip

`b_okay.MD2` (and all `b_*.MD2`) store 6 state meshes as a parent chain, offset ~166–170 game units apart in X:

| Index | Mesh name | Texture suffix | State |
|-------|-----------|----------------|-------|
| 0 | `b_okay` | (none) | normal |
| 1 | `disabled` | `g` | disabled |
| 2 | `hilite` | `h` | hover |
| 3 | `hidown` | `d` | pressed while hovering |
| 4 | `helddown` | `d` | held |
| 5 | `down` | `d` | toggled down |

The game's fixed UI camera shows only the state currently in frame. The runtime loader bakes all 6 into one combined `MeshInstance3D` with 6 surfaces. Use `LevelLoader.BuildUiButtonPreviewNode(stem)` to show only the normal state (surface named `b_{stem}`). Do not use `BuildUiMd2PreviewNode` for `b_` buttons.

## Current State

- Folder layout is subsystem-first under `scripts/App` and `scripts/Runtime`.
- `LevelLoader` remains the orchestration hub for one-shot level assembly.
- Install-time WAD/category logic and interactor binding are now explicit top-level helpers instead of private loader-only recursion.
- Post-load runtime behavior now routes through explicit clock, animation, and terrain module contracts.
- Exact gameplay cores are intentionally disconnected from Godot while their callers remain incomplete; the runtime does not substitute generic ledger, staff, payroll, or advisor rules.
- This is the implementation path canonical docs should optimize around.
