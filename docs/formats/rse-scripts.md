---
title: RSE Scripts
summary: Canonical documentation for RSE ride-script bytecode, the shared parser/runtime path, and the current verified event semantics.
kind: format
status: active
audience: both
last_verified: 2026-04-25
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
- The `EVENT` opcode (13) exclusively triggers **positioned 3D sounds** via `RSE_EVENT_Dispatch` (`006ad3c0`). The three arguments are `(eventType, node, soundIndex)` where `eventType` selects the audio category bank (1=one-shot pool, 2=looping pool, 3–4=cat_rides/ambient secondary, 5=cat_rides primary, 6–10=cat_kids/staff/ambient/ui/entity), `node` is the spline node index for 3D positioning, and `soundIndex` is the asset ID within that bank. Previous notes that `EVENT 5` triggers dialog speech or `EVENT 2` advances camera path nodes were incorrect — both are sound cues whose timing happens to coincide with camera movement or speech in `Camera.RSE`. See `docs/decompile/subsystem-rse.md` for the full confirmed dispatch table.
- The jump table at `DAT_006ab5f0` (110 entries) has been fully mapped. All 106 opcode handler addresses (opcodes 0–105) are confirmed. Key decoded semantics (session 2026-04-25):
  - **TURBO** (51): sets context+0xb8 "always-update" flag — bypasses every-8-tick optimization in `Ride_SimulationTick`.
  - **TOUR** (53): 16-sub-command multiplexer for flying/island rides (`IslandSim`). `TOUR 1` creates the island, `TOUR 2` destroys it; handle stored at context+0x9c.
  - **Literals and results**: a literal is its sign-extended low word (`006ad3a1`), and ADD, SUB, MULT, DIV and MOD leave their result for the next branch; a division by zero gives zero.
  - **BUMP** (54): 17-sub-command multiplexer for kart/bumper cars; wraps `Kart_OpenRide`, `Kart_CloseRide`, `Kart_StartBumpRide`, `Kart_GetPeepCount`, etc.
  - **COAST** (55): 8-sub-command multiplexer for roller coasters. `COAST 8` binds the coaster via `Coaster_GetSplineByTag`; handle stored at context+0xe0.
  - **LIMBO** (58) / **UNLIMBO** (59): queue/release a peep group for a timed duration. Slots in context+0x24 array (stride 8: group_id + abs_deadline_ms).
  - **BOUNCE** (72) / **UNBOUNCE** (73): take a person onto a trampoline and give one back. Slots at context+0x28 (stride 16B: person, slot node, end ms, start ms), their number is the header's bounce size, active count at +0x6c. `BOUNCE person seconds` (`006aa555`) fills the first free slot, result 1, or 0 when full. `UNBOUNCE var` (`006aa654`) takes the first slot whose end is past (`end < now`) while `(now - start) % 1000 < 200`, and writes the person or 0 into `var`; `FORCEUNBOUNCE` (`006aa6ea`) ignores the end. `BOUNCING var` writes the active count.
  - **WALKON** (76): 7-operand — spawn a peep-walking waypoint segment using two RSE_LookupNodePosition calls to resolve world positions.
  - **HUSH** (42) / **HOP** (43): push/pop a FIFO value buffer at context+0x20 — inter-opcode communication mechanism.
  - **GETANIM** (20): reads current animation frame state from entity; returns -1 when idle.
- See `docs/decompile/subsystem-rse.md` §Opcode Semantics for the full per-opcode breakdown and §RSE Script Context Layout for the complete context struct field map.

## AnimId Suffix System

The first operand of animation opcodes (`TRIGANIM`, `LOOPANIM`, `WAITANIM`, etc.) is an `animId` (0–11) that selects a companion MD2 file by appending a suffix letter to the base asset name. The suffix table lives at `0x0093b20c` in Game.exe (12 × 8-byte entries):

| animId | Suffix | Constant | Meaning |
|--------|--------|----------|---------|
| 0 | `c` | `ANIM_Create` | Construction scaffolding |
| 1 | `d` | — | Unknown |
| 2 | `i` | — | Unknown |
| 3 | `l` | — | Unknown |
| 4 | `s` | — | Unknown |
| 5 | `m` | `ANIM_Main` | Main operational animation |
| 6 | `e` | — | Unknown |
| 7 | `u` | — | Unknown |
| 8 | `w` | — | Unknown |
| 9 | `b` | `ANIM_Break` | Broken/fault state |
| 10 | `r` | `ANIM_Repair` | Repair sequence |
| 11 | `o` | — | Opening/unlock state (special locked rides) |

The second operand of animation opcodes is an HMP section selector: `0` = idle/close, `1` = open/transition, `2` = held.

Example: `TRIGANIM 5, 1, 0` = trigger companion `<asset>m.MD2` into its open/transition section.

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
