---
title: Peep & PeepGroup Simulation
summary: Struct layout, memory layout, and tick functions for peeps (visitors) and their group movement AI.
kind: reference
status: active
audience: both
last_verified: 2026-04-24
source_paths:
  - OGData/Game.exe
related:
  - index.md
  - subsystem-parkmap.md
  - subsystem-ride.md
  - subsystem-simulation.md
---

# Peep & PeepGroup Simulation

## Overview

Peeps (park visitors) are simulated as two distinct structures:

1. **Peep** — the physical/visual particle: position, velocity, collision radius, animation state,
   sprite handle. Stored in a flat array allocated at startup.
2. **PeepGroup** — the pathfinding/AI agent: group destination, speed, formation, state machine.
   References one or more Peep entries.

The entity table at `DAT_00aa18b0` (in ParkMap) holds 5-DWORD per-slot index entries that connect
tile-occupancy tracking to the actual Peep/PeepGroup objects. It is **not** the Peep struct itself.

---

## Peep Array

| Global | Value / Role |
|--------|--------------|
| `DAT_00b8a288` | Peep buffer base (`GlobalAlloc(0x40, 0xac00)` = up to 100 peeps) |
| `DAT_00b8a28c` | Active peep count |
| `DAT_00b8a27c` | Tick counter (incremented each `Peep_CollisionTick` call) |

Magic guard at `DAT_00b8a278 = 0x4A454647` ("JEGG") — `Peep_CollisionTick` bails if this != "JEGG".

**Stride:** 0xAC bytes (0x2B DWORDs = 43 DWORDs). Peep `N` starts at `DAT_00b8a288 + N * 0xAC`.

---

## Peep Struct Layout (stride 0xAC)

| Offset (DWORD index) | Byte offset | Type | Role |
|----------------------|-------------|------|------|
| `[0x00]` | +0x00 | DWORD | **Flags** (see bit table below) |
| `[0x02]` | +0x08 | DWORD | Group slot / ride seat index |
| `[0x04]` | +0x10 | DWORD | Ride type or current state enum |
| `[0x05]` | +0x14 | DWORD | State: 3=?, 5=scared, 0xc=on_vehicle |
| `[0x08]` | +0x20 | DWORD | Sprite / sound handle |
| `[0x0d]` | +0x34 | DWORD | World X (milli-units; 3000 units per tile) |
| `[0x0e]` | +0x38 | DWORD | World Z (milli-units) |
| `[0x0f]` | +0x3c | DWORD | Velocity X delta (applied each tick) |
| `[0x10]` | +0x40 | DWORD | Velocity Z delta |
| `[0x11]` | +0x44 | DWORD | Smoothed velocity X |
| `[0x12]` | +0x48 | DWORD | Smoothed velocity Z |
| `[0x16]` | +0x58 | DWORD | Vertical velocity / bounce |
| `[0x19]` | +0x64 | DWORD | Collision radius |
| `[0x1d]` | +0x74 | DWORD | Angular velocity |
| `[0x1e]` | +0x78 | DWORD | Animation frame — current |
| `[0x1f]` | +0x7c | DWORD | Animation frame — target |
| `[0x20]` | +0x80 | DWORD | PeepGroup slot index |
| `[0x22]` | +0x88 | DWORD | Animation countdown timer |
| `[0x23]` | +0x8c | DWORD | Lap / pass counter |
| `[0x24]` | +0x90 | DWORD | Tick counter (incremented per `Peep_CollisionTick` call) |
| `[0x26]` | +0x98 | DWORD* | Current floor/collider node ptr (changes as peep moves surfaces) |
| `[0x27]` | +0x9c | DWORD* | Ride/type descriptor ptr (see sub-fields below) |
| `[0x29]` | +0xa4 | DWORD | Collision bounce count |
| `[0x2a]` | +0xa8 | DWORD | Bounce timer |

### Flags word at `[0x00]`

| Bit | Meaning |
|-----|---------|
| `0x000001` | Active (slot in use) |
| `0x000004` | On ride (suppress floor collision) |
| `0x000008` | ? |
| `0x000010` | ? |
| `0x000020` | ? |
| `0x000040` | ? (lap completion branch) |
| `0x000080` | ? (animation chain flag checked via `[0x26]+0x1c`) |
| `0x000200` | ? (suppresses peep-to-peep collision loop) |
| `0x010000` | Animation tick — trigger anim frame advance |
| `0x020000` | Speed cap — suppress brake from `[0x27]+0x68` |
| `0x040000` | ? |
| `0x080000` | Sound override |
| `0x090000` | Combined sound + speed override |
| `0x200000` | Scared / bumped (set on hard collision) |

### Ride/type descriptor at `[0x27]` (fields within the pointed-to struct)

| Sub-field offset | Type | Role |
|-----------------|------|------|
| `+0x00` | DWORD | Type enum (negative values: -1, -3, -5, -6, -8, -0xb, -0xc, -0xd, -0xe, -0xf) |
| `+0x14` | DWORD | Race state (2=racing, 3=race_over) |
| `+0x1a` | DWORD | Finish distance threshold |
| `+0x24/+0x25` | DWORD | Acceleration bounds (min/max) |
| `+0x2c` | DWORD | Mass (used in collision force calculation) |
| `+0x50` | DWORD | Stopped flag |
| `+0x68` | DWORD | Speed maximum |
| `+0xa8` | DWORD* | Animation list head (linked list; each node: `[0]`=next, `[4]`=frame ID, flags bits `0x1`, `0x2`, `0x4`) |
| `+0x29` | DWORD | ? slot |

---

## Peep Tick Functions

### `Peep_CollisionTick` — `0x00696770`

Called **every simulation tick (31ms)** from `GameLoop_Update`.

Resolves all active peeps in order:
1. First pass: for each active peep, calls `FUN_00697170` (movement/path-follow state machine),
   then `FUN_00697e90` if flags still have bit 0x1.
2. Second pass: for each active peep, if not `flags & 0x200` (wall-clip):
   - Inner loop: compares vs all other active peeps for collision (O(n²))
   - Applies impulse if peep centres within `r1 + r2` distance
   - Hard collision (high relative speed): sets `flags |= 0x200000` (scared), sets state=5 (scared) or state=3
3. Per-peep tail: calls `FUN_00699c60` (floor/collider reposition), `FUN_006998c0` (?),
   `FUN_00696d90` (?)

### Sub-functions

| Address | Role |
|---------|------|
| `FUN_00697170` | Path-follow state machine: advances peep along anim chain node, selects next frame |
| `FUN_00697e90` | Second-stage path/collision handler |
| `FUN_00699c60` | Floor collision: keeps peep within collider bounds; reflects velocity at wall |
| `FUN_006997a0` | Tests whether (X,Z) is inside a circular collider node |
| `FUN_00697af0` | Updates position toward target using velocity + mass |
| `FUN_0069a710` | Exit-collider handler (peep leaving ride/attraction) |
| `FUN_0069b5a0` | Find next collider node for peep |
| `FUN_00699320` | Find nearest collider node to a point |
| `FUN_0069b800` | Transition to next ride/attraction segment |
| `FUN_006992b0` | 2D distance (Manhattan approximation) |

---

## PeepGroup Array

| Global | Role |
|--------|------|
| `DAT_00b8ec24` | PeepGroup array (up to 100 groups) |
| `DAT_00b8ebf4` | 4096-entry trig table (pre-computed sine/cosine for heading angles) |

**Stride:** 0x39 DWORDs = 0xE4 bytes per group. Each group holds up to 20 peeps (slots 0–19),
each sub-slot at offset `group_base + local_10 * 0x39 * 4`.

### PeepGroup struct (group-level fields, DWORD indices)

| DWORD index | Role |
|-------------|------|
| `[0]` | Member count (total in group) |
| `[3]` | Current active count |
| `[4]` | Destination tile index |
| `[5]` | Destination world X |
| `[6]` | Destination height (Y) |
| `[7]` | Destination world Z |
| `[8]` | Group bounding radius |
| `[9]` | Base walk speed |
| `[0xa]` | Maximum walk speed |
| `[0xb]` | Arrived-at-destination flag |
| `[0xc]` | Radius scale |
| `[0xd]` | Movement mode |
| `[0xe]` | Flags |
| `[0xf]` | Leader stopped flag |
| `[0x10]` | Group heading angle (0–0xfff) |
| `[0x11]` | Formation type (0=free, 1=formation) |
| `[0x13]` | Attraction type |
| `[0x14]` | Walk speed (milli-units per tick) |
| `[0x15]` | Walk time / step timer |

### Per-peep sub-slot fields (within group, at `group + slot * 0x39 + 0x17`)

| Relative DWORD | Role |
|----------------|------|
| `[1]` | World X |
| `[2]` | Height (Y) |
| `[3]` | World Z |
| `[4]` | Heading angle (0–0xfff) |
| `[5]` | Pitch / lean |
| `[6]` | Bank / roll |
| `[7]–[9]` | Previous frame X/Y/Z |
| `[0x13]` | Target X |
| `[0x14]` | Target height |
| `[0x15]` | Target Z |
| `[0x1c]` | Damped speed |
| `[0x1d]` | Angular velocity |
| `[0x1e]` | Current speed |
| `[0x1f]` | Base speed |
| `[0x20]` | State machine (1–9, see below) |
| `[0x21]` | State timer / countdown |
| `[0x23]` | Priority flag |
| `[0x2d]` | Is leader flag |
| `[0x2e]` | Formation break flag |
| `[0x2f]` | Approach heading angle |
| `[0x4f]` | Sprite/render handle |

### Movement state machine (field `[0x20]`)

| State | Meaning |
|-------|---------|
| 1 | Idle — standing still, waiting for destination |
| 2 | Walk to destination |
| 3 | Arrive / decelerate |
| 4 | Stand at destination |
| 5 | Approach ride/attraction |
| 6 | Swing to target heading |
| 7 | Near destination — final approach |
| 8 | At destination, check for departure |
| 9 | Leave / walk away from destination |

### `PeepGroup_MovementTick` — `0x006b25f0`

Called **every 2 simulation ticks** from `GameLoop_Update`.

Runs the 9-state machine for each peep in all 100 groups. Uses a 4096-entry trig lookup
table (`DAT_00b8ebf4`) for heading → (sin, cos) conversion. Park bounds checked against
`DAT_009d94b4/b8/bc/c0` (minX, minZ, maxX, maxZ).

---

## Entity Table (`DAT_00aa18b0`)

5 DWORDs per slot. This is an **index table** mapping tile-occupancy slots to peep pointers,
not the Peep struct itself.

Initialised by `FUN_00648df0` (`ParkMap_PostInit` sub):
- Slots start at `DAT_00aa18d4` (first real slot; `DAT_00aa18b0`–`c0` = header globals)
- Each slot: `[0]=0, [1]=0, [2]=0, [3]=sequential_index, [4]=ptr_to_next_free`
- Free-list head: `DAT_00ad39a4`
- Total slots: from `0xaa18d4` to `0xad3974` = `0x28EA0` bytes ÷ 20 = ~8300 slots

Slot access from tile: `tile[+0x10]` = slot index → `(&DAT_00aa18b0)[slot * 5]` = peep ptr.

Key header globals at `DAT_00aa18b0`–`00aa18c0`:

| Global | Role |
|--------|------|
| `DAT_00aa18b0` | Entity free-list / state (0 = nothing) |
| `DAT_00aa18b4` | ? |
| `DAT_00aa18b8` | ? |
| `DAT_00aa18bc` | ? |
| `DAT_00aa18c0` | ? |
| `DAT_00ad3964` | Entity table tail |
| `DAT_00ad3968` | Max entity slots (0x2809) |
| `DAT_00ad396c/70/74` | State counters |
| `DAT_00ad39a4` | Free-list head ptr |

---

---

## Staff Slots

Staff are managed by `Staff_GenerateOpeningPool` (`00631f30`) and `Staff_InitSlot` (`006302c0`).
The staff slot struct layout (byte offsets confirmed from `Staff_InitSlot`):

| Byte offset | Type | Role |
|-------------|------|------|
| +0x00 | DWORD | **Staff type** (0=Mechanic, 1=Handyman, 2=Guard, 3=Entertainer, 4=Researcher, 5=Gardener) |
| +0x08 | DWORD | **Hire cost** (salary × cost-table multiplier from `DAT_00a02420 + tier×0x24`) |
| +0x0c | DWORD | **Salary tier index** (random pick; used as index into `DAT_00a02424` stride-0x24 tier table) |
| +0x10 | BYTE  | **Sprite variant** (from `Staff_PickSpriteVariant(sprite_id)`) |
| +0x11 | BYTE  | **Init flag** (set to 1 by `Staff_InitSlot`) |
| +0x18 | DWORD | **Morale/capacity field**: `rand() % (DAT_00a02224 >> 1) + DAT_00a02224` |
| +0x1c | DWORD | **Salary** (base salary ± random variation ± tier modifier; capped at `DAT_00a02260`) |

### Sprite IDs per staff type

| Type | Name | Sprite ID |
|------|------|-----------|
| 0 | Mechanic | 9 |
| 1 | Handyman | 10 |
| 2 | Guard | 8 |
| 3 | Entertainer | 11 |
| 4 | Researcher | 12 |
| 5 | Gardener | 18 |

### Salary globals

| Global | Role |
|--------|------|
| `DAT_00a021a4` | Mechanic base salary (also used for Gardener) |
| `DAT_00a021a8` | Handyman base salary |
| `DAT_00a021ac` | Guard base salary |
| `DAT_00a021b0` | Entertainer base salary |
| `DAT_00a021b4` | Researcher base salary |
| `DAT_00a0222c` | Salary variation half-range (random ±) |
| `DAT_00a02260` | Max salary cap (all types) |
| `DAT_00a02224` | Morale/capacity base value |
| `DAT_00a02424` | Salary tier table (stride 0x24; `+0` = salary multiplier %) |
| `DAT_00a02420` | Cost tier table (stride 0x24; `+0` = cost bonus multiplier %) |
| `DAT_00a02308/233c/22f4/231c/2330/22e0` | Per-type cost-calculation tables (Mechanic/Handyman/Guard/Entertainer/Researcher/Gardener) |

---

## AI / Pathfinding Init

`FUN_00693270` (`006b1ea0` = `Math_InitSineTable` already named) initialises the peep AI system:
- Builds 0x180-entry sine table at `DAT_00b89a78` (angle → signed integer sine × 1024)
- Allocates 6 GlobalAlloc buffers for physics/path data
- Initialises free-list for collider node pool (`DAT_00b8a2a8`, 0x5000 bytes, stride 0x14, nodes linked via `+0x10`)

`FUN_0063eaa0` — Steering-behavior registry: resolves "avoid_walls" (weight 0xe666),
"follow_path" (weight 0x8000), "separation" (weight 0x1999) from a named behavior table
(`PTR_DAT_009d4ef8`). Writes behavior + weight pairs to a stack at `DAT_00aa0b88`–`0b90`.
