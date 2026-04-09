---
title: Sprite, Terrain, and Save Formats
summary: Consolidated status page for sprite, terrain, tile-map, font, and save-related formats that do not yet justify separate canonical pages.
kind: format
status: partial
audience: both
last_verified: 2026-04-09
source_paths:
  - source/OpenTWI.Files/Formats/Sprite
  - source/OpenTWI.Files/Formats/Save/TpwsSaveFile.cs
  - scripts/Runtime/Data/TileGrid.cs
related:
  - ../reference/supported-formats.md
  - ../concepts/reverse-engineering.md
---

# Sprite, Terrain, and Save Formats

## Overview

This page groups formats that are supported or partially understood, but are not yet large enough in the active runtime to justify separate canonical pages.

## File Location

- Sprite formats appear in extracted art and object-related archives.
- Save formats appear in user/save data.
- Terrain/tile formats appear under theme terrain data and related global resources.

## Encoding / Binary Layout

- `TPC` and `FPC` are palette-based sprite frame containers.
- `ESP` is partially parsed sprite/animation data.
- `TPWS`, `TPWI`, and `LAYS` are save-state containers handled by a maintained structured parser.
- `GMS` is a smaller global/profile save container that appears to track slot/meta state rather than a full park snapshot.
- `base.map` is a `TP2M` tile-classification map used directly by the runtime.
- `LND` is a terrain-related binary format that is only partially decoded.
- `BF4` is the Bullfrog font format and is not yet implemented.

## Loader / Viewer Support

- `TPC`, `FPC`, and `ESP` have parser coverage but limited or no active FileTools/runtime integration.
- `TPWS` family files have maintained parser support and FileTools preview support.
- `GMS` is only partially understood but now has a read-only structured `FileTools` inspection preview.
- `base.map` is an active runtime input and also has FileTools preview support.
- `LND` and `BF4` remain partial or missing.

## Current Knowledge

- Save parsing is stronger than sprite/terrain parity.
- `TPWS` currently looks like a large runtime park snapshot with compressed object/state data, not just a tiny path overlay.
- `GMS` currently looks like a compact profile/index format with scenario names, known markers, and a large fixed-width record table near the front.
- `base.map` is actively used by the runtime for floor and bounds logic.
- Terrain and font fidelity still depend on unfinished reverse engineering.

## Implemented

- `TPCFile`
- `FPCFile`
- partial `ESPFile`
- `TpwsSaveFile`
- `GmsFile`
- runtime `TileGrid`

## Missing

- Dedicated FileTools viewers for `TPC`, `FPC`, and `ESP`.
- Full `LND` terrain decode.
- `BF4` parser and runtime font integration.

## Unknowns

- Complete `ESP` semantics.
- Complete `LND` procedural terrain behavior.
- Exact `TPWS` storage for tile/state/runtime terrain-derived data beyond the known path graph and object/state blocks.
- Exact `GMS` field semantics.
- Full original font layout/render behavior from `BF4`.

## Examples

- `base.map`
- `.tpws`
- `.tpc`
- `.fpc`

## References

- [Supported formats](../reference/supported-formats.md)
- [Reverse engineering](../concepts/reverse-engineering.md)
- [Archived mixed format notes](../archive/file_formats_reference.md)
