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

## Person AI Object

Visitors have a **three-tier structure**:

| Layer | Stride | Role |
|-------|--------|------|
| **Peep** | 0xAC | Physical particle: position, velocity, sprite, collision (in `DAT_00b8a288` array) |
| **PeepGroup** | 0xE4 | Group movement/pathfinding AI (in `DAT_00b8ec24` array) |
| **Person** | ≥ 0x2E5 | Behavioral AI: stats, decisions, current ride, state machine (in entity linked list) |

The Person object is what `FUN_006375e0` (type dispatch), `FUN_00619b50` (cell-effect tick), and
`FUN_006118d0` (ride-use result) all operate on. Person objects are stored as a linked list accessible
via the entity table at `DAT_00aa18b0`; the linked list head is `DAT_00aa116c`.

### Person struct layout (confirmed fields)

| Offset | Type | Role |
|--------|------|------|
| `+0x02` | byte | **Type code** — dispatched by `FUN_006375e0` (1=adult visitor, 3–8=other sub-types) |
| `+0x03` | byte | **Active flag** — must be 0 to be ticked; set non-zero to skip |
| `+0x05` | byte | **Current tile row** (Y/Z coordinate) |
| `+0x07` | byte | **Current tile col** (X coordinate) — tile index = col×128+row+1 |
| `+0x14` | int | Pathing mode flag (0 → use walk-to-object path; else use alternative nav) |
| `+0x28` | ushort | Movement param A (passed to movement function in state 7) |
| `+0x2a` | ushort | Movement param B |
| `+0x2c` | int | Destination object ID (from SAM stall/attraction table; set in state 4) |
| `+0x30` | int | Tile/world coord A (passed to path functions) |
| `+0x34` | int | Tile/world coord B |
| `+0x38` | int | Flag A (cleared in state 0x13, set in state 0x14) |
| `+0x3c` | int | Flag B (cleared in state 0x13, set in state 0x14) |
| `+0xe0` | int | Countdown timer (state 0x1a: decrements from 10 each tick; see `FUN_00619ff0` case 0x1a) |
| `+0xe8` | int* | Movement ptr (non-null triggers movement call in state 7) |
| `+0xd8` | short | **Financial stat / prize money** (case 4 of prize-tier switch in `Person_ApplyStallResult`) |
| `+0x1bc` | float | **Happiness** (0.0–100.0) — confirmed via `"Person %d: Happiness changed by %d since using object %d"` (`FUN_006118d0`) and MapEffect accumulator |
| `+0x1c0` | float | TBD stat (written by `Person_ApplyStallResult`; role TBD) |
| `+0x1c8` | float | **Thirst** (0.0–100.0) — confirmed by assembly: loaded for `ThirstEffect` COS lookup (SAM+0x200); builds up at `_DAT_0093ad1c` per 16 frames |
| `+0x1cc` | float | **Hunger** (0.0–100.0) — confirmed by assembly: loaded for `HungerEffect` COS lookup (SAM+0x204); builds up at `_DAT_0093ad1c` per 16 frames; also receives MapEffect short[2] |
| `+0x1d0` | float | **Toilet need** (0.0–100.0) — cleared to 0.0 after toilet use; SAM+0x214 delta from food/drink stalls (eating increases need); builds up at `_DAT_0093a034` per 16 frames; COS lookup uses `DAT_0093e664[(val+4)/5]` |
| `+0x1d4` | float | **Illness / nausea** (0.0–100.0) — loaded for illness COS score (only scored for toilet stalls); set to 95.0f after toilet use (post-treatment value); receives MapEffect short[1]; receives SAM+0x208 from stalls |
| `+0x1d8` | float | **Food/drink satisfaction** — receives SAM+0x210 from food/drink stalls; role TBD (not thirst/hunger — those are `+0x1c8`/`+0x1cc`; prize-tier cases 2 and 3 write to `+0x1c8`) |
| `+0x1e0` | int | Counter (decremented once per cell-effect tick) |
| `+0x1ec` | int | Ride-type-0 visit count (incremented on ride exit: `FUN_006118d0`) |
| `+0x1f0` | int | Ride-type-1 visit count |
| `+0x1f4` | int | Ride-type-2 visit count |
| `+0x1f8` | int | **Arcade/sideshow visit count** — incremented by `Person_ApplyStallResult` for SAM category-2 stalls |
| `+0x204` | ushort | **Current ride/object entity slot index** (indexes `DAT_00aa18b0`) |
| `+0x208` | ushort | TBD (written by `Person_ApplyStallResult`; role TBD) |
| `+0x20a` | short | **Recent-ride history [0]** — most-recent ride slot; penalizes score ÷5 in COS |
| `+0x20c` | short | **Recent-ride history [1]** — second most recent; penalizes score ÷4 |
| `+0x20e` | short | **Recent-ride history [2]** — penalizes score ÷3 |
| `+0x210` | short | **Recent-ride history [3]** — penalizes score ÷2 |
| `+0x212`–`+0x218` | 4×short | **Temp-ride history [0–3]** — additional ride penalty slots (same divisor pattern) |
| `+0x21b` | byte | Sideshow result flag (set by `FUN_005e7a00` in state 0x11; used as admission bool) |
| `+0x21c` | int | Ride type preference / category (set from ride data in state 0xe; compared in states 0x13/0x14) |
| `+0x224` | int | Tick timestamp — state 0xe entry time |
| `+0x228` | int | Timer (state 3: random 200–350) |
| `+0x22c` | int | Handle (checked non-zero in state 0x1e before dispatching) |
| `+0x230` | int | Tick timestamp — state 8 (arrival) |
| `+0x238` | int | Handle (checked non-zero in states 0x14/0x15) |
| `+0x294` | int | Task/animation handle A (released on state transitions) |
| `+0x298` | int | Task/animation handle B |
| `+0x2a4` | int | Ride scoring mode (0/1/2 → different ride score modifiers from global config) |
| `+0x2a8` | byte | **Excitement preference** (0–100; compared against ride excitement in COS scoring) |
| `+0x2a0` | int | Callback ptr (passed to async task in state 0x13) |
| `+0x2b4` | int | Value set to 100 in state 0x1b |
| `+0x2c0` | int | **Current AI state** (0–0x1e; see table below) |
| `+0x2c4` | int | **Saved return state** (restored after state 0x1a wait) |
| `+0x2c8` | int | State param (set to 4 in state 0xc transition) |
| `+0x2cc` | ushort | Cleared for states 0xe–0x11 |
| `+0x2ce` | ushort | Cleared for states 0xe–0x11 |
| `+0x2d0` | int | TBD (written by `Person_ApplyStallResult`; role TBD) |
| `+0x2d4` | int | TBD (written by `Person_ApplyStallResult`; role TBD) |
| `+0x2d8` | int | TBD (written by `Person_ApplyStallResult`; role TBD) |
| `+0x2dc` | float | Secondary float stat (decreased on sideshow loss in `FUN_006118d0`) |
| `+0x2e4` | byte | ? |

### AI state table (`+0x2c0`)

| State | Meaning |
|-------|---------|
| 0 | Idle / init |
| 1 | Walking to destination |
| 2 | Choosing destination |
| 3 | Wait state (timer 200–350 ticks) |
| 4 | At stall entrance — match tile position to object |
| 5 | ? |
| 6 | Walk to target |
| 7 | Arrive / place in object queue |
| 8 | Waiting in queue (timestamps arrival) |
| 9 | ? |
| 0xa | Using ride |
| 0xb | ? |
| 0xc | Leaving ride |
| 0xd | ? |
| 0xe | Post-ride recovery (captures ride type + timestamp) |
| 0xf | ? |
| 0x10 | ? |
| 0x11 | Sideshow — resolve admission |
| 0x12 | ? |
| 0x13 | Entering ride/stall (fires async admission task) |
| 0x14 | Admitted to ride/stall (starts show) |
| 0x15 | Exit ride/stall |
| 0x16 | ? |
| 0x1a | Suspend/wait loop (counts down `+0xe0` from 10) |
| 0x1b | ? (sets +0x2b4 = 100) |
| 0x1e | End of show (dispatch based on +0x22c) |

### Key functions (Person AI)

| Address | Name | Confidence | Role |
|---------|------|------------|------|
| `006375e0` | `Person_TypeDispatch` | confirmed | Switch on person type (+2), calls per-type tick pair |
| `0061a540` | `Person_SetState` | confirmed | Writes new state to +0x2c0; per-state entry actions |
| `00619b50` | `Person_CellEffectTick` | confirmed | Type-1 (adult) cell-effect + crime check tick |
| `00619ff0` | `Person_StateMachineTick` | confirmed | Type-1 (adult) AI state machine (≥30 states) |
| `006118d0` | `Person_RideExitResult` | confirmed | Apply happiness delta from using an object; log ride-use counts |
| `00649450` | `Person_SimulationTick` | confirmed | Per-frame loop: walks entity list, dispatches Person_TypeDispatch |
| `006101e0` | `Person_COS_Score` | confirmed | Cost-of-Selection: weighted score for ride/stall candidate selection |
| `00612740` | `Person_ApplyStallResult` | confirmed | Apply stall exit effects to peep stats: happiness, toilet need, food/drink, prize tiers |

### COS scoring factors and weights

`Person_COS_Score` computes a weighted average of 7 factors, each with a global weight:

| Factor | Weight global | Score component |
|--------|--------------|-----------------|
| Excitement match (`+0x2a8` vs stall excitement) | `DAT_00a01acc` | 0–100, penalty if |diff| > 50 |
| Distance (modified by MapEffect short[4]) | `DAT_00a01ac4` | 0–100 (100=at door) |
| Queue closeness (`StallEntity_GetQueueCount` vs capacity×4) | `DAT_00a01ac8` | 0–100 (100=empty) |
| Illness match (peep illness vs stall remedy flag) | `DAT_00a01adc` | 0 or from table |
| Toilet match (peep toilet need vs stall toilet flag) | `DAT_00a01ad8` | 0 or from table |
| Hunger match (peep hunger vs stall `HungerEffect`) | `DAT_00a01ad4` | lookup table score |
| Thirst match (peep thirst vs stall `ThirstEffect`) | `DAT_00a01ad0` | lookup table score |

Weather multipliers (`WeatherSystem` entity `+0x70` weather type → `SAM_config` field):
- Type 1 (sunny): `+0xfc`, type 2 (cloudy): `+0xf4`, type 3 (storm): `+0xf8`, type 4 (rain): `+0xf0`

Scoring-mode multipliers from person `+0x2a4` (0/1/2) → `SAM_config + 0x110/114/118`.

The need-effect table at `DAT_0093e5e8` is 11×11 bytes, indexed by
`effect/10 * 11 + need/10`. The toilet/illness curve at `DAT_0093e664` is 21 bytes,
indexed by `(need+4)/5`. Both byte arrays are copied verbatim into
`OpenTP.Simulation.Visitors.PersonCosScore`.

---

## Entity Type Codes (byte at `+0x02`)

All entity types (visitors, staff, rides, advisor) share the same entity base structure and are dispatched by `Person_TypeDispatch` (`006375e0`) on the type byte at `+0x02`.

| Type | Name | Tick functions |
|------|------|----------------|
| `1` | Adult visitor (Person) | `Person_CellEffectTick` + `Person_StateMachineTick` |
| `3` | Ride / stall object | `StallEntity_MaintenanceTick` + `RideEntity_SimTick` |
| `4` | Mechanic | `FUN_00628050` + `FUN_005da280` |
| `5` | Handyman | `FUN_005d5000` + `FUN_005d5710` |
| `6` | Entertainer | `FUN_005d1960` + `FUN_005d1e20` |
| `7` | Security Guard | `FUN_005d3b40` + `FUN_005d3c60` |
| `8` | Researcher | `FUN_00628050` + `FUN_0061b620` |
| `0xb` | Advisor | `FUN_00718190` |
| `0xc` | **TagSystem entity** — timed park messages/notifications | `TagSystem_Tick` |
| `0xe` | **Research Lab entity** — 2-zone building; researchers (state 0x18) contribute productivity → ride unlock | `ResearchLab_Tick` — runs every 6 ticks; aggregates researcher efficiency; calls `ResearchProject_ApplyProgress` |
| `0xf` | **Weather System entity** | `WeatherSystem_Tick` |
| `0x12` | Online player A | (online-gated) |
| `0x13` | Online player B | (online-gated) |
| `0x14` | Gardener | `FUN_005d2820` + `FUN_005d2a60` |
| `0x15` | Online player C | (online-gated) |
| `0x16` | Special ride auto-trigger (global tick, no entity ptr) | `SpecialRide_AutoTrigger` |

---

## Entity Table (`DAT_00aa18b0`)

5 DWORDs per slot. This is an **index table** mapping tile-occupancy slots to entity (Person/staff/ride) pointers.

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
| +0x00 | DWORD | **Staff type** (0=Handyman, 1=Mechanic, 2=Entertainer, 3=Guard, 4=Researcher, 5=Gardener) |
| +0x08 | DWORD | **Monthly wage** from `Staff_ComputeMonthlyWage`, then modified by agency `InitialWageModifier` |
| +0x0c | DWORD | **Agency tier index** (random pick among agencies unlocked by promotion level) |
| +0x10 | BYTE  | **Sprite variant** (from `Staff_PickSpriteVariant(sprite_id)`) |
| +0x11 | BYTE  | **Init flag** (set to 1 by `Staff_InitSlot`) |
| +0x18 | DWORD | **Candidate timeout**: `ParkMap_NextRandom() % (StaffTimeoutTime >> 1) + StaffTimeoutTime` |
| +0x1c | DWORD | **Experience**: average ± `AvgWageDifference/2`, agency modifier, capped at `MaxExperience` |

### Sprite IDs per staff type

| Type | Name | Sprite ID |
|------|------|-----------|
| 0 | Handyman | 9 |
| 1 | Mechanic | 10 |
| 2 | Entertainer | 8 |
| 3 | Guard | 11 |
| 4 | Researcher | 12 |
| 5 | Gardener | 18 |

### Candidate and wage globals

| Global | Role |
|--------|------|
| `DAT_00a021a4` | Handyman average experience (also reused for Gardener) |
| `DAT_00a021a8` | Mechanic average experience |
| `DAT_00a021ac` | Entertainer average experience |
| `DAT_00a021b0` | Guard average experience |
| `DAT_00a021b4` | Researcher average experience |
| `DAT_00a0222c` | `StaffPoolInfo.AvgWageDifference`; full random experience range |
| `DAT_00a02260` | `AllStaffConstants.MaxExperience` |
| `DAT_00a02224` | `StaffPoolInfo.StaffTimeoutTime` |
| `DAT_00a02420 + tier×0x24` | agency `InitialWageModifier` |
| `DAT_00a02424 + tier×0x24` | agency `InitialExperienceModifier` |
| `DAT_00a02308/233c/22f4/231c/2330/22e0` | per-role `MaxWage`: Handyman/Mechanic/Entertainer/Guard/Researcher/Gardener |

`Staff_ComputeMonthlyWage` (`0062cd30`) scales the role's `MaxWage` by
`experience / MaxExperience` using 14-bit fixed-point integer arithmetic, rounds down
to a multiple of 20, and enforces a minimum of 10.

When a candidate becomes an active staff object, `Staff_ConstructFromCandidate`
(`00626190`) stores that monthly wage at active-staff `+0x214` and experience at
`+0x210`. `Staff_InitSharedState` (`00626390`) subscribes the employee to monthly
message `0x0c`. The common receiver `Staff_ReceiveBaseMessage` (`006265c0`) debits
`+0x214` once per month, updates the wrapping staff-wage statistic at ParkMap
statistics `+0x1fa58`, then calls `Staff_ApplyMonthlySalaryEffects` (`0062cda0`).
The six specialized staff receivers all fall through to this common receiver.

The separate staff-event manager handles monthly strike cadence. Its six records use
the order Mechanic, Handyman, Guard, Entertainer, Researcher, Gardener, which maps back
to candidate/staff type IDs `1, 0, 3, 2, 4, 5`. `StaffStrike_ProcessMonthly`
(`00632c20`) skips empty categories and duplicate ParkMap turns, stores the current
turn, then either enters the full strike transition function `006330b0` or ends an
active strike. This outer loop is ported in `StaffStrikeMonthlyCore`; the transition
function remains disconnected pending its complete time/morale/RNG reconstruction.

`Staff_InitSlot` does not use one RNG stream. Agency selection alone calls Microsoft
CRT `_rand`. Sprite selection, experience, name selection, and timeout call
`ParkMap_NextRandom` (`006493e0`), whose seed at `ParkMap+0x1eab3c` is serialized as
`mRandomSeed`. The function stores the LCG result after a 13-bit rotate-right, then
returns its absolute signed value without storing that absolute value back. Name
generation (`Staff_GenerateUniqueName`, `006300f0`) consumes one ParkMap value and
retries up to 15 times while the chosen name is already in use, so the timeout draw has a
variable position in the stream. `OpenTP.Simulation` therefore ports the two RNG
algorithms and the candidate arithmetic, but leaves the runtime staff pool disabled
until this shared call sequence and the dynamically loaded sprite counts are ported.

---

## AI / Pathfinding Init

`FUN_00693270` (`006b1ea0` = `Math_InitSineTable` already named) initialises the peep AI system:
- Builds 0x180-entry sine table at `DAT_00b89a78` (angle → signed integer sine × 1024)
- Allocates 6 GlobalAlloc buffers for physics/path data
- Initialises free-list for collider node pool (`DAT_00b8a2a8`, 0x5000 bytes, stride 0x14, nodes linked via `+0x10`)

`FUN_0063eaa0` — Steering-behavior registry: resolves "avoid_walls" (weight 0xe666),
"follow_path" (weight 0x8000), "separation" (weight 0x1999) from a named behavior table
(`PTR_DAT_009d4ef8`). Writes behavior + weight pairs to a stack at `DAT_00aa0b88`–`0b90`.
