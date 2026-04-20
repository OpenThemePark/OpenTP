---
title: FSH and FSHPI Textures
summary: Canonical documentation for the SHPI texture container family used by FSH assets and related texture payloads.
kind: format
status: active
audience: both
last_verified: 2026-04-19
source_paths:
  - source/OpenTP.Files/Formats/Image/TextureFile.cs
  - source/OpenTP.FileTools
  - scripts/Runtime/Loading/TpiLoader.cs
related:
  - ../concepts/rendering-order.md
  - ../projects/filetools.md
  - ../reference/supported-formats.md
---

# FSH and FSHPI Textures

## Overview

`FSH` is the active texture container family in OpenTP. These files use the `SHPI` texture format family and supply image data for terrain-adjacent assets, shared textures, object materials, and preview rendering.

## File Location

- Shared theme textures appear in archives such as `sharetex.wad` and `ssharete.wad`.
- Object-specific textures usually live beside their matching meshes/scripts inside category or ride WADs.
- Some related texture families such as `.wct` appear in terrain-oriented data sets.

## Encoding / Binary Layout

- The support matrix tracks these files as `.fsh` / `SHPI`.
- OpenTP currently documents them as a texture/image container family rather than as one single flat bitmap encoding.
- `TextureFile.cs` is the maintained decode path for preview and runtime material consumption.

## Loader / Viewer Support

- FileTools provides direct image preview support.
- The Godot runtime uses decoded texture frames for material setup and texture override precedence.
- Shared texture caching and override precedence are active runtime behavior.

## Current Knowledge

- `FSH`/`SHPI` is the main maintained texture path for the runtime and FileTools.
- Higher-level meaning for some texture families is still partly semantic rather than purely binary; decoding is stronger than documentation of every usage pattern.
- `.wct` remains related but only partially understood in its original terrain role.

## Implemented

- Maintained parser support in `TextureFile.cs`.
- Runtime texture loading/material hookup.
- FileTools preview support for texture payloads.

## Missing

- Full semantic documentation for every special-purpose texture family and naming convention.
- Complete original terrain-texture workflow reconstruction around `.wct` and related control data.

## Unknowns

- Not every material/texture naming rule used by the original content has been elevated into a stable canonical rule.
- Some family-specific usage patterns are still inferential even though image decode itself works.

## Examples

- `sharetex.wad`
- `ssharete.wad`
- `.wct` terrain-adjacent texture data

## References

- [Rendering order](../concepts/rendering-order.md)
- [Supported formats](../reference/supported-formats.md)
