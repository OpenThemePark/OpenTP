---
title: Research System
summary: Research subsystem struct, tick state machine, progress/fatigue model, and named functions.
kind: reference
status: active
audience: both
last_verified: 2026-04-24
source_paths:
  - OGData/Game.exe
related:
  - index.md
  - subsystem-peep.md
  - subsystem-parkmap.md
---

# Research System

## Overview

Block 5 in `ParkMap_LoadSAM`. Despite the "Research" label, this block manages **all six staff
types** (Mechanic, Handyman, Entertainer, Guard, Researcher, Gardener). `Research_Init` (`0061bb30`)
creates the system struct. `Research_Tick` (`0061b620`) drives a per-staff-slot state machine.
`Staff_DispatchWork` (`0062d810`) is the shared entry point that routes to the correct per-type
work-finding tick.

The struct holds two 20-WORD item arrays (researched / available), a 7-slot category pool, and
per-staff state for salary, progress, fatigue, and navigation.

---

## Globals

| Global | Role |
|--------|------|
| `DAT_00a022cc` | Fatigue completion threshold (half = rest trigger) |
| `DAT_00a02254` | Tiredness threshold (below = rest not needed) |
| `DAT_00a02258` | Morale penalty per tick when no rest area found |
| `DAT_00a0225c` | Research progress penalty when path to rest is blocked |
| `DAT_00a02260` | Max salary cap |
| `DAT_00a02270` | Salary motivation base multiplier |
| `DAT_00a02274` | Max morale bonus cap |
| `DAT_00a02278` | Motivation multiplier (salary → progress rate) |
| `DAT_00a0227c` | Max per-tick progress bonus cap |
| `DAT_00a0229c` | Rest area capacity limit |
| `DAT_00a02600/04` | Strike destination world coords (X/Z base) |
| `DAT_00a02608/0c` | Strike destination range (X/Z modulus for random offset) |
| `DAT_00a02418` | Tier bonus table A (stride 0x24; index = `+0x244 * 0x24`) |
| `DAT_00a0241c` | Tier bonus table B (same stride) |
| `DAT_0093ad1c` | Research decrement rate per tick (state 1) |
| `DAT_0093afc8` | Progress rate multiplier (no-staff path) |
| `DAT_0093e3b0` | Morale rate multiplier (no-staff path) |
| `DAT_0093b858` | Float constant 1.0 |
| `DAT_0093ac24` | Float constant 100.0 (progress/morale cap) |
| `DAT_0093a038` | Float constant 0.0 (floor) |
| `DAT_0093ad04` | Tier multiplier scale |
| `DAT_0093a238` | Progress rate constant |
| `DAT_00ae0128` | Event dispatch target (event 0xa9 = idle, 0xa8 = active) |

---

## Research System Struct Layout

Anchored at the block returned by `Research_Init`.

| Byte offset | Type | Role |
|-------------|------|------|
| +0x00 | DWORD | Type / block ID |
| +0x24 | WORD[20] | Researched item IDs (completed) |
| +0x4c | WORD[20] | Available item IDs (to research) |
| +0x1a0 | DWORD | Strike flag (0=normal, 1=on strike — "I'm fed up, I'm going on strike") |
| +0x1b4 | DWORD | **State machine** (see table below) |
| +0x210 | DWORD | Current researcher salary |
| +0x230 | float | Research progress [0.0–100.0] (decremented each tick in state 1; advanced in state 3) |
| +0x234 | float | Secondary progress accumulator |
| +0x238 | float | Morale / experience float [0.0–100.0] |
| +0x23c | DWORD | Completion threshold counter (checked by `Research_CheckCompletion`) |
| +0x244 | DWORD | Researcher tier/specialty index (indexes into tier bonus tables) |
| +0x248 | SHORT | Rest area entity slot |
| +0x27c | SHORT | Research room entity slot |
| +0x27e | BYTE | Navigation flag |
| +0x24c | DWORD | Patrol zone min col |
| +0x250 | DWORD | Patrol zone max col |
| +0x254 | DWORD | Patrol zone min row |
| +0x258 | DWORD | Patrol zone max row |
| +0x2480 | — | 7-slot research category pool (stride 16 bytes) |
| +0x5d2 | SHORT | Guard: target entity slot |
| +0x5d4 | DWORD | Pay/timer value (Mechanic=ride-type pay; Handyman=game-tick timer) |
| +0x5d8 | SHORT | Primary navigation target (Mechanic=broken ride slot; Handyman=loo/bin slot; Guard=patrol dest; Gardener=plant slot) |
| +0x5dc | SHORT | Secondary navigation target (Handyman=bin slot; Guard=alternate patrol dest) |

---

## State Machine (`+0x1b4`)

| State | Meaning |
|-------|---------|
| 0 | Idle — fires event 0xa9; calls `Research_CheckCompletion` |
| 1 | Active research — fires event 0xa8; calls `Research_UpdateFatigue`; decrements `+0x230` by `DAT_0093ad1c` |
| 2 | Walking to rest area — calls `Research_TryRest` |
| 3 | Active with progress bonus — calls `Research_AdvanceProgress` |
| 4 | On strike — researcher walks to random position |
| 0x19 | Walking to research room |
| 0x1e | Blocked path to rest penalty state |
| 0x23 | Post-rest resume |

---

## Named Functions

| Address | Name | Confidence | Role |
|---------|------|------------|------|
| `0061bb30` | `Research_Init` | confirmed | Block 5 init: allocate struct; build 2×20-WORD item arrays at +0x24/+0x4c; 7-slot pool at +0x2480 |
| `0061b620` | `Research_Tick` | confirmed | Per-tick state machine; drives all states; calls sub-functions below |
| `0062ca10` | `Research_CheckCompletion` | likely | State 0: check if `+0x23c` passed threshold; call `Staff_DispatchWork` if passed |
| `0062bba0` | `Research_UpdateFatigue` | confirmed | Shared fatigue check for all staff types; if strike threshold exceeded → set `+0x1a0=1`, random walk; else → rest area (state 2) or research room (state 0x19) |
| `0062b3e0` | `Research_ProgressNoStaff` | likely | Update `+0x230` (progress) and `+0x238` (morale) using `(1 - salary/max)` factor when no staff assigned |
| `0062a1c0` | `Research_AdvanceProgress` | confirmed | State 3: advance `+0x230`, `+0x234`, `+0x238` with salary+tier bonuses; at 100.0 calls `Staff_DispatchWork` |
| `0062d810` | `Staff_DispatchWork` | confirmed | Route to per-type work tick by byte at `param+0x02` (4=Mechanic, 5=Handyman, 6=Entertainer, 7=Guard, 8=Researcher, 0x14=Gardener); then rest-area check |
| `005da3d0` | `Mechanic_FindWork` | confirmed | Find broken ride (`+0x5d8`=target slot); Advisor msg 0x43; navigate; state via `FUN_005da150` |
| `005d52a0` | `Handyman_FindWork` | confirmed | Find dirty loo (`+0x5da`) or burning bin (`+0x5dc`); state via `FUN_005d5630` |
| `005d1a30` | `Entertainer_FindWork` | confirmed | Find attraction; "Too tired to entertain"; park mode 1/2 branch; state via `FUN_005d1d30` |
| `005d3c10` | `Guard_FindWork` | confirmed | Minimal: check park mode flag; state via `FUN_005d3e70` |
| `0061b820` | `Researcher_FindWork` | confirmed | Find research room; "Too tired to research"; decrement `+0x230`; state 0x19 = walk to room |
| `005d28c0` | `Gardener_FindWork` | confirmed | Find dry plant (`+0x5d8`); "Gardener found dry plant"; state 0x1f via `FUN_005d0f90` |
| `00629ef0` | `Research_TryRest` | confirmed | State 2: navigate to rest area slot at `+0x248`; join if capacity < `DAT_00a0229c` (state 3); else penalise progress |
| `0062e0e0` | `Research_FindRoom` | likely | Walk entity list from ParkMap `+0x1eab88`; find first entity with flag 0x200 (research room); write slot to output |
| `00628180` | `Research_SetState` | likely | Set state machine field `+0x1b4`; transition helper called by all sub-functions |
| `0062c110` | `Research_FindNearestRoom` | likely | Find nearest research room to researcher's current position |
| `0062ba20` | `Research_FindNearestRest` | likely | Find nearest rest area entity slot |
| `0062eb10` | `Research_PathTo` | likely | Set navigation target (entity slot + tile coords) |
| `0062eac0` | `Research_SetWalkTarget` | likely | Set walk destination (variant of above) |
| `0062c230` | `Research_NotifyComplete` | likely | Called after category completion; fires event or UI notification |
| `0060b460` | `Staff_HasArrived` | likely | Check if staff has reached their navigation target |
| `0062af70` | `Research_GetCurrentStaff` | likely | Return current active staff slot |
| `0062b010` | `Research_GetPathState` | likely | Return path/navigation state (2=resting, 7=arrived) |

---

## Progress Model

The salary ratio `r = salary / max_salary` drives all progress rates:

- **With staff (state 3):** base rate = `DAT_00a02270 + r`; tier bonus from `DAT_00a02418[tier×0x24]`; updates `+0x230`, `+0x234`, `+0x238`.
- **No staff:** rate = `(1 - r) × DAT_0093afc8`; updates `+0x230` and `+0x238` using different multipliers.
- **State 1 idle decay:** `+0x230` decremented by `DAT_0093ad1c` each tick.

Progress and morale are both clamped to `[0.0, 100.0]`.

---

## Staff Work Dispatch

`Staff_DispatchWork` dispatches on byte at `param_1 + 0x02` (staff action type):

| Case | Function | Staff type |
|------|----------|------------|
| 4 | `Mechanic_FindWork` | Mechanic — find broken ride |
| 5 | `Handyman_FindWork` | Handyman — find dirty loo/bin |
| 6 | `Entertainer_FindWork` | Entertainer — find attraction |
| 7 | `Guard_FindWork` | Guard — patrol |
| 8 | `Researcher_FindWork` | Researcher — find research room |
| 0x14 | `Gardener_FindWork` | Gardener — find dry plant |

Note: the byte at `+0x02` is a staff action type distinct from the `Staff_InitSlot` type enum
(0=Mechanic, 1=Handyman, 2=Guard, 3=Entertainer, 4=Researcher, 5=Gardener). The mapping is
confirmed by string literals in each target function.
