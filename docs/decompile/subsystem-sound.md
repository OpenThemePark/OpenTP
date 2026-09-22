---
title: Sound System
summary: SFX/speech/music asset loading, positioned sound requests, category handles, and the advisor music system.
kind: reference
status: active
audience: both
last_verified: 2026-09-22
source_paths:
  - OGData/Game.exe
related:
  - index.md
  - subsystem-gamescreen.md
---

# Sound System

> **Scope:** Asset loading plus the confirmed positioned-request wrapper. The runtime audio
> engine is QSOUND / QMIXER.DLL (dynamically loaded via `LoadLibraryA`/`GetProcAddress`).
> OpenTP uses its own audio engine, so final device dispatch remains an external boundary.

---

## File Types

| Extension | Role |
|-----------|------|
| `.wad` | Packed archive containing raw sound samples (same WAD format as graphics) |
| `.sdt` | Sound Data Table — maps sound IDs to BANK entries; per-category |
| `BANK.map` | Maps sound banks to QSOUND channel groups |
| `SFX.map` | Maps SFX IDs to BANK entries |
| `.lip` | Lip-sync data for speech (`\Speech\lips\sp_%04d.lip`) |

Two SDT variants:
- `HD.sdt` — DirectSound / hardware mixing path
- `HW.sdt` — QSOUND hardware mixer path (older path)

---

## Global WAD Files

| Path | Contents |
|------|----------|
| `data\global\sound.wad` | Main sound samples |
| `data\global\speech.wad` | Speech audio |
| `data\global\speech\lips.wad` | Lip-sync data |
| `data\global\speech\lips\` | Per-line `.lip` files: `sp_%04d.lip` |

Path resolution goes through `Config_ResolvePath` before opening.

---

## Sound Category System

Sounds are grouped into named categories. Each category has a file triple:
`<cat>BANK.map` + `<cat>SFX.map` + `<cat>HD.sdt` (or `HW.sdt`)

Known categories (string evidence):

| Category string | Role |
|-----------------|------|
| `cat_ride` | Per-ride-type SFX |
| `cat_rides` | All rides aggregate |
| `cat_globallobbysfx` | Global lobby ambient SFX |
| `cat_locallobbysfx` | Local / per-map lobby SFX |
| `cat_locallobbymusic` | Local lobby music |
| `cat_speech` | Speech audio |
| `cat_music` | Background music |
| `MUSIC` | Music channel label |
| `SPEECH` | Speech channel label |

String addresses:
- `009a7a64` = `cat_ride`
- `009a7a70` = `cat_rideBANK.map`
- `009a7a84` = `cat_rideSFX.map`
- `009a7a98` = `cat_rideHD.sdt`
- `009d5a70` = `cat_globallobbysfx`
- `009d5a88` = `cat_locallobbysfx`
- `009d5aa0` = `cat_locallobbymusic`
- `009d5ab8` = `cat_speech`
- `009d5b04` = `cat_music`

---

## Loading Pipeline

Sound categories are **lazy-loaded per-frame** inside `Sound_Update` (`00657640`), not during
explicit park/ride init. `Sound_Update` detects which categories are needed each frame and
triggers loading on first request. There is no separate "sound init" call from park startup.

Call chain: `GameLoop_Update` (every frame) → `Sound_Update` → `Sound_LoadCategory` (per
category) → `SFX_LoadCategory` → `SFX_LoadFull`.

### Per-category SFX load — `FUN_008a6af0`

```
Config_ResolvePath(sdt_path)
  → FUN_007cf450(&cat_name_str, -1)       // open category table entry
  → FUN_007cf5d0(buf, entry_id)            // read entry
  → FUN_007ccc70(result)                   // some init
  → FUN_007cf3b0("SFX.map", 0)             // find SFX.map in category
  → FUN_007cf5d0(buf2, sfx_entry_id)       // read SFX.map entry
  → vtable +0x1c call (param SFX entry)
  → FUN_008a6c60(...)                      // full load
```

### Full SFX/BANK load — `FUN_008a6c60` (`__thiscall`)

```
Config_ResolvePath(sdt_path)
  → vtable +0x20 call with sdt_path
  → FUN_008a8470(...)                      // check if already loaded
  → Config_ResolvePath(sdt_path again)
  → vtable +0x20 call with "BANK.map"
  → FUN_008a6910()                         // load BANK resource
  → operator_new(0x34) → FUN_0081f750()   // create sound bank object
    vtable: PTR_FUN_00949328 / 00949330
  → FUN_007cf450("data\\", -1)             // open data path entry
  → FUN_007cf600(...)                      // read path
  → vtable +0x1c call (path)
  → vtable +0x20 call with "SFX.map"
  → FUN_008a7b40(...)                      // process SFX.map
  → FUN_008a7d80(...)                      // process SFX.map (2nd pass)
  → FUN_008a9450(9 params from obj+0x9c–0xb8)  // load sound data
  → FUN_008a8450(...)                      // finalize SFX
```

Bank object layout (0x34 bytes):
- `+0x08` = `FUN_008a6910()` result (BANK resource handle)
- `+0x24` = vtable `PTR_FUN_00949328`
- `+0x28` = vtable `PTR_FUN_00949330`

---

## Config Keys (sound settings)

| Key | Role |
|-----|------|
| `MusicEnabled` | Toggle music on/off |
| `SpeechVolume` | Speech volume level |
| `AmbientSfxHandle` | Handle for ambient SFX channel |
| `numAmbientSfx` | Number of ambient SFX entries |
| `DIPMUSIC` | Music dip level |

---

## Debug Strings

- `"Final speech (%li) finished...\n"` — at `009ba304`
- `"Intro, speech status %li, speech num %li...\n"` — at `009ba32c`
- `"Music level down to %li...\n"` — at `009b7dc0`
- `"Music level up to %li...\n"` — at `009b7de4`
- `"PlayMusic"` — at `009960s8`
- `"GlobalSpeech"`, `"LocalSpeech_"`, `"LocalMusic_"` — channel name prefixes at `009a7ea0/c0/d0`

---

## Sound Functions

| Address | Name | Confidence | Role |
|---------|------|------------|------|
| `00657640` | `Sound_Update` | confirmed | Per-frame: lazy-loads categories (ambient/rides/speech/music), ticks sound |
| `00651a80` | `Sound_LoadCategory` | confirmed | Resolves category path, vtable+4 on DAT_00adf080 to load into QSOUND |
| `00652860` | `Sound_PlayAtPos` | confirmed | Guarded positioned category-sound request through device vtable `+0x08` |
| `008a6af0` | `SFX_LoadCategory` | likely | Opens SDT + SFX.map, calls SFX_LoadFull |
| `008a6c60` | `SFX_LoadFull` | likely | Loads BANK.map + SFX.map + sound data |
| `008a6910` | `Bank_Load` | suspected | Loads BANK resource |
| `008a7b40` | `SFXMap_Process1` | suspected | First-pass SFX.map processing |
| `008a7d80` | `SFXMap_Process2` | suspected | Second-pass SFX.map processing |
| `008a9450` | `Sound_LoadData` | suspected | Loads sound data into QSOUND channels |
| `008a8450` | `Sound_Finalize` | suspected | Finalizes SFX setup |
| `008a8470` | `Sound_CheckLoaded` | suspected | Checks if sound bank already loaded |

Call flow: `Sound_Update` → `Sound_LoadCategory` (per category) → `SFX_LoadCategory` → `SFX_LoadFull`

`DAT_00adf080` = shared D3D/QSOUND device object. `Sound_LoadCategory` calls vtable+4 on it to route to QSOUND.

## Positioned category-sound wrapper

`Sound_PlayAtPos` (`00652860`–`006528e7`) returns zero unless globals
`DAT_00adf07c` and `DAT_00adf088` and the requested sound ID are all non-zero. On the
accepted path it builds this 0x1c-byte stack request:

| Offset | Type | Role |
|--------|------|------|
| `+0x00` | pointer | vtable `0093ed3c` |
| `+0x04` | DWORD | category-bank handle |
| `+0x08` | int | sound ID |
| `+0x0c/+0x10/+0x14` | float3 | X/Y/Z, each converted from a signed int with x87 `FILD` |
| `+0x18` | DWORD | zero |

The request and the first caller argument are passed to virtual method `+0x08` on
`DAT_00adf080`; its return value is propagated unchanged. `SoundPlayAtPositionCore`
ports this wrapper as an isolated boundary, but QSOUND/device dispatch is not connected
to the Godot runtime.

---

## Advisor Response System

> **Scope:** This is **not** general park background music. It is the in-game advisor's speech/music pipeline — triggered when the advisor has a response to deliver. General ambient/ride/UI SFX are handled by the category system above.

The advisor response system lives in a static contiguous **0x17c-byte** block at `DAT_00bef068` (zeroed by `AdvisorMusic_Init`, `00715850`), not in a heap-owned `MusicSystem` object. It drives the in-game advisor character: plays a speech sample from `cat_speech` or the scenario music WAD, syncs an animation pose sequence on the advisor model, and lights up a track slot node on the in-world mixer. Its selected entity/channel index is held in `DAT_00bef07c`; the entity provides the material-bearing targets used by the two five-slot tables.

Callers: `FUN_0071ad10` and `FUN_0071a9f0` (advisor response trigger — check `cue_id != 0x3f6` sentinel before firing); `FUN_0054d480` (re-trigger last response on UI click, `param_2 == 0x10004`). `AdvisorMusic_Update` runs every frame from `GameLoop_Update` and the ATM screen loop. The three ambient fill tracks (`0x46e`/`0x46f`/`0x470`) played in `AdvisorMusic_Stop` are inter-response filler, not general park BGM.

### Sound Category Handles

| Address | Category string | Role |
|---------|-----------------|------|
| `DAT_00ae012c` | `cat_speech` | Global speech WAD (advisor voice lines) |
| `DAT_00ae0138` | local music | Scenario-specific music |
| `DAT_00ae0118` | `cat_ambient` | Ambient SFX |
| `DAT_00ae0120` | `cat_rides` | Ride SFX |
| `DAT_00ae0124` | `cat_ui` | UI SFX |
| `DAT_00ae011c` | `cat_kids` | Kids area SFX |
| `DAT_00ae0128` | `cat_staff` | Staff SFX |

Populated by `Sound_LoadCategories` (`00657550`) from two WAD handles at `DAT_00adf620` and `DAT_00adfba8`. Released by `Sound_UnloadCategories` (`006577f0`).

### Music Cue Table — `DAT_00bef1f0`

Stride **0x20** (8 dwords), terminated by sentinel entry with `cue_id = 9999`. Filled at startup by `AdvisorMusic_InitCueTable` (`00708bf0`).

```c
struct AdvisorMusicCue {
    int  cue_id;         // +0x00 — advisor response ID matched by AdvisorMusic_Play
    int  sound_id;       // +0x04 — QSOUND sample ID (e.g., 0x46d, 0x46e…)
    int  speech_ref;     // +0x08 — speech sample index for lip file lookup
    int  anim_type;      // +0x0c — -1 = procedurally generated; ≥0 = canned sequence slot
    int  channel_packed; // +0x10 — high 16: music source (0=global/speech, 1=scenario); low 16: channel slot
    int  special_check;  // +0x14 — 0x29a triggers special path; -1 = normal
    int  extra;          // +0x18 — extended param
    int  sound_group;    // +0x1c — advisor sound group ID (default 0x97)
};
```

`AdvisorMusic_GetSoundGroup` (`00716d10`) looks up `cue_id` and returns the `sound_group` field (default `0x97`).

The `anim_type` field drives which animation path fires in `AdvisorMusic_Play`:
- `-1` → `AdvisorAnim_GenerateSequence(sample_len_ms + 500)` — random pose sequence fitted to sample length
- `≥ 0` → `AdvisorAnim_SetCannedSequence(anim_type - 0x10, ...)` — fixed motion clip

### Advisor Animation Sequence Table — `DAT_00bef134`

Array of up to 19 entries, each a packed int:
- Bits `0x00ff80ffff` — animation slot index (1–10) or `0xf` = end sentinel
- Bits `0x007f0000` — flag for current slot (stored in `DAT_00bef068`)

Written by `AdvisorAnim_GenerateSequence` (`00715ab0`): picks a random slot (1–10) per chunk, fitted to the total sample duration. The first entry is always slot `0xe` (intro pose). `AdvisorMusic_Update` (`00716ed0`) walks this array via `DAT_00bef184` cursor. The transition parameter selected by `AdvisorMusic_TrackAdvance` is read from `DAT_00bef0d0[cursor]`; its exact audio-unit semantics are not yet proven.

### Track Node Table — `DAT_00bef0a0`

Maps `(channel, slot)` → in-world sound node index. Used by `AdvisorMusic_Update` to set/clear mute flag `0x10` on the node (lights up the in-world mixer widget).

Layout (2 channels × 5 slots + 2 master entries):
- `bef0a0` — channel 0 master node (slot = `0xffffffff`)
- `bef0a4` — channel 1 master node
- `bef0a8..bef0b8` — channel 0 slots 1–5
- `bef0bc..bef0cc` — channel 1 slots 1–5

Access formula: `table[channel_slot_packed] = (slot + channel * 5) * 4 + &bef0a4`.

Populated at init by `AdvisorMusic_Init` (`00715850`) via `thunk_FUN_0049a510(channel_obj, 0, slot)`.

### Key Globals

| Address | Role |
|---------|------|
| `DAT_00bef06c` | Current music time reference (ms) |
| `DAT_00bef070` | Sample end timestamp |
| `DAT_00bef074` | Music playing flag |
| `DAT_00bef07c` | Cue-selected entity/channel index (low WORD of cue `+0x10`), used to select material-bearing targets |
| `DAT_00bef080` | Music source: 0 = global (speech WAD), 1 = scenario music |
| `DAT_00bef084` | Active sound ID |
| `DAT_00bef088` | Active QSOUND stream handle |
| `DAT_00bef09c` | Fade-in start timestamp |
| `DAT_00bef0d0..00bef0f4` | Ten per-animation values loaded from the selected entity; consumed by QSOUND dispatch (exact volume semantics not yet proven) |
| `DAT_00bef134` | Current animation/music mode bits selected from the animation-sequence entry and consumed by `AdvisorMusic_TrackAdvance` |
| `DAT_00bef184` | Animation sequence read cursor |
| `DAT_00bef18c` | Track slots per channel (= 5) |
| `DAT_00bef1a4` | Target track slot (next) |
| `DAT_00bef1a8` | Current track slot |
| `DAT_00bef1bc` | Lip-sync script data ptr (malloc'd or static buffer at `DAT_00bf6e50`) |
| `DAT_00bef198` | Pause flag (music timer frozen) |
| `DAT_00bf7240` | Transition/special-mode gate (normal vs special cue mode) |
| `DAT_00bf7241` | Alternate transition gate, set when cue `+0x0c == 0x11` |
| `DAT_009ddbe8` | Last played cue ID (guards re-trigger) |

### Advisor Music Functions

| Address | Name | Confidence | Role |
|---------|------|------------|------|
| `00715850` | `AdvisorMusic_Init` | confirmed | Zeros state block, fills track node table, loads anim weight table |
| `00708bf0` | `AdvisorMusic_InitCueTable` | confirmed | Fills `DAT_00bef1f0` cue table (stride 0x20, sentinel 9999) |
| `00716230` | `AdvisorMusic_Play` | confirmed | Looks up `cue_id`, plays sample, queues lip-sync + anim |
| `00716950` | `AdvisorMusic_Stop` | confirmed | Stops current sample, releases stream, clears state |
| `00716ed0` | `AdvisorMusic_Update` | confirmed | Per-frame: advances anim cursor, manages track-slot mute flags, cross-fades |
| `00716d10` | `AdvisorMusic_GetSoundGroup` | confirmed | Returns `sound_group` field for a `cue_id` (default `0x97`) |
| `00715ab0` | `AdvisorAnim_GenerateSequence` | confirmed | Random pose sequence generator — fills `DAT_00bef134` from duration |
| `00715bc0` | `AdvisorAnim_SetCannedSequence` | confirmed | Loads fixed animation sequence from cue table data |
| `00657550` | `Sound_LoadCategories` | confirmed | Opens two WADs, resolves 6 category handles into `DAT_00ae011c..0x012c` |
| `006577f0` | `Sound_UnloadCategories` | confirmed | Releases all 6 category handles |

Random ambient music (menu/lobby): `AdvisorMusic_Stop` picks one of three tracks `0x46e`/`0x46f`/`0x470` when `DAT_00bf7240` and `DAT_00bf7241` are both clear (non-speech, non-special mode).

### Advisor Mixer Envelopes

`AdvisorMusic_TrackAdvance` (`00715ed0`) controls a local mixer group; its calls are not direct
QMIXER DLL imports. `QMIXER.DLL` and `QSWaveMixSetSourcePosition` appear as dynamic-loader
strings at `00c69f40` and `00c6a030` respectively (`QSWaveMixSetVolume` at `00c69f90`), but the
advisor path stages state in the game-local mixer first.

| Address | Evidence-backed role |
|---------|----------------------|
| `007ba870` | Reconciles mixer source voice count for a 0x54-byte group. `TrackAdvance` uses group 0 and requests `(count, profile)` `(2,0x31)`, `(3,0x31)`, `(0,0x2c)`, `(2,0x2c)`, or `(0,0)`. Profiles are internal IDs, not proven vendor/API handles. |
| `007ba960` | Sets the first timed two-component envelope: `(group, snap, a, b, duration)`. With `snap`, the current pair is initialized immediately; otherwise the prior target is used. Pump `007baac0` linearly interpolates it using the advisor music clock. It is not established as direct volume/gain. |
| `007baa30` | Sets the second timed two-component spatial/pan envelope with the same snap/target/duration mechanics. `007baac0` passes its evolving values to local source-position routine `00659270` at `007bac11`; this supports spatial/pan semantics, not `SetVolume`. |

`TrackAdvance` passes `DAT_00bef0d0[DAT_00bef188]` as `007ba960`'s duration at
`00716054/8f/d7/134`. Its observed envelope pairs include `(0,0)`, `(-0.8,-0.8)` and the spatial
pairs `(+0.6,+0.4)`, `(+0.2,+0.2)`, `(0,0)` with fixed durations `2.0`, `0.2`, and `2.0` on
separate branches. Exact perceptual gain and profile semantics remain unproven.
