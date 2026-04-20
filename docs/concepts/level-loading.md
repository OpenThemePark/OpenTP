---
title: Level Loading
summary: Explains how theme directories are structured and how the current Godot runtime turns them into runtime objects.
kind: concept
status: active
audience: both
last_verified: 2026-04-14
source_paths:
  - scripts/Runtime/Loading
  - scripts/Runtime/Data/SamLoader.cs
  - scripts/Runtime/Data/TileGrid.cs
related:
  - rendering-order.md
  - ../projects/godot-runtime.md
---

# Level Loading

## Overview

Each playable theme lives under `OGData/Data/levels/<theme>/` and combines terrain, object category folders, SAM settings, sounds, sky assets, and theme-specific archives. The current Godot runtime reads those directories directly rather than relying on a prebuilt intermediate asset database.

## Render / Data Flow

- `terrain.wad` supplies perimeter meshes and terrain-local textures.
- The primary terrain height silhouette currently comes from authored terrain mesh geometry such as `terrain/base.MD2`; local inspection of `science/terrain/base.MD2` shows wide Y-range variation rather than a flat floor.
- `sharetex.wad`, `ssharete.wad`, and `miscmesh.wad` contribute shared textures.
- Release-`Game.exe` decompilation currently supports `base.map` as park tile/state data plus active-rectangle origin/size rather than confirmed terrain-height data.
- Release-`Game.exe` decompilation currently supports `base.lnd` as procedural terrain colour/blend input rather than a finished runtime height source.
- Release-`Game.exe` decompilation also confirms `Terrain/<theme>.tct` path-texture config (`PathTex` / `SPathTex`), which means the current fixed per-theme floor texture mapping is only a placeholder and path autotiling is still missing.
- Release-`Game.exe` decompilation now also supports the original engine copying terrain heights into a runtime grid/flag structure derived from the loaded terrain object; the current Godot runtime now mirrors that direction more closely by building a sampled runtime heightfield from the loaded terrain mesh before placing floor tiles.
- The real ground layer is now emitted as one runtime tile instance per `base.map` cell instead of one merged terrain mesh, but the current loader still derives its visible park rectangle heuristically from boundary tiles rather than from the executable's active-map origin/size globals.
- Path and entrance cells keep the base terrain tile underneath; only obstacle-marked cells punch holes in the floor layer.
- `Standard.sam` and related SAM files supply level lighting, object rules, and fixed-layout data.
- Object category folders under `rides`, `shops`, `features`, `facilities`, and related directories are scanned by `LevelLoader` partials.

## Current State

- `LevelLoader` remains the one-shot load orchestrator, but runtime-facing concerns are now exposed through explicit modules for animation, clock, and terrain interaction.
- Category/WAD installation and post-load interaction binding now route through dedicated installer/helper classes instead of being embedded directly in `LevelLoader`.
- Level metadata, tile data, animation companions, and sign metadata are all discovered from the original directory structure.
- `wIntro` intentionally exits early after terrain/theme setup because it follows a different presentation flow.

## Implemented

- Theme discovery by folder name.
- Terrain/floor/object/sign loading against the original game data layout.
- Placeholder theme-keyed default tile-floor texture selection for the supported runtime themes.
- Per-tile ground rendering with per-instance brightness control hooks for future locked/unlocked park shading.
- Terrain-snapped floor tiles backed by a runtime heightfield sampled from the authored terrain mesh instead of staying flat at Y=0.
- Heuristic bounding-box and entrance extraction from tile data.
- SAM-backed theme lighting and object metadata loading.
- Explicit runtime module contracts (`IGameClock`, `ILevelAnimationService`, `IParkTerrainRuntime`) so UI, interaction, and animation code no longer need the full loader type for post-load work.
- Dedicated load-time installers for category scans, per-WAD install policy, runtime attachment binding, and post-load interactor binding.

## Missing

- A fully documented manifest of every optional level-side file.
- Full parity for all category folders and theme-specific exceptions.
- Executable-derived active map origin/size instead of boundary-count heuristics.
- `.tct` path autotiling parity (`PathTex` / `SPathTex` selection and neighbour-mask lookup).
- Full original-engine terrain heightfield parity, including the same cell flags and bounds/origin inputs.
- A preprocessing/cache layer for faster large-scale analysis.

## Runtime Module Boundary

- `LevelLoader` is responsible for assembling a level scene and wiring runtime modules during load.
- `LevelCategoryInstaller`, `LevelWadInstaller`, and `LevelRuntimeAttachmentInstaller` now own category scans, per-WAD install policy, and runtime attachment wiring.
- `ILevelAnimationService` owns post-load animation control, queries, and seek operations.
- `IGameClock` owns advancing and formatting game time.
- `IParkTerrainRuntime` owns terrain projection and path/edit interactions used after load.
- `LevelInteractionBinder` owns the recursive post-load binding of `ObjectInteractor` nodes to camera/UI/animation services.

## Entry Points

- `scripts/Runtime/Loading/LevelLoader.cs`
- `scripts/Runtime/Loading/Installers`
- `scripts/Runtime/Modules/LevelRuntimeContracts.cs`
- `scripts/Runtime/Data/SamLoader.cs`
- `scripts/Runtime/Data/TileGrid.cs`

## References

- [Rendering order](rendering-order.md)
- [SAM settings](../formats/sam.md)
- [WAD archives](../formats/wad-archives.md)
- [FSH and FSHPI textures](../formats/fsh-fshpi-textures.md)
- [MD2 models](../formats/md2-models.md)
