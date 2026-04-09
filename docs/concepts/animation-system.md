---
title: Animation System
summary: Describes the current relationship between compact MD2 animation companions, HMP state data, RSE scripts, and texture-swap animators.
kind: concept
status: active
audience: both
last_verified: 2026-04-08
source_paths:
  - scripts/Runtime/Loading/LevelLoader.CompactAnimation.cs
  - scripts/Runtime/Loading/LevelLoader.MeshAnimationBinding.cs
  - scripts/Runtime/Animation/HmpAnimator.cs
  - scripts/Runtime/Animation/TextureSwapAnimator.cs
  - scripts/Runtime/VM/GodotRideVM.cs
related:
  - rendering-order.md
  - ../formats/render-assets.md
---

# Animation System

## Overview

Animation in the current runtime is a layered system:

- base `.MD2` files provide render geometry,
- compact `.MD2` companions provide mesh or transform animation data,
- `.hmp` files provide per-part state timing,
- `.rse` files provide bytecode-driven ride logic,
- texture-swap animation is handled at the material level through `TextureSwapAnimator`.

## Render / Data Flow

- `LevelLoader` discovers animation companions during mesh loading.
- Companion `.md2` animation files now resolve their target stem against both already-spawned meshes and the full `qickload.txt` mesh list, so files that appear earlier than their base mesh can still queue and bind later.
- If a compact animation parses successfully, `LevelLoader` binds morph or transform playback helpers.
- Compact companions with `m`-suffix stems are treated as idle-loop animations in runtime playback.
- If a compact file describes texture swaps, `TextureSwapAnimator` is attached to the mesh instance.
- If compact or texture-swap companions still cannot bind, `LevelLoader` now leaves a diagnostic metadata node with status/error details so the debug inspector can show the failure by file name.
- Fixed level features use the direct compact-animation loop path by default so they visibly animate in the park without waiting for controller state changes.
- `HmpAnimator` handles idle/transition/held animation state tables, including asset sets that ship with `.hmp` data but no `.rse`.
- `GodotRideVM` interprets `RseFile` bytecode and can trigger HMP-driven animation state changes.

## Runtime Inspection

- The F1 debug inspector still shows per-object animation rows inline.
- Right-clicking an in-park object that has animation metadata now exposes `[DEBUG] Animations`.
- That context-menu action opens a dedicated animation window for the selected object, with:
  - a sorted animation list by file name,
  - object-level play-all / stop-all controls,
  - selected-animation play / stop controls,
  - a compact seek slider for bound non-texture-swap animations,
  - detailed status, frame, cycle, base-reference, and bind-error readouts.

## Current State

- Compact animation support exists and is split into parsing, math/types, and playback partials.
- Transform-track playback now rebuilds mesh transforms through the same shared hierarchy rules used for base model spawning, including per-link parent-basis inheritance where mesh attachments are authored in parent-local space.
- Transform-track looping and seek now use the authored track/keyframe timeline rather than the compact header duration when those differ.
- Hidden helper-node transforms discovered in MD2 files are collapsed into visible mesh locals during parsing, and transform-track playback now uses those helper-collapsed local bases directly instead of the static-view sanitizer path.
- Supplemental animated companions now share the same attachment-placement rules as static companions, so sidecar models keep their authored local offset while still aligning to the host anchor mesh.
- Feature loads now auto-start texture-swap animators by default, even when the asset only provides HMP state data.
- Fixed level features now auto-play bound compact animations by default instead of entering the controller-driven idle-rest path on load.
- HMP-backed assets now log whether every moving part in the HMP table received a bound compact animation state.
- Texture-swap companions now log unresolved base-stem and bind-failure cases through `GD.PrintErr`, and unresolved files remain visible in the debug inspector instead of being dropped silently.
- The debug inspector now lists animation metadata recursively under the selected node and sorts entries by animation file name for easier per-asset auditing.
- HMP and RSE are understood enough for active runtime usage.
- The system is functional but still format-family-driven rather than generalized into a unified animation authoring layer.

## Implemented

- Morph compact animation playback.
- Transform-track compact animation playback with the same shared mesh-placement rules used by static spawn.
- Texture-swap animation playback.
- HMP table parsing and runtime stepping.
- RSE parsing with runtime VM support.

## Missing

- Exhaustive verification for every animation asset variant.
- A canonical viewer/editor for compact animation state inspection.
- Full parity between reverse-engineered behavior and every runtime edge case.

## Entry Points

- `scripts/Runtime/Loading/LevelLoader.CompactAnimation.cs`
- `scripts/Runtime/Loading/LevelLoader.MeshAnimationBinding.cs`
- `scripts/Runtime/Animation/HmpAnimator.cs`
- `scripts/Runtime/Animation/TextureSwapAnimator.cs`
- `scripts/Runtime/VM/GodotRideVM.cs`

## References

- [Render assets](../formats/render-assets.md)
- [Archived animation notes](../archive/animation_pipeline.md)
- [Archived compact MD2 notes](../archive/md2_animation.md)
