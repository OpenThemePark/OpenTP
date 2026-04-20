---
title: RSE Scripts
summary: Canonical documentation for RSE ride-script bytecode, the shared parser/runtime path, and the current verified event semantics.
kind: format
status: active
audience: both
last_verified: 2026-04-19
source_paths:
  - source/OpenTP.Files/Formats/VM/RseFile.cs
  - source/OpenTP.Files/Formats/VM/RseProgram.cs
  - source/OpenTP.Files/Formats/VM/RseMachine.cs
  - scripts/Runtime/VM/GodotRideVM.cs
  - source/OpenTP.FileTools
related:
  - ../concepts/animation-system.md
  - ../projects/runtime-roadmap.md
  - ../reference/supported-formats.md
---

# RSE Scripts

## Overview

`RSE` files contain ride/object bytecode and state-machine logic used by the runtime animation/control layer. OpenTP now treats RSE as a shared parser/runtime concern instead of a runtime-only wrapper detail.

## File Location

- RSE files appear in ride, feature, obstacle, and test-script asset sets.
- They often live beside meshes, textures, HMP data, and SAM settings inside the same WAD-backed object family.
- Notable real assets include intro/camera and feature scripts under level directories.

## Encoding / Binary Layout

- The maintained parser path is `RseFile.cs`, with decoded executable/runtime semantics represented through `RseProgram` and `RseMachine`.
- OpenTP documents RSE as bytecode/state-machine data rather than as a fully complete opcode reference.
- The current parser/runtime path is backed by dedicated regression tests and a small real-asset corpus.

## Loader / Viewer Support

- FileTools provides an annotated disassembly/text preview.
- The Godot runtime uses shared RSE decode/runtime types through `GodotRideVM`.
- RSE decoding and interpreter semantics now live in `OpenTP.Files` rather than only in a Godot-specific wrapper.

## Current Knowledge

- RSE is understood well enough for active runtime usage, but full parity still needs care.
- The `wIntro` `camera.RSE` intro sequence has verified event semantics: `EVENT 5, 1, X` triggers TPDialog speech and `EVENT 2, N, dur` advances named camera path nodes.
- Many game/system opcodes still depend on ongoing reverse engineering and some remain stubbed.

## Implemented

- Maintained binary parsing in `RseFile.cs`.
- Shared program/runtime representation in `RseProgram` and `RseMachine`.
- Runtime integration through `GodotRideVM`.
- FileTools annotated disassembly preview.
- Dedicated parser/VM regression coverage in `OpenTP.Files.Tests`.

## Missing

- Complete verified opcode coverage for all game/system behaviors.
- Broader canonical documentation for every original-engine runtime interaction that RSE can trigger.

## Unknowns

- Some opcodes and side effects are still only partially named or inferred.
- The full relationship between RSE control flow and every HMP-backed asset family is still being documented.

## Examples

- `extracted/Data/levels/arabian/obstacles/Camera/camera.RSE`
- `extracted/Data/levels/arabian/features/instal1/instal1.RSE`
- `extracted/TestScript/TEST.RSE`

## References

- [Animation system](../concepts/animation-system.md)
- [Runtime roadmap](../projects/runtime-roadmap.md)
- [Supported formats](../reference/supported-formats.md)
