---
title: Level Loading
summary: Explains how theme directories are structured and how the current Godot runtime turns them into runtime objects.
kind: concept
status: active
audience: both
last_verified: 2026-12-22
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
- `terrain/base.MD2` now supplies the authoritative runtime terrain heightfield as well as the authored perimeter mesh geometry.
- `sharetex.wad`, `ssharete.wad`, and `miscmesh.wad` contribute shared textures.
- Release-`Game.exe` decompilation confirms `base.map` as park tile/state data rather than terrain-height data.
- Release-`Game.exe` decompilation currently supports `base.lnd` as procedural terrain colour/blend input rather than a finished runtime height source.
- Release-`Game.exe` decompilation also confirms `Terrain/<theme>.tct` path-texture config (`PathTex` / `SPathTex`), which means the current fixed per-theme floor texture mapping is only a placeholder and path autotiling is still missing.
- Release-`Game.exe` decompilation now also confirms that the original engine loads a terrain sub-object from `base.MD2`, with a file-relative pointer at `file[0x6c]`, a corner-height grid pointer at `terrain+0x28`, and a per-cell flag pointer at `terrain+0x2c`.
- The Godot runtime now mirrors that structure directly: it parses the raw `base.MD2` blob, validates the terrain pointer/array layout, then uses the baked `(width+1) x (depth+1)` corner grid as the source of truth for floor height, path height, tile-center Y, and placed-object Y.
- Godot batches the visible ground by material and brightness. It reads four corner heights per tile and treats bit 0 of each terrain cell at the table referenced by `terrain+0x2c` as a cutout. This rendering interpretation was checked against Science, Arabian and Water. Runtime tile registration still uses the existing map classes.
- The SAM footprint limits where obstacle graphics can temporarily replace floor tiles. The renderer projects the loaded terrain and obstacle triangles onto an 8 × 8 sample grid per candidate tile. All 64 samples must be covered before hiding the tile. The floor is restored when the obstacle presentation completes or the obstacle is hidden. This is a Godot rendering approximation.
- Every ride ships its own ground plate (`dbdrop`: `4x6dropbase`). A placed object with geometry more than 2 units below that ground (the Diving Bell Drop well) removes the floor tiles that geometry runs under, when the object draws opaque texels over them completely (`LevelLoader.FloorHoles.cs`); freeing the object restores them. The native instruction that skips these tiles is not identified: no static write of cell-flag bit 0 was found, and the per-object `.hmp` terrain cache holds heights and footprint membership, not a cutout.
- A placed object puts its authored origin on the footprint grid corner, halfway between the lowest and highest footprint corner. The rim of its base follows the ground, and the floor under it takes the shape of the base ([Placed objects on sloped ground](../decompile/subsystem-parkmap.md#placed-objects-on-sloped-ground)).
- Obstacle SAM `ShapeOffsetX/Y` are now interpreted in playable-park coordinates and translated through the resolved `base.map` play-rect origin before masking floor tiles. This matters because shipped maps reserve a sentinel entrance tile at raw `(0,0)`, while the actual playable rect for the main parks starts at `minTx=4`, `minTy=0`.
- `Standard.sam` and related SAM files supply level lighting, object rules, and fixed-layout data.
- Object category folders under `rides`, `shops`, `features`, `facilities`, and related directories are scanned by `LevelLoader` partials.

## Sky

`main.tscn` gives the background a procedural sky, tinted with the level's fog colour. `SkyBox` only builds its textured cube when the scene has no sky: its half side equals the camera's 5000 far plane, so it showed as white slabs in front of the sky.

## Terrain Height Integration

The current runtime terrain-height path is intentionally split between `base.map` and `base.MD2`:

- `base.map` remains the build/path/entrance/obstacle tile classifier.
- `base.MD2` now owns terrain height and terrain cell flags.

At load time:

1. `LevelLoader` parses `terrain/base.MD2` through `OpenTP.TerrainHeightField`.
2. The parser validates the custom magic `0x1cd15d46`, terrain pointer at `0x6c`, dimensions at `terrain+0x18/+0x1c`, and the two baked arrays at `terrain+0x28` and `terrain+0x2c`.
3. The loader aligns the playable park rectangle to the parsed heightfield dimensions rather than trusting a loose `base.map` fallback rectangle.
4. Each floor tile maps game coords to heightfield coords using the runtime's rotated convention:
   `col = ty - bbMinTy`, `row = tx - bbMinTx`.
5. The tile mesh is built from the 4 baked corner heights for that cell.
6. `ParkTerrainRuntime` reuses those stored floor heights for path overlays, cursor projection, tile-center queries, and placed-object Y.

The runtime deliberately does **not** guess the original triangle split flags yet. To avoid baking in unverified diagonal semantics, each tile is rendered as a small center-fan patch derived from the 4 corner heights. This preserves the authored slope and keeps every post-load terrain query on the same authoritative height source without claiming full original-engine `Terrain_GetHeight` parity.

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
- Terrain-snapped floor tiles backed by the parsed `base.MD2` corner-height grid instead of staying flat at Y=0.
- Sloped path overlays and tile-center/object placement Y now re-use the same parsed `base.MD2` height source as the floor tiles.
- Heuristic bounding-box and entrance extraction from tile data.
- SAM-backed theme lighting and object metadata loading.
- Explicit runtime module contracts (`IGameClock`, `ILevelAnimationService`, `IParkTerrainRuntime`) so UI, interaction, and animation code no longer need the full loader type for post-load work.
- Dedicated load-time installers for category scans, per-WAD install policy, runtime attachment binding, and post-load interactor binding.

## Missing

- A fully documented manifest of every optional level-side file.
- Full parity for all category folders and theme-specific exceptions.
- Executable-derived active map origin/size instead of the current best-fit heightfield/boundary rect alignment.
- `.tct` path autotiling parity (`PathTex` / `SPathTex` selection and neighbour-mask lookup).
- Full original-engine terrain heightfield parity, including the same arbitrary-point diagonal sampling and a fully verified cell-flag bit layout.
- A preprocessing/cache layer for faster large-scale analysis.

## Runtime Module Boundary

- `LevelLoader` is responsible for assembling a level scene and wiring runtime modules during load.
- `LevelCategoryInstaller`, `LevelWadInstaller`, and `LevelRuntimeAttachmentInstaller` now own category scans, per-WAD install policy, and runtime attachment wiring.
- `ILevelAnimationService` owns post-load animation control, queries, and seek operations.
- `IGameClock` owns advancing and formatting game time.
- `IParkTerrainRuntime` owns terrain projection and path/edit interactions used after load, including the [ride queues](../decompile/subsystem-parkmap.md) built from the level's `queue.wad`.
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
