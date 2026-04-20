---
title: Particle Assets
summary: Canonical summary for `.plb` particle libraries, their fixed-record layout, and current FileTools inspection support.
kind: format
status: active
audience: both
last_verified: 2026-04-14
source_paths:
  - source/OpenTP.Files/Formats/Particle/PlbFile.cs
  - source/OpenTP.FileTools/MainWindow.PlbPreview.cs
  - OpenTP.gpr
  - OpenTP.rep
  - tools/ghidra/FindParticleStringRefs.java
  - tools/ghidra/FindParticleFunctionContext.java
  - tools/ghidra/DumpDecompiledFunction.java
  - tools/ghidra/DumpFunctionRefs.java
  - tools/ghidra/ListFunctionsInRange.java
related:
  - ../reference/supported-formats.md
  - ../concepts/reverse-engineering.md
---

# Particle Assets

## Overview

`.plb` files are particle libraries. The currently verified sample, `Data/Particle/Tp2.plb`, is a fixed-record archive rather than a compressed container.

The parser now exposes two layers:

- a primary particle-definition table with 105 records in `Tp2.plb`
- a secondary auxiliary-effect table embedded in the trailing chunk

## File Location

- Main particle library: `Data/Particle/Tp2.plb`
- Particle IDs also appear in archived reverse-engineering material and older VM notes.

## Encoding / Binary Layout

Verified `Tp2.plb` layout:

- File header:
  - `uint32 entry_count`
  - `uint32 record_size`
- Primary table:
  - `entry_count * record_size`
  - `Tp2.plb` uses `105 * 320`
- Trailing chunk:
  - second header with its own `entry_count` and `record_size`
  - `Tp2.plb` uses `20 * 104`
- Footer:
  - `8` bytes remain after the secondary table in `Tp2.plb`

Verified primary record layout for `320`-byte particle entries:

- `0x000-0x0D7`: scalar/control words, semantics still mostly unknown
- `0x0D8-0x117`: 16 packed ARGB color keys
- `0x118-0x137`: fixed ASCII name field
- `0x138-0x13F`: zero padding

Verified auxiliary record layout for `104`-byte entries:

- `0x000-0x04F`: scalar/control words
- `0x050-0x067`: fixed ASCII name field

## Loader / Viewer Support

- `PlbFile` parses the primary and auxiliary tables.
- FileTools can preview `.plb` files with a structured inspector that shows:
  - entry counts
  - record sizes
  - selectable primary particle and auxiliary-effect lists
  - palette-ramp strips and a palette-driven sprite approximation per primary entry
  - packed color keys, auxiliary names, and interpreted control-word tables
  - raw record words and hex for deeper reverse-engineering

## Current Knowledge

- Primary entry order matches the legacy particle enum names in `ParLib.cs`.
- The 16-color ramp is stable and decoded confidently.
- The scalar/control words are preserved and exposed, but most field meanings are not yet named.
- The trailing chunk is not random padding; it is a second table containing auxiliary effect definitions such as `Coll`, `Coll2`, `UIAttr`, `UIRepel`, `KeyAttr`, and `UiBigRepel`.
- Repo-backed Ghidra tracing against `OpenTP` `/Game.exe` shows the particle system does use external textures for at least weather effects.
  The verified paths are `Data\Generic\Weather\raindrop.tga`, `Data\Generic\Weather\lightning.tga`, and `Data\Generic\Weather\snow.tga`.
- The `Tp2.plb` string is referenced from `FUN_006a3150`, and that same function calls `FUN_006a2860`, which references the weather textures above.
  This strongly suggests `Tp2.plb` is one input to the broader particle subsystem, while some rendered particle families bind their sprite textures from engine-side paths instead of storing texture names inside PLB records.
- Decompilation of the authoritative project shows `FUN_006ea7c0` builds runtime sprite resources from those weather TGAs and stores them in a render object, while `FUN_006a27a0` and `FUN_006a2860` are higher-level setup helpers that register the same texture set with the particle/weather subsystem.
- Decompilation also exposes the runtime particle-manager path:
  - `FUN_0065bd10` and `FUN_0065b6e0` are generic particle-spawn entrypoints that accept a primary particle index `< 0x69`, seed a live emitter from the PLB-backed runtime definition store, and then call `FUN_00659e20` to allocate live particle instances.
  - `FUN_006598b0` is the main particle update/spawn tick and `FUN_0065b140` is a live-particle update/expiry pass.
  - `FUN_006ad3c0` is a higher-level effect dispatcher that routes effect type `1` and `2` into the particle spawn APIs above, while effect types `3+` branch into sound spawning instead.
- Common SAM particle IDs now map cleanly onto `Tp2.plb` primary-entry names:
  - `77` → `Destroy3`
  - `81` → `Create3`
  - `82` → `Create4`
- The `wIntro/obstacles/Camera/camera.RSE` intro script does not use the `SPARK` opcode.
  Its verified behavior is animation triggering plus `EVENT` timing for dialog and camera-path cues, which means the visible desk/lightning-style effects in `camera.MD2` are more likely authored mesh/material content than direct RSE particle spawns.
- The current maintained reproduction path is a single-process `analyzeHeadless` run against the repo-backed `OpenTP` project, not a temporary scratch import.

## Fountain Case Study

The fountain is the current anchor example for keeping particle evidence separate from authored mesh animation.

- Particle track:
  - `fountain.sam` uses `Info.CreateParticleEffect = 81` and `Info.DestroyParticleEffect = 77`.
  - Those IDs map to `Create3` and `Destroy3` in `Tp2.plb`.
  - `Create3`, `Destroy3`, and the other nearby `Create*` / `Destroy*` entries share the same warm orange/yellow palette family, not a blue water palette.
  - No current executable trace proves that the fountain's visible looping water spray is coming from those lifecycle particle IDs.
- Texture-animation track:
  - `fountain.MD2`, `fountainm.MD2`, and `fountainc.MD2` reference authored water/spray content such as `water1` through `water12` and `spray`.
  - The fountain asset folders also contain water-specific textures such as `water2.tga` and `waterdown.tga`.
  - `fountain.RSE` only drives object animation timing and uses `ADDOBJ 3`, not `SPARK`.
  - That means the visible fountain spray/water loop is currently best explained as authored mesh/material animation plus HMP/RSE playback, not as a verified particle-system effect.

## Evidence Rule

- Treat a visual effect as particle-driven only when the executable trace shows a particle ID or effect type reaching the particle manager.
- Treat a visual effect as authored animation when mesh references, `HMP`, `RSE`, and texture folders explain it without a particle-manager handoff.
- Do not use weather-particle texture binding as proof that unrelated fountain water visuals are particles.

## Implemented

- Fixed-record `.plb` parser in `OpenTP.Files`
- Auxiliary table parsing
- ARGB ramp decoding for primary particle entries
- FileTools structured particle inspector for `.plb`

## Missing

- Field-by-field naming for the scalar/control word ranges
- Runtime particle playback wired to the Godot renderer
- Authoring/export support
- General particle texture binding rules outside the weather paths

## Unknowns

- Exact semantics of most scalar/control words
- Precise role of the 8-byte footer after the auxiliary table
- How the auxiliary table maps into engine-side collision/UI behavior beyond the known names
- Which non-weather particle families use external sprite textures versus palette-only/generated rendering
- The exact executable path that copies `CreateParticleEffect` / `DestroyParticleEffect` SAM keys into the runtime effect records consumed by `FUN_006ad3c0`
- Whether fountain lifecycle events actually trigger `Create3` / `Destroy3` in gameplay, versus only carrying those IDs as dormant metadata

## Examples

- `Tp2.plb`
- Primary entries: `Sparks`, `Smoke`, `Firework1`, `WaterFall`, `Create2`
- Common object metadata IDs: `77=Destroy3`, `81=Create3`, `82=Create4`
- Auxiliary entries: `Coll`, `Coll2`, `UIAttr`, `UIRepel`, `KeyAttr`, `UiBigRepel`

## References

- [Supported formats](../reference/supported-formats.md)
- [Reverse engineering](../concepts/reverse-engineering.md)
