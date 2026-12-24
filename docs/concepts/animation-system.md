---
title: Animation System
summary: Describes the current relationship between compact MD2 animation companions, HMP state data, RSE scripts, and texture-swap animators.
kind: concept
status: active
audience: both
last_verified: 2026-12-22
source_paths:
  - scripts/Runtime/Loading/LevelLoader.CompactAnimation.cs
  - scripts/Runtime/Loading/LevelLoader.MeshAnimationBinding.cs
  - scripts/Runtime/Animation/HmpAnimator.cs
  - scripts/Runtime/Animation/TextureSwapAnimator.cs
  - scripts/Runtime/VM/GodotRideVM.cs
related:
  - rendering-order.md
  - ../formats/md2-models.md
  - ../formats/hmp-animation.md
  - ../formats/rse-scripts.md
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
- Compact companions with `c`-suffix stems are now treated as construct animations: they bind in their finished pose by default, then placement rewinds and plays them once on the newly placed object.
- If a compact file describes texture swaps, `TextureSwapAnimator` is attached to the mesh instance.
- If compact or texture-swap companions still cannot bind, `LevelLoader` now leaves a diagnostic metadata node with status/error details so the debug inspector can show the failure by file name.
- Fixed level features use the direct compact-animation loop path by default so they visibly animate in the park without waiting for controller state changes.
- Placement templates that include compact companions are now instantiated as live scene loads instead of inert duplicates, so one-shot construct clips can actually play when the object is built.
- `HmpAnimator` handles idle/transition/held animation state tables, including asset sets that ship with `.hmp` data but no `.rse`.
- `GodotRideVM` interprets `RseFile` bytecode and can trigger HMP-driven animation state changes.

## Runtime Inspection

- The F1 debug inspector still shows per-object animation rows inline.
- The F1 debug menu now includes an `Advisor` tab that spawns the global advisor asset set in a dedicated preview viewport, lists its bound compact `advisorm*.MD2` companions, and exposes play/stop/seek controls against the same runtime animation service used elsewhere.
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
- Hidden helper-node transforms discovered in MD2 files are collapsed into visible mesh locals during parsing; static spawn and transform-track playback start from the same authored local matrices.
- Supplemental animated companions now share the same attachment-placement rules as static companions, so sidecar models keep their authored local offset while still aligning to the host anchor mesh.
- Feature loads now auto-start texture-swap animators by default, even when the asset only provides HMP state data.
- Fixed level features now auto-play bound compact animations by default instead of entering the controller-driven idle-rest path on load.
- HMP-backed assets now log whether every moving part in the HMP table received a bound compact animation state.
- Texture-swap companions now log unresolved base-stem and bind-failure cases through `GD.PrintErr`, and unresolved files remain visible in the debug inspector instead of being dropped silently.
- The debug inspector now lists animation metadata recursively under the selected node and sorts entries by animation file name for easier per-asset auditing.
- Advisor animation inspection now has a dedicated debug path, which keeps the global advisor preview and its companion MD2 states accessible even though they are not part of the normal park object hierarchy.
- HMP and RSE are understood enough for active runtime usage.
- The system is functional but still format-family-driven rather than generalized into a unified animation authoring layer.

## Implemented

- Morph compact animation playback.
- Transform-track compact animation playback with the same shared mesh-placement rules used by static spawn.
- Texture-swap animation playback.
- HMP table parsing and runtime stepping.
- RSE parsing with runtime VM support.

- Route following for animated nodes (`LevelLoader.CompactRoutes.cs`), used by the park transports (bus, monorail, helicopter, seaplane, ferry). See [MD2 models](../formats/md2-models.md).
- `TRIGANIM` publishes the clip length into its third operand when it is a variable, and `WAIT4ANIM` lets a looping clip finish its cycle.
- `TransportAnimationLoop` is an animation test, not the original dispatcher. It answers the transport scripts after a fixed pause and is off; `LevelLoader.TransportAnimationTest` turns it on. In play the [arrival](../decompile/subsystem-visitor-arrival.md#arrival-005bcb10-005bcd60) calls the vehicles. Check with `tools/test_transports.gd`.

## Script-driven clips (all objects)

- One rule names a clip for every RSE object: the animation id is the slot in the letter table `c d i l s m e u w b r o` (`Game.exe` `004C2080`, table `0093B20C`), then the section number, with the number optional for a lone section (`RseClips.FileNames`).
- A loop request made while construction plays is queued behind it, as the game queues any non-immediate request (`006a8045`, [native animation request](../decompile/native-animation-request.md)); it never cuts the construction.
- A placed object's script drives only the clips of the placed instance. The template built on the first placement registers clips of its own, which must not be counted with it.
- `tools/test_construction.gd -- <park>` places rides, shops and sideshows without catalog preload and checks that construction is not cut.
- A script that opens by waiting on construction (id `0`) waits for the clip its placement started and does not replay it at level load. A later request plays it.
- Track flag `0x20000` is node visibility (`004DDAE0`): `u16` key count at track `+0x16`, `int16` keys at the pointer in `+0x30`. The last key whose absolute value is not after the tick wins; positive shows, zero or negative hides. The state persists across clips.
- Special rides (`Info.IsSpecial`) stay unbuilt while `VAR_SPECIAL` is 0: their script loops clip `o`. The context-menu `Open` sets `VAR_SPECIAL`, and the script plays `c`. Which native action writes `VAR_SPECIAL` is not traced.
- A script plays a clip's section `[0, duration]` (`+0x210`); later keys are not played.
- A looping clip keeps the channel busy for the script, but does not block an engine-side open request.
- The entrance gate's closed pose is the last pose of the clip its own script closes with (`RseClips.TryGetGateCloseClip`).
- Animation channels: the channel is the last operand of every `*_CH` opcode (`TRIGANIM_CH id,section,duration,channel`; `LOOPANIM_CH id,section,channel`; `GETANIM_CH dest,channel`; `006A8503`, `006A877F`, `006A8A0D`). Channel-less requests are channel 0. Each channel holds one clip, and the clips on one mesh pose it together (jungle totem and hyenas).
- `GETANIM` gives `-1` when the channel is idle and is also the condition result the next branch tests. The runtime reports `1` while playing; the native frame value is not reproduced.

## Rotation keys under invisible nodes

The parser folds an invisible ancestor's turn into the mesh matrix (`HelperFrame`). A rotation key replaces that matrix basis, so the turn is applied back after the key. Across the shipped WADs, 184 keyed tracks under a turned ancestor match the rest pose with `key * HelperFrame` and none with the key alone (12 undecided). Without it the water road sign lay flat and the ice cream shop sank upside down.

## Obstacle cameras

A clip camera's keys are relative to its parent node. The water swamp camera hangs under `Box01`, a mesh turned -90 degrees about X; without that frame it flew under the park on its side. Every other shipped obstacle camera has an identity parent.

## Terrain clips

`terrain.wad` ships the park ground as `base.MD2` plus an idle clip `basem.MD2` (science, jungle) or `basem1.MD2` (water). The loader takes `^base(m\d*)?\.md2$` from the archive and starts those clips at load: UV tracks move the rivers on the three parks and `waterfall01` on the water park. These clips keep the loaded mesh pose: composing it again moved the boundary hoardings placed by `ApplyTerrainBoundaryMeshCorrections`. The sounds and splashes of the same places come from [scape.omp](../formats/scape-ambient.md).

## Arrival camera flight

The native park opening (`005D0400`) plays the `Camera Path` object (`Info.IsCameraPath`, ids 1798, 2798, 3798 and 4798). Science, water and arabian ship it in `obstacles/Camera.wad`: an invisible node follows a spline of the base model for 500 ticks with its own rotation keys. No shipped park has id 4798; jungle `features/camera.wad` is a decorative security camera. The flight is off by default; `tools/launch_park.gd -- <park> --cameraIntro true` plays it (`LevelLoader.PlayArrivalCamera`), and Escape ends it. The native speed change and advisor message of `005D0400` are not reproduced.

## Missing

- The dispatch of World's island transports (seaplane, ferry).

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

- [MD2 models](../formats/md2-models.md)
- [HMP animation state data](../formats/hmp-animation.md)
- [RSE scripts](../formats/rse-scripts.md)
