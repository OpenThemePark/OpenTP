---
title: MD2 Models
summary: Canonical documentation for Bullfrog's custom MD2 model family, including render meshes and compact animation companions.
kind: format
status: active
audience: both
last_verified: 2026-12-22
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

## Routes (park transports)

Verified on `Game.exe` (`004ddae0`, `004e3010`, `004e24a0`) and on the bus, monorail, helicopter and seaplane assets.

- Base model header `+0xAC`: spline table. Entry: `u32 flags` (bit 0 closed, bit 1 Bezier), `u16 pointCount`, `u16`, `u32 pointsOffset`, `u32 lengthsOffset`. Points are `float3` in model coordinates.
- Animation track flag `0x200` without flag `0x1`: track `+0x24` points to `u32 start`, `u32 count`, `u32`, `u32 valuesOffset`. There is one `float` per tick: the percentage of the route.
- Native parameter: `v = fmod(value + 1000, 100)`, then `p = segments × v / 100` when closed, else `(segments − 1) × v / 100`, with `segments = pointCount / 3`. Bezier segment `floor(p)` uses points `3i .. 3i+3`.
- Water `busm2` ends at 100.21 and wraps through `fmod`.
- A node follows a route only when its parent node has flag `0x8`. The parent's `u16` at `+0x52` selects the spline (`haunt` has one per cart). The point replaces the node translation in the parent's space, so the parent supplies the offset (480,170 in fantasy, hallow, jungle and space). Such a model takes no scene rotation.
- The node keeps its last route pose after the clip ends, so an idle clip does not move the body.
- Track flag `0x400`: the node rotation is replaced by the curve tangent (`004e2670`, `004dc720`): local +Z follows the tangent, up is world up unless flag `0x8` keeps the node's. The fantasy, hallow, jungle and space bus, seaplane and ferry use it.
- Any model with a route and route tracks follows it: transports, and also the haunt, go-kart, belt and snake rides.
- Model node table: `u16` count at `+0x48`, 20-byte entries at `+0x7c` (`u32` type, `u32` number). `ADDOBJ` finds its node there (`006acbd0`, `0049a3d0`) and uses that node's animated matrix. For table index i, 00499720 uses ordinal u16(+0x46) + i. Below u16(+0x44) this selects a mesh at +0x70 (stride 0xa0), otherwise a helper at +0x74 (subtract mesh count, stride 0x58). Particle anchors now use this mapping. Sound routing was not changed.
- Not reproduced: non-Bezier splines, and the node-record spline index (`+0x52`). Each shipped transport model has one spline.

## Node visibility

Compact clips carry visibility keys on tracks with flag `0x20000`; see [Animation System](../concepts/animation-system.md). The runtime hides the mesh of the keyed node only; inheritance to child nodes is not established.

## Position keys under invisible nodes

Absolute position keys of a mesh under invisible nodes are relative to those nodes. The engine applies the same helper matrix that the parser folded into the static mesh transform (`Mesh` collapse in `ModelFile.cs`, exposed as `HierarchyNodeInfo.HelperFrame`), so a placement translation that the fold drops is dropped here too. Science `jacobd` holders sit under node 33 at (15, 2, 15). Across all shipped parks this moves 406 position tracks closer to their static pose and none further from it.

## Texture coordinate keys

Compact tracks with flag `0x10000` animate UVs (water, lava; `004DDAE0` calls `004E1FA0`). Track `+0x2c` points to `u32 count`, `u32 pairs`, `u32`, `u32 ticks`, `u32 values`. There is one entry per render vertex of the target node's mesh, in base-mesh order: `pairs` holds `u16 first`, `u16 keys`; `ticks` holds `u16` key times; `values` holds absolute `float2` UVs, interpolated linearly. In such a record `+0x2c` is not a morph descriptor. The additive mode of `004E1FA0`, used when blending, is not reproduced.

A compact clip may have no tracks and no texture keys at all (`JunsprayI1`): it only lasts for the duration at block `+8`.

## Material flags and uniform colour

- Material flags `0x10` and `0x20` wrap the texture; without them the game clamps it (`006daaf0`). The rule and its Godot reproduction are in [Renderer Transparency](../decompile/subsystem-renderer.md).
- Bit 0 of the last word of a mesh material batch gives the batch one uniform colour (`006ee050`).
- Transparency is not a material property: the texture alpha decides it.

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
