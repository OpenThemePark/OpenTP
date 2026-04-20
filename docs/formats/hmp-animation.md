---
title: HMP Animation State Data
summary: Canonical documentation for HMP animation-state tables and their role in runtime object animation.
kind: format
status: active
audience: both
last_verified: 2026-04-19
source_paths:
  - source/OpenTP.Files/Formats/VM/HmpFile.cs
  - scripts/Runtime/Animation/HmpAnimator.cs
  - source/OpenTP.FileTools
related:
  - ../concepts/animation-system.md
  - ../projects/godot-runtime.md
  - ../reference/supported-formats.md
---

# HMP Animation State Data

## Overview

`HMP` files provide animation state/timing data used by object animation in the current runtime. They sit between compact model animation payloads and higher-level controller logic.

## File Location

- HMP files appear alongside animated object asset sets, especially rides, features, and related multi-part animated objects.
- They are usually discovered during level/object loading rather than treated as stand-alone top-level theme assets.

## Encoding / Binary Layout

- OpenTP currently documents HMP as frame/state timing data rather than as a fully named authoring spec.
- The maintained parser is `source/OpenTP.Files/Formats/VM/HmpFile.cs`.
- Runtime stepping is handled by `HmpAnimator`.

## Loader / Viewer Support

- FileTools provides text/summary preview support.
- The Godot runtime actively uses HMP data through `HmpAnimator`.
- HMP-only feature asset sets now bind through the same runtime controller path as RSE-backed features.

## Current Knowledge

- HMP is understood well enough for active runtime usage.
- HMP data commonly works together with compact MD2 companions that supply the visible motion payloads.
- Assets that ship with HMP data but no `.rse` now still animate through the shared runtime controller path.

## Implemented

- Maintained parser support in `HmpFile.cs`.
- Runtime stepping/control through `HmpAnimator`.
- FileTools textual preview support.

## Missing

- A full authoring/editing workflow.
- Exhaustive verification for every HMP-driven asset variant.

## Unknowns

- The exact original authoring semantics for every state/control field are not fully named in canonical docs.
- Some HMP/RSE interplay cases still rely on observed runtime behavior and targeted reverse engineering.

## Examples

- HMP-backed multi-part feature asset sets
- assets that idle-loop without requiring an accompanying `.rse`

## References

- [Animation system](../concepts/animation-system.md)
- [Supported formats](../reference/supported-formats.md)
