---
title: Kart Rides & Bumper Cars
summary: Kart track struct layout, race state machine, save/load, and peep vehicle simulation.
kind: reference
status: active
audience: both
last_verified: 2026-12-23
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

Go-karts, water rides and arena rides (bumper boats and cars) share one system. Rides are a flat
array at `DAT_00b8a280` (stride `0xd0`, 64 entries). Their vehicles are a separate array at
`DAT_00b8a288` (stride `0xac`, 256 entries); `vehicle[0x27]` points to the ride. They are **not**
visitor records: a rider is a list node holding a person id. The vehicle tick is `00696770`
(31 ms). Colliders (`DAT_00b8a290`, stride `0x20`) describe drivable areas and obstacles, and
buoys (`DAT_00b8a298`, stride `0x1c`) the points vehicles steer to.

---

## Globals

| Global | Role |
|--------|------|
| `DAT_00b8a278` | Magic guard `0x4A454647` ("JEGG") — system active flag |
| `DAT_00b8a280` | Kart track array base (stride 0xd0) |
| `DAT_00b8a284` | Active kart track count |
| `DAT_00b8a288` | Vehicle array (stride 0xAC) |
| `DAT_00b8a28c` | Vehicle count |
| `DAT_00b8a290` | Collider node array base |
| `DAT_00b8a294` | Collider node count |
| `DAT_00b8a298` | Buoy array (stride 0x1c) |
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

## Arena rides (ported)

Ported in `source/OpenTP.Simulation/Rides/NativeBumperWorld.cs` for types `-1` (jungle cars),
`-3` (water), `-6` (Hallow cars and Science `hvbumps` boats), `-14` (space) and `-15` (Arabian
scorpions). `tools/native_bumper_x86_oracle.py` runs the original instructions; the port matches
them tick for tick (positions, velocities, headings, riders, random seed).

| Address | Role |
|---------|------|
| `00669aa0` | Ride placement: the arena anchor from the footprint and `Bumper.*Adjust` |
| `00694be0` | Makes the ride: a circular area, eight buoys |
| `00694370` | Speed percent: acceleration, friction, turn and bounce from the template |
| `00693810`, `00693a20`, `006940b0` | Open, close, start |
| `0069a3f0`, `0069b720`, `00693b90` | Add one vehicle, remove one, remove all |
| `0069b370`, `0069a140`, `0069b450` | A person waits, boards, gets off |
| `0069a710` | Next goal of a vehicle: place it, chase another, or a buoy |
| `00697170`, `00697af0` | Steering and throttle |
| `00697e90` | Friction, step, drawn heading |
| `00696770` | Vehicle collisions (impulse or separation) |
| `00699c60` | Bounce off the rim |
| `00695b70` | Drawing: position ahead by the velocity, yaw, height and tilt from four samples |

Templates are at `009d7300 - (type + 1) * 0xd0`. The game's FPU runs in single precision
(DirectDraw without `DDSCL_FPUPRESERVE`), which the port reproduces.

### Science lake (`vict_hs`, type `-11`)

`00694caf..00694efa` reads the loaded `bumper.sam` settings. Two different anchors give the same
absolute start and geometry. The `+0xc0` chain visits all eight collision circles in reverse order,
including coincident circles. The `+0xa8` chain visits twelve buoys in file order. With seeds 22
and 493, one and four riders respectively, the x86 oracle records 330 states, checks each rider
leaves once and verifies that `006948d0` frees all four pools. This covers the arena simulation
only. To compare the fixture, set `SAM` to the extracted `bumper.sam` member of Science's
`rides/vict_hs.wad` and run the following in the oracle environment.

```sh
python3 -B tools/native_special_bumper_x86_oracle.py --sam "$SAM" --check
```

### BUMP (handler `006a9804`)

The first operand picks the call: 1 wait (person), 2 get off (writes the person), 3 start,
4 add a vehicle, 5 read a counter, 6 close, 7 open, 8 broken or fixed, 9 worn or fixed,
10 remove all, 11 count, 12 board, 13 duration (times 30 ticks), 14 negated duration,
15 nothing, 16 remove one, 17 speed. Calls 5 and 17 are not ported.

`hvbumps.RSE` opens the ride, then keeps as many boats as `VAR_CAPACITY`, empty or not. A visitor
takes the first empty boat; the boats start when all are taken or ten seconds after the last one
boarded.

### Not ported

- Track vehicles (go-karts, water rides) and the Fantasy `bbugs` layout of type `-11`.
- In the game: `-15` is simulated but not wired (its anchor is checked for one rotation only).
- Sounds, particles, the wake and bob of the jungle cars' type `-1`.
- The height samples use the ride model's triangles; `004a68a0` reads the game's own height data.
- The model's front direction follows from the yaw formula; it was not compared on screen.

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

- `00696770` is the vehicle tick (it carried the name `Peep_CollisionTick` before).
- The kart track array uses a 1-byte index (handle `& 0xff`), so at most 255 simultaneous tracks.
- Build date string at `DAT_009d81d8` = `"Dec 14 2000"` is written as a sentinel to the save
  stream to detect old-format saves.

### Campaign opening of the Great Lake

On Science, the fixed 1110 site consumes one ticket and three gardeners. The SAM
tables at `009a4524`, `009a5af0` and `009a5ab4` supply price, slots and counts.
`00623dc0` walks 14 counts at config +0x380, stores ability index + 1 and
uses `0062b640` for the profession. `00623fb0` checks the job and ability
before filling a vacancy. `00587219` enables the button through `006243c0`
only with the slots filled and the balance sufficient. `00586d5a` calls
`005e8230`, charging config +0x174 against campaign +0x1074 via `0074c8c0`
before writing VAR_SPECIAL. OpenTP matches the qualified staff already in
this park. Their individual approach to a work site is not reproduced here.

The original NS2WWgate script clears TRIG, OPN and FLAG before its first
ENDSLICE. Sending TRIG earlier on cold load loses the command and causes
the gate to intercept Escape after its shot. Run the initial slice first.

### Arabian Genie Spinner

The same fixed site checks apply to 3109. The original g-spnr configuration
requests one slot at index 12 (ability 13, excavation) and one ticket.
Its RSE uses WALKON and ADDHEAD. The fixed site owns its queue and keeps
its model at reload, as on Science, with scripted boarding in place of
an arena. In mission 07, inc07d exercised the right-click action, charge
and queue. inc07i measured 70 for challenge 28 and earned two tickets,
2500 shares and promotion 4. That result alone gives no boarding evidence.

### OpenTP checkpoint compatibility for Science Hover Bumpers

Early OpenTP v2 saves wrote the passengers and the running RSE without
the vehicle pools. Re-saving these can create a closed empty arena. This is
a recovery policy for an incomplete OpenTP checkpoint, not a TPWS rule.
For the shipped Science hvbumps.RSE (program D60FCC48…0A21D7A), word 199
polls BUMP 2 (0069b450), 202 loops to 131 on zero, 204 decrements ONRIDE
and 212 returns to word 18, skipping OPEN at 12. Without vehicles or
leavers, dispatch never completes. The next cycle at words 28–58 compares
CARS to CAPACITY and uses BUMP 4 (0069a3f0) to replace missing vehicles.

On the first park turn, only for this script running with positive car
count, confirmed riders matching ONRIDE, no admission or release in flight
and missing or empty closed arena, recover using OPEN, BOARD (0069b370),
CLOSE (00693a20 moves boarding into leaving) and OPEN (00693810). Align
CARS with the empty pool. Use saved visitor order because historical seat
order and positions are unavailable. The RSE releases each rider through
the ordinary payment path. No ride income or rider debt is written by the
migration. The next start supplies DURATION through BUMP 13 at word 120.
Test with tools/test_hover_recovery.gd and a copy of the pre-arena v2 or
its empty-arena descendant. Receipts astra-261226-inc10old and
astra-261226-inc10legacy. Valid occupied checkpoints retain their pools.
