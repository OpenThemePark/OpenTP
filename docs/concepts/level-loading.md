---
title: Level Loading
summary: Explains how theme directories are structured and how the current Godot runtime turns them into runtime objects.
kind: concept
status: active
audience: both
last_verified: 2026-04-07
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
- `sharetex.wad`, `ssharete.wad`, and `miscmesh.wad` contribute shared textures.
- `base.map` supplies tile-classification data used for floor generation and park bounds.
- `Standard.sam` and related SAM files supply level lighting, object rules, and fixed-layout data.
- Object category folders under `rides`, `shops`, `features`, `facilities`, and related directories are scanned by `LevelLoader` partials.

## Current State

- The loader is subsystem-split but still centered around `LevelLoader`.
- Level metadata, tile data, animation companions, and sign metadata are all discovered from the original directory structure.
- `wIntro` intentionally exits early after terrain/theme setup because it follows a different presentation flow.

## Implemented

- Theme discovery by folder name.
- Terrain/floor/object/sign loading against the original game data layout.
- Bounding-box and entrance extraction from tile data.
- SAM-backed theme lighting and object metadata loading.

## Missing

- A fully documented manifest of every optional level-side file.
- Full parity for all category folders and theme-specific exceptions.
- A preprocessing/cache layer for faster large-scale analysis.

## Entry Points

- `scripts/Runtime/Loading/LevelLoader.cs`
- `scripts/Runtime/Data/SamLoader.cs`
- `scripts/Runtime/Data/TileGrid.cs`

## References

- [Rendering order](rendering-order.md)
- [SAM settings](../formats/sam.md)
- [Render assets](../formats/render-assets.md)
- [Archived level writeup](../archive/level_definition.md)
