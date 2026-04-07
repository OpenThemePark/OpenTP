---
title: Render Assets
summary: Canonical overview for the archive, texture, model, and animation formats most directly involved in object rendering.
kind: format
status: active
audience: both
last_verified: 2026-04-07
source_paths:
  - source/OpenTWI.Files/Formats/Archive/WadArchive.cs
  - source/OpenTWI.Files/Formats/Image/TextureFile.cs
  - source/OpenTWI.Files/Formats/Model/ModelFile.cs
  - source/OpenTWI.Files/Formats/Model/ModelFile.CompactAnimation.cs
  - source/OpenTWI.Files/Formats/VM/HmpFile.cs
  - source/OpenTWI.Files/Formats/VM/RseFile.cs
related:
  - ../concepts/rendering-order.md
  - ../concepts/animation-system.md
  - ../reference/supported-formats.md
---

# Render Assets

## Overview

The active rendering stack is built around Bullfrog archives and companion files:

- `WAD` packages object/theme content,
- `FSH/SHPI` stores textures,
- `MD2` stores render meshes,
- compact `MD2` companions store certain animation payloads,
- `HMP` and `RSE` coordinate stateful object animation.

## File Location

- Theme terrain and shared render data live under `levels/<theme>/`.
- Object-specific render assets live under category folders such as `rides`, `shops`, `features`, and `obstacles`.
- Runtime consumers are concentrated in `scripts/Runtime/Loading` and `scripts/Runtime/Animation`.

## Encoding / Binary Layout

- `WAD` is the archive container used for most object and theme data.
- `FSH/SHPI` is the active texture container used by FileTools and Godot materials.
- `MD2` is used for meshes; compact animation variants reuse the container with different payload layout.
- `HMP` contains frame/state timing tables.
- `RSE` contains ride bytecode/state-machine data.

For deeper historical notes, see the archived pages linked below.

## Loader / Viewer Support

- `WAD`, `FSH`, `MD2`, `HMP`, and `RSE` all have maintained parser support.
- FileTools can browse `WAD`, preview `FSH`, inspect `MD2`, and show textual summaries for `HMP` and `RSE`.
- The Godot runtime actively consumes `WAD`, `FSH`, `MD2`, compact animation data, `HMP`, and `RSE`.

## Current Knowledge

- Texture precedence and model loading are active runtime behavior, not just static docs.
- Compact animation support exists for the currently known morph and transform-track families.
- `RSE` and `HMP` are good enough for active runtime usage, but complete parity should still be treated carefully.

## Implemented

- `WadArchive`
- `TextureFile`
- `ModelFile`
- compact animation parsing in `ModelFile.CompactAnimation`
- `HmpFile`
- `RseFile`

## Missing

- Exhaustive validation for every compact animation family.
- Canonical viewer tooling for all animation internals.
- Some higher-level material semantics that still depend on reverse-engineering.

## Unknowns

- Not every original animation asset variant has been confirmed against the current compact animation parser.
- Material and terrain interactions around some texture families remain partly inferential.

## Examples

- `terrain.wad` for theme terrain.
- `sharetex.wad` for shared theme textures.
- `waterm.MD2`-style compact animation companions for texture-swap or animation data.

## References

- [Animation system](../concepts/animation-system.md)
- [Rendering order](../concepts/rendering-order.md)
- [Archived animation notes](../archive/animation_pipeline.md)
- [Archived compact MD2 notes](../archive/md2_animation.md)
