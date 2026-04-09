---
title: Sign Rendering
summary: Captures the current SGN-driven sign pipeline, including discovery, font lookup, runtime attachment, and known gaps.
kind: concept
status: partial
audience: both
last_verified: 2026-04-08
source_paths:
  - scripts/Runtime/Loading/LevelLoader.SignLoader.cs
  - scripts/Runtime/Loading/LevelLoader.FontLoader.cs
  - scripts/Runtime/Rendering/SignTextRenderer.cs
  - source/OpenTWI.Files/Formats/Sign/SgnFile.cs
related:
  - rendering-order.md
  - ../formats/sign-definition.md
---

# Sign Rendering

## Overview

The current sign pipeline discovers `.sgn` files next to ride, feature, shop, facility, and sideshow assets, parses their font metadata through `SgnFile`, and attaches `SignTextRenderer` to the best matching sign surface in both the park scene and the Park HUD catalog preview.

## Render / Data Flow

- `LoadGlobalFonts()` scans extracted fonts and builds a runtime font cache.
- `TryLoadSgnFile()` parses header dimensions, font metadata, and the first record's width/offset/metrics hints.
- `ApplySignsToChildren()` scores candidate sign textures, groups sequential sign-family surfaces such as `sign1` and `sign2`, and builds a `SignTextRenderer`.
- `SignTextRenderer` uses SGN header size plus the first record's width and offsets to place wrapped text into a transparent texture, then applies that texture to the chosen sign material or splits it across paired sign halves.
- `BuildCatalogPreviewNode()` runs the same SGN pass for Park HUD previews so the catalog view matches the in-park object more closely.

## Current State

- SGN discovery and parsing are wired into the active runtime.
- Runtime sign rendering now uses SGN-driven texture size, text-box width, offsets, and font-size hints instead of mesh-AABB-derived sizing.
- Sequential placeholder sign families such as `sign1` / `sign2` are overridden together so the rendered text spans the combined sign width.
- Park HUD previews and in-park objects now share the same sign pass.
- The system still contains placeholder behavior and should not be treated as fully faithful to the original engine.

## Implemented

- SGN parser in `OpenTWI.Files`.
- FileTools SGN preview.
- Runtime SGN parsing of header dimensions plus per-record layout/metrics bytes.
- Font cache lookup from extracted TTF files.
- Runtime text-to-texture application with sign-family grouping, cross-surface splitting, and basic font palette heuristics.

## Missing

- Full Bullfrog font support and parity with original font/render behavior.
- Confirmed mapping for every sign surface/material combination and animated sign-family variant.
- Save-driven or gameplay-driven text updates beyond the current temporary debug text.
- Strong validation that the current text rendering matches original engine placement, color treatment, and caching.

## Entry Points

- `scripts/Runtime/Loading/LevelLoader.SignLoader.cs`
- `scripts/Runtime/Loading/LevelLoader.FontLoader.cs`
- `scripts/Runtime/Rendering/SignTextRenderer.cs`
- `source/OpenTWI.FileTools/MainWindow.Previews.cs`

## References

- [Sign definition (`.sgn`)](../formats/sign-definition.md)
- [Archived SGN format notes](../archive/sgn_format.md)
- [Archived SGN implementation notes](../archive/sgn_godot_integration.md)
- [Archived TTF/sign rollout log](../archive/ttf_font_implementation.md)
