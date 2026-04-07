---
title: Sign Rendering
summary: Captures the current SGN-driven sign pipeline, including discovery, font lookup, runtime attachment, and known gaps.
kind: concept
status: partial
audience: both
last_verified: 2026-04-07
source_paths:
  - scripts/Runtime/Loading/LevelLoader.SignLoader.cs
  - scripts/Runtime/Loading/LevelLoader.FontLoader.cs
  - scripts/Runtime/Rendering/SignComponent.cs
  - source/OpenTWI.Files/Formats/Sign/SgnFile.cs
related:
  - rendering-order.md
  - ../formats/sign-definition.md
---

# Sign Rendering

## Overview

The current sign pipeline discovers `.sgn` files next to ride, feature, shop, facility, and sideshow assets, parses their font metadata through `SgnFile`, caches those definitions in `LevelLoader`, and attaches `SignComponent` to meshes that have known sign metadata.

## Render / Data Flow

- `LoadGlobalFonts()` scans extracted fonts and builds a runtime font cache.
- `LoadSignDefinitions()` scans eligible object directories for `.sgn` files whose basename matches the WAD/object directory.
- Parsed `SgnFile` headers and record counts are cached in `_sgnFileCache` and `_signMetadata`.
- `ApplySignToMesh()` creates a `SignComponent` for a spawned mesh with known sign metadata.
- `SignComponent` resolves a font path from `LevelLoader`, renders text into an image, and applies it to the parent mesh material.

## Current State

- SGN discovery and parsing are wired into the active runtime.
- Runtime sign rendering is functional enough for inspection and basic attachment.
- The system still contains placeholder behavior and should not be treated as fully faithful to the original engine.

## Implemented

- SGN parser in `OpenTWI.Files`.
- FileTools SGN preview.
- Runtime SGN discovery and metadata caching.
- Font cache lookup from extracted TTF files.
- Basic runtime text-to-texture application.

## Missing

- Full Bullfrog font support and parity with original font/render behavior.
- Confirmed mapping for every sign surface/material combination.
- Save-driven or gameplay-driven text updates beyond default object-name behavior.
- Strong validation that the current text rendering matches original engine placement and caching.

## Entry Points

- `scripts/Runtime/Loading/LevelLoader.SignLoader.cs`
- `scripts/Runtime/Loading/LevelLoader.FontLoader.cs`
- `scripts/Runtime/Rendering/SignComponent.cs`
- `source/OpenTWI.FileTools/MainWindow.Previews.cs`

## References

- [Sign definition (`.sgn`)](../formats/sign-definition.md)
- [Archived SGN format notes](../archive/sgn_format.md)
- [Archived SGN implementation notes](../archive/sgn_godot_integration.md)
- [Archived TTF/sign rollout log](../archive/ttf_font_implementation.md)
