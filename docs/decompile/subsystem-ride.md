---
title: Ride Simulation
summary: Ride struct layout, linked list management, and simulation/render tick functions.
kind: reference
status: active
audience: both
last_verified: 2026-04-22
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
3. Sound position update: `thunk_FUN_006b5e60` (if distance > 3 units), `thunk_FUN_006b5ee0`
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

## Named Functions

| Address | Name | Confidence | Role |
|---------|------|------------|------|
| `006a6cf0` | `Ride_SimulationTick` | confirmed | Per-tick car advance, sound, slave sync |
| `006adbd0` | `Ride_RenderSprites` | confirmed | Per-frame sprite queue for all ride cars |
| `006adf70` | `Ride_UpdateTriggers` | confirmed | Per-frame trigger/waypoint segment state machine |
| `004c9ed0` | `Ride_SetWorldPosition` | confirmed | Tile (col,row) → world (X,Z) → writes to ride object |
| `006af510` | `Ride_DeactivateById` | confirmed | Find by ID, play departure sound, call Ride_Remove; removes slaves |
| `006ae8b0` | `Ride_Remove` | confirmed | Doubly-linked list removal; frees all heap sub-allocations |
| `006b0740` | `Ride_FindById` | confirmed | Walk DAT_00b8c5c8 list, return node with [0x02]==id |
| `006a73a0` | `RSE_VM_Step` | confirmed | RSE VM fetch-decode-dispatch; also advances car on spline |
| `006ae860` | `FUN_006ae860` | suspected | Ride list head init/clear |
| `006afd90` | `Ride_LoadSave` | confirmed | Save/restore RSE state from savegame stream |
| `006b0cd0` | `FUN_006b0cd0` | suspected | Ride list count or speed accessor |
