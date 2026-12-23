---
title: TOUR Flight Simulation and Separate Lobby Visuals
summary: TOUR attraction simulation (0x122c bytes, 20 slots) and distinct ISLAND/FLYINGMESH lobby visuals; historical analyst names do not establish floating gameplay islands.
kind: reference
status: active
audience: both
last_verified: 2026-11-07
source_paths:
  - OGData/Game.exe
related:
  - index.md
  - subsystem-peep.md
  - subsystem-parkmap.md
  - subsystem-ride.md
---

# Flying Rides System

## Overview

This page historically grouped two **separate systems** under analyst-assigned names.
Shipped scripts and executable localization now identify TOUR as the attraction-flight
simulation for **High Flyer (1170), Pelican Airways (2170), and Flight Of The Phoenix (3170)**.
The ISLAND/FLYINGMESH parser instead belongs to lobby visuals. Neither the shared names nor
nearby analysis notes prove floating gameplay islands. See [identity and evidence](flyingride-identity.md).

1. **Island simulation struct** (0x122c bytes) — runtime peep-movement data; allocated by
   `IslandSim_Create` and stored as a pointer in a 99-slot array at `DAT_00b8ec28`. Contains
   a header (navigation/state) and 20 peep sub-slots (0xe4 bytes each, stride from island+0x5c),
   each holding target/current/velocity position + heading + animation state for one peep-group slot.

2. **Lobby ISLAND visual entity** (0x74 bytes) — text-script-driven visual parameters; allocated via
   `operator_new(0x74)` per `ISLAND` keyword and constructed by `Island_Construct`. Holds sky
   color, lightning/rain effect handles, and lobby-mesh positioning parameters.

**Flying mesh** objects (0x5c bytes) represent lobby-scene meshes such as butterflies and bats,
registered in the mesh manager at `DAT_00c07da0`. TOUR's supplemental ride vehicles instead
come from SAM `SupplementalMeshes[0]` through config `+0x610` and `004c3710`.

Lobby visual configuration comes from text records in `lobby.wad`, parsed by `FlyingRide_ParseScript`, which
dispatches on five keyword commands: `ISLAND`, `FLYINGMESH`, `LIGHTNING`, `RAINY`, and
`SKYCOLOUR`.

---

## Globals

| Global | Role |
|--------|------|
| `DAT_00b8ec18` | Active island simulation slot count |
| `DAT_00b8ec24` | Array header DWORD (index 0; unused slot) |
| `DAT_00b8ec28` | Island sim struct pointer array base (indices 1–99; each → 0x122c-byte simulation struct) |
| `DAT_00b8ebf4` | Sine table (lazy-init; 0x4000 bytes = 4096 int entries; also shared with kart system) |
| `DAT_00b8ec04/0c/14/20` | Per-frame velocity X/Z, heading, velocity Z output globals from `FlyingRide_PeepGroupInterp` |
| `DAT_00b8ebec/ebf0` | Per-frame interpolated heading Z/Y output globals |
| `DAT_00c064ec` | Island instance registry (inner ptr at `+0x10`; position arrays at `+0x1c+i*4` / `+0x44+i*4`) |
| `DAT_00c07a20` | Sky configuration object (`+0x28/0x2c/0x30` = sky params set by `FlyingRides_LevelInit`) |
| `DAT_00c07da0` | Flying mesh manager (vtable dispatch at `+0x18` used to register meshes) |
| `DAT_00c07a1c` | Flying rides system object (vtable dispatch at `+0x18` used to register island entities) |

---

## Island Simulation Struct (0x122c bytes)

Allocated by `IslandSim_Create` (`006b1f40`) via `FUN_007cbb70(0x122c)`. Stored as a pointer in
`DAT_00b8ec28` (index 1…99). This struct drives all peep-group movement on the island.

### Header (island+0x00 to +0x5f)

| DWORD | Byte offset | Type | Role |
|-------|-------------|------|------|
| `[0x00]` | +0x00 | DWORD | Active flag (1 = slot in use) |
| `[0x01]` | +0x04 | DWORD | Flag (1) |
| `[0x03]` | +0x0c | DWORD | Live owned-entry count: incremented by allocator `006b2080`, decremented by cleanup `006b5000`; gates allocation against `+0x00` |
| `[0x04]` | +0x10 | DWORD | Per-entry speed/timing parameter (default 300); TOUR setter applies signed division by 64 truncated toward zero and upper-clamps all 20 subslot `+0x84` fields |
| `[0x05]` | +0x14 | DWORD | Initial destination X |
| `[0x06]` | +0x18 | DWORD | Initial destination Y/height |
| `[0x07]` | +0x1c | DWORD | Initial destination Z |
| `[0x08]` | +0x20 | DWORD | Bounding radius (0x400 = 1024) |
| `[0x09]` | +0x24 | DWORD | Bounding radius 2 (0x400) |
| `[0x0a]` | +0x28 | DWORD | Walk speed 2 (300) |
| `[0x0b]` | +0x2c | DWORD | Flag (1) |
| `[0x0c]` | +0x30 | DWORD | Initial max-speed: 5000 if variant/type `+0x4c` is 0, otherwise 2500 |
| `[0x0d]` | +0x34 | DWORD | TOUR mode (default 1; setter dispatches four modes 1–4) |
| `[0x0e]` | +0x38 | DWORD | Flag (1) |
| `[0x10]` | +0x40 | DWORD | Initial heading angle (0x400 − param6) |
| `[0x13]` | +0x4c | DWORD | Creation-time TOUR variant/type argument (0 → initial max speed 5000; nonzero → 2500) |
| `[0x14]` | +0x50 | DWORD | Step timer (5) |
| `[0x15]` | +0x54 | DWORD | Init param |
| `[0x16]` | +0x58 | USHORT | Entity slot index (used in entity table lookup) |

### Peep Sub-slot Array (20 × 0xe4 bytes starting at island+0x5c)

Each sub-slot holds flight state and sprite/sound handles for one peep-group slot. The original
pointer arithmetic starts slot 0 at `island+0x5c`; `island+0x60` is its current X coordinate.
The prior offset map used `+0x60` as the slot base, shifting all logical offsets by four bytes.

| Sub-slot offset | Byte in island (slot 0) | Type | Role |
|----------------|------------------------|------|------|
| +0x00 | +0x5c | DWORD | Parent IslandSim table index/back-reference; assigned by allocator (not a peep/group ID) |
| +0x04/+0x08/+0x0c | +0x60/+0x64/+0x68 | DWORD ×3 | Current world X/Y/Z used by the flight steering code |
| +0x10 | +0x6c | DWORD | Current heading used for sine-table movement |
| +0x1c..+0x30 | +0x78..+0x8c | DWORD ×6 | Per-tick snapshots of current movement fields, taken before state processing |
| +0x4c/+0x50/+0x54 | +0xa8/+0xac/+0xb0 | DWORD ×3 | Navigation target X/Y/Z |
| +0x58/+0x5c/+0x60 | +0xb4/+0xb8/+0xbc | DWORD ×3 | Committed navigation waypoint X/Y/Z |
| +0x64 | +0xc0 | DWORD | Zero-initialized; semantics unrecovered |
| +0x68/+0x70 | +0xc4/+0xcc | DWORD ×2 | Horizontal X/Z velocity, derived from heading and forward speed by `006b25f0` |
| +0x74 | +0xd0 | DWORD | Vertical correction accumulator, clamped to [-0x200,0x200] |
| +0x78 | +0xd4 | DWORD | Forward-speed accumulator |
| +0x7c | +0xd8 | DWORD | Per-slot countdown, decremented every movement tick |
| +0x80 | +0xdc | DWORD | Flight state/occupied flag (states 1–9; zero = reusable) |
| +0x84 | +0xe0 | DWORD | State-2/3 countdown: initialized 1; set from island `+0x10` on entry to state 2; decremented each movement tick |
| +0x88 | +0xe4 | DWORD | Four-way waypoint-cycle index (`(+1)&3` in `006b41f0`) |
| +0x8c | +0xe8 | signed DWORD | TOUR queue cursor / phase guard: positive pushes become negative on state-7→1; movement transitions test zero/nonzero |
| +0x90..+0xb0 | +0xec..+0x10c | DWORD[9] | Raw TOUR LIFO payload cells; read only by TOUR pop, never by movement/animation |
| +0xb4 | +0x110 | DWORD | Formation/leader-related transition flag |
| +0xb8 | +0x114 | DWORD | Animation-variant flag (selects request 5 vs 9) |
| +0xc0 | +0x11c | DWORD | Asset table slot index (refreshed by `006b6b60` via `DAT_00a327a4`) |
| +0xc4 | +0x120 | DWORD | Owned `0040a8fd` resource handle (mode helper types 0x27/0x28); released via `00401ac3`; audio semantics not established |
| +0xc8 | +0x124 | DWORD | Transition flag (0 = lerp, 1 = snap to target) |
| +0xcc/+0xd0/+0xd4 | +0x128/+0x12c/+0x130 | DWORD ×3 | Cached animation request ID, argument, and mode; maintained by `006b2470` |
| +0xd8 | +0x134 | DWORD | Current animation frame offset |
| +0xdc | +0x138 | DWORD | Total animation frames |
| +0xe0 | +0x13c | DWORD | Owned engine/render/effect handle; created/replaced during slot operation and released by `006b5000` |

Sub-slot 1 starts at `island+0x5c+0xe4 = island+0x140`; slot 19 ends at island+0x122c.

### Movement dispatcher and states (`006b25f0`)

`006b25f0` (thunk `0040223e`) iterates islands 1..99 and each 20-slot array at
`island+0x5c` (stride `0xe4`). A zero `sub+0x80` is free; nonzero states dispatch through
`006b3c24`. Before dispatch, `+0x04..+0x18` are copied to `+0x1c..+0x30`; afterward, common tail
`006b3637` performs movement, steering, avoidance, speed decay and handle update.

| State | Handler | Behavior / transition |
|-------|---------|-----------------------|
| 1 | `006b2a72` | Idle. Halves `+0x14`; stays under the state guards, otherwise RNG-rerolls `+0x7c`, sets `+0x84=island+0x10`, computes an elevated target, then enters 2. |
| 2 | `006b301f` | Ascent. On arrival clears `island+0x2c`; enters 4 if leave flag `+0xb4`, otherwise enters 3 and commits a grid waypoint. |
| 3 | `006b3142` | Loiter. On arrival/expiry calls `006b4310`; otherwise enters 4 and sets target Y `0x36b0`. |
| 4 | `006b3270` | Cruise/exit. On arrival, leave flag with zero queue cursor (`+0x8c`) enters 9; otherwise deterministic helper `006b41f0` enters 8. |
| 5 | `006b290a` | Approach variant. On arrival enters 6; leave with zero queue cursor instead returns to 4. |
| 6 | `006b3475` | Final approach. On arrival enters 7 and targets island X/Y/Z. |
| 7 | `006b356e` | Landing. On reaching island Y, snaps it, enters 1, sets `island+0x3c=1`, clears/negates transition fields. |
| 8 | `006b26ad` | Orbit/return. Updates `+0xe0`; may return to 4. Arrival runs `006b41f0`; one-shot gate `island+0x2c` then enters 5 or 6. |
| 9 | `006b2f44` | Depart/despawn. On arrival sets `+0x80=0`, calls `006b5000`, releasing `+0xc4/+0xc0/+0xe0` and decrementing island live count. |

Spawn `006b2080` performs five LCG draws in order: countdown, axis, along-border coordinate,
opposite border, animation frame offset. It normally initializes state 4, but the first live slot is
placed at island X/Y/Z and initialized as state 1. State-9 entry (`006b334a`) draws three LCG values:
axis, coordinate, opposite border; it writes state 9, target Y `0x36b0`, and `+0x7c=island+0x28*2`.
The proven RNG `0040a92f → 006493e0` is `s = ror(s*0x19660d + 0x3c6ef35f,13)` followed by absolute
value (with `INT_MIN` remaining negative).

`006b41f0` is deterministic: it snapshots target to `+0x58/+0x5c/+0x60`, sets target Y
`max(island+0x18+0x1388,0x36b0)`, increments `+0x88` modulo 4, then selects island X/Z ±`0x61a8`
(order: ++, +−, −−, −+). `FlyingRideNavigationCore.AdvanceOrbitWaypoint` now ports this
operation in the Godot-independent simulation domain, retaining signed 32-bit overflow.

`006b4310` is the state-3 waypoint planner. It first commits target `+0x4c/+0x50/+0x54` to
`+0x58/+0x5c/+0x60`, takes exactly one RNG draw modulo 4, and never writes state or island fields.
A nonzero result probes dominant-axis step `(X±20000,Z)` or `(X,Z±20000)` using `006b4df0`; when its
cost is below current Y+5000, it grid-snaps and advances the target. Result zero or an unsuitable
cost enters a four-probe loop (perpendicular/signed alternatives), increasing threshold by 5000 until
one has acceptable cost. It samples the snapped target and current-position endpoints, compares their
signed world heights, then **resamples** the higher endpoint (ties choose current), setting target Y
to `max(wrap32(height*300+5000),12000)`. Exact negative multiples snap to the preceding grid cell,
not mathematical floor-to-center. `FlyingRideNavigationCore.PlanLoiterWaypoint` ports this complete
planner with explicit RNG/clearance/terrain boundaries; 384 original-x86 helper executions verify
orbit/loiter post-images and ordered calls. See [REA navigation port](flyingride-rea-navigation.md)
for Evidence IDs, reproduction commands and the unresolved whole-game integration gap.
`006b4df0` returns
100000 outside the map's **extended** rectangle (the four terrain bounds expanded by 20000), then
returns 30000 when the candidate lies within 10000 (Euclidean distance, quantised down to 32-unit
steps) of any non-null IslandSim entry. Candidates in the 20000-unit margin but outside the strict
terrain rectangle return 0. Strictly in-bounds candidates are converted to clamped terrain-cell
coordinates and queried through `FUN_00407c66(cellX, cellZ, 0)`, a thunk to `004a8760`. That routine
returns a sampled elevation in `ST(0)`: its normal surface path samples one byte from the selected
terrain grid, scales it by `100/255` (`DAT_0093afc4`), and adds the float at
`*(*([DAT_00a327a4 + 4×index]+0x08)+0x04+0x78)+0x10+0x34`. The enclosing `+0x10` block has a
confirmed contiguous float triple at `+0x30/+0x34/+0x38`. `00797140–0079716b` resolves exactly the
same chain and stores a supplied three-float vector into those fields in order, proving that the
additive value is the triple's middle component. The copied descriptor's `+0x78` pointer is
relocated or redirected to a copied 0x58/0xa0-byte record by `004aafb0` (`004ab428–004ab47e`); the
concrete type and original source of that record remain unresolved. `006b4df0` converts the resulting
float with `0086fab0` (x87 `fistp` under round-toward-zero control), then multiplies that integer by
300. State-3's
caller sets state 4 before its exit-path call and overwrites the helper target Y with `0x36b0`.

`DAT_00a327a4_SetVector` (`00797140`, reached through the sole thunk `0040ce46`) has four proven
direct callers: `00799507`, `00799892`, `0079e255`, and `007a3f38`. The first two pass evolving
or PRNG-derived local triples; `0079e255` propagates an input object's three contiguous floats; and
the island constructor path `007a3e10–007a3f38` passes `(incoming[0], 0.0f, incoming[2])`. This
confirms the field sampled as the additive term is the second component and that construction
explicitly initializes it to zero, but does not by itself prove a semantic axis name.

`IslandSim_GetDistanceCost` takes candidate world X and Z as its two arguments. Its branch order is
therefore semantically important: proximity to an island wins over the outside-strict-bounds zero
case. The island scan reads each live simulation block's header `+0x14/+0x1c` and tests
`floor(sqrt((trunc32((x−islandX)/32))² + (trunc32((z−islandZ)/32))²)) * 32 < 10000`. Direct PE
evidence: `006b4df0–006b4f80`.

---

## RSE `TOUR` Interface

`RSE_op_TOUR` (`006a9464`, opcode 53) controls IslandSim through the RSE context. `TOUR 1,variant`
creates an IslandSim via `006b1f40` and stores its **table index** in context `+0x9c`; creation
uses context `+0xac` entity slot, `+0x08` init/ride ID, asset-derived coordinates from `+0xc8`, and
the variant (written to island `+0x4c`). `TOUR 2` calls `006b57b0` to destroy it but deliberately
does not clear the stale index.

Confirmed subcommands are: 3/4 active-subslot queue push/pop through a required RSE variable,
5 control write, 8 speed setter `006b5e60`, 9 mode setter `006b5ff0`, 10/11/15 queries,
and 12/14/16/17 control writes plus query 18; 6/7/13 take the VM error path. `TOUR 8` first
multiplies the decoded integer by 1000 with 32-bit wrapping (`006a963d–006a964c`). The speed setter
stores signed `rawSpeed/64`, **truncated toward zero**, at island `+0x10` and upper-clamps every
one of the 20 subslot `+0x84` fields using a signed comparison, without occupancy filtering.
Indices outside 1..99 and null entries are no-ops; it has no reliable status return. The isolated
port and original-instruction differential fixtures are described in
[`flyingride-rea-speed-control.md`](flyingride-rea-speed-control.md). Queue push/pop
uses slot `+0x8c` as an unchecked index/counter and island `+0x48` as an unchecked aggregate;
faithful code must not silently add bounds checks. Queue storage is `sub+0x90..+0xb0` (nine
DWORDs structurally), but push has no capacity check and can overwrite `+0xb4`; its raw values are
opaque RSE DWORDs, consumed LIFO. State-7→1 negates a positive cursor, enabling TOUR 4 pop; a
nonzero cursor blocks several movement transitions but does not itself select movement or animation.
Query 10 reads `island+0x3c`; query 11
conditionally clears that field after returning success; query 15 tests slot 0 formation/state.

`TOUR 9` stores mode 1..4 at island `+0x34`, acting chiefly on subslot 0: mode 1 restores active
control and releases its `+0xc4` resource; mode 2 replaces it with class `0x27`; modes 3/4 establish
formation, clear countdown, and replace it with class `0x28` (mode 4 additionally forces island
`+0x00=1` after its loop). See RSE context detail in `subsystem-rse.md`.

## Island Visual Entity Struct (0x74 bytes)

Allocated via `operator_new(0x74)` for each `ISLAND` keyword encounter; constructed by
`Island_Construct` (`007a3e10`). The **parent context** passed to `FlyingRide_ParseScript` holds a
pointer to the visual entity at context+0x10.

| DWORD index | Byte offset | Type | Role |
|-------------|-------------|------|------|
| `[0x00]` | +0x00 | vtable* | vtable `&PTR_LAB_00940e3c` |
| `[0x01]` | +0x04 | handle | entity handle (from `thunk_FUN_00797be0`; 0x34-byte entity descriptor) |
| `[0x02]` | +0x08 | DWORD | ? |
| `[0x03]` | +0x0c | DWORD* | engine object ptr |
| `[0x04]` | +0x10 | DWORD | init flag (0 = not yet post-inited; set to 1 by `Island_PostInitCheck`) |
| `[0x05]` | +0x14 | float | speed/scale factor (`param_6 × DAT_00940e00 × DAT_0093fe1c`) |
| `[0x06]` | +0x18 | handle | render/sprite handle (from `thunk_FUN_006572e0`) |
| `[0x07]` | +0x1c | DWORD | 0 |
| `[0x08]` | +0x20 | DWORD | 0 |
| `[0x09]` | +0x24 | DWORD | island ID / type param |
| `[0x0a]` | +0x28 | DWORD* | virtual method called (from vtable `+0x14`) |
| `[0x0b]` | +0x2c | DWORD | ? |
| `[0x0c]` | +0x30 | DWORD | arg to sprite handle lookup via `thunk_FUN_006572e0` |
| `[0x0d]` | +0x34 | DWORD | ? |
| `[0x0e]` | +0x38 | DWORD | ? |
| `[0x0f]` | +0x3c | float | visual/vector-like component 0 (registry `DAT_00c064ec+0x10+id*4+0x1c`) |
| `[0x10]` | +0x40 | float | second trailing script float from `ISLAND(...)`, copied before allocation reuses its temporary |
| `[0x11]` | +0x44 | float | visual/vector-like component 2 (registry `DAT_00c064ec+0x10+id*4+0x44`) |
| `[0x12]` | +0x48 | DWORD* | vtable method called at `+0x14` |
| `[0x13]` | +0x4c | DWORD | ? |
| `[0x14]` | +0x50 | DWORD | ? |
| `[0x15]` | +0x54 | DWORD | ? |
| `[0x16]` | +0x58 | DWORD | ? |
| `[0x17]` | +0x5c | DWORD | lightning effect handle (init: 0; set by `LIGHTNING` keyword) |
| `[0x18]` | +0x60 | DWORD | rain effect handle (init: 0; set by `RAINY` keyword) |
| `[0x19]` | +0x64 | DWORD | sky color R (init: `(rand() & 0xff) << 16`; overwritten by `SKYCOLOUR`) |
| `[0x1a]` | +0x68 | DWORD | sky color G |
| `[0x1b]` | +0x6c | DWORD | sky color B |
| `[0x1c]` | +0x70 | DWORD | ride handle param |

Sky colors are stored as 16.16 fixed-point: `value = channel_byte << 16`.

---

## Flying Mesh Object (0x5c bytes)

Allocated via `operator_new(0x5c)` for each `FLYINGMESH` keyword; constructed by
`FlyingMesh_Construct` (`007999a0`). Registered in `DAT_00c07da0` (mesh manager) on construction.

| DWORD index | Byte offset | Type | Role |
|-------------|-------------|------|------|
| `[0x00]` | +0x00 | vtable* | vtable `&PTR_LAB_00940d08` |
| `[0x01]` | +0x04 | DWORD | 0 |
| `[0x02]` | +0x08 | INT | population: `clamp((DAT_00a03aec × param_2) / 100, 1, param_2)`; `00799cd0` spawns up to it ([lobby](lobby-rendering.md)) |
| `[0x03]` | +0x0c | DWORD | 0 |
| `[0x04]` | +0x10 | DWORD* | vtable method at `+0x14` (set from param_3 object) |
| `[0x09]` | +0x24 | DWORD* | vtable method at `+0x14` (set from param_3 object) |
| `[0x0e..0x10]` | +0x38/+0x3c/+0x40 | float ×3 | Triple derived from parent Island `+0x3c/+0x40/+0x44` (middle component receives +50.0f); axis names remain unproven |
| `[0x11]` | +0x44 | DWORD | direction/velocity X |
| `[0x12]` | +0x48 | DWORD | direction/velocity Y |
| `[0x13]` | +0x4c | DWORD | direction/velocity Z |
| `[0x14]` | +0x50 | DWORD | param_5 |
| `[0x15]` | +0x54 | DWORD | param_6 |
| `[0x16]` | +0x58 | DWORD* | ptr to 0x10-byte animation sub-object (vtable `&PTR_LAB_00940d04`) |

---

## Script Keyword Summary

`FlyingRide_ParseScript` reads a script file line by line; lines starting with a recognised
keyword trigger the corresponding handler.

| Keyword | Arguments | Action |
|---------|-----------|--------|
| `ISLAND(…)` | `id, "mesh1", "mesh2", "mesh3", "anim", float1, float2` | Allocate island entity; combine registry first/third components with the second trailing script float |
| `FLYINGMESH(…)` | `"name", "anim", speed, component0, component1, component2, velX, velY, velZ, float` | Allocate flying mesh; derive a three-component field from Island entity `+0x3c/0x40/0x44` |
| `LIGHTNING(int)` | integer handle | Write to `island_entity[0x17]` (+0x5c) |
| `RAINY(int)` | integer handle | Write to `island_entity[0x18]` (+0x60) |
| `SKYCOLOUR(R, G, B)` | three integer channels | Write 16.16 values to `island_entity[0x19/0x1a/0x1b]` (+0x64/+0x68/+0x6c) |

The `ISLAND(` discriminator is the literal at `009ebbf8`; its handler (`007a87dc–007a8a38`) parses
one leading numeric ID, four quoted fields, then two delimiter-terminated numeric fields before
allocating the 0x74-byte entity. With `registry = *(DAT_00c064ec+0x10)`, it builds
`(registry[id*4+0x1c], second trailing script float, registry[id*4+0x44])` and passes its address
as the eighth explicit constructor argument. `007a3e92–007a3eaa` copies this triple verbatim to
entity `+0x3c/+0x40/+0x44`. The first trailing script float is a separate constructor argument.

### Parser stack ledger (confirmed, Ghidra 12.1.4 + original PE instructions)

Let `B` be ESP at `007a8937`, before the first trailing numeric token's three argument pushes.
Normalize every operand against B; identical printed ESP offsets at different instructions do not
necessarily refer to identical storage.

| Instruction(s) | ESP relative to B | Normalized cell | Proven value / use |
|----------------|-------------------|-----------------|--------------------|
| `007a8958/007a895d` | -0x10 | B+0x14 (`[esp+0x24]`) | First script float returned by `0086f896`, stored as float32 |
| `007a8988/007a898c` | -0x0c | B+0x44 (`[esp+0x50]`) | Registry `+0x1c+id*4`, triple member 0 |
| `007a899d/007a89a2` | -0x10 | B+0x18 (`[esp+0x28]`) | Second script float returned by `0086f896`, stored as float32 |
| `007a89b5/007a89bf` | 0 | B+0x18 → B+0x48 | Copy the second script float into triple member 1 |
| `007a89c8/007a89cc` | -0x04 | B+0x4c (`[esp+0x50]`) | Registry `+0x44+id*4`, triple member 2; allocation size is already pushed |
| `007a89d0/007a89d8` | 0 after caller cleanup | B+0x18 | Allocation result reuses the old numeric temporary, **not** B+0x48 |
| `007a8a08` | -0x10 | B+0x14 (`[esp+0x24]`) | Load the first script float for its separate scalar argument |
| `007a8a0c/007a8a10` | -0x10 before push | B+0x44 (`lea [esp+0x54]`) | Push the triple pointer; twelve pushes total precede constructor call `007a8a33` |

Thus allocation never overwrites the copied middle member. The constructor separately copies the
input into local storage and overwrites only that local middle member with zero at `007a3ed1`.
Setter call `007a3f38` receives `(arg8[0], 0.0f, arg8[2])`, while entity `+0x40` retains the script
float. The terrain descriptor and visual triple are distinct storage; axis/position names remain
unproven. A local narrow-string buffer initialized by `007ccc00` is also separate from both triples.

Reproduce the bounded instruction/stack regression with
`python3 tools/test_island_parser_dataflow.py`. It checks the original `OGData/Game.exe` using GNU
objdump and rejects the superseded allocation-pointer documentation. This is static evidence
validation, **not** an original-runtime golden trace or a gameplay port; no simulation/Godot hookup
is added by this finding.

---

## Named Functions

| Address | Name | Confidence | Role |
|---------|------|------------|------|
| `007a8700` | `FlyingRide_ParseScript` | confirmed | Parse island script file; dispatch on ISLAND/FLYINGMESH/LIGHTNING/RAINY/SKYCOLOUR |
| `007a73c0` | `FlyingRides_LevelInit` | confirmed | Sky/cloud setup; register `FlyingRide_ParseScript` as engine load callback |
| `007a78e0` | `FUN_007a78e0` | likely | Walk island list; call `FlyingRide_ParseScript` per entry |
| `007a3e10` | `Island_Construct` | confirmed | Island visual entity constructor (`__thiscall`; 0x74-byte object) |
| `007999a0` | `FlyingMesh_Construct` | confirmed | Flying mesh constructor (`__thiscall`; 0x5c-byte object) |
| `007a40a0` | `Island_PostInitCheck` | confirmed | If `island+0x10 == 0`: call `thunk_FUN_00797040`, set `island+0x10 = 1` |
| `00797140` | `DAT_00a327a4_SetVector` | confirmed | Store supplied float triple through table owner → wrapper → copied descriptor `+0x78`, at record `+0x40/+0x44/+0x48` |
| `006b1f40` | `IslandSim_Create` | confirmed | Allocate 0x122c-byte island simulation struct; init header + 20 sub-slot active flags; store in DAT_00b8ec28 |
| `006b50f0` | `FlyingRide_PeepGroupInterp` | confirmed | Per-frame lerp for all island peep sub-slots; writes interpolated pos/heading to sprite via DAT_00a327a4 |
| `006b58f0` | `IslandSim_FreeAll` | confirmed | Free all island simulation structs; advance sprite animation per sub-slot; zero pointer array |
| `006b6b60` | `IslandSim_UpdateAssets` | confirmed | Walk all island sub-slots; refresh asset table slot index at sub+0xbc via entity table lookup |
| `006b4df0` | `IslandSim_GetDistanceCost` | confirmed | Candidate X/Z cost: outside extended terrain bounds → 100000; within 10000 of a live island → 30000; strict-outside terrain bounds → 0; otherwise trunc-toward-zero of sampled triple middle component + `sampleByte×100/255`, then ×300 |
| `004082f1` | `FlyingRides_LoadSave` (write) | confirmed | Write "FLY_" magic + island data + per-slot 0x122c-byte save blocks |
| `0040cb35` | `FlyingRides_LoadSave` (read) | confirmed | Read same layout; lazy-init sine table + slot array; restore island simulation structs |

---

## Save/Load Notes

`006b6510` (write, callback `004082f1`) and `006b6720` (read, callback `0040cb35`) use the
following layout. The callback names are historical: one direction is selected by the caller.

1. `FLY_` (`0x5f594c46`) then `DAT_00b8ec18`.
2. If that DWORD is zero, return immediately; no table, globals, padding, or island images follow.
3. Length `0x190`, then 0x190 raw bytes from `DAT_00b8ec24`: the header word plus 99 pointer-table
   entries. Pointers act only as presence sentinels on load.
4. Four raw DWORD globals `DAT_009d94b4..00c0`, followed by `PAD_` (`0x5f444150`) and four padding
   DWORD transfers retained solely for stream layout.
5. Length `0x122c`, then one raw IslandSim image for every non-null slot 1..99.

Before a nonempty read, `006b6720` calls teardown, clears `DAT_00b8ec18`, initializes it and
`DAT_00b8ec1c` to 1, clears the table, allocates/regenerates the 0x4000-byte sine table, and
allocates fresh IslandSim blocks for each saved non-null sentinel. Thus the saved active value is a
presence gate, not restored numerically, and `DAT_00b8ebf4` is regenerated rather than persisted.
No constructor, asset refresh, or handle reacquisition follows each raw 0x122c read. Visual island
entities and flying meshes are not serialized here.

`IslandSim_FreeAll` (`006b58f0`) releases the sine table, then every live IslandSim. Before each
block free, stateful sub-slots are frame-advanced and passed to `006b5000`, which releases and
zeros subslot `+0xc4` through `00401ac3 → 00659300`, removes owned asset-table reference/index
`+0xc0` through `00407108 → 004c46f0`, and releases owned engine/render/effect handle `+0xe0`
through `0040cf1d → 00652cb0`; it decrements parent `island+0x0c` once per cleanup. These fields
are nevertheless saved raw in the 0x122c image and restored as raw values with no load fixup. A
faithful port must preserve this save/load asymmetry instead of silently reinitializing them.
