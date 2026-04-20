---
title: MD2 Models
summary: Canonical documentation for Bullfrog's custom MD2 model family, including render meshes and compact animation companions.
kind: format
status: active
audience: both
last_verified: 2026-04-19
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

## Loader / Viewer Support

- FileTools supports mesh preview.
- The Godot runtime uses `MD2` as the main mesh-loading path for level objects and terrain-adjacent geometry.
- Compact animation companions are consumed by runtime animation binding and associated debug tooling.

## Current Knowledge

- Shared MD2 mesh transform composition is active runtime behavior.
- Runtime hierarchy composition now supports both translation-only child links and parent-basis child links depending on authored attachment patterns.
- Hidden helper nodes are collapsed into visible mesh locals during parsing.
- Base mesh parsing now tolerates unresolved material frame offsets instead of aborting the whole model load, which covers advisor-style edge cases.
- Compact companion support exists for the currently verified morph and transform-track families, but exhaustive coverage is still not claimed.

## Implemented

- Base mesh parsing in `ModelFile.cs`.
- Compact animation parsing in `ModelFile.CompactAnimation.cs`.
- Runtime mesh loading, hierarchy composition, and compact animation binding.
- FileTools mesh preview support.

## Missing

- Exhaustive verification across every compact animation family and authoring edge case.
- A canonical dedicated viewer/editor for all compact animation internals.

## Unknowns

- Not every original animation companion variant has been verified against the current parser.
- Some higher-level material semantics still depend on reverse-engineering rather than a fully named model spec.

## Examples

- `terrain/base.MD2`
- advisor asset families such as `global/Advisor/advisor.MD2`
- compact companions such as `waterm.MD2`

## References

- [Animation system](../concepts/animation-system.md)
- [Rendering order](../concepts/rendering-order.md)
- [Supported formats](../reference/supported-formats.md)
