---
title: Sprite, Terrain, and Save Formats
summary: Consolidated status page for sprite, terrain, tile-map, font, and save-related formats that do not yet justify separate canonical pages.
kind: format
status: partial
audience: both
last_verified: 2026-04-19
source_paths:
  - source/OpenTP.Files/Formats/Sprite
  - source/OpenTP.Files/Formats/Save/TpwsSaveFile.cs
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
  They are two renderings of the same frames, never layered: `TPC` is seen from above (park camera) and `FPC`
  at eye level (first person view).
  Current decode understanding: frame payloads are row-packed and use a Bullfrog run-length variant where literal runs use `count = n` and repeat runs use `count = 256 - n`.
- `ESP` is the animation table of a sprite sheet: `ESP_FILE2.00`, the sheet name, then from `0x10E` one
  record per animation id `{u16 first frame, u8 frames per direction, u8 directions}`. Frames run direction
  by direction. The header bytes before `0x10E` are unknown.
- `TPWS`, `TPWI`, and `LAYS` are save-state containers handled by a maintained structured parser.
- `GMS` is a smaller global/profile save container that appears to track slot/meta state rather than a full park snapshot.
- `base.map` is a `TP2M` tile-classification map used directly by the runtime. The 128x128 attributes start
  at file offset `0x48`, indexed `x * 128 + y` in native coordinates. The runtime `TileGrid` reads from `0x44`,
  so its column is the native `y + 4`.
- Inside a `TPWS` save (zlib stream at file offset `0x641`) the map is 16384 records in native order
  (`y * 128 + x`). Each record is a status byte; bit 0 adds a 29 byte tile (direction 1, flags 2, mesh
  instance 4, neighbours 1, overlap counter 2, parent id 2, tile data 12, type 4, hoarding neighbours 1) and
  27 bytes (litter 4, collector 2, scripts 4+4, pylon 2, status flags 1, time 4, 2 unknown, obstacle 4); bit 1
  adds 31 bytes of track; bit 2 adds 10 bytes of ride cell. Observed on one original science save; not used
  by the parser yet.
- `LND` is a terrain-related binary format that is only partially decoded.
- `BF4` is the Bullfrog font format and is not yet implemented.

## Loader / Viewer Support

- `TPC` and `FPC` now have working parser coverage plus active runtime decoding and FileTools sprite-sheet preview support.
- `ESP` is parsed fully for its animation records; the runtime uses them for visitors.
- `TPWS` family files have maintained parser support and FileTools preview support.
- `GMS` is only partially understood but now has a read-only structured `FileTools` inspection preview.
- `base.map` is an active runtime input and also has FileTools preview support.
- `LND` and `BF4` remain partial or missing.

## Current Knowledge

- Save parsing is stronger than sprite/terrain parity, but sprite decode fidelity is now materially better than earlier placeholder assumptions.
- `TPWS` currently looks like a large runtime park snapshot with compressed object/state data, not just a tiny path overlay.
- `GMS` currently looks like a compact profile/index format with scenario names, known markers, and a large fixed-width record table near the front.
- `base.map` is actively used by the runtime for floor and bounds logic.
- Terrain and font fidelity still depend on unfinished reverse engineering.

## Implemented

- `TPCFile`
- `FPCFile`
- `ESPFile` animation records
- `TpwsSaveFile`
- `GmsFile`
- runtime `TileGrid`

## Missing

- Runtime animation of staff from their `ESP` records.
- Full `LND` terrain decode.
- `BF4` parser and runtime font integration.

## Unknowns

- Meaning of `ESP` animation ids above 2 and of the header bytes before `0x10E`.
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
