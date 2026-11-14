---
title: Opt-in RSE native primitive VM dispatch
summary: Explicit clock and map-RNG dispatch through the shared VM, per-context deadlines, result-register synchronization, and decoder admission limits.
kind: reference
status: active
audience: both
last_verified: 2026-11-14
source_paths:
  - source/OpenTP.Files/Formats/VM/RseMachine.cs
  - source/OpenTP.Files/Formats/VM/RseNativeClockRandomCore.cs
  - source/OpenTP.Files.Tests/RseNativeDispatchTests.cs
  - source/OpenTP.Files.Tests/RseNativeClockRandomDispatchTests.cs
  - OGData/Game.exe
related:
  - rse-native-clock-random.md
  - subsystem-rse.md
---

# Integration boundary

Both `RseMachine(RseFile, ...)` and `RseMachine(RseProgram, ...)` accept the final
optional parameter `RseNativeClockRandomCore? nativeServices = null`. The default
is deliberately **disconnected**. Existing runtime/Tour hosts do not opt in merely
by implementing an interface; Godot callers are not changed or auto-activated.

To admit these primitives, the caller supplies a core constructed with **both**
`Func<int> absoluteNow` and `Func<int> nextRandom`. They must access the same shared
absolute clock and map RNG as other admitted consumers. The Files layer has no
Simulation dependency and installs neither a substitute RNG nor a default clock.
A test uses the actual Simulation `FlyingRideMapRandomState` across two machines;
its clock callback is an explicitly controlled boundary, not an assertion that
VM elapsed time reconstructs the original pause/scale/freeze clock.

Opt-in dispatch forwards raw source words to the core and returns before the
legacy switch. It does not eagerly resolve a RAND bound or implement a second
scalar decoder. Native `SETTIMER` delegates its lazy variable-index reads through
`GetVar`, so the core retains exact high-byte `0x40` tagging and signed low-16-bit
immediates. All native destination writes use the core's exact tag gate.
`Random.Shared` remains reachable only through the intentionally unchanged legacy
RAND path.

# Original executable evidence

Canonical `OGData/Game.exe` SHA-256:
`6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7`.
Retained evidence is in sibling `OpenTPI-rea-scheduler-next/REPORT.md` sections 4/6
and `OpenTPI-rea-clock-random-port/REPORT.md`, with 62 dispatcher observations plus
six additional boundary/mutation observations. See `rse-native-clock-random.md`
for the full REA parent identifiers and original-instruction qualification.

| Opcode | Original address | Native operand words | Preserved behavior |
| --- | --- | --- | --- |
| GETTIME 7 | `006a75d5` | 1 | Shared absolute clock, then result/destination tail. |
| RAND 28 | `006a8c47` | 2 | Raw destination and raw bound captured before one shared draw; logical SHR1; signed16(bound)+1 divisor. |
| SETTIMER 95 | `006ab2c8` | 1 | Decode duration before clock; wrapping absolute deadline replacement; no result publication. |
| GETTIMER 96 | `006ab2f7` | 1 | Clock before deadline reload; wrapping signed difference clamped at zero; deadline retained. |

RAND's map draw is `0040a92f -> 006493e0` using ParkMap `+1eab3c`.
Bound zero still consumes it; bound low word `ffff` throws `DivideByZeroException`
after the draw (original `#DE` at `006a8c93`). No destination/result write occurs
on that fault. Native bounds are inclusive for ordinary nonnegative signed16
inputs; a tagged bound `40000001` still supplies low word 1, not variables[1].

# One result register and one deadline per machine

Every opted-in machine creates its own `RseNativeClockRandomContext`, initially
zero, with `SetFlags` as the synchronous result publisher. Sharing a core shares
services, **not** deadline storage. The core publishes before a destination store,
including when the destination is untagged.

`SetFlags` also synchronizes the native result cell for COPY, TEST, CMP and TOUR
writers. The equality guard avoids recursive re-publication through the context
callback. Dispatch never "synchronizes" by setting Result immediately before a
native call: that would manufacture a result write before a RAND fault, or before
a SETTIMER operation that does not write the result at all. A regression observes
actual setter publications, not merely equal before/after result values.

Branch tests execute real COPY/TEST/TOUR predecessors, a native RAND/GETTIME/
GETTIMER producer, and a following zero/nonzero/negative branch. A skipped
sentinel COPY proves that the shared VM consumes the newly published result.
The fixtures check that input words remain unchanged.

# Decoder compatibility and final integration

The implementation-stage decoder probe reproduced high-bit RAND bounds and
GETTIME/GETTIMER destinations being split into spurious instructions. This was
a blocking defect, not a safely admitted boundary. The parent consolidation
replaced the global SETTIMER special case with explicit native decoding.

`RseProgram.Decode(file, nativeMode: true)` consumes proven raw arities 7:1,
28:2, 95:1 and 96:1, including bit31 operands, and rejects truncation. The file
constructor selects this mode when native services are supplied. Legacy callers
retain their default delimiter decoder. For the program constructor, explicitly
supply a native-decoded program; it does not reinterpret existing instructions.
See `rse-native-operand-decoding.md`. No shipped bytecode was padded or mutated.

The final independent review passed; **271 Files tests pass** and Godot compiles.
Earlier verification totals below describe implementation-stage snapshots.

# Verification

External output directory:
`/home/bazzite/Documents/repos/OpenTPI-rea-native-vm-dispatch/`.

- Strict corrective TDD: `01-sync-red.log` has three expected stale-result
  failures; `02-sync-green.log` passes all three after `SetFlags` synchronization.
  `03-fault-red.log` observes the unwanted `[-7]` publication before RAND faults;
  `04-fault-green.log` passes after removing pre-dispatch writes.
- New `RseNativeDispatchTests`: **33 passing cases**: immediate other-writer
  synchronization, publication-free fault, shared real map RNG/independent
  deadlines, zero/raw bounds, lazy signed16/exact-tag timer scalar decoding,
  absolute-clock behavior, immutable input words, following branches and legacy
  fallback. Additional branch/boundary cases are regression coverage of the
  inherited dispatch, not retrospectively claimed RED tests.
- Native-focused Debug: **178 passed** = 33 new integration cases + 69 existing
  VM dispatch cases (62+6 native observations and constructor API) + 76 core cases.
- Native-focused Release with `CheckForOverflowUnderflow=true`: **178 passed**.
- Complete Files suite: **236 passed, 0 failed, 0 skipped**, including existing
  VM/TOUR host and corpus tests. Test counters are retained in TRX files.
- Root `dotnet build OpenTP.csproj --no-restore`: succeeded, **0 errors**, three
  warnings in untouched `MusicPlayer.cs` and `LevelLoader.MeshSpawning.cs`.

This proves the selected VM primitive boundary, not scheduler/WAIT/budget fidelity,
complete ordered RNG consumer admission, save restoration, production clock
binding, passenger/resource ownership, or live Godot gameplay activation.
