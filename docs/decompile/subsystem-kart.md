---
title: Kart Rides & Bumper Cars
summary: Kart track struct layout, race state machine, save/load, and peep vehicle simulation.
kind: reference
status: active
audience: both
last_verified: 2026-04-23
source_paths:
  - OGData/Game.exe
related:
  - index.md
  - subsystem-peep.md
  - subsystem-parkmap.md
  - subsystem-ride.md
---

# Kart Rides & Bumper Cars

## Overview

Go-karts and bumper cars (collectively "kart rides") are stored as a flat array of **track structs**
at `DAT_00b8a280`. Each entry defines one race track or bumper arena — it is not a per-vehicle
record. The actual vehicles are **peep entities** in the standard peep buffer (`DAT_00b8a288`) whose
`[0x27]` pointer links them back to their parent track struct.

The kart system shares the peep buffer with normal visitor peeps. Vehicle physics and collision run
through `Peep_CollisionTick` (`00696770`). Track-level race logic (lap counting, race-over, ride
open/close) is handled by the dedicated kart functions listed below.

---

## Globals

| Global | Role |
|--------|------|
| `DAT_00b8a278` | Magic guard `0x4A454647` ("JEGG") — system active flag |
| `DAT_00b8a280` | Kart track array base (stride 0xd0) |
| `DAT_00b8a284` | Active kart track count |
| `DAT_00b8a288` | Peep buffer base (stride 0xAC; shared with visitor peeps) |
| `DAT_00b8a28c` | Active peep count |
| `DAT_00b8a290` | Collider node array base |
| `DAT_00b8a294` | Collider node count |
| `DAT_00b8a298` | Animation node table base (stride 0x1c; `+0x08/0x0c` = frame ID pair, `+0x10` = next ptr) |
| `DAT_00b8a29c` | Count of active path segment nodes |
| `DAT_00b8a2a0` | Heap alloc ptr (freed on `KartRides_Destroy`) |
| `DAT_00b8a2a4` | Segment pool active count |
| `DAT_00b8a2a8` | Collider node pool base (stride 0x14; `+0x10` = next free ptr) |
| `DAT_00b8a2ac` | Collider free-list head |

---

## Kart Track Struct Layout (stride 0xd0)

Accessed as `DAT_00b8a280 + (index & 0xff) * 0xd0`. The composite **handle** used throughout
the kart API is `(index & 0xff) | (ptr[0] << 8)`.

| DWORD index | Byte offset | Type | Role |
|-------------|-------------|------|------|
| `[0x00]` | +0x00 | INT | **Type** — negative enum (see below) |
| `[0x01]` | +0x04 | DWORD | Race duration (countdown ticks; restored to each peep's `[0x22]` on ride start) |
| `[0x04]` | +0x10 | DWORD | Speed / excitment param |
| `[0x05]` | +0x14 | DWORD | Speed X component |
| `[0x06]` | +0x18 | DWORD | Speed Y component |
| `[0x07]` | +0x1c | DWORD | Speed Z component |
| `[0x11]` | +0x44 | DWORD | ? |
| `[0x14]` | +0x50 | DWORD | **Race state**: 0=closed, 1=waiting, 2=running, 4=race over |
| `[0x17]` | +0x5c | DWORD | Peep/rider count |
| `[0x29]` | +0xa4 | DWORD* | Current path/animation node ptr |
| `[0x2a]` | +0xa8 | DWORD* | Path animation chain head (linked via `+5`; bit 2 = start node, bit 1 = interim) |
| `[0x2b]` | +0xac | DWORD | Active path segment node count |
| `[0x2c]` | +0xb0 | DWORD | Excitement score |
| `[0x2d]` | +0xb4 | 8B | Track segment position data (two DWORDs) |
| `[0x2f]` | +0xbc | DWORD* | Segment/collider list head (next at `[7]`, pool entry `[9]`) |
| `[0x30]` | +0xc0 | DWORD* | Lap counter list head (linked via `[5]`) |
| `[0x31]` | +0xc4 | DWORD* | Closed-segment list (merged into `[0x32]` on close) |
| `[0x32]` | +0xc8 | DWORD* | Open-segment list |
| `[0x33]` | +0xcc | DWORD* | Current leader peep ptr (set when peep flag `0x400000` is set) |
| `[0x50]` | +0x140 | DWORD | Timing value (from save chunk type 3) |
| `[0x9c]` | +0x270 | DWORD* | Collider node ptr (`+0x60` = rider count in collider) |

### Kart type enum (at `[0x00]`)

Negative values mirror the peep ride/type descriptor `+0x00` field. Kart-specific values observed:

| Value | Ride type |
|-------|-----------|
| `-1` | Bumper cars (special: also dispatches `0x4000` flag audio) |
| `-3`, `-4` | Normal go-kart track variants |
| `-5` | Go-kart (open racing variant) |
| `-6` | ? |
| `-7`, `-8` | Racing track variants |
| `-9`, `-10` | ? |
| `-0xb` | ? |
| `-0xc`, `-0xd` | ? |
| `-0xe`, `-0xf` | Non-racing (walking/wandering types) |

For types `-0xd/-0xc/-8/-5`: `Kart_OpenRide` sets state 2 and logs start-of-direction.
For types `-0xa/-9/-7/-4`: `Kart_OpenRide` sets state 1 (waiting for peeps).
For types `-0xf/-0xe/-0xb/-6/-3/-1`: `Kart_CloseRide` releases peeps to walking state.

---

## Save/Load Chunk Format (KART / TPWS chunk 10)

`KartRides_LoadSave` uses a nested chunk stream. The outer chunk (type 1) is a header; sub-chunks
carry the actual data:

| Chunk type | Content |
|-----------|---------|
| 1 | Outer header |
| 2 | Close / end of sub-chunks |
| 3 | Track segment: position (8B), speed, duration, timing |
| 4 | Create track cell: `thunk_FUN_0069c030(track, X, Z, type, ...)` |
| 5 | Peep entity: 0xAC-byte peep struct + collider link + sprite handle |
| 6 | Restore kart current path node (walk chain to non-`2`-bit node) |
| 7 | Attach kart to path node: `thunk_FUN_0069b4e0(track_id, node)` |
| 8 | Segment pair: `thunk_FUN_0069b370(type, id)` |
| 9 | Lap counter node: links `[0x30]` list, updates collider `+0x60` rider count |

---

## Named Functions

| Address | Name | Confidence | Role |
|---------|------|------------|------|
| `006912e0` | `KartRides_LoadSave` (write) | confirmed | Write kart state to save stream |
| `006921a0` | `KartRides_LoadSave` (load) | confirmed | Read kart state from save stream |
| `0065cfa0` | `KartRides_LoadAssets` | confirmed | Load go-kart mesh assets from `rides/gokarts/` |
| `006931c0` | `Math_InitSineTable` | confirmed | Fills 0x180-entry sine table at `DAT_00b89a78` |
| `006933a0` | `KartRides_Destroy` | confirmed | Full system teardown; frees all allocs, clears all globals |
| `00693550` | `KartRides_ClearAll` | confirmed | Clears all active tracks; resets collider pool |
| `00693810` | `Kart_OpenRide` | confirmed | Opens a kart track; sets race state 1 or 2, finds start node |
| `00693a20` | `Kart_CloseRide` | confirmed | Closes a kart track; merges segment lists; releases peeps if non-racing type |
| `006940b0` | `Kart_StartBumpRide` | confirmed | Transition state 1→2; kick peeps out of collider; start bump audio |
| `006944b0` | `Kart_GetPeepCount` | confirmed | Returns `track[0x17]` (rider count) |
| `006946b0` | `Kart_ResetRace` | confirmed | End race; remove all peeps; compact animation list; free segment/collider lists |
| `006948d0` | `Kart_Remove` | confirmed | Full track removal: remove peeps, free all sub-lists, zero slot, decrement count |
| `00694be0` | `Kart_SetTrackPosition` | suspected | Writes position data to track struct; increments/decrements `DAT_00b8a284` |
| `006912e0` | `KartRides_LoadSave` | confirmed | Save-path variant (chunk writer) |

---

## Notes

- Kart vehicles run through `Peep_CollisionTick` (`00696770`) — no separate kart physics tick.
- The peep entry for a kart vehicle has `[0x27]` pointing to the track struct and `[0x9c]` to a
  collider node. The collider node's `+0x60` field tracks rider count.
- The kart track array uses a 1-byte index (handle `& 0xff`), so at most 255 simultaneous tracks.
- Build date string at `DAT_009d81d8` = `"Dec 14 2000"` is written as a sentinel to the save
  stream to detect old-format saves.
