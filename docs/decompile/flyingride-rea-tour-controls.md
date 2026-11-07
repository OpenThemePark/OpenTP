---
title: FlyingRide TOUR queue and mode core
summary: Original-instruction-backed queue phases, activation and four control modes with explicit engine boundaries.
kind: reference
status: active
audience: both
last_verified: 2026-11-07
source_paths:
  - OGData/Game.exe
  - source/OpenTP.Simulation/FlyingRides/FlyingRideTourCore.cs
  - source/OpenTP.Simulation.Tests/FlyingRideTourNativeOracleTests.cs
  - tools/flyingride_x86_oracle.py
related:
  - subsystem-flyingride.md
  - flyingride-rea-navigation.md
  - flyingride-rea-speed-control.md
---

# TOUR queue phases and control modes

## Implemented operations

`FlyingRideTourCore` operates on the same raw images and index table as the
existing navigation and speed cores. It does not infer a user-visible object
name from the historical `IslandSim` label.

| Native entry | Port | Contract |
|---|---|---|
| `006b5d20` | `Push` | First state-1 slot only; negative cursor rejects without considering later slots. Writes raw payload at `island+0xec+slot*0xe4+cursor*4`, increments cursor, updates attachments, increments aggregate `+0x48`. |
| `006b5a80` | `Pop` | First state-1 slot only, negative cursor required; detaches before cursor mutation, increments negative cursor toward zero, decrements aggregate, returns payload LIFO. |
| `006b5bc0` | `Remove` | First **positive cursor**, without a slot-state filter. Detaches, moves cursor toward zero, decrements aggregate, returns last payload. |
| `006b5f30` | `SetActive` | Nonzero enables, copies `+4` to `+0`, sets `+0x38`. Zero is ignored in mode 3; otherwise makes active count 1, clears timers of nonzero states, negates positive cursors only on state-1 slots and clears `+0x38`. |
| `006b5ff0` | `SetMode` | Stores any changed mode value, even outside 1..4. Repeating the current mode causes no writes or engine calls. |

Mode 1 restores header `+0`, conditionally transitions slot 0 through
`006b2470(index,0,10,0,0)`, clears formation, plays the exact mode sound,
conditionally consumes one ParkMap random result, and releases/clears `+0x120`.
Mode 2 restores `+0`, releases an existing controller and creates class `0x27`
using slot-0 raw coordinates. Modes 3/4 set formation `+0x114`, clear timer
`+0xe0`, and replace the controller with class `0x28`, using signed
`wrap32(coordinate<<10)/300`. Mode 4 additionally calls the actual `Remove`
port until its **returned payload** is zero, then sets header `+0` to one.
A zero payload can stop the loop with entries remaining; this is not normalized
into an abstract 'drain until empty' operation.

Every public operation preserves signed 1..99/null table guards. Queue arithmetic
is unchecked and has no invented nine-item capacity check: pushing at cursor 9
writes physical `+0x110`, slot-relative `+0xb4`. Managed image accesses throw if
malformed input points outside the complete 0x122c image; this does **not**
reproduce arbitrary memory corruption outside the native allocation. Native
signed IDIV quotient overflow is explicitly trapped even when only remainder
is used. Assembly establishes division-before-null-asset-check order, which
Ghidra's simplified short-circuit pseudocode alone can obscure.

## Declared, unimplemented engine boundaries

`IFlyingRideTourEnvironment` has no default implementation. The host must
supply real adapters for:

- ParkMap RNG, retaining signed low-DWORD and INT_MIN absolute-value behavior.
- `0049a3d0(entity,0x80,ordinal)` attachment lookup; asset arguments in the C#
  interface are raw `DAT_00a327a4` indices, not invented persistent objects.
- `0049a700` attach and `0049a820` detach, including original entity+8 resolution.
- `00659300` resource release and `0065bd10` creation, returning the raw handle.
- `006b2470` transition and `Sound_PlayAtPos(0,DAT_00ae0120,0xbb,x,y,z)`.

The mode's transition call is deliberately an explicit boundary here, not a
claim that animation/rendering or the complete transition callee is implemented.
Queue callbacks reread table-backed state where the original does so; mode
operations retain their original selected-image reference. No default/no-op
adapter is connected to Godot.

## REA evidence

REA `procedure_pseudo_code` ran against the admitted original PE and the private
copy of the existing Ghidra project. Read-back evidence and exported bundles:

- `/home/bazzite/Documents/repos/OpenTPI-rea-controls-v1/`: push, pop, remove,
  control factor `006b5ee0`, and mode.
- `/home/bazzite/Documents/repos/OpenTPI-rea-controls-extra-v1/`: activation and
  transition callee.

Push Evidence: `ev_f2d716cb8c5fb09aaf6b3b91ec01c390de49b783325989f6ca97955e0e07281b`.
Pop Evidence: `ev_32229380a82811bef8d459e8f470ae50b1d15ef74cf62e7e7b99578d17b5d414`.
Remove Evidence: `ev_0b1d3772d19aaacc33edff8669398f2b16841bb89f7471e009c1052da409fced`.
Mode Evidence: `ev_a6fec53d8a4e418e1431dce209a740cc1dcbc978946218d6e1d50e0c1e6febe0`.
Activation Evidence: `ev_29c5a2db647ad8fa8eb6c56fad3e3a81f4a80e90813745ee40fb9f2dab3d942b`.

The attempt to request `006b5fc0` as a decompiled function failed in the selected
existing project; no function was silently created or canonical analysis changed.
No getter implementation is claimed from that failed request.

## Differential checks

`FlyingRideTourOracle.json` stores **1320** bounded original x86 executions:
312 each for push, pop and remove, and 192 each for activation and mode. Each C# result is checked
against the entire original post-image and hash, the exact return where meaningful,
and ordered injected boundary calls. Cases include invalid/null indices, all
20 slot positions with successful attachments, negative phases, signed overflow in coordinates and offsets,
attachment lookup returning −1, non-state-1 queue removal, and same/unknown modes.

Each queue operation additionally covers 80 attachment-lookup callback mutations,
including 60 replacement-image cases, and 20 native IDIV overflow faults. The
selected image's asset field is reread after lookup even if the table entry was
replaced; subsequent queue/count updates reload the table at their original
instruction points (`006b5ded`, `006b5b16`, `006b5c56`). Both original and replacement
post-images are compared. Overflow cases verify native #DE at `006b5dc9`,
`006b5ae6` or `006b5c26` and the managed exception, rather than inventing a return.
Schema 2 includes family-specific engine-boundary limitations.

The original queue/activation/mode instructions execute. External attachment,
resource, RNG, sound and transition calls are explicit fixture-controlled
boundaries; their internal algorithms are not proven by these tests.

```bash
/home/bazzite/tools/opentpi-oracle-venv/bin/python \
  tools/flyingride_x86_oracle.py --family tour \
  --output source/OpenTP.Simulation.Tests/Fixtures/FlyingRideTourOracle.json --check

dotnet test source/OpenTP.Simulation.Tests/OpenTP.Simulation.Tests.csproj \
  --no-restore --filter FullyQualifiedName~FlyingRideTour
```

Hand-authored tests additionally exercise an actual push→phase-change→LIFO-pop
sequence, ninth-index overwrite, first-idle rejection, exact resource classes and
scaling, ordered mode-1 calls, and zero-payload early termination of mode 4.
These are executable-backed connected domain operations, not whole-game runtime
or Theme Park World parity.
