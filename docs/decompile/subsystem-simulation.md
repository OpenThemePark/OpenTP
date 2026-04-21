---
title: Simulation Subsystem
summary: Fixed-step simulation tick hierarchy — peeps, rides, entities, SFX animation. Park bounds, peep struct layout, PeepGroup state machine.
kind: reference
status: active
audience: both
last_verified: 2026-04-21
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

The simulation runs on a fixed 31 ms step driven by `GameLoop_Update`. Each frame, if enough time has elapsed, one or more ticks fire in this order:

| Every | Function | Address | Role |
|-------|----------|---------|------|
| tick | `SFX_AnimationTick` | `006598b0` | Advance SFX animation list |
| tick | `Peep_CollisionTick` | `00696770` | Per-peep collision resolution |
| tick | `Ride_SimulationTick` | `006a6cf0` | Ride car advancement + sound emission |
| 2 ticks | `PeepGroup_MovementTick` | `006b25f0` | PeepGroup pathfinding state machine |
| 8 ticks | `Scene_EntityTick` | `00649450` | Scene entity updates (trees, scenery, etc.) |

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

## Entity System — `Scene_EntityTick` (`00649450`)

Runs every 8 simulation ticks. Updates all active scene entities (decorative objects, trees, scenery).

### Entity List

| Global | Role |
|--------|------|
| `DAT_00aa116c` | Active entity linked list head |
| `DAT_00aa18b0` | Entity table base |
| `DAT_00aa18b8` | Entity sibling table |

**Entity table**: 5 DWORDs per entry.

**Known entity type codes:**

| Code | Role |
|------|------|
| 3 | Static scenery |
| 4 | Animated prop |
| 5 | Tree / foliage |
| 6 | Ride entrance/exit |
| 7 | Path node |
| 8 | Peep spawn |
| 0xb | Food/shop stall |
| 0x14 | Ride car |
| 0x16 | Coaster car |

---

## ParkMap

- Size: `0x1EAB90` bytes (~1.9 MB)
- Pointer: `DAT_00aa1484`
- `+0x1EAB78`: game sub-mode (`4` = coaster editor)
- Allocated by `ParkMap_Create` as one contiguous block

---

## Simulation Functions

| Address | Name | Confidence | Role |
|---------|------|------------|------|
| `006598b0` | `SFX_AnimationTick` | likely | Advance SFX animation list per tick |
| `00696770` | `Peep_CollisionTick` | likely | Per-peep collision each tick |
| `006a6cf0` | `Ride_SimulationTick` | likely | Ride car advancement + sound each tick |
| `006b25f0` | `PeepGroup_MovementTick` | likely | PeepGroup pathfinding every 2 ticks |
| `00649450` | `Scene_EntityTick` | likely | Scene entity update every 8 ticks |
