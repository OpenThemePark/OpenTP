---
title: Park Scape (scape.omp)
summary: Fixed river, waterfall and sea sounds and splash particles of each park, and how the runtime plays them.
kind: format
status: active
audience: both
last_verified: 2026-12-22
source_paths:
  - source/OpenTP.Files/Formats/Sound/ScapeFile.cs
  - scripts/Runtime/Loading/LevelLoader.Scape.cs
  - tools/test_scape.gd
related:
  - ../decompile/subsystem-sound.md
  - particle-assets.md
  - sound-assets.md
---

# Park Scape (`scape.omp`)

## Overview

`scape.omp` places the sounds and particles that belong to the park terrain itself: rivers, the waterfall, the sea and their splashes.

## File Location

`levels/<park>/scape.omp`, one per park and one for `wIntro` (no records). The native reader is `006a6110`, called from `Game_InitGameMode` with the `\Scape.omp` name.

## Encoding / Binary Layout

Little-endian. Header: `OBJ_` (`0x5F4A424F`), `int32` record count, `int32` record size (60). The native reader consumes at most 60 bytes of a record and skips the rest of a larger one. Only the first nine `int32` are used:

| Index | Point sound (1) | Particle (2) | Area sound (3) |
|---|---|---|---|
| 0 | type 1 | type 2 | type 3 |
| 1 | bank: 0 global, else park | particle id | bank: 0 global, else park |
| 2 | sound id | unused | sound id |
| 3, 4, 5 | X, Y, Z | X, Y, Z | X, Y, Z |
| 6 | size | unused | unused |
| 7, 8 | unused | unused | signed rectangle extent in X and Z |

Positions are in 1/1024 world units. The Godot position is `(X, Y, -Z) / 1024`.

## Loader / Viewer Support

`OpenTP.ScapeFile` parses the records. `LevelLoader.SpawnScape` creates a `Scape` node under `terrain`: sounds reuse `ParkSoundEmitter` as persistent voices, particles reuse `ParticleSprite`. Each sound id has one voice, moved every frame to the point nearest the camera among all its records and rectangles: records of one shore played together stay in phase and saturate. This is an OpenTPI mixing choice. FileTools has no viewer.

## Current Knowledge

- The bank selector picks `DAT_00ae0118` (global `cat_ambient`) or `DAT_00ae0130` (the park's `cat_ambient`).
- Global id 7 (`water000`-`water006`): rivers. Id 8 (`watfall`): waterfall. Ids 3 and 310 (`SEA*`): shore.
- Particle 20: splashes at the top and foot of the water park waterfall.
- Some records name ids with an empty or absent entry (jungle 182, hallow 144, space, arabian 139 and 162). They are silent.

## Implemented

All three record types on the seven parks.

## Missing

Native distance attenuation and listener placement. The runtime uses Godot's attenuation, as for the other park sounds, and the Godot camera as listener.

## Unknowns

- A point sound's `size * 2 / 1024` is the seventh argument of the native request (`00652a90`). Using it as the full-volume distance is an assumption.
- The nearest-point rule for area sounds is inferred from the rectangle stored on the voice (`0089d1d0`, flag `0x1000`); the mixer code that reads it was not traced.
- Park-bank point sounds also go to `005bf380`, which was not traced.

## Examples

Water park, record `(1, 0, 8, 407500, 0, 452500, 50000, 0, 0)`: global sound 8 at Godot `(398, 0, -442)`, on the `waterfall01` mesh.

## References

- [Sound decompilation](../decompile/subsystem-sound.md)
- [Particle assets](particle-assets.md)
- [Sound assets](sound-assets.md)
- Check: `tools/test_scape.gd -- <park>`
