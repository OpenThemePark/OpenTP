---
title: Ride Simulation
summary: Ride struct layout, linked list management, and simulation/render tick functions.
kind: reference
status: active
audience: both
last_verified: 2026-12-22
source_paths:
  - OGData/Game.exe
related:
  - index.md
  - subsystem-parkmap.md
  - subsystem-peep.md
  - subsystem-simulation.md
---

# Ride Simulation

## Overview

Rides (roller coasters, go-karts, etc.) are stored as a singly-linked list. Each node
represents one **car** (not one ride installation — a multi-car ride has multiple nodes linked
together, with slave cars synchronising speed from the master car via `[0x03]`).

The list is walked every simulation tick (`Ride_SimulationTick`) and every render frame
(`Ride_RenderSprites`).

---

## Globals

| Global | Role |
|--------|------|
| `DAT_00b8c5c8` | Ride list head (first ride node ptr; null-terminated) |
| `DAT_00b8c5b8` | Ride system active flag (0 = nothing to tick) |
| `DAT_00b8c5bc` | Ride tick counter (incremented every `Ride_SimulationTick` call) |
| `DAT_00b8c5cc` | Return value cache (value returned by tick functions) |
| `DAT_00b8c5b4` | Per-tick update flag (set to 0 before inner loop) |
| `DAT_00b8c5c4` | Ride list count (decremented by `Ride_Remove`, tracks active car nodes) |

---

## Ride Struct Layout (linked list nodes)

Nodes are traversed via `puVar4 = DAT_00b8c5c8; ... puVar4 = (undefined4 *)*puVar4`.
The list is **doubly-linked** via `[0x00]` (next) and `[0x01]` (prev).

All offsets are **DWORD indices** (`[N]` = byte offset `N × 4`).

| DWORD index | Byte offset | Type | Role |
|-------------|-------------|------|------|
| `[0x00]` | +0x00 | DWORD* | Next ride ptr (null-terminates) |
| `[0x01]` | +0x04 | DWORD* | Prev ride ptr (doubly-linked) |
| `[0x02]` | +0x08 | DWORD | Ride ID (matches ride index from SAM) |
| `[0x03]` | +0x0c | DWORD | Slave/linked ride ID (slave syncs speed from master; cleared to 0 on removal of linked car) |
| `[0x04]` | +0x10 | DWORD | Secondary linked ride ID (multi-car chain) |
| `[0x05]` | +0x14 | DWORD | Tertiary linked ride ID |
| `[0x06]` | +0x18 | DWORD* | Heap alloc ptr #1 (freed on removal) |
| `[0x07]` | +0x1c | DWORD* | Spline node ptr (`+0x0c`=segment speed, `+0x1c`=spline type) |
| `[0x08]` | +0x20 | DWORD* | Heap alloc ptr #3 (freed on removal) |
| `[0x09]` | +0x24 | DWORD* | Heap alloc ptr #4 (freed on removal) |
| `[0x0a]` | +0x28 | DWORD* | Seat array ptr (each seat: 0x10 bytes; see below) |
| `[0x0b]` | +0x2c | DWORD* | Trigger/waypoint segment array ptr (stride 0x20; count=[0x1f]; see below) |
| `[0x0c]` | +0x30 | DWORD* | Entity/animation slot array ptr (count=[0x13]; each element = DWORD) |
| `[0x0d]` | +0x34 | DWORD* | Heap alloc ptr #8 (freed on removal) |
| `[0x0e]` | +0x38 | DWORD* | Heap alloc ptr #9 (freed on removal) |
| `[0x0f]` | +0x3c | DWORD | Car state: −1 = inactive/removed |
| `[0x13]` | +0x4c | DWORD | Entity/animation slot count for `[0x0c]` array |
| `[0x19]` | +0x64 | DWORD | Seat capacity (max peeps per car) |
| `[0x1f]` | +0x7c | DWORD | Trigger segment count for `[0x0b]` array |
| `[0x20]` | +0x80 | DWORD | Trigger timer start timestamp |
| `[0x21]` | +0x84 | DWORD | Trigger timer duration (cleared to 0 when expired) |
| `[0x23]` | +0x8c | DWORD | Phase/position counter (>3 → play sound) |
| `[0x25]` | +0x94 | DWORD | Update iterations per frame |
| `[0x26]` | +0x98 | DWORD | Remaining update iterations (counts down from `[0x25]`) |
| `[0x27]` | +0x9c | DWORD* | Sound emitter ptr |
| `[0x2b]` | +0xac | USHORT | Peep entity table slot index (into `DAT_00aa18b0` × 5) |
| `[0x2c]` | +0xb0 | DWORD* | Effect node linked list head (see below) |
| `[0x2e]` | +0xb8 | BYTE | Always-update flag — skip every-8-tick optimisation |
| `[0x30]` | +0xc0 | SHORT | Current speed (sent to sound and camera functions) |
| `[0x32]` | +0xc8 | DWORD | Ride asset handle (into `DAT_00a327a4` for sprite + sound) |
| `[0x33]` | +0xcc | DWORD | Sound loop handle (freed via `006593e0` on removal) |
| `[0x34]` | +0xd0 | DWORD* | FX/effect ptr (freed via `00652d00` on removal) |
| `[0x35]` | +0xd4 | DWORD* | Additional ptr (freed via `00653200` on removal) |
| `[0x38]` | +0xe0 | DWORD | Camera attachment handle |
| `[0x39]` | +0xe4 | SHORT | Sound volume modifier |
| `[0x3b]` | +0xec | DWORD | Paused / stopped flag |

### `[0x6e]` (SHORT, byte offset +0x1b8)
Y-axis display offset (elevation) — used in `Ride_RenderSprites` for sprite Y positioning.

---

## Trigger/Waypoint Segment Array (at `[0x0b]`)

Each entry is **0x20 bytes** (16 shorts). Processed per-frame by `Ride_UpdateTriggers`.

| Short offset | Byte offset | Role |
|-------------|-------------|------|
| `[0]` | +0x00 | `from_node` — start node index on spline |
| `[1]` | +0x02 | `to_node` — end node index |
| `[2]` | +0x04 | `transition_from` — node ID for multi-segment transitions |
| `[3]` | +0x06 | `transition_to` |
| `[4..5]` *(int32)* | +0x08 | `ts_start` — tick timestamp when activation began |
| `[6..7]` *(int32)* | +0x0c | `ts_end` — tick timestamp when activation ends |
| `[8..9]` *(int32)* | +0x10 | `asset_handle` — sound/animation asset |
| `[0xa]` | +0x14 | `angle` — computed yaw/direction |
| `[0xb]` | +0x16 | `type`: 1=platform_enter, 2=open_track, 4=platform_exit |
| `[0xc]` | +0x18 | `state`: 0=idle, 1=approaching, 2=passed, 3=leaving, 4=done |

---

## Seat Array (at `[0x0a]`)

Each entry is 0x10 bytes (4 DWORDs):

| DWORD | Role |
|-------|------|
| `[0]` | Peep entity slot index (ushort, `& 0xffff`) |
| `[1]` | Seat sub-index within car |
| `[2]` | — |
| `[3]` | Time-in-ride counter |

---

## Effect Node List (at `[0x2c]`)

Each node is a small struct linked via `[0]`:

| DWORD | Role |
|-------|------|
| `[0]` | Next effect node ptr |
| `[1]` | — |
| `[2]` | Effect type (1–10, processed by switch in `Ride_SimulationTick`) |
| `[3]` | Effect target handle |
| `[4]` | Effect timer / countdown (-1 = inactive) |
| `[5+]` | Type-specific parameters |

Effect types observed:
- 1: Speed-based volume (`thunk_FUN_00659270`)
- 2: Speed-based position + volume + pitch
- 3–10: Position update every 8 ticks (`thunk_FUN_00652c40`)

---

## Tick Functions

### `Ride_SimulationTick` — `0x006a6cf0`

Called **every simulation tick (31ms)** from `GameLoop_Update` (via `thunk_FUN_006a6cf0`).

Per-car logic (skipped if `[0x3b] != 0`, i.e. paused):
1. Update loop: calls `FUN_006a73a0(car)` up to `[0x25]` times per frame. Counts down `[0x26]`.
2. Sound pitch: `thunk_FUN_004e0a70(asset, speed * scale * volume_mod)`
3. FlyingRide controls: when context `+0x9c` is nonzero and signed context `+0x8c > 3`, `006a6e0a` forwards `[[context+0x1c]+0x0c] × 1000` (unchecked) to speed setter `006b5e60` through thunk `00408062`. This is not sound positioning; `+0x8c` is not proven to be a distance. The adjacent `006b5ee0` call requires separate semantic verification.
4. Camera: `thunk_FUN_0047c690(camera_handle, speed)`
5. Peep sync: if `[0x2b]` slot occupied, call `thunk_FUN_00694370(peep_ptr, speed)` to update rider animation
6. Slave car sync: walks ride list to find matching `[0x02] == master [0x03]`; copies `[0x30]` (speed)
7. Effect node loop: walks `[0x2c]` linked list, dispatches by type

Optimisation: if `[0x2e] == 0`, only processes on `(car_id ^ tick_counter) & 7 == 0`
(1-in-8 tick stagger), reducing per-tick cost for idle/slow rides.

If `car_state ([0x0f]) < 0`: calls `thunk_FUN_006af510(ride_id, 0)` to deactivate.

### `Ride_RenderSprites` — `0x006adbd0`

Called once per frame (after simulation, before UI).

Walks the ride linked list. For each active car (`[0x3b] == 0`):
1. Reads seat array (`[0x0a]`) for up to `[0x19]` peep entries.
2. For each occupied seat: resolves sprite frame from asset handle + speed modulo 7.
3. Calls `thunk_FUN_0060ab70(sprite_handle, Y_offset, sprite_frame, car_id, type)`
   — queues sprite for render.
4. Calls `FUN_006adf70(car)` — per-car post-process (unknown).

---

## Kart / Bumper Car System

A **separate flat array** for physics-based kart and bumper car rides — distinct from the
RSE spline-car system above.

### Globals

| Global | Role |
|--------|------|
| `DAT_00b8a278` | Magic guard: `0x4A454647` ("JEGG") — system active check |
| `DAT_00b8a280` | Kart array base (flat allocation) |
| `DAT_00b8a284` | Kart count |
| `DAT_00b8a288` | Kart peep array base (see subsystem-peep.md) |
| `DAT_00b8a28c` | Kart peep count |
| `DAT_00b8a298` | Kart type/physics table (stride 0x1c; accessed via peep `[0x1f]` ride index) |

### Kart struct layout (stride 0xD0 = 0x34 DWORDs)

Encoded kart ID: `(slot_index) | (kart[0x00] << 8)`.

| DWORD index | Byte offset | Role |
|-------------|-------------|------|
| `[0x00]` | +0x00 | Ride type enum (negative: -4, -5, -7, -8, -9, -0xa, -0xc, -0xd) |
| `[0x01]` | +0x04 | Saved field (serialised in `KartRides_LoadSave`) |
| `[0x04]` | +0x10 | Saved field |
| `[0x05]` | +0x14 | Saved field |
| `[0x06]` | +0x18 | Saved field |
| `[0x07]` | +0x1c | Asset / sound handle (passed to `thunk_FUN_00694370(kart_id, [0x07])`) |
| `[0x14]` | +0x50 | Open state: 0=closed, 1=open, 2=special-open |
| `[0x29]` | +0xa4 | Current animation node ptr (set by `Kart_OpenRide`) |
| `[0x2a]` | +0xa8 | Animation list head |
| `[0x2c]` | +0xb0 | Saved field |
| `[0x2f]` | +0xbc | Peep chain head (singly linked; each node's next at `node+0x24`) |
| `[0x31]` | +0xc4 | Linked list head 2 (saved in `KartRides_LoadSave` chunk type 8) |
| `[0x32]` | +0xc8 | Linked list head 3 (saved in `KartRides_LoadSave` chunk type 7) |

### Ride type split in `Kart_OpenRide`

| Type codes | Open behaviour |
|------------|---------------|
| -0xd, -0xc, -0x8, -0x5 | Open at `[0x14]=2` (special open) |
| -0xa, -0x9, -0x7, -0x4, (default) | Open at `[0x14]=1` (normal open) |

### Named Kart functions

| Address | Name | Confidence | Role |
|---------|------|------------|------|
| `006933a0` | `KartRides_Destroy` | confirmed | Free all kart allocations |
| `00693550` | `KartRides_ClearAll` | confirmed | Reset all kart slots |
| `0065cfa0` | `KartRides_LoadAssets` | confirmed | Load kart sprite/sound assets |
| `006912e0` | `KartRides_LoadSave` | confirmed | Serialise kart+peep state to save stream |
| `00693810` | `Kart_OpenRide` | confirmed | Set kart open state; advance animation to first non-loop frame |
| `00693a20` | `Kart_CloseRide` | confirmed | Close kart ride |
| `006940b0` | `Kart_StartBumpRide` | confirmed | Trigger collision/bump animation |
| `006944b0` | `Kart_GetPeepCount` | confirmed | Return occupant count for a kart slot |
| `006944b0` | `Kart_GetPeepCount` | confirmed | Return occupant count for a kart slot |

---

## Stall / Attraction Entity (entity type 3)

Park stalls and attractions are **entity type 3** in the entity dispatch table. They are separate from
the RSE spline-car system — they are stationary structures that accept visitor queues and run shows.

Each stall entity is a struct; the relevant fields confirmed from `StallEntity_MaintenanceTick`
(`005e4790`) and `RideEntity_SimTick` (`005e4cb0`):

| Offset | Type | Role |
|--------|------|------|
| `+0x05` | byte | **Current tile row** (Y/Z in tile grid) |
| `+0x07` | byte | **Current tile col** (X in tile grid) — tile index = col×128+row+1 |
| `+0x16` | ushort | **Ride type ID** — indexes SAM config via `Entity_GetSAMConfig` (`005df6d0`) |
| `+0x28` | int | **Asset index** — indexes `DAT_00a327a4` for sprite/sound asset handle |
| `+0x2c` | int | **Ride ID** — passed to `Ride_FindById` (`006b0740`) to get ride node |
| `+0x3c` | int | Occupant / queue-slot reference (0 = empty; toilet stall checks this) |
| `+0x42` | byte | Flags byte — bit 0x1 = is-toilet, bit 0x4 = exempted from capacity check |
| `+0x4c` | int | Entity slot index (in entity table `DAT_00aa18b0`) |
| `+0x50` | int | Queue count |
| `+0x54` | float | Capacity-progress metric — set to `(3 − queue_state) × 33` |
| `+0x58` | float | Maintenance factor |
| `+0x7c` | int | State flag |
| `+0x9c` | int | **Quality/freshness delta** — added to peep illness, happiness, and food-sat for category-1 food/drink stalls |
| `+0xa0` | int | **Operational state** — dispatched by both tick functions |
| `+0x12e` | byte | Breakdown flag |
| `+0x130` | int* | **Per-ride statistics object** (optional, size `0x14c8`); `+0x2a8`=best quality, `+0x330`=high quality, `+0x3b8`=medium, `+0x440`=poor, `+0x4c8`=game wins, `+0x550`=nausea incidents |

### Operational state values (`+0xa0`)

Both `StallEntity_MaintenanceTick` and `RideEntity_SimTick` switch on `+0xa0`:

| State | Role in SimTick | Role in MaintenanceTick |
|-------|-----------------|------------------------|
| 0 | `RideEntity_IdleCheck` (breakdown/condemnation detection) | maintenance checks |
| 1,2,4 | Queue/admission check (SAM config `+0xcc` capacity gate) | — |
| 3 | Queue slot management — sets 4 tile slots (IDs 10–13) around stall | — |

### Queue slot management (state 3 in SimTick)

Queue positions are placed on up to 4 tiles around the stall (slot IDs 10–13):
- `MapTile_SetSlot(slot_id, tile_index)` (`005d74d0`) — mark a tile as a queue position
- `MapTile_ClearSlot(slot_id, tile_index)` (`005d74a0`) — unmark

The game speed tier (1–4, at `game_settings_obj+0x70`) controls elapsed time comparison:
speed floats stored at `DAT_00a029a4/a8/ac/b0`.

### SAM config object offsets (from `Entity_GetSAMConfig`)

`Entity_GetSAMConfig` (`005df6d0`) reads entity `+0x16` (ride type ushort) and returns the SAM
config object for that ride/stall type. Confirmed field offsets:

| Offset | Type | Role |
|--------|------|------|
| `+0x78` | int | Gate flag — if non-zero, ride is online/weather gated (checked vs result of `FUN_0068e7b0`) |
| `+0xcc` | int | Capacity gate — 0 = admission blocked (checked in stall tick before opening) |
| `+0xf0` | int | Rain weather score multiplier (×uVar14/100) |
| `+0xf4` | int | Cloudy weather score multiplier |
| `+0xf8` | int | Storm weather score multiplier |
| `+0xfc` | int | Sunny weather score multiplier |
| `+0x110` | int | COS scoring-mode 0 multiplier |
| `+0x114` | int | COS scoring-mode 1 multiplier |
| `+0x118` | int | COS scoring-mode 2 multiplier |
| `+0x174` | int | "GT only" flag — ≥1 means giant/premium ride (score bonus path) |
| `+0x198` | float | Nausea factor — applied to peep nausea stat on ride exit |
| `+0x200` | byte | `ThirstEffect` — stall thirst satisfaction level (÷10 for bucket lookup) |
| `+0x204` | byte | `HungerEffect` — stall hunger satisfaction level |
| `+0x208` | int | Illness delta — added to peep `+0x1d4` (illness) on exit |
| `+0x20c` | int | Happiness multiplier — scaled by quality score `uVar6`, added to peep `+0x1bc` |
| `+0x210` | int | Food/drink delta — added to peep `+0x1d8` (food/drink satisfaction) for category-1 stalls |
| `+0x214` | int | Toilet need delta — added to peep `+0x1d0` (eating/drinking increases toilet need) |
| `+0x218` | int | **Prize tier** (0=none, 1=comfort prize, 2=small prize, 3=big prize, 4=cash) |
| `+0x21c` | int | Usage category — 1=arcade/game, 3=toilet/weather-gated ride |
| `+0x228` | int | Prize value tier 2 — added to peep `+0x1c8` |
| `+0x22c` | int | Prize value tier 1 — added to peep `+0x1d0` |
| `+0x230` | int | Prize value tier 3 — combined with `+0x200`, added to peep `+0x1c8` |
| `+0x234` | int | Prize value tier 4 (cash) — scaled by quality score, added to peep `+0xd8` (short) |
| `+0x244` | int | Capacity check flag — triggers adjacent-slot search when set |
| `+0x2ac` | int | Ride price (used for expensive-ride score bonus path) |
| `+0x4e4` | char* | Ride name string (logged in COS debug output) |
| `+0x600` | int | Ride category (0/1/2) — selects branch in `Person_ApplyStallResult` |

Score lookup table for thirst/hunger: `DAT_0093e5e8[(stall_effect_bucket * 11) + peep_stat_bucket]`.
Toilet/illness lookup: `DAT_0093e664[(peep_stat + 4) / 5]`.
Entity is-toilet flag: `entity[+0x42] & 1`.

### Monthly accounting and statistics history

`RideStatistics_Construct` (`005e9dc0`) lays out 13 histories of 30 entries at
`+0x000..+0x6e7`, followed by six histories of 144 entries starting at `+0x6e8`,
`+0x938`, `+0xb88`, `+0xdd8`, `+0x1028`, and `+0x1278`. Each long history is
`0x250` bytes: current accumulator `+0x00`, 144 DWORD entries at `+0x04`, current
index `+0x244` (initialized to `-1`), entry count `+0x248` (`0x90`), and wrap byte
`+0x24c`. `RideStatistics_SaveLoad` (`005ea020`) serializes these fields.

On monthly message `0x0c`, `Ride_ReceiveMessage` (`005defff`–`005df19c`) reads the
prior `+0x938` history entry before rolling the current accumulators. It adds that
entry to entity `m_runningCost` `+0x84`, except operational states 1 and 4 suppress
only the running-cost component. It then derives current statistics at `+0xdd8`,
`+0xb88`, and `+0x1028`, appends and clears all six long accumulators in executable
order, withdraws the previously computed amount, and adds it to global ParkMap
statistics `+0x20f28`. `RideMonthlyAccountingCore` is the isolated exact port.

---

### RideDB parameter slots

`Ride_FindById` (`006b0740`) can be called with an optional second parameter to navigate to a
sub-handle for a specific parameter group. `RideDB_GetParam` (`006b0c90`) reads a value from that
handle. Known slot IDs:

| Slot | Type | Role |
|------|------|------|
| 0 | ? | — |
| 1 | int | **Queue count** (visitors waiting) |
| 7 | int | Breakdown / condemned flag |
| 10 | int | Queue state counter |
| 0xe | int | Elapsed time (ms) — divide by 1000 for seconds |

---

## Status panels and script variables

Static reading of `Game.exe` (2026-12-22).

- The four status pictures are `Closed`, `Hoarding`, `Condemn` and `Upgrade` in the level's `miscmesh.wad/textures`.
- When a model is loaded with flag `8` and a footprint (`004c2e20`), `004a8d60` builds one wall around it: a 10 x 10 panel per footprint boundary edge, ordered by angle round the centre.
- `004aa970(panels, type)` picks the picture and raises the wall: `1` closed, `2` hoarding (breakdown), `4` condemned, `8` upgrade. Type `1` does not replace another picture already shown. `004aac90` lowers it (progress speed `-0.3`, raise `+0.2`, progress clamped to 0..1).
- `005e5160(state)` stores the ride state at `+0xa0` (`1`, `2`, `4`) and sets script variable 6, `VAR_RIDECLOSED`.
- `005e5960` reacts to a breakdown: it reads script variable 7 (`VAR_BROKEN`) and shows either picture 2 (broken down) or picture 4 (condemned).
- Geometry (`004a8d60`): a panel end is a footprint tile corner pulled half way to the nearest vertex of the model's ground mesh (a single-tile footprint uses a fixed 0.3). The offset along a tile side applies only at a footprint corner. Panels are sorted by ascending angle round the footprint centre (`004dc550`).
- Ground (`004aa490`): each panel end follows the terrain height of its tile corner.
- Animation (`004aa740`): with progress `p` and panel `i` of `n`, the rise is `clamp(4p - 3.2 i / n, 0, 1)`, times `0.8` for every second panel; full height is 10. The bottom texture coordinate follows the rise, so the picture slides out of the ground. With more than 16 panels the last ones stop slightly short.
- Time step (`004df810`): `DAT_00a485f0` is elapsed milliseconds times `0.001`, so a wall rises in 5 s and sinks in 3.3 s (`004aae10`).
- A new ride is created shut: `005db1b0` raises picture 1 for UI category 0 (rides; shops and sideshows only under a further test, not features). The path tool (`00660d80`) opens it with `005e1dc0` once `005e1a50` passes, which for a queued ride tests that the queue reaches a path (`005e07b0`), and closes it with `005e1bf0` when the queue no longer does.
- The wall is also raised with picture 1 when a ride closes (`005e1620`, `005e1bf0`, `005e1cd0`, maintenance request `005e3400`), with picture 8 on an upgrade request (`005e3600`), and lowered when the ride reopens (`005e1dc0`).
- Ride scripts read `VAR_RIDECLOSED` (idle, closing clip) before `VAR_BREAKSTAT` (breakdown effects and clip), set `VAR_BROKEN` themselves, and play the repair clip when `VAR_BREAKSTAT` returns to 0.

OpenTPI runtime (`LevelLoader.RideStatus.cs`, `RideHoarding.cs`, debug menu "Attractions" tab, `tools/test_ride_status.gd`):

- A ride with a queue is shut when placed, opens when the queue reaches a path and shuts again when that link is cut (`ParkCursorController.SyncRideOpenings`). Shops and sideshows are not shut on placement.
- A status sets `VAR_RIDECLOSED` and `VAR_BREAKSTAT`; a broken-down ride stays open to its script so that it can break.
- The wall follows the geometry, ground and animation above (the object's plate vertices are kept as `plate_points` when it is placed). It is drawn unlit.
- `VAR_CAPACITY` and `VAR_DURATION` are filled from upgrade level 0 when a status is applied, if still 0: some scripts (jungle `incagod`) otherwise never reach their breakdown test.
- Nothing in gameplay changes status yet; only the debug menu does.

## Named Functions

| Address | Name | Confidence | Role |
|---------|------|------------|------|
| `006a6cf0` | `Ride_SimulationTick` | confirmed | Per-tick car advance, sound, slave sync |
| `006adbd0` | `Ride_RenderSprites` | confirmed | Per-frame sprite queue for all ride cars |
| `006adf70` | `Ride_UpdateTriggers` | confirmed | Per-frame trigger/waypoint segment state machine |
| `004c9ed0` | `Ride_SetWorldPosition` | confirmed | Tile (col,row) → world (X,Z) → writes to ride object |
| `006af510` | `Ride_DeactivateById` | confirmed | Find by ID, play departure sound, call Ride_Remove; removes slaves |
| `006ae8b0` | `Ride_Remove` | confirmed | Doubly-linked list removal; frees all heap sub-allocations |
| `006b0740` | `Ride_FindById` | confirmed | Walk DAT_00b8c5c8 list; optional 2nd arg selects sub-handle |
| `006b0c90` | `RideDB_GetParam` | likely | Read integer param from ride handle at given slot ID |
| `006b0780` | `RideDB_SetParam` | likely | Write integer param to ride handle at given slot ID |
| `006a73a0` | `RSE_VM_Step` | confirmed | RSE VM fetch-decode-dispatch; also advances car on spline |
| `006ae860` | `FUN_006ae860` | suspected | Ride list head init/clear |
| `006afd90` | `Ride_LoadSave` | confirmed | Save/restore RSE state from savegame stream |
| `006b0cd0` | `FUN_006b0cd0` | suspected | Ride list count or speed accessor |
| `005e4790` | `StallEntity_MaintenanceTick` | likely | Type-3 entity tick: breakdown/maintenance, state machine on +0xa0 |
| `005e4cb0` | `RideEntity_SimTick` | likely | Type-3 entity tick: queue slots, speed tier, capacity metric |
| `005e5960` | `RideEntity_IdleCheck` | likely | Called in state 0 — detects breakdown/condemnation transitions |
| `005df6d0` | `Entity_GetSAMConfig` | likely | Reads entity +0x16 (ride type) → FUN_0043c700 → SAM config object |
| `005e9dc0` | `RideStatistics_Construct` | confirmed | Initialize 13×30-entry and 6×144-entry statistic histories |
| `005ea020` | `RideStatistics_SaveLoad` | confirmed | Serialize the optional per-ride history object |
| `005eb090` | `UnsignedStatHistory144_TryGetRelative` | confirmed | Relative lookup with wrap handling |
| `005eb320` | `UnsignedStatHistory144_Append` | confirmed | Advance/wrap and append one unsigned statistic |
| `005ba700` | `SignedStatHistory144_Append` | confirmed | Bit-identical append used for the signed `+0x1028` series |
| `005d74d0` | `MapTile_SetSlot` | suspected | Mark tile slot as occupied (queue position) |
| `005d74a0` | `MapTile_ClearSlot` | suspected | Unmark tile slot |
