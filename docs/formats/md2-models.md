---
title: MD2 Models
summary: Canonical documentation for Bullfrog's custom MD2 model family, including render meshes and compact animation companions.
kind: format
status: active
audience: both
last_verified: 2026-04-21
source_paths:
  - source/OpenTP.Files/Formats/Model/ModelFile.cs
  - source/OpenTP.Files/Formats/Model/ModelFile.CompactAnimation.cs
  - scripts/Runtime/Loading/LevelLoader.CompactAnimation.cs
  - source/OpenTP.FileTools
related:
  - ../concepts/animation-system.md
  - ../concepts/rendering-order.md
  - ../reference/supported-formats.md
---

# MD2 Models

## Overview

Theme Park Inc uses a Bullfrog custom `MD2` family for meshes and compact animation companions. This is not Quake MD2; OpenTP treats it as its own model format family with shared mesh and animation handling.

## File Location

- Terrain perimeter and terrain-shape assets include files such as `terrain/base.MD2`.
- Object meshes live inside ride, shop, feature, facility, and obstacle asset sets.
- Compact animation companions typically appear beside their base meshes with naming conventions such as `*m.MD2`.

## Encoding / Binary Layout

- Base `MD2` files contain mesh data, hierarchy information, and material references.
- Compact `MD2` companions reuse the container family for animation payloads rather than static render geometry.
- OpenTP's current understanding is split between `ModelFile.cs` for base meshes and `ModelFile.CompactAnimation.cs` for compact animation families.

## Terrain Height Payload

`terrain/base.MD2` also carries a non-mesh terrain payload that the original executable patches in-place after load.

- Magic is `0x1cd15d46` and is not Quake MD2.
- The terrain sub-object pointer is stored as a file-relative offset at `file[0x6c]`.
- Inside that sub-object:
  `+0x18` = grid width,
  `+0x1c` = grid depth,
  `+0x28` = file-relative pointer to the baked corner-height grid,
  `+0x2c` = file-relative pointer to the per-cell flag array.
- The height grid is a shared-corner layout:
  `float[(width + 1) x (depth + 1)]`.
- The cell flags are one `uint32` per terrain cell:
  `uint32[width x depth]`.

OpenTP now parses that terrain payload through `TerrainHeightField.cs` instead of deriving runtime floor height from the spawned terrain mesh.

## Loader / Viewer Support

- FileTools supports mesh preview.
- The Godot runtime uses `MD2` as the main mesh-loading path for level objects and terrain-adjacent geometry.
- The Godot runtime also parses the terrain-specific `base.MD2` height payload and uses it to build sloped floor/path tiles.
- Compact animation companions are consumed by runtime animation binding and associated debug tooling.

## Current Knowledge

- Shared MD2 mesh transform composition is active runtime behavior.
- Runtime hierarchy composition now supports both translation-only child links and parent-basis child links depending on authored attachment patterns.
- Hidden helper nodes are collapsed into visible mesh locals during parsing.
- Base mesh parsing now tolerates unresolved material frame offsets instead of aborting the whole model load, which covers advisor-style edge cases.
- Terrain `base.MD2` files now have a dedicated shared parser for the baked height/flag payload, separate from render-mesh parsing.
- Compact companion support exists for the currently verified morph and transform-track families, but exhaustive coverage is still not claimed.

## Implemented

- Base mesh parsing in `ModelFile.cs`.
- Terrain height payload parsing in `TerrainHeightField.cs`.
- Compact animation parsing in `ModelFile.CompactAnimation.cs`.
- Runtime mesh loading, hierarchy composition, and compact animation binding.
- FileTools mesh preview support.

## Missing

- Exhaustive verification across every compact animation family and authoring edge case.
- A canonical dedicated viewer/editor for all compact animation internals.

## Unknowns

- Not every original animation companion variant has been verified against the current parser.
- Some higher-level material semantics still depend on reverse-engineering rather than a fully named model spec.
- The exact original diagonal-split semantics inside the terrain cell-flag word are still being reconciled against observed little-endian bytes, so OpenTP currently avoids claiming full `Terrain_GetHeight` parity there.

## Examples

- `terrain/base.MD2`
- advisor asset families such as `global/Advisor/advisor.MD2`
- compact companions such as `waterm.MD2`

## References

- [Animation system](../concepts/animation-system.md)
- [Rendering order](../concepts/rendering-order.md)
- [Supported formats](../reference/supported-formats.md)
