---
title: Peep & PeepGroup Simulation
summary: Struct layout, memory layout, and tick functions for peeps (visitors) and their group movement AI.
kind: reference
status: active
audience: both
last_verified: 2026-12-14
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

The park visitor of the shipped game (type 1 person, state at +0x2c0), with its walk pace,
thoughts, voices and card, is covered in
[subsystem-visitor-arrival.md](subsystem-visitor-arrival.md).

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
| `00649450` | `Person_SimulationTick` | confirmed | Guarded eight-step callback; increments ParkTurn, then gates entity dispatch and calendar path |
| `006101e0` | `Person_COS_Score` | confirmed | Cost-of-Selection: weighted score for ride/stall candidate selection |
| `00612740` | `Person_ApplyStallResult` | confirmed | Apply stall exit effects to peep stats: happiness, toilet need, food/drink, prize tiers |


### State-entry RNG frontier (2026-12-14, static REA)

The caller query for `Person_SetState` (`0x0061a540`) alone is empty, but
its wrapper `0x004096e2` has 46 distinct caller functions and 92 reference
sites in the retained Ghidra project. This is not an absent-call result.
`Person_StateMachineTick` (`0x00619ff0`) calls that wrapper with immediate
states `0x12`, `1`, `2`, `7`, `0xe`, `0x14`, and `6`; its own direct calls
never pass state `3`. Its state-2 arm instead calls `0x0040c4d2 → 0x00615a80`,
and state-3 calls `0x00404cdc → 0x00615b40`. Both targets occur in the wrapper
caller set. The retained `0x00615a80` dossier now establishes the conditional
state-2 → state-3 edge: after `0060b3f0`, `0060b460()==0` permits a
`0064fa30()` check; nonzero requests state 3, zero requests state 4.
The two gates are now distinguished by complete REA bodies (2026-12-14 03:33).
`0064fa30` is only `MOV EAX,[ECX+0x1eab44]; RET`, with no writes or calls;
`00615adf..00615ae5` supplies ECX from `[00ade6b0]`. The raw field's
meaning and writers remain unknown. In contrast, `0060b460` is not a pure
accessor: it calls `0063ef10`, `0063dd20`, then `0063ef10` on `person+0xec`,
passes shifted coordinates to `00637b70`, and clears `person+0x1b0` before
checking `person+0x1a4`. Nonzero returns 2. Otherwise `0063e8d0` on
`person+0xec` returning `0x10000` selects the only return-0 arm, which first
stores `0091e074(...) & 0xffff` to `person+0x2c`. The other arm also writes
`+0x2c`, chooses descriptor checks and a conditional `005d0f90` write on
`person+0x14`, computes a squared-distance/FSQRT-derived float, calls
`005d10f0` on that subobject, and returns 1. No direct RNG call appears in
this body; nested callees remain unqualified. Thus state 3 requires the
return-0 arm's effects followed by a nonzero raw map field, not two passive
boolean reads. No gameplay meaning is assigned to these values.
Evidence: `ev_52bc5a54f6a16f08dd73c74852b7794512a8f5ed830ab0760d1321bfa874fc62`
and `ev_fd4d9df9dffdb995d08fd7af0285ec1723ce6966cf7c302ab35ebba3cfcc7a54`,
exported/read back in Hermes
`scratch/simulation-spine-state23-gates-20261214-0333/evidence.json`.

The next nested boundary is retained (2026-12-14 04:06): with `s=person+0xec`,
`0063e8d0` returns `0x10000` immediately when byte `s+0x60==1`.
Otherwise it calls `00404610 → 0063a690` using `s+0x64+8*[s+0x5c]`
and `s+8`, takes signed conditional negations of the returned pair, and
forms a wrapped sum `N=[s+0xa8]-(min(a,b)>>1)+[s+0xa4]+a+b`.
If `[s+0xa0]==0` it returns `0x10000`; otherwise the original
`0063e951..0063e967` sequence forms signed `N<<16` in EDX:EAX,
performs signed IDIV by `[s+0xa0]`, and subtracts the quotient from
`0x10000`. Thus the caller's equality is not proof of a single boolean
flag: a zero quotient also produces it. No clamping or division-fault
handling is present in this body; raw field meanings remain unknown.

`0063dd20` is a larger mutator, not a pure prerequisite check: it walks
8-byte entries between `00aa0b88` and `00aa0b8c`, invokes an indirect
object callback per entry, aggregates a pair through nested helpers,
writes `s+0x10/+0x14`, and conditionally updates `s+8/+0xc` or shifts/sets
`s+0xb0`. After further helpers it calls `0063e8d0` itself, shifts
`s+0xb0` again, sets its low bit when the signed result is no greater
than the previous `s+0xac`, then stores that result at `s+0xac`.
Neither retained body directly calls ParkMap RNG; callback targets and
nested helpers prevent a claim of zero transitive draws. Static evidence
only; no runtime behavior or port is added. Next bounded question:
qualify the pair subtraction and callback boundary before assigning semantics
to the gate (continued below).
Evidence: `ev_ad8501c0167c3727dbfc233d92220f576a142315a48429407d4632005b38f5de`
and `ev_39e3b156b8b7b8652768f5cba66aa87003853fd7de4d53c2f4329c27144f42f8`,
exported/read back in Hermes
`scratch/simulation-spine-state23-nested-20261214-0406/evidence.json`.



The 04:39 continuation qualifies two nested boundaries. `0063a690` subtracts
an input pair from the pair addressed by ECX, writes two wrapped DWORD results
to the output pointer, and returns that pointer in EAX (original instructions;
the decompiler labels the return void). Thus the `0063e8d0` pair is the
selected `s+0x64+8*[s+0x5c]` pair minus `s+8/+0xc`, not an opaque accessor.
`0063f5d0` decodes each input's low 16 bits by subtracting one, extracting
low seven bits and logical-shifting right seven. It rejects non-neighbor
pairs, may set `00aa0f44=1`, and tests cardinal/diagonal cases through
`005d7b60` with direction selectors 0..3 and the third argument forwarded.
Diagonal cases can accept either of two ordered two-edge routes. This is
static evidence of a pair-transition predicate, not yet proof of the fields'
player-visible meaning. Neither body directly calls RNG; transitive effects
are not yet qualified.
Evidence: `ev_97e59cdd3e23d7edb798ef8ff81997124ed4587e406999904de69db6f5f96b9b`
and `ev_bd8b345a8840d7b1446efcf3a443259072896b095b275b58b6320b8e402676c5`,
exported/read back in Hermes
`scratch/simulation-spine-state23-pair-20261214-0439/evidence.json`.

`005d7b60` is now retained: its first two arguments are read as bytes,
the third low byte selects direction, and the fourth DWORD is a mode tested
against 1/2/3. Boundary pairs (x=0,dir=3), (y=0,dir=0),
(x=127,dir=1), (y=127,dir=2) return 1, which makes the outer
`0063f5d0` reject that edge. The original instructions at `005d7be1..005d7c07`
build two record pointers from `*DAT_00aa131c + 0x418 + 0x48*ushortIndex`:
EDI is the source and ESI the neighbor. Preserve these receivers: the
pseudocode drops ECX and misleadingly shows repeated identical getter calls.
For example `005d7c29..005d7c3d` tests `0067f6b0` on EDI then ESI,
not twice on one record. Mode 2 can traverse entity links and call
`004666e0` for type 3; another branch calls `005c17b0` then `006855e0`.
No direct RNG call appears, but transitive effects and callback argument
packing remain unresolved. The next two complete leaf dossiers establish
`0067f6b0` as exactly `DWORD[ECX+8]==4`, returning EAX 0/1, and
`005c17b0` as `DWORD[00ade6b4]+0x11ffd8+0x28*WORD[ECX]`.
Neither leaf calls another function or consumes RNG; the latter only writes
its temporary stack cell, not a persistent object. Their incoming thunks are
`00403143` and `00401839`, respectively. At `005d7e10..005d7e40`,
ECX is the neighbor ESI for the lookup; the caller reads WORD[result+0x10]
(or WORD[ESI] on the other branch), zero-extends that index, then sets ECX
to `DWORD[DWORD[00aa131c]]+0x120438+0x28*index` for
`00401190 -> 006855e0`. Thus the pointer returned by `005c17b0` is
not itself the next service receiver. Its field semantics remain unnamed.

The outer state-2 caller is now connected statically: `FUN_00615a80` calls
`FUN_0060b460` through the verified `0040989a → 0060b440 → 004069f6`
JMP veneers. `0060b460` reaches `0063dd20` through `00402eaa → 0063eef0 →
00401e1f`; `0063dd20`'s indirect call through file-backed slot `009d524c`
selects `00405efc → 0063f5d0`, which calls `005d7b60` through `0040a358`.
The original `Game.exe` bytes verify all 83 direct calls to `0040a358` from
eight functions, plus seven wrapper-entry JMPs and 25 incoming wrapper
transfers. One verified outer site at `006a5313` connects `GameLoop_Update`
through `0040943a → 00467930` to `0040a358 → 005d7b60`. The state-2 helper
consumes `0060b460`'s return and can request state 3 or 4 on its zero-return
branch. The return from the neighbor-pair predicate is also consumed inside
`0063dd20`: its indirect call at `0063de9b` is followed by `TEST EAX,EAX` at
`0063dea4`; zero sets bit 0 of receiver DWORD `+0xb0`, while nonzero copies two
computed values to receiver `+0x08/+0x0c`. Those are raw field effects only;
the fields remain unnamed. This is a conditionally reachable native chain,
not a runtime trace. See the static byte-check and evidence ledger in
`subsystem-simulation.md`; no Person movement port or Godot activation exists.
Leaf Evidence: `ev_ee5c07e45b2991ab0921f674e59143f1c155a8756d0720e67651ee6959c7d528`
and `ev_f4ac8b801b3c2e8941b9c6d511092d4039084c3c775b6061e52818f0aab960e1`,
exported/read back in `scratch/simulation-spine-edge-leaves-20261214-0544/evidence.json`.
`006855e0` is now qualified from its complete instructions: EAX is 1 iff
`BYTE[ECX+0xe] & 0x0f` is nonzero, otherwise 0. It neither writes memory
nor calls another function, hence consumes no RNG. `004666e0` instead reads
`DWORD[00a327a4+4*argument]`, calls `004080a8 -> 0049a3d0` with that value,
`0x1000`, and `1`, then normalizes the full EAX result to 0/1. Its incoming
wrapper is `0040a2d6`; empty direct caller arrays do not establish absence.
The nested callee is now qualified below; field semantics remain unresolved.
Evidence: `ev_17605ab36d5507ae378594ef0358e910531f146a16dfae397d079c2218b73f9c`
and `ev_3d02f77039a9249457f3ce7017d82b9bd58e81bcf47aac114faea8f224630f46`,
exported/read back in Hermes
`scratch/simulation-spine-edge-next-20261214-0616/evidence.json`.
`0049a3d0` follows `p -> DWORD[p+8] -> DWORD[that+4]`, reads
an unsigned WORD count at the resulting base+0x48 and a record pointer at
base+0x7c, then scans records of stride 0x14. It returns the first zero-based
index with record DWORD+4 equal to argument 3 and record DWORD+0 intersecting
the mask; no match returns `0xffffffff`. A mask disjoint from `0x03da1f83`
is replaced by `0x03da1f82`; the caller's `0x1000` is retained. There are no
nested calls or persistent writes, hence no RNG draw in this callee.
Importantly, `004666fb..004666ff` uses NEG/SBB/NEG: the wrapper returns
**0 for matching index 0, but 1 for both a later match and no match**.
Do not reinterpret it as a conventional found/not-found predicate.
Complete parent Evidence `ev_ef707e5e0ed525e2498b8c422991d7706683580f4c0362fe9cbf5eb7c5b3513f`
was exported/read back in `scratch/simulation-spine-edge-callee-20261214-0649/evidence.json`.
The prior tracker ID was not found in the searched retained scratch/repository
bundles, so this is a recovered dossier for an already counted address.
The mode-2 callsite index is now qualified: after neighbor gates, `005d7cad`
reads source-record WORD+0x10, selects `DWORD[00aa131c]+0x418+0x48*index`,
and reads its WORD+0x28 list head. `005d7ce2..005d7d0b` resolves each nonzero
link via `DWORD[00aa18b0+0x14*link]`, checks entity BYTE+2 for type 3,
and otherwise follows entity WORD+0x0a. The first type-3 entity supplies its
full DWORD+0x28 at `005d7d81`, pushed at `005d7d84` and passed through
`005d7d85 -> 0040a2d6 -> 004666e0`. This is not the list link or tile index.
`005d7d8d..005d7d96` inverts the normalized result: this branch returns 1
only for scan index 0, and 0 for later matches or no match. It returns at the
first type-3 entity; it does not aggregate all entities. Static evidence only.
Retained parent `simulation-spine-edge-20261214-0512/evidence.json` plus
original PE instructions corroborate the traversal; fresh REA instruction
Evidence is exported/read back in Hermes
`scratch/simulation-spine-edge-index-20261214-0722-r2/evidence.json`.
The mode-2 neighbor gates are now qualified: `005d7c92 -> 0040c086 ->
0067f720` rejects immediately when receiver BYTE+0xf bit 2 is set and
receiver DWORD+0x24 is zero. Otherwise `005d7ca4 -> 0040cc1b -> 0067f600`
permits the linked-entity traversal only when receiver DWORD+8 equals 9;
a false result skips to `005d7d0d`, not an immediate rejection. Both calls
use the same ESI receiver. Both leaves are call-free, read-only, return
normalized 0/1 and consume no RNG. Raw fields are not assigned new gameplay
semantics. Complete parents `ev_c4834b831c8c5c13d9ff8fc568fef3511740b19cc2142a3c9e82a09a57b0308e`
and `ev_f8bf481e3fc33cac9822db4fbaaec36a55dc57d5660e488f01732c0ce7eae557`
were exported/read back in Hermes
`scratch/simulation-spine-neighbor-gates-20261214-0755/evidence.json`.
The retained caller assembly establishes branch order; original PE JMP bytes
corroborate both wrapper edges. Static proof only. The `005d7d0d` fall-through
gates are now characterized at the raw-field/control-flow level (details in
`subsystem-simulation.md`); their gameplay meaning and other branches remain
unresolved. Indirect callback argument packing and whole-tick RNG interleaving
remain unresolved.
Evidence: `ev_50d2eae3d55d35baf86fd55baa3b7011e9503084accec0f0c4c8fb77fcead33a`,
exported/read back in Hermes
`scratch/simulation-spine-edge-20261214-0512/evidence.json`.


In `0x00615b40`, when `0064fa30()==0 && 0064fa50()==1`, a zero
DWORD `+0x22c` leads to clearing `+0x228` and requesting state 2.
With nonzero `+0x22c`, the cell-value equality branch takes a direct
`ParkMap_NextRandom` draw, passes `draw & 1` to `005d7a70`, then requests state 5 after `0060b7f0`.
On the other outer branch, nonzero `+0x228` is decremented; zero invokes
`00615d50` (conditionally twice), requests state `0x16`, and clears `+0x1e0`.
This is a static conditional path, not observed gameplay reachability.

Full dossiers: `ev_73b246dcdd47feebd257cb03d096a9084196d16e7de45fe1f41759d0797250ba`
and `ev_eb180b1b21542ab15cb031adc2a58d2a0f5345e181f6717c0ad307334f26afe1`,
exported/read back in `scratch/simulation-spine-person-state23-20261214-0227/evidence.json`
under the Hermes cache.

The setter writes `+0x2c0` first. Its state-3 entry calls `0x00406a37` on
`person+0x14` before `0x0061a5e2` calls RNG thunk `0x0040a92f`, then performs
unsigned remainder by `0x96` and writes remainder plus `200` to `+0x228` at
`0x0061a5f7`. The preceding helper is now resolved: `00406a37` is a
tail JMP to `005d0f90`, whose complete body is `MOV EAX,[ESP+4];
MOV [ECX+0xc],EAX; RET 4`. The caller pushes 3 and sets ECX to
`person+0x14` at `0061a5d2..0061a5d7`, so this writes DWORD
`person+0x20=3` without any nested call or RNG draw. Thus this state-3
setter arm contains exactly one RNG call; this does not establish the
whole tick's draw count or assign gameplay meaning to `+0x20`.
Full helper evidence: `ev_49a9daebf3e4fc752d75539a20fde8708be3329d4acc432acd82686bb7a791ff`,
exported/read back in Hermes `scratch/simulation-spine-state3-helper-target-20261214-0300/evidence.json`;
wrapper evidence is in `scratch/simulation-spine-state3-helper-20261214-0300/evidence.json`.

Evidence: setter `ev_43f4b338142eb9d93eadd4742cfcfa606ae00b91378c6b32a703470494bc01f8`;
tick `ev_fe6b9390d3fe04315586f2e0e4ce796b78d45e93947d7dea860b59d938e3209a`;
wrapper callers `ev_9c15b51e768e235403021c4c37ec930eb636ef829b0e7a0362233977d69f55ac`;
wrapper xrefs `ev_158bf348f5ab23e34f21fd6fd25e1de3281c9509f88f58a6ce995bc6ab0b918f`.
Fresh wrapper Evidence was exported and read back at
`/home/bazzite/.hermes/cache/scratch/simulation-spine-person-setstate-wrapper-20261214-r1/evidence.json`.
No runtime code, connection or parity claim is added.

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

The documented RNG consumers in these type branches use the shared ParkMap
`ParkMap_NextRandom` state at `ParkMap+0x1eab3c` (`mRandomSeed`). They are
conditional on handler state, not a fixed draw count per `Person_SimulationTick`.
Direct callsites and the outer simulation/calendar gates are documented in
[subsystem-simulation.md](subsystem-simulation.md); complete nested RNG
interleaving remains unresolved.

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
`ParkMap_NextRandom` (`006493e0`), whose state is `ParkMap+0x1eab3c`. The map
initializer stores the result of `00872826` directly into this cell at `00648166`;
that helper depends on local/system time and timezone data, so the seed is not a
fixed constant. The cell is selected through the current map pointer `[00aa1484]`.
The native map archive writes this cell as the four-byte `mRandomSeed` field in
save-side `FUN_0064a230` (`0064a769`–`0064a793`) and reads it back in load-side
`FUN_0064bc00` (`0064c0f2`–`0064c11d`). This is separate from the adjacent
`ParkMap+0x1eab40` field archived as `mGameTick`. The function stores the LCG
result after a 13-bit rotate-right, then
returns its absolute signed value without storing that absolute value back. Name
generation (`Staff_GenerateUniqueName`, `006300f0`) consumes one ParkMap value and
retries up to 15 times while the chosen name is already in use, so the timeout draw has a
variable position in the stream. `StaffCandidatePool` reproduces this call order; the
runtime seeds it from the clock, as the original does.

### Hiring pool

Loading a park reaches `005d65a0`, which calls `Staff_GenerateOpeningPool`
(`00631f30`). `00631b40` then maintains the 32 records (0x20 bytes each):

- A record older than four times its `+0x18` timeout in turns is dropped, unless it is
  attached to the cursor (`+0x12`) or highlighted on the hiring screen.
- More than `TimeBetweenStaffUpdates * 4` turns after the last refill, up to
  `min(MaximumNewPerUpdate, free records)` candidates are added. A role whose employees
  reached its `MaxInPark` is blocked (`00631490`). Roles are drawn with a ParkMap
  random value weighted by `MaxInPool - candidates of the role`, over the order
  Handyman, Mechanic, Entertainer, Guard, Researcher, Gardener.
- Minimums follow (`00631690`), in the order Mechanic, Handyman, Gardener, Entertainer,
  Guard, Researcher: candidates are added while employees plus candidates stay below
  `MinInPool`.
- The gardener reuses the handyman's experience average, maximum and minimum pool
  values. `00631410` has no reference in the executable.

`StaffPoolInfo` globals are contiguous in SAM order: average experience at `00a021a4`,
opening counts at `00a021b8`, maximum in pool at `00a021cc`, minimum in pool at
`00a021e4`, maximum in park at `00a021fc`, then `TimeBetweenStaffUpdates`
(`00a0221c`), `MaximumNewPerUpdate` (`00a02220`) and `StaffTimeoutTime` (`00a02224`).

### Hire Staff screen and placement

- `00540940` / `00540180` fill one row per candidate of the tab: name, experience bar,
  wage (slot `+0x08`) and agency name (UITEXT table `009d2cd8`). The bar takes
  `experience / MaxExperience * 100` (`00630220`, float `0093ac24`) scaled to 1024.
- The researcher tab lists nothing without a research room (object flag `0x200`,
  `UsageInfo.ThinkingSpace`, set in `005db1b0`).
- On the panel (`0053f3b0`), event `0x401` highlights a row and shows its sprite
  (`00540c60`); event `0x400` hires.
- `Staff_SelectHiringCandidate` (`00630d10`) holds the record and attaches a placement
  to the cursor. No withdrawal happens: hiring costs nothing.
- The placement handler `004d4eb0` accepts tile types 0, 1 (path), 3 and 9 (queue),
  refuses flag `0x40` and track nodes, and also accepts some buildings (type 4 of an
  object category).
- `Staff_ClearCandidateSelection` (`006319e0`) removes the record once the employee is
  placed; a cancelled placement keeps it.

Runtime status: pool, screen and placement on empty or path tiles are connected.
Buildings as targets, the strike column, employee movement and animation and
firing are not. Wages are debited each month. The screen layout is the runtime's own; the native widget file is not
read. `Spr_*` sheets are absent for entertainers in jungle, so none can be placed there.

---

## AI / Pathfinding Init

`FUN_00693270` (`006b1ea0` = `Math_InitSineTable` already named) initialises the peep AI system:
- Builds 0x180-entry sine table at `DAT_00b89a78` (angle → signed integer sine × 1024)
- Allocates 6 GlobalAlloc buffers for physics/path data
- Initialises free-list for collider node pool (`DAT_00b8a2a8`, 0x5000 bytes, stride 0x14, nodes linked via `+0x10`)

`FUN_0063eaa0` — Steering-behavior registry: resolves "avoid_walls" (weight 0xe666),
"follow_path" (weight 0x8000), "separation" (weight 0x1999) from a named behavior table
(`PTR_DAT_009d4ef8`). Writes behavior + weight pairs to a stack at `DAT_00aa0b88`–`0b90`.
