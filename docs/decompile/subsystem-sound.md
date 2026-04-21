---
title: Sound Asset Loading
summary: How SFX, music, and speech assets are loaded from WAD/SDT/BANK/map files. Engine is QSOUND (QMIXER.DLL, dynamically loaded) — not documented here.
kind: reference
status: active
audience: both
last_verified: 2026-04-21
source_paths:
  - OGData/Game.exe
related:
  - index.md
  - subsystem-gamescreen.md
---

# Sound Asset Loading

> **Scope:** Asset loading pipeline only. The runtime audio engine is QSOUND / QMIXER.DLL
> (dynamically loaded via `LoadLibraryA`/`GetProcAddress`). OpenTP uses its own audio engine;
> only the file formats and loading paths matter here.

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
