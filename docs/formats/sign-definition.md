---
title: Sign Definition Format
summary: Canonical summary of the SGN file format and the current parser/viewer/runtime support built around it.
kind: format
status: partial
audience: both
last_verified: 2026-04-08
source_paths:
  - source/OpenTWI.Files/Formats/Sign/SgnFile.cs
  - source/OpenTWI.FileTools/MainWindow.Previews.cs
  - scripts/Runtime/Loading/LevelLoader.SignLoader.cs
related:
  - ../concepts/sign-rendering.md
  - ../reference/supported-formats.md
---

# Sign Definition Format

## Overview

`.sgn` files store sign-related metadata such as dimensions, font information, and record data that the current runtime uses to discover sign-capable objects and attach text-rendering behavior.

## File Location

- SGN files live next to object assets inside ride, feature, shop, facility, and sideshow directories.
- The current runtime expects the SGN basename to match the object/WAD directory name during discovery.

## Encoding / Binary Layout

- Magic/version value: `0x65`.
- Header contains reserved bytes, width, height, font name, and font filename.
- Data section begins after the fixed header and is interpreted as repeating fixed-size records.
- The parser validates records heuristically rather than claiming complete semantic certainty for every field.

## Loader / Viewer Support

- Parser: `source/OpenTWI.Files/Formats/Sign/SgnFile.cs`
- Runtime consumers: `LevelLoader.SignLoader` and `SignTextRenderer`
- FileTools: `.sgn` preview now lives in the active FileTools project

## Current Knowledge

- Header-level font metadata is stable enough for active runtime and tooling use.
- The first valid record exposes a usable text-box width, placement offsets, and a metrics block that the runtime now uses as layout hints.
- Record validation is intentionally conservative because the format is not fully confirmed.
- The current runtime uses SGN mainly as sign metadata and text-rendering hints, not as a complete replica of the original sign pipeline.

## Implemented

- Header parsing
- Record extraction and basic validation
- Capture of the per-record font-metrics block for runtime layout heuristics
- FileTools preview
- Runtime SGN discovery plus park and Park HUD sign attachment

## Missing

- Full semantic decode for every record field.
- Full parity with original text caching, sign-material behavior, and font/color treatment.
- End-to-end validation against original font rendering.

## Unknowns

- Exact meaning of all record payload bytes.
- Whether all texture/cache data is currently interpreted correctly.

## Examples

- Ride and feature signs discovered through `LoadSignDefinitions`.
- Header font names used to look up extracted font assets.

## References

- [Sign rendering](../concepts/sign-rendering.md)
- [Archived SGN reference](../archive/sgn_format.md)
- [Archived SGN implementation notes](../archive/sgn_implementation_guide.md)
