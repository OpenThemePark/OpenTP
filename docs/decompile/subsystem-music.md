---
title: Park Music
summary: How Game.exe chooses and joins the park's music tracks, and what OpenTPI reproduces.
kind: reference
status: active
audience: both
last_verified: 2026-12-25
source_paths:
  - OGData/Game.exe
  - source/OpenTP.Files/Formats/Sound/MusicSequence.cs
  - scripts/Runtime/Audio/MusicPlayer.Park.cs
related:
  - subsystem-sound.md
  - ../formats/sound-assets.md
  - ../projects/godot-runtime.md
---

# Park Music

The park music is one voice of the sound engine, sound 2 of the level's `cat_music` category.
It plays short tracks end to end. Each track is drawn from an intensity group, and the group
follows **one value: the number of visitors on foot**. Money, mission and park level are not
read on this path.

## The value (0 to 89)

| Address | Role |
|---------|------|
| `006a5136` (`GameLoop_Update`) | each frame, unless the park sub-mode `+0x1eab78` is 4 (coaster editor) or byte `+0x2e` of the object read by `005beea0` is set: `00657050(min(005b05a0(), 89))` |
| `005b05a0` | `min(005b0210(0) / 2, 100)`, 0 when the count is not positive |
| `005b0210` | counts entities of type 1 that `0060be00` accepts |
| `0060be00` | reads the tile under the entity (bytes `+5`, `+7`) and accepts tile types 0, 1, 3, 9 and 10 |
| `00657050` | sets parameter **4** of the voice in `DAT_00ae0198` |

Type 1 is read as "visitor" because the port's visitor records are the type 1 persons; the
tile types are those of [visitor arrival](subsystem-visitor-arrival.md) (0 open ground,
1 path, 3 and 9 queue).

Other writers of the same parameter: `00649e60` (park lost) sets 0; `005bd890` (`ATM_Init`)
sets 0 or 21; `00542ed0` (`Screen_ParkRelease`) sets 21 and blocks the game loop's write;
`00535bf0` steps it up and down with the messages `Music level up/down to %li`.

## The data (`cat_musicSFX.map`)

| Offset | Content |
|--------|---------|
| `0x00` | magic, two DWORDs, DWORD entry count (1) |
| `0x1c` | entry, 24 bytes |
| `0x34` | sound, 20 bytes: id (2), group count, ..., byte `+0x12` = parameter type (**4**) |
| `0x48` | one 42 byte header per group: sample count, transition count, WORD `+0x16` fade in, WORD `+0x1a` fade out, DWORD `+0x1e` weight |
| after | per group: samples of 16 bytes (track number from 1 in SDT directory order, cumulative weight up to `0xffff`, duration in ms, bank), then transitions of 8 bytes (group from 1, WORD, low, high) |

In the shipped maps every group carries the same transitions, so the value alone names the
next group. Fade in and fade out are 0 everywhere.

The group count and ranges come from each level's map. In the Inc parks, group `N` holds the
tracks named `LevelN-*`; World names are irregular.

| Level | Values per group | Visitors on foot where each group starts | Tracks per group |
|-------|------------------|------------------------------------------|------------------|
| arabian | 0-10, 11-26, 27-42, 43-58, 59-74, 75-90, 91-100 | 0, 22, 54, 86, 118, 150, never | 23, 13, 18, 33, 31, 23, 3 |
| science | 0-10, 11-26, 27-42, 43-58, 59-74, 75-90 | 0, 22, 54, 86, 118, 150 | 13, 11, 27, 14, 28, 25 |
| water | 0-20, 21-39, 40-55, 56-76, 77-90 | 0, 42, 80, 112, 154 | 17, 22, 23, 16, 38 |
| jungle | 0-14, 15-29, 30-44, 45-59, 60-74, 75-90 | 0, 30, 60, 90, 120, 150 | 17, 8, 24, 16, 40, 24 |
| fantasy | 0-12, 13-25, 26-38, 39-51, 52-64, 65-78, 79-90 | 0, 26, 52, 78, 104, 130, 158 | 10, 13, 13, 17, 16, 10, 10 |
| hallow | 0-18, 19-36, 37-54, 55-72, 73-90 | 0, 38, 74, 110, 146 | 13, 12, 34, 15, 12 |
| space | 0-18, 19-36, 37-54, 55-72, 73-90 | 0, 38, 74, 110, 146 | 25, 21, 20, 31, 28 |

The value stops at 89, so arabian's seventh group is never heard in play.

## The voice

Voice vtable `00948e70`.

| Address | Role |
|---------|------|
| `00656fc0` (called at `006a3e42`, `Game_InitGameMode`) | plays sound 2 of `cat_music` and sets parameter 4 to 0 |
| `008a35b0` | voice start: parameter type from sound byte `+0x12`; first group, first track |
| `008a31d0`, `008a5d30` | set parameter: stores the value; **does not cut the track** |
| `008a5c00` | next group: the transition of the current group whose range holds the value. The first call takes group 1 whatever the value. No matching range: the voice waits (flag `0x40`) |
| `008a3cd0` | next track: first whose cumulative weight reaches a 16 bit draw (LCRNG `0x19660d`/`0x3c6ef35f`); with more than two tracks, the position just played is replaced by the next one |
| `008a55a0` | the step: group, track, start |

So a change of crowd is heard when the current track ends (tracks last about 8 to 50 s), with
a straight butt joint and no crossfade.

Not traced: the exact moment `008a55a0` runs relative to the end of the track (at the end, or
queued ahead), and whether the mixer trims the MPEG padding at the joint.

## OpenTPI

`MusicMapFile`, `MusicTracks` and `MusicSequencer` (`OpenTP.Files`) port the data and the
choice; `MusicPlayer.Park.cs` feeds an `AudioStreamGenerator` so tracks join to the sample.
The value is `ParkVisitors.OnFootCount / 2`.

OpenTPI's own choices:

- the next track is chosen 3 s before the current one ends;
- each track is cut to the map's duration, which drops the silent MPEG padding;
- riders are not counted; where the original keeps a rider is not traced;
- damaged tracks are skipped, and a group with none left borrows the next calmer group;
- the random draw is .NET's, not the game's shared generator.

The values 21 and 0 of the attract and park release screens are not wired: the port has no
equivalent screen. Lobby and menu music still plays its tracks in order.

### Damaged archives

In the installs checked on 2026-12-25, `MusicHD.sdt` holds unreadable data for 40 of
arabian's 143 tracks (104 on) and for part of water's 116 (15 tracks from 102 on); `OGData/`
is the same. Science, wIntro and the four World parks are complete. Arabian's group 6 has no readable track, so a
crowded arabian park borrows group 5. Whether another copy of the game has them intact is
not checked.

Tests: `source/OpenTP.Files.Tests/MusicSequenceTests.cs`, `tools/test_music.gd`. On 2026-12-25
the in-game test passed in all seven parks of the two installs (empty park, first group only).
