---
title: Ride Sign Subsystem
summary: GDI-based ride name rendering into sign1.tga/sign2.tga texture slots, .sgn pre-rendered image cache, Data\Fonts directory, and ride asset table.
kind: reference
status: active
audience: both
last_verified: 2026-12-23
source_paths:
  - OGData/Game.exe
  - source/OpenTP.Files/Formats/Sign/SgnFile.Background.cs
  - scripts/Runtime/Rendering/SignTextRenderer.cs
related:
  - index.md
  - subsystem-ride.md
  - subsystem-simulation.md
---

# Ride Sign Subsystem

> **Scope:** How the game renders ride name text onto in-world sign boards.

---

## Overview

Each ride model may contain two material slots named `sign1.tga` and `sign2.tga`. At park load time, the game replaces those texture slots with dynamically rendered text using Windows GDI, then uploads the result to the renderer. The ride name can be split across two signs if it contains a space.

Pre-rendered cache images (`.sgn` files) can override GDI rendering — the cache is looked up by ride-name hash or by name directly before any rendering occurs.

---

## Data\Fonts Directory

Fonts are loaded from `<exedir>Data\Fonts`. `RideSign_BuildFontPath` (`004cb5c0`) constructs this path from the exe directory obtained via `thunk_FUN_00771380() + 8`, with separator detection (`\\` suffix check).

The actual font-rendering device context is created per sign via `GetDC(DAT_00a2c1e4)` and passed to `thunk_FUN_007b9b00`.

---

## Globals

| Address | Role |
|---------|------|
| `DAT_00a327a4` | Ride asset pointer table (indexed by ride slot) |
| `DAT_00a101e0` | Sign system active flag (`0` = skip all sign rendering) |
| `DAT_00a2c1e4` | Main window HWND (used for `GetDC`) |

---

## Function Reference

### `RideSign_Render` (`004cac10`) — confirmed

Core rendering function. Signature (inferred):

```c
int RideSign_Render(
    int ride_asset_ptr,     // param_1: ride asset (entity+8 → asset)
    char *engine_tex_ptr,   // param_2: engine ptr + 0x3e0
    char *name_override,    // param_3: optional name override or NULL
    char *font_path,        // param_4: Data\Fonts path
    char *name_line1,       // param_5: first name string (split on space for 2-line)
    char *name_line2        // param_6: second line or NULL
);
```

**Algorithm:**
1. If `param_6 == 0`, searches `param_5` for a space: left part → `local_860` (line 1), right part → `local_660` (line 2). Otherwise uses `param_5`/`param_6` as-is.
2. Walks the ride model's material list (count at `asset[0x36]`, stride `0x10` per entry):
   - Bit `0x8` on material flags → sign1 slot (already loaded)
   - Bit `0x10` → sign2 slot (already loaded)
   - Otherwise, checks material name string against `"sign1.tga"` / `"sign2.tga"` (via `FUN_008733a0`)
3. If exactly 2 sign slots found and neither already loaded (`local_a94 == 0`):
   - Calls `thunk_FUN_006e47f0(&local_a9c, 2)` — assigns sign IDs
   - Sets slot IDs into the sign objects at `+0x12`
   - Sets flag `0x2` on both slots
4. Looks up `.sgn` cache file:
   - Path: `"<exedir>/<hash>.sgn"` (hash from `thunk_FUN_00448b60(name)`)
   - Fallback: `"<exedir>/<name>.sgn"`
   - Checks via `thunk_FUN_004d9d20`
5. `GetDC(DAT_00a2c1e4)` → `thunk_FUN_007b9b00(hDC, &params)` — GDI text render
6. `ReleaseDC(...)` → `thunk_FUN_007b98e0(param_4)` — release
7. Sets `0x8000` on ride material flags and `0x8000000` on ride asset `+4` flags
8. Returns 1 on success, 0 on failure

Error path: if only 1 sign slot found, logs `"Ride %s does not have correctly ..."` via `thunk_FUN_004d15e0`.

**GDI render params struct** (at `&local_a84` on stack, 7 fields):
| Offset | Value |
|--------|-------|
| +0 | ptr to `local_860` (line 1 wchar buffer) |
| +4 | ptr to `local_660` (line 2 wchar buffer) |
| +8 | sign1 slot data `+0x12` |
| +c | sign2 slot data `+0x12` |
| +10 | `0x80` (width?) |
| +14 | `0x80` (height?) |
| +18 | quality/mode: 2 if `DAT_00be2384==2`; else `(DAT_00be2384!=3)+1` |

---

### `RideSign_BuildFontPath` (`004cb5c0`) — confirmed

Builds `<exedir>Data\Fonts` into a caller-supplied buffer. Returns 1.

---

### `RideSign_LoadBySlot` (`004cb640`) — confirmed

Loads the sign for the ride at index `param_1` in `DAT_00a327a4`.

1. Calls `thunk_FUN_005df6d0()` — renderer/D3D check
2. Reads `*(int *)(param_1 + 0x28)` as font/sign asset reference
3. Guards on `DAT_00a101e0 == 0` (returns 1 immediately if sign system disabled)
4. Constructs font path, looks up ride asset, calls `RideSign_Render`
5. Sets `0x8000000` on asset `+4` flags

---

### `RideSign_LoadBySlotNamed` (`004cb760`) — confirmed

Like `RideSign_LoadBySlot` but accepts explicit name params `(param_2, param_3, param_4, param_5)` passed through to `RideSign_Render`. Used when the caller controls the display name.

---

### `RideSign_LoadAll` (`004cb870`) — confirmed

Walks the entity list at `DAT_00aa1484 + 0x1eab88`. For each ride entity whose asset lacks flag `0x8000000`, constructs the font path and calls `RideSign_Render` to populate sign textures.

Called once at park load completion after all ride assets are placed.

---

## Sign Slot Layout (in ride model material list)

Material list base: `asset → [0x8] → [0x4] → at +0x50` (ptr to material array), `+0x54` (flags array). Count at `+0x36`.

| Flag bit | Role |
|----------|------|
| `0x8` | Material is sign1 slot (already assigned) |
| `0x10` | Material is sign2 slot (already assigned) |
| `0x2` | Mark slot as pending render (set during `RideSign_Render`) |
| `0x8000` | Sign texture has been rendered (set on success) |

Material name strings compared against `"sign1.tga"` and `"sign2.tga"`.

---

## Painted board inside `.sgn` (confirmed from shipped data)

The two letter colour ramps start at `0x3a1` (12-byte header: width, height, 4;
ARGB pixels). Many signs carry one more block after them, the board the letters
are painted on. It is a `.wct` picture behind a 36-byte header:

| Offset | Content |
|---|---|
| `0x00`, `0x04` | width, height (256x128, or 128x128) |
| `0x08` | 4 (channel count) |
| `0x0c`..`0x18` | float dequantisation scales for Y, Cb, Cr, A |
| `0x1c`, `0x20` | colour and alpha chunk sizes |
| `0x24` | the two `BILZ` chunks, half-scale WCT coding |

Channels are stored blue first (checked against a screenshot of the Space gate).
A sign split over `sign1`/`sign2` shows the left and right halves. All shipped
`.sgn` files decode; the gates of jungle, hallow, space and fantasy, their
`sign1` features, the lobby islands and a few rides have a board, most other
signs do not.

OpenTPI: `SgnFile.DecodeBackground`, composed under the lettering by
`SignTextRenderer`. The native function that reads the block was not located.

The island parks' gates are lettered with the lobby island's name: their gate ids
are the same as the Theme Park Inc parks', whose names the sign table holds.

---

## .sgn File Cache

Pre-rendered sign images bypass GDI rendering. Two lookup paths attempted in order:

1. `<exedir>/<name_hash>.sgn` — hash via `thunk_FUN_00448b60`
2. `<exedir>/<name>.sgn` — literal name

If either exists, it is loaded via `thunk_FUN_007b8ff0` + `thunk_FUN_007b9310` before the GDI render path.
