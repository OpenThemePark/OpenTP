---
title: Simulation Subsystem
summary: Fixed-step simulation tick hierarchy — peeps, rides, entities, SFX animation. Park bounds, peep struct layout, PeepGroup state machine. Entity animation slot layout. Per-frame visual interpolation pipeline.
kind: reference
status: active
audience: both
last_verified: 2026-09-13
source_paths:
  - OGData/Game.exe
related:
  - index.md
  - subsystem-gamescreen.md
  - subsystem-sound.md
---

# Simulation Subsystem

> **Scope:** Fixed-step simulation tick architecture. Render pipeline is in `subsystem-gamescreen.md`.

---

## Tick Architecture

The simulation runs on the fixed-step block at `GameLoop_Update` `006a501c`–`006a50fb`. The maintained Ghidra project names the owning function `GameLoop_Update` at `006a4fd0`.

The exact scheduling order is:

| Every | Function | Address | Role |
|-------|----------|---------|------|
| tick | `SFX_AnimationTick` | `006598b0` | Advance SFX animation list |
| tick | `Peep_CollisionTick` | `00696770` | Per-peep collision resolution |
| tick | `Ride_SimulationTick` | `006a6cf0` | Ride car advancement + sound emission |
| 2 ticks | `PeepGroup_MovementTick` | `006b25f0` | PeepGroup pathfinding state machine |
| 2 ticks | `AnimScheduler_Tick` | `004e3a70` | Timed animation/sequence scheduler (slot array `DAT_00a48684`) |
| 8 ticks | `Person_SimulationTick` | `00649450` | Person AI/type dispatch, followed by shared systems including calendar transition detection |
| 8 ticks | unknown ride/audio selector | `006b0d50` | Always runs on the 8-tick branch, even after the heavy-work budget is exhausted |

### Catch-up and gating details

- `DAT_00b8b49c` receives the current time before the loop.
- The subtraction and all loop comparisons are signed 32-bit operations. If `current - lastProcessed > 2000`, `lastProcessed` becomes `current - 2000`.
- The loop condition is strict `lastProcessed < current`. Each iteration first adds 31 and increments the simulation tick, so the last step can intentionally pass the current time.
- Time and the simulation tick advance even when gameplay callbacks are gated off.
- Gameplay callbacks run when `(DAT_00a2c9f4 & 8) != 0 || (DAT_00a2ca84 & 1) == 0`.
- The heavy-work guard uses an **unsigned** comparison of `DAT_00b8c008 < 3` (`JAE` at `006a5080`, `006a50ac`, and `006a50d2`).
- On even ticks, `DAT_00b8b5ac` is updated before the guarded 2-tick callbacks. On ticks divisible by eight, `DAT_00b8b844` is updated before the guarded entity callback.
- The 8-tick branch increments the budget immediately before `Person_SimulationTick`. `006b0d50` remains outside that budget guard.
- `DAT_00b8c008` is reset much later at `006a574e`, after rendering/coaster work and optional screenshot capture.

This control flow is ported without runtime hookups in `source/OpenTP.Simulation/Timing/GameLoopFixedStepCore.cs` and covered by focused order, gate, catch-up, signedness, and budget tests.

### Initialization and save semantics

`Game_InitGameMode` initializes the three time bases with **three distinct clock reads** at `006a37cf`–`006a37f2`, then clears the simulation tick and `DAT_00b8b4a0` at `006a37fe`–`006a3804`. `Screen_ParkRelease` repeats the same sequence at `006a43f3`–`006a442d` when its state-change flag is set.

`006a2160` writes nine consecutive 32-bit timing records:

1. absolute last-processed time;
2. absolute 2-tick time;
3. absolute 8-tick time;
4. simulation tick count;
5. `DAT_00b8b4a0`;
6. an uninitialized stack DWORD, retained as an explicit reserved value in the port;
7. last-processed time minus current time;
8. 2-tick time minus current time;
9. 8-tick time minus current time.

`006a2390` reads the same order. After all nine reads succeed, `006a2524`–`006a254a` rebases the three timestamps on the current process clock using records 7–9; the absolute copies read first are therefore replaced. The port models this completed-read transformation but does not yet claim parity for partial stream-I/O failures.

Counter globals that gate each tier are in the fixed-step loop body.

---

## SFX Animation — `SFX_AnimationTick` (`006598b0`)

Walks the SFX animation list and advances frame indices.

| Global | Role |
|--------|------|
| `DAT_00af3954` | SFX animation list base (stride 0x140 per entry) |
| `DAT_00af3978` | Active flag / entry count |

---

## Peep System — `Peep_CollisionTick` (`00696770`)

Resolves peep-to-peep and peep-to-world collisions for all active peeps.

### Peep Array

| Global | Role |
|--------|------|
| `DAT_00b8a288` | Peep array base |
| `DAT_00b8a28c` | Active peep count |

**Struct layout** (stride `0xAC` = 43 DWORDs):

| Offset | Type | Role |
|--------|------|------|
| `+0x00` | DWORD | Magic guard: `0x4A454747` (`"JEGG"`) |
| … | … | Position, velocity, state (not yet fully mapped) |

---

## PeepGroup System — `PeepGroup_MovementTick` (`006b25f0`)

Runs every 2 simulation ticks. Manages groups of peeps walking paths around the park.

### Layout

- 100 groups total at `DAT_00b8ec24`
- Up to 20 peeps per group
- Stride: 0x39 DWORDs per group entry

### 9-State Pathfinding Machine

| State | Role (inferred) |
|-------|----------------|
| 0 | Idle / uninitialized |
| 1 | Walking to target |
| 2 | Queuing for ride |
| 3 | On ride |
| 4 | Exiting ride |
| 5 | Wandering |
| 6 | Buying food/souvenir |
| 7 | Sitting / resting |
| 8 | Leaving park |

State transitions driven by pathfinding result and park state.

### Park Bounds Globals

| Address | Role |
|---------|------|
| `009d94b4` | Park bounds — min X |
| `009d94b8` | Park bounds — min Z (or max X) |
| `009d94bc` | Park bounds — max Z (or min Z) |
| `009d94c0` | Park bounds — max (4th bound) |

4096-entry trig lookup table used for peep movement direction.

---

## Ride System — `Ride_SimulationTick` (`006a6cf0`)

Advances ride cars along spline, emits sound events, updates per-car state.

| Global | Role |
|--------|------|
| `DAT_00b8c5c8` | Ride render list head (linked list) |
| `DAT_00b8c5b8` | Ride system active flag |

Each linked list node represents one ride instance. The tick advances car position along the spline and triggers sound category lookups (→ `Sound_Update` path via `SFX_AnimationTick`).

---

## Person system — `Person_SimulationTick` (`00649450`)

Runs on the guarded eight-tick scheduler branch. The function walks Person objects and
first increments ParkMap turn `+0x1eab40`, then dispatches their type/state behavior;
the full object and state-machine mapping lives
in [Peep Subsystem](subsystem-peep.md). Its tail calls `005d65e0`, which calls
`GameTime_UpdateCalendar` (`006083d0`). Calendar day/month/year messages therefore
inherit this guarded eight-tick opportunity and the scheduler's unsigned three-batch
per-frame budget. The calendar comparison itself may observe that multiple components
changed and preserves the executable order `0x0b`, `0x0c`, `0x0d`.

---

## ParkMap

- Size: `0x1EAB90` bytes (~1.9 MB)
- Pointer: `DAT_00aa1484`
- `+0x1EAB78`: game sub-mode (`4` = coaster editor)
- Allocated by `ParkMap_Create` as one contiguous block

---

## Entity Animation Slot Layout

Confirmed from `Entity_AnimIsComplete` (`004df880`) and `Entity_AnimSlotQuery` (`004e09a0`).

Each entity has an animation slot array at `entity+0x10` (count at `entity+0xe` as ushort). Stride is **0x38 bytes** per slot.

| Byte offset | Type | Role |
|-------------|------|------|
| `+0x00` | byte | Flags (bit 0x40 = high-precision timing mode) |
| `+0x04` | int | State: `0xc` = done/idle; other = playing |
| `+0x0c` | float | Playback speed scale |
| `+0x10` | DWORD | Tick timestamp at animation start |
| `+0x14` | DWORD | Current tick timestamp |
| `+0x18` | DWORD | End tick timestamp |
| `+0x1c` | float | Duration (total frames / sections) |
| `+0x20` | float | Current progress fraction (updated each tick) |

`Entity_AnimIsComplete` returns true when all slots have state `0xc`.

`Entity_AnimSlotQuery` (`004e09a0`): takes `(entity_ptr, &out_state2, &out_state3, slot_index)` — returns `slot[0]` (flags+state DWORD), writes `slot[1]` and `slot[2]` to the output pointers.

**GETANIM** opcode check: reads slot 0 via `Entity_AnimSlotQuery`; if bit 2 of return is set → write -1 (idle). Maps to state `0xc & 4 != 0` → idle.

The entity animation tick `FUN_004e0450` (`Entity_AnimTick`):
- Polls completion with `Entity_AnimIsComplete`; if still running, advances with `thunk_FUN_004df610` (up to 3 steps per call)
- Then calls `thunk_FUN_004dfa30(entity, slot_ptr, param)` per slot to advance frame state
- Bit 0x40000000 on entity flags triggers a pylon "dirty" flag propagation (`DAT_00be2328 |= 0x80000000`)

---

## Per-Frame Visual Interpolation Pipeline

After each render frame (outside the fixed step loop), three interpolation passes smooth visual positions between physics ticks. All three use a fractional time `(current_time - last_tick_time) * scale`:

| Address | Name | frac source | Entities covered |
|---------|------|-------------|-----------------|
| `0064e380` | `Ride_PosInterp` | `(cur − last_31ms) × scale1` | Type 3 (ride entity) with position handler at `+0x30` |
| `006b50f0` | `FlyingRide_PeepGroupInterp` | `(cur − last_2tick) × scale2` | Flying-ride peep group slots (100 × 20 sub-slots) |
| `0064e270` | `Entity_PosInterp` | `(cur − last_8tick) × scale3` | Types 1/4/5/6/7/8/0x12/0x14 → peep interp; type 3 → ride-rider interp |

Entity type codes (confirmed from `Entity_PosInterp`):

| Type byte | Role |
|-----------|------|
| 1 | Standard peep |
| 3 | Ride entity / peep-on-ride |
| 4 | Staff: mechanic |
| 5 | Staff: handyman |
| 6 | Staff: guard |
| 7 | Staff: entertainer |
| 8 | Staff: researcher |
| 0x12 (18) | Staff: gardener |
| 0x14 (20) | Special/ride-vehicle |

---

## ParkScriptVM Scheduler (`004e3a70`)

Every-2-tick scheduler for the secondary ParkScriptVM. It also coordinates timed script/sequence
records; the older `AnimScheduler_Tick` name is therefore incomplete.

| Global | Role |
|--------|------|
| `DAT_00a48684` | Dynamic VM slot pointer-array base |
| `DAT_00a48688` | Slot-array capacity/count used for iteration and persistence (initial 100; grows by 50) |
| `DAT_00a486a8` | VM initialized flag (0 = skip) |
| `DAT_00a48690` | Current tick timestamp |
| `DAT_00a4869c` | Accumulated processed count (output) |
| `DAT_00a486a4` | Maximum handler dispatches per VM scheduling pass (50) |
| `DAT_00a486ac` | Current executing VM record |

Each slot is a heap object with:
- `+0x18` = state: `4` = expired (freed via `FUN_007cbb90`)
- `+0x7c` = next-run deadline timestamp
- `+0x80` = tick interval (period between runs)

`thunk_FUN_004e3580(slot)` advances one running slot; returns count.

---

## Simulation Functions

| Address | Name | Confidence | Role |
|---------|------|------------|------|
| `006598b0` | `SFX_AnimationTick` | likely | Advance SFX animation list per tick |
| `00696770` | `Peep_CollisionTick` | likely | Per-peep collision each tick |
| `006a6cf0` | `Ride_SimulationTick` | likely | Ride car advancement + sound each tick |
| `006b25f0` | `PeepGroup_MovementTick` | likely | PeepGroup pathfinding every 2 ticks |
| `004e3a70` | `ParkScriptVM_SchedulerTick` | confirmed | Secondary park-script VM scheduler every 2 ticks; see [subsystem-parkscript-vm.md](subsystem-parkscript-vm.md) |
| `00649450` | `Person_SimulationTick` | confirmed | Person simulation and shared tail every 8 ticks |
| `006083d0` | `GameTime_UpdateCalendar` | confirmed | FILETIME calendar conversion and ordered day/month/year transition dispatch |
| `004df880` | `Entity_AnimIsComplete` | confirmed | Poll entity animation slot completion |
| `004e09a0` | `Entity_AnimSlotQuery` | confirmed | Read entity animation slot state record |
| `004e0450` | `Entity_AnimTick` | likely | Per-entity animation frame advance + pylon dirty propagation |
| `0064e380` | `Ride_PosInterp` | likely | Per-frame ride visual position interpolation |
| `006b50f0` | `FlyingRide_PeepGroupInterp` | confirmed | Per-frame flying-ride peep group position lerp |
| `0064e270` | `Entity_PosInterp` | likely | Per-frame peep/staff visual position interpolation |
