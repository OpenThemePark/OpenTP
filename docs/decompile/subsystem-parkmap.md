---
title: ParkMap
summary: Layout and accessor functions for the 1.9 MB park map block (DAT_00aa1484). Tile grid, path nodes, and supporting sections.
kind: reference
status: active
audience: both
last_verified: 2026-12-25
source_paths:
  - OGData/Game.exe
related:
  - index.md
  - subsystem-simulation.md
  - subsystem-gamescreen.md
---

# ParkMap

> **Scope:** Internal memory layout of the 0x1EAB90-byte park map block and `.SAM` file loading.
> Terrain heights and path flags live in a separate scenario config object (`DAT_00a2b1e4`), not in this block.

---

## Overview

The park map is a single contiguous 0x1EAB90-byte (~1.9 MB) allocation stored at `DAT_00aa1484`.
Debug name in the executable: **"World_Struture"** (typo for "Structure") at `009d545c`.

Allocated by `ParkMap_Create` (`00428440`), constructed by `ParkMap_Init` (`006474c0`),
finalised by `ParkMap_PostInit` (`00647680`).

---

## Section Layout

| Offset | Size | Count | Stride | Role |
|--------|------|-------|--------|------|
| `+0x000` | 0x418 | — | — | **Header** — dimensions, scenario flags |
| `+0x418` | 0x48 | 1 (sentinel) | 0x48 | Tile index-0 sentinel (null tile) |
| `+0x460` | 0x120000 | 0x4000 | 0x48 | **Section A — Tile grid** (indices 1–0x4000) |
| `+0x120438` | 0x28 | 1 (sentinel) | 0x28 | Path-node index-0 sentinel |
| `+0x120460` | 0xA0000 | 0x4000 | 0x28 | **Section B — Path nodes** (indices 1–0x4000) |
| `+0x1C0460` | 0x1104 | — | — | Gap / fixed structure (not yet identified) |
| `+0x1C1564` | 0x28000 | 0x4000 | 10 | **Section C — MapEffect array** (5 shorts per entry) |
| `+0x1E9564` | 0xB4 | — | — | Gap / fixed structure |
| `+0x1E9618` | 0x1548 | 0x96 | 0x24 | **Section D — Ride Rating Summary Cache** (150 entries × 0x24 bytes; built by `RideRating_BuildCache`) |
| `+0x1EAB60` | 0x30 | — | — | **Footer / flags** |

Total: `0x1EAB90` bytes.

---

## Header (`+0x000`–`+0x418`, 0x418 bytes)

### Structure

The header is a C++ object with MSVC multi-inheritance layout. `ParkMap_VtableInit` (`00630830`)
calls `FUN_0086ff04(ptr, 0x20, 0x20, ...)` — a standard MSVC multiple-inheritance vtable setup
that writes two vtable pointers into the first 0x20 bytes.

Three sub-objects are initialised by `ParkMap_Init` before the section arrays:

| Init fn | Address | ParkMap offset | Size | Role |
|---------|---------|---------------|------|------|
| `ParkMap_VtableInit` | `00630830` | `+0x000` | ~0x20 | MSVC multi-inheritance vtable header |
| `GameTime_Construct` | `00607e90` | `+0x428` | 0x20 | In-game clock state |
| `FUN_005bc640` | `005bc640` | `+0x44c` | 0x10 | Small state sub-object (initial state = 5) |

`ParkMap_Init` saves `this` in ESI; the constructor call at `006474e7` loads
`ECX=ESI+0x428` and calls thunk `00403a44 -> 00607e90` at `006474f1`. The state
sub-object uses `ECX=ESI+0x44c` at `006474f6` before thunk `004061c2 -> 005bc640`
at `006474fc`. The vtable initializer receives the ParkMap base in ECX and is
thunked through `00402a1d -> 00630830` at `006474e0`. Thus GameTime is at
`ParkMap+0x428`, after the `0x418` header and before the section arrays beginning
at `+0x460`.

### GameTime sub-object (8 DWORDs)

Initialised by `GameTime_Construct` (`00607e90`):

| Field index | Constructor result | Serialized field / role |
|-------------|--------------------|-------------------------|
| `[0..1]` (`+0x00`) | FILETIME for 2000-01-01 00:00:00 | `mFunnyTimeStart` |
| `[2..3]` (`+0x08`) | FILETIME converted from `GetLocalTime()` | `mSessionStart` |
| `[4]` (`+0x10`) | `0` | `mMonthAtLastUpdate` (zero-based) |
| `[5]` (`+0x14`) | `0xFFFFFFFF` | `mDayAtLastUpdate` (unset sentinel) |
| `[6]` (`+0x18`) | `0` | `mYearAtLastUpdate` |
| `[7]` (`+0x1c`) | `15000` | `mFunnySecsPerRealSec` |

`GameTime_Construct` (`00607e90`) first calls `FUN_007d9140` with `ECX=this+0` and
2000-01-01, setting `mFunnyTimeStart`; it then obtains local time and calls the helper
with `ECX=this+8`, setting `mSessionStart`. `GameTime_SaveLoad` (`00607f70`) names and
serializes these fields. Thus the current local time is the session-start timestamp,
not the funny-time origin; the value `15000` at `+0x1c` is the funny-seconds-per-real-
second scale, not a bank balance.

The ParkMap archive wrapper `FUN_005d6500` calls `GameTime_SaveLoad` with
`ECX=ParkMap+0x428` at `005d6537`–`005d653d`; it calls the neighboring sub-object
at `+0x44c` afterward. Both map archive paths route through thunk `00408e31`:
save-side `FUN_0064a230` pushes mode `1` at `0064abff` and calls it at `0064ac08`;
load-side `FUN_0064bc00` initializes `EBX=0` at `0064bc28`, pushes that mode at
`0064c57d`, and calls it at `0064c581`. `GameTime_SaveLoad` reads
or writes its six fields individually, in order `mFunnyTimeStart`, `mSessionStart`,
year, month, day, scale; it returns failure at the first failed field/size check.
No rollback is visible in that method or its wrapper, so a failed load is not an
all-or-nothing transaction. This native archive is not yet mapped to TPWS
`save.Clock.RawValue`: the current `TpwsSaveFile.ParseClockChunk` exposes the
first DWORD of its separate `Clock`/`KOLC` chunk as a signed raw value, and the
LevelLoader adapter stores/logs it without restoring these six fields or
`mGameTick`.

### State sub-object (4 DWORDs)

Initialised by `FUN_005bc640`:

| Field index | Initial value | Role |
|-------------|--------------|------|
| `[0]` | `5` | Initial state enum |
| `[1]–[3]` | `0` | — |

### Map dimensions

Map dimensions are **not** inside this block. They live in a separate scenario config object:

| Address | Field | Role |
|---------|-------|------|
| `DAT_00a2b1e4 + 0x6c + 0x18` | int | Map width (columns) |
| `DAT_00a2b1e4 + 0x6c + 0x1c` | int | Map depth (rows) |
| `DAT_00a2b1e4 + 0x6c + 0x28` | float* | Heightmap pointer — `float[row*(width+1)+col]` |
| `DAT_00a2b1e4 + 0x6c + 0x2c` | ushort* | Path flags pointer — directional bits per tile |
| `DAT_00a2b1e4 + 0x6c + 0x94` | ptr | Lookup table |

Two globals cache the logical extents for the tile-address clamping in `Tile_GetByCoord`:

| Global | Role |
|--------|------|
| `DAT_00a2abe4` | Map logical width (columns) |
| `DAT_00a2ac44` | Map logical height (rows) |

---

## Terrain / Height System

> **Separate from ParkMap.** Heights are not stored in the tile grid. The terrain is a separate
> object pointed to by `DAT_00a2b1e4 + 0x6c`.

### Scenario config object (`DAT_00a2b1e4`)

| Field | Role |
|-------|------|
| `+0x6c` | ptr to terrain sub-object |
| `+0x78` | terrain mesh object (passed to `Terrain_UpdateVertexColors`) |

### Terrain sub-object layout

Pointer chain: `*(int *)(DAT_00a2b1e4 + 0x6c)`.

| Offset | Type | Role |
|--------|------|------|
| `+0x06` | ushort | Total cell count (width × height) — used by flag-reset loop |
| `+0x08` | float | World X origin of grid corner (0,0) |
| `+0x0c` | float | World Z origin of grid corner (0,0) |
| `+0x10` | float | Cell scale X — **10.0 world units per tile column** |
| `+0x14` | float | Cell scale Z — **10.0 world units per tile row** |
| `+0x18` | uint | Grid width (columns, e.g. 128) |
| `+0x1c` | uint | Grid depth (rows, e.g. 128) |
| `+0x28` | float\* | **Heightmap** — `float[(width+1) × (height+1)]` corner grid |
| `+0x2c` | uint\* | **Path/tile flags** — `uint32[width × height]`, one entry per cell |

### Coordinate system

Each map tile is **10×10 world units**:

```
world_x = col * 10.0 + origin_x
world_z = row * 10.0 + origin_z
```

### Heightmap origin — `<level>\Terrain\base.md2`

The heightmap (and the entire terrain sub-object) is **embedded in `base.md2`** — a custom
proprietary format (magic `0x1cd15d46`, not Quake2 MD2). The file is a flat binary blob with
self-relative pointers: all internal offsets are 0-based from the buffer start and patched at
load time by adding the buffer's load address.

Load chain:

```
FUN_004a4dd0 (terrain loader)
  → FUN_004c2080("Base", …, &DAT_00a2a47c)          // locate + load base.md2
      → FUN_004d7830(path, …)                        // open + read raw bytes
          → FUN_004d6f20(path, flags)                // parse magic, patch pointers
              magic check: file[0] == 0x1cd15d46
              piVar13[0x1b]  ←  terrain sub-object (0x1b*4 = 0x6c offset)
              terrain_obj+0x28 += load_base          // fix up heightmap ptr
              terrain_obj+0x2c += load_base          // fix up path-flags ptr
  → DAT_00a2b1e4 = *(*(DAT_00a2a47c + 8) + 4)       // cache scenario config ptr
  → DAT_00a2b214 = *(terrain_obj + 0x2c)             // cache path-flags ptr
```

**The float corner grid is baked into `base.md2`.** It is not read from `Base.map` (which
contains per-tile byte flags, not floats) or `base.lnd` (which is procedural texture data).

`base.md2` format notes:
- Magic: `0x1cd15d46` at byte 0.
- Version: `int` at offset 4 (valid: `>= 0xdd`; `0xde` seen in the field).
- Terrain sub-object at `file[0x6c]` (i.e. `int*` field index `0x1b`).
- All internal pointers stored as file-relative offsets; patched by `FUN_004d6f20`.

### Heightmap layout

The heightmap is a **corner grid** — shared between adjacent tiles. A `width × height` tile map
has `(width+1) × (height+1)` height values (one per grid vertex / corner).

```c
height_index = row * (width + 1) + col;   // col and row are corner indices in [0, width] × [0, height]
float h = heights[height_index];
```

Each tile has 4 corners: `(col,row)`, `(col+1,row)`, `(col,row+1)`, `(col+1,row+1)`.

### Height sampling (`Terrain_GetHeight`)

`Terrain_GetHeight(float world_x, float world_z) → float`

1. Bounds-check world coordinates against `width×10` and `height×10`.
2. Compute cell: `col = floor(world_x / 10)`, `row = floor(world_z / 10)`.
3. Compute intra-cell fractions: `fx = frac(world_x / 10)`, `fz = frac(world_z / 10)`.
4. Read diagonal split bits from `path_flags[col + width*row]`.
5. Determine which triangle the sample point falls in.
6. Return **bilinear (barycentric) interpolation** of the 3 relevant corner heights.

`Terrain_GetHeightEx(world_x, world_z, above_terrain_flag)` is the same but:
- If `above_terrain_flag == 0` and `path_flags & 1` → returns special height `_DAT_0093afc0` (water/impassable).

### Path/tile flags per cell (`uint32`)

Array base: `*(int *)(terrain + 0x2c)`. Index: `col + width * row`. Stride: 4 bytes.

Also aliased as `DAT_00a2b214` (used directly in `Terrain_UpdateVertexColors`) and
`*(ptr at DAT_00a2a41c + 0x2c)` (original copy from SAM; used in `Terrain_ResetDiagonalFlags`).

| Bits | Meaning |
|------|---------|
| `0x0001` | Water / impassable (triggers special height in `Terrain_GetHeightEx`) |
| `0x0004` | Diagonal cut orientation (**A**: lower-left ↔ upper-right) |
| `0x0800` | Secondary diagonal selector (determines A vs B cut in `Terrain_GetHeight`) |
| `0x1000` | Corner shade flag — top-left vertex darkened |
| `0x2000` | Corner shade flag — bottom-left vertex darkened |
| `0x4000` | Corner shade flag — top-right vertex darkened |
| `0x8000` | Corner shade flag — bottom-right vertex darkened |
| byte+1 `0x10` | Path connection — right neighbour |
| byte+1 `0x20` | Path connection — left neighbour |
| byte+1 `0x40` | Path connection — down neighbour |
| byte+1 `0x80` | Path connection — up neighbour |
| byte+1 `0x30,0x50,0xa0,0xc0` | Diagonal path connections |

Corner shade flags are written by `Terrain_UpdateVertexColors` to darken terrain under trees/buildings.
Path connection bits are recalculated by `Terrain_UpdatePathFlags` after every tile placement or demolish.

---

## Placed objects on sloped ground

Static reading of `Game.exe` (2026-12-22). No instruction found that writes the corner heightmap after load. The object's ground plate is deformed, and it replaces the floor under it.

- Placement (`004c3710`) takes the height from `004c9b60`: (minimum + maximum) / 2 of the corner heights under the occupied footprint tiles.
- `004c9ed0` puts the model origin on a grid corner: `X = column * cellSizeX + originX`, `Z = row * cellSizeZ + originZ`. Models are authored from that corner (base plate `x 0..width`, `z 0..depth`, parts centred over it).
- When the object type is prepared, `004cf450` marks the footprint boundary edges (table `00a414dc`, 40 x 40) and calls `004ce600` in collect mode. It records base vertices that lie on those edges at model height 0: grid corners for the main pass (tolerance 0.01), any point on a grid line (tolerance 0.1) for mesh records flagged `0x40`. Model flag `+0x30 & 0x100` records every corner.
- At placement, `004ce470` calls `004ce600` in apply mode: each recorded vertex gets `Y = terrain height at its XZ - object height + Y`. Meshes flagged `0x20000` are draped entirely. That flag comes from bit `0x10000` of the model's per-node table (`+0x7c`, count `+0x48`, 20 bytes per entry), translated by `00499720`.
- Plate tiles are triangle fans around a vertex one unit inside the tile. That vertex stays at the object height, so the slope to the rim is one unit wide.
- The footprint loop of `004c3710` then rewrites the occupied tiles (`flags & 6 | shape bits | 0x281`, which sets the cutout bit `0x1`), and `006e41f0` (called from `004c3710`, failure message "Could not blend base for ride") builds blended textures for them.

OpenTPI runtime:

- A model that the loader did not centre has its origin placed on the footprint's grid corner (`LevelLoader.PlacedCatalogObjects.cs`), at the native (minimum + maximum) / 2 height.
- `LevelLoader.BaseConform.cs` moves base vertices on the footprint rim to the terrain and keeps them there across animation poses. It takes every rim vertex on a grid line, not only the corners, and does not drape `0x20000` meshes.
- The same file reshapes the floor under the footprint. Tiles the plate covers are redrawn from the plate's triangles with their ground texture, instead of the native blended textures. Other footprint tiles keep their quad, with vertices inside the footprint at the object height. Freeing the object restores the floor. The heightmap used by gameplay code is unchanged.
- Drawn seams (OpenTPI choice, not read from `Game.exe`): floor tiles, `base.MD2`, ground plates and floor underlays are separate meshes, and steps of 0.01 to 0.12 world units or a 0.027 horizontal inset showed the sky between them. Floor corners take the `base.MD2` height within 0.15; placed plate rims go to the drawn floor height and snap onto grid lines within 0.1; map obstacle plates (science bridge: 0.12 under its east bank) are lifted onto the floor on grid lines. Animation poses and brightness rebuilds keep these offsets.
- Obstacle tiles (SAM `Shape`, then `AfterShape` once the script has cleared the obstacle) refuse objects, paths and queues (`ParkTerrainRuntime.SetObstacleTiles`). The owner reports that the original refuses them; the native check has not been read.
- Terrain flag `0x1` (water, cliffs, walls) and the cells outside the park's own range refuse construction.
- Mission land outlines are anchored two rows beyond entrance B `+(3,0)`; see [Theme Park Inc mission land](#theme-park-inc-mission-land).
- The hoarding brightness mask now reaches `base.MD2` (boundary walls, river): its idle clip moves no vertex, so the pose upload skipped the recolour.

## Ride queues

Static reading of `Game.exe` (2026-12-22).

- `0065cd80` loads the models of the level's `queue.wad` into the table at `009d6048`: `quedead`, `quedead`, `questra`, `quebnd2`, `quebnd1`, `queend`, `quebin1`, `quebin2`. `0065cea0` places one with rotation `(360 - angle) % 360` through `004c3710` (flags `0x33a`).
- `0067fb80` / `0067fce0` update one cell. `0067ee90` picks piece and angle from the cell's neighbour mask (cell `+0xc`): queue table `009d5c90`, path table `009d5d18`. Bits: `0x01` row - 1, `0x04` column + 1, `0x10` row + 1, `0x40` column - 1. The bit assignment matches the rail openings of the models.

| Piece | Mask (angle) |
|---|---|
| `questra` | `0x11` (0), `0x44` (90) |
| `quedead` | `0x10` (0), `0x40` (90), `0x01` (180), `0x04` (270) |
| `quebnd2` | `0x14` (0), `0x50` (90), `0x41` (180), `0x05` (270) |

- Under further direction tests a bend becomes `quebnd1`. A queue cell that joins a path cell takes the piece three indices up: `queend`, `quebin1`, `quebin2`.
- Cell `+0xd` (`0065cc40`) is a direction byte; `005d92e0` returns the neighbour in that direction.
- Leaving the queue tool sets `m_bFlashUnconnectedExit` (ride `+0x12f`, set in `004d2d20`, saved by `005dc430`). While `005e0940` finds no connection, `005e4ae0` adds a square dynamic face (`00687970`) on the neighbour of queue cell ride `+0x48`. Faces of kind 1 are drawn for 7 counter steps and skipped for 2 (`00687753`).

OpenTPI runtime (`ParkTerrainRuntime.Queues.cs`, `LevelLoader.QueuePieces.cs`, `ParkCursorController.Queue.cs`):

- The fixed path tiles before the park gate (map value `8`) cannot be removed; new paths may start on them, cross them and end on them.
- Only objects with `Info.HasQueue` (the rides) get a queue; shops, sideshows and features get a plain path stub. Placing a ride with a separate entrance lays the first queue tile and opens the queue tool. A click extends the queue in a straight stroke from its end. Escape leaves the tool and keeps the tiles; clicking the end again resumes.
- The straight piece's arch is turned away from the ride, and `quebnd1` is used for bends that turn anticlockwise. Both are OpenTPI choices: the native bend and arch tests are not reconstructed.
- Queue models are centred on their tile and draped on the floor. The native ground texture under a queue cell is not reproduced.
- The red selector flashes on the last tile of an unfinished queue, and on the exit tile while no path tile touches it, with the 7:2 pattern at an assumed 30 steps per second. The placement follows how the original game looks to a player; the static reading above puts the face on a neighbour named by the queue cell's direction byte, so which cell ride `+0x48` holds is not settled (partial).
- Connecting a queue plays `connectPath`, turns the view toward the exit (Camera option, off by default; up to 180 degrees) and draws the exit path. Turning back once the exit reaches a path is a requested difference from the original.
- Demolishing a queue tile removes it and every tile beyond it; demolishing the ride removes the queue.
- `tools/test_ride_queue.gd` drives the whole sequence with mouse clicks.
- Path and queue previews are blue up to the first tile that refuses the stroke, red from there on. Over an attraction the tiles lie on top of its model. Both follow a capture of the original game; the native height rule is not reconstructed, OpenTPI uses the top of the model.
- The Delete key selects the demolition tool. Its preview also covers each touched attraction and its queue. The ride's exit path stays unless it is inside the selection.

## SAM File Loading

The park map is populated from `.SAM` level files by `ParkMap_LoadSAM` (`00648070`).

### File paths

| Condition | Path |
|-----------|------|
| Offline mode | `data\levels\Standard.sam` |
| Online mode | `data\levels\online\Standard.sam` |
| Level-specific | `sprintf(buf, "%s%s%s", param_2, "Standard.sam", ...)` |

Path resolution goes through `Config_ResolvePath` before opening.

### 13 subsystem blocks

`ParkMap_LoadSAM` loads 13 fixed-size blocks in order (`local_4` = 0–0xc), writing a status
ushort to the footer for each.

| `local_4` | Footer | Block | Handler | Role |
|-----------|--------|-------|---------|------|
| 0 | `+0x1EAB4C` | `0x1AC` | `StaffEventManager_Construct` (`00632270`) | ch 9: staff strikes plus guard/security events; 7 subscriptions (0xc/0xe/0x2a/0x2b/0x21/0x23/0x24); six strike records at +0x15c |
| 1 | `+0x1EAB4E` | `0x18` | `SAMBlock1b_Init` (`005da920`) | ch 10: single event queue ch.7; sets +0x14=0 |
| 2 | `+0x1EAB50` | `0x118` | `MusicSystem_Init` (`00717650`) | ch 0xb: 8 track slots (stride 0x18); zeros +0xe0/0xe8/0x100 |
| 3 | `+0x1EAB52` | `0x830` | `RideTypeTable_Init` (`00635180`) | ch 0xc: 900-byte ride-type objects at `DAT_00a09728` (indices 0x18/0x19/0x1b) |
| 4 | `+0x1EAB54` | `0x22878` | `PlacedEntities_Init` (`005ac390`) | ch 0xd: 0x400 entity slots + 4 special + 22 table; −1M.0f unplaced sentinels |
| 5 | `+0x1EAB56` | `0x2508` | `Research_Init` (`0061bb30`) | ch 0xe: **Research** system — 2×20-WORD sub-arrays at +0x24/0x4c; 7-slot research-category pool at +0x2480; manages scientists/researchers, research rooms, ride/shop unlock |
| 6 | `+0x1EAB74` | `0x18` | `SAMBlock6b_Init` (`006399b0`) | ch 0x17: sets state field to 3 |
| 7 | `+0x1EAB58` | `0x80` | `WeatherSystem_Construct` (`00641420`) | type-`0x0f` weather singleton: monthly scheduling/current-weather records and message-`0x0c` subscription |
| 8 | `+0x1EAB5A` | `0x130` | `AdmissionFee_Init` (`005bfb70`) | ch 0x10: entrance fee tiers (log: "Admission fee set to %d"); 3 event queues |
| 9 | `+0x1EAB5C` | `0x14` | `EventSystem_Init` (`0063a060`) | ch 0x11: 13-channel event dispatch hub (0x7/0x8/0xf/0x12/0x13/0x21–0x24/0x27/0x2a/0x2b) |
| 10 | `+0x1EAB6A` | `0x5D8` | `SAMBlock10_Init` (`005c7400`) | ch 0x13: **Challenges** — 10 challenge slots × 0x90 bytes at +0x18 (stride 0x24 DWORDs); 4 event queues ch 0x20/0xb/0x11/0x7; populated from `data/challenges.sam` by `Challenges_LoadFromSAM`; prerequisites validated by `Challenges_ValidatePrerequisites` |
| 11 | `+0x1EAB72` | `0x30` | `ShowcaseAnim_Init` (`005d0090`) | ch 0x16: **Park Showcase Animation** — clears playing flag `DAT_00a9d230`; race-mode flag `DAT_00a9d255`; park-opening featured-ride cinematic |
| 12 | `+0x1EAB6C` | `0x1C` | `SAMBlock12_Init` (`005eedd0`) | ch 0x15: **Park Entry/Gate** — 5 event queues ch 0x23–0x26/0x29; sets +0x1a=1; mode-gated `ParkEntrance_PostInit` (`005eef60`) sets up 5 entrance configurations, creates World object `DAT_00bfc484` (0x4740B), fires event 0x1e3 |

**Post-block sequence** (after all 13 blocks):

1. `SAMPostBlock_Init` (`0061bbd0`) — **Park attraction tracker/rating**: ch 0x11/0x27/0x21; checks available entity count via `ParkStatistics_CountActiveSupportedEntityType(8)`; calls `ParkRating_BuildRideList` (`0061c9e0`) to iterate ride-type table and compute 7-slot weighted percentages at +0x2478; calls `ParkRating_ScoreByCategory` (`0061cd80`) to find best-rated ride per category (6 categories × 0x10 bytes at +0x2484)
2. `SharesGame_Init` (`00620930`) — **"Shares Game Init"**: stock market for online mode; sets share price from `DAT_00a0216c/68/70`
3. Vehicle-type registration loop (`thunk_FUN_0043c6b0`/`thunk_FUN_0043c6d0` iterator): compares each SAM record's discriminator string at record `+0x4e4` to four **runtime-supplied discriminator pointers** in this strict order: `DAT_00ad40a0`, `DAT_00aa15f8`, `DAT_00aa1118`, `DAT_00aa14f0`. `FUN_00870578` returning zero is a match; the `if/else-if` chain admits at most one registration per record. A match allocates 0x148 bytes and calls the common constructor `005db1b0` with flag 1, the record's leading WORD, and two zero arguments. The first match stores the returned WORD at `ParkMap+0x1eab66`; the third at `+0x1eab70`; the second and fourth have no visible footer-handle store. All four globals are zero in the executable image and have no statically recoverable direct writer, so their names/type values remain unproven. The separate `"coaster"` literal at `009a7b4c` belongs to UI/config code (`00430c20`), not this registration path.
4. `thunk_FUN_00693270` — peep AI init (sine table + GlobalAlloc collision buffers)
5. `thunk_FUN_0063eaa0` — steering behavior registry ("avoid_walls", "follow_path", "separation")
6. Sets sub-mode `+0x1eab78 = 0` (loading complete)

On entry, `+0x1EAB78` is set to `1` (sub-mode = loading). On successful completion it is set to `0`.

---

## Section A — Tile Grid

**128-column row stride.** Indices are computed as `row * 128 + col + 1` (1-indexed).
Index 0 is the null/sentinel tile at `+0x418`.

### Tile address formula

```c
tile_ptr = DAT_00aa1484 + 0x418 + tile_index * 0x48;
// For a (col, row) coordinate:
tile_index = row * 0x80 + col + 1;
tile_ptr   = DAT_00aa1484 + 0x418 + tile_index * 0x48;
// Field +N:
tile_field = DAT_00aa1484 + 0x418 + N + tile_index * 0x48;
```

### Tile entry layout (stride 0x48 = 72 bytes)

Field names confirmed from `Tile_SaveLoad` (`005c18b0`) and `Tile_LitterSaveLoad` (`005d8580`).

| Offset | Size | SAM field name | Role |
|--------|------|---------------|------|
| `+0x00` | ushort | — | Tile ID — `0x423F` = null sentinel |
| `+0x02` | byte | — | Init type code (`1` = empty) |
| `+0x03` | byte | — | — |
| `+0x04` | 4 | `mMeshInstance` | Mesh instance handle for rendered tile object |
| `+0x08` | 4 | `mType` | **Tile type enum** (see codes below) |
| `+0x0C` | 1 | `mNeighbours` | Neighbour connection bits (path routing) |
| `+0x0D` | 1 | `mDirection` | Tile rotation / orientation |
| `+0x0E` | 2 | `mFlags` | **Flags word** — bit-tested/cleared by `Tile_FlagsTest`/`Tile_FlagsClear` |
| `+0x10` | 2 | `mParentID` | **Associated entity/ride slot index** — indexes `DAT_00aa18b0` entity table |
| `+0x12`–`+0x13` | 2 | — | Padding |
| `+0x14` | 12 | `mTileData` | 12-byte tile-type-specific data block |
| `+0x20` | 2 | `mOverlapCounter` | **Occupancy counter** — decremented when tiles removed; `0xFFFF`=full |
| `+0x22` | 1 | `mHoardingNeighbours` | Hoarding / fence connectivity bits |
| `+0x23` | 1 | — | Padding |
| `+0x24` | 4 | `mIsObstacle` | Obstacle flag / occupant presence flag |
| `+0x28` | 2 | `mWho` | Entity/peep index currently occupying this tile |
| `+0x2A` | 1 | `mStatusFlags` | Status flags byte |
| `+0x2B` | 1 | — | Padding |
| `+0x2C` | 4 | `mLitterScript` | Litter script handle |
| `+0x30` | 4 | `mLitter` | Litter object handle |
| `+0x34` | 2 | `mLitterCollector` | Litter collector entity index |
| `+0x36`–`+0x37` | 2 | — | Padding |
| `+0x38` | 4 | `mTimeMarkedForLitterCollection` | Timestamp when tile was flagged for litter collection |
| `+0x3C` | 4 | `mLitterScript` (2) | Secondary litter / burn script handle |
| `+0x40`–`+0x43` | 4 | — | Unused / gap |
| `+0x44` | 2 | `mPylonIndex` | Pylon / post index for fencing |
| `+0x46`–`+0x47` | 2 | — | Padding |

### Tile type codes at `+0x08`

| Code | Meaning |
|------|---------|
| `0` | Not yet placed (default after bulk zero) |
| `1` | Path (`Tile_SetType`, `0067cb70`, debits `Costs.PathCell`) |
| `3` | Queue (`Tile_SetType` debits `Costs.QueueCell`) |
| `4`, `9`, `10` | Not re-verified. `Tile_SetType` treats them alike when a queue tile becomes path. Earlier labels ("path", "path hybrid", "path variant") are unconfirmed |
| `0x15` | Ride / entity occupant |
| Others (`0xb`–`0x13`, `0x16`–`0x19`) | Connection types (from path-node/ride junction context) |

### Flags word at `+0x0E` (known bits)

| Bit | Meaning |
|-----|---------|
| `0x0010` | Used for path connection checks (bit tested in `Tile_CanPlaceType` and `Tile_OccupancyDecrement`) |
| `0x0020` | Occupied / neighbour-connected (debug string: "Removing path cell with no neigh" if set on empty tile) |
| `0x0040` | Checked in placement validation (`Tile_CanPlaceType`) |
| `0x0100` | High byte bit 0 (`+0x0F & 1`) — checked against current ride in placement |

### Accessor globals (set by `TileArray_SetupAccessors`)

| Global | Value | Role |
|--------|-------|------|
| `DAT_00a9b854` | `DAT_00aa1484 + 0x460` | Tile array base ptr (entry 1) |
| `DAT_00a9b864` | `0x48` | Tile stride |
| `DAT_00a9b858` | `DAT_00aa1484 + 0x120460` | Tile array end ptr |
| `DAT_00ade6b4` | `DAT_00aa1484 + 0x460` | Duplicate tile base (set by PostInit) |
| `DAT_00ade6b0` | `DAT_00aa1484` | ParkMap base ptr |

---

## Section B — Path Nodes

1-indexed array. The sentinel slot at `+0x120438` acts as index 0 (null path node).
Index formula: `base_ptr = DAT_00aa1484 + 0x120438; node_ptr = base_ptr + idx * 0x28`.

### Path node layout (stride 0x28 = 40 bytes)

Tiles and path nodes share a common header (+0x00–+0x23). `Tile_CoreSaveLoad` (`005c18b0`) handles
both. `PathNode_SaveLoad` (`00638fb0`) calls `Tile_CoreSaveLoad` then adds the path-node-only field.

| Offset | Size | SAM field name | Role |
|--------|------|---------------|------|
| `+0x00` | ushort | — | Node ID / index |
| `+0x02` | byte | — | Type code (`2` = unused/empty) |
| `+0x03`–`+0x03` | 1 | — | — |
| `+0x04` | 4 | `mMeshInstance` | Mesh instance handle |
| `+0x08` | 4 | `mType` | Subtype / connection type |
| `+0x0C` | 1 | `mNeighbours` | Neighbour connection bits |
| `+0x0D` | 1 | `mDirection` | Orientation |
| `+0x0E` | 2 | `mFlags` | Flags (cleared during state transitions) |
| `+0x10` | 2 | `mParentID` | Linked tile index |
| `+0x12`–`+0x13` | 2 | — | Padding |
| `+0x14` | 12 | `mTileData` | 12-byte data block (shared with Tile) |
| `+0x20` | 2 | `mOverlapCounter` | Occupancy counter |
| `+0x22` | 1 | `mHoardingNeighbours` | Fence connectivity bits |
| `+0x23` | 1 | — | Padding |
| `+0x24` | 2 | `mSegmentNumber` | Path-node-only: segment/track number |
| `+0x26`–`+0x27` | 2 | — | Padding |

Observed **path-node type codes** at `+0x08` (from `FUN_00685de0`):
- `0xb`, `0xd`, `0x10`, `0x12`, `0x19` — ride/path junction types (bidirectional)
- `0xc`, `0x11` — one-way/specific connection types
- `2` — unused slot

### Accessor globals (set by `PathNodeArray_SetupAccessors`)

| Global | Value | Role |
|--------|-------|------|
| `DAT_00a9b85c` | `DAT_00aa1484 + 0x120460` | Path node array base |
| `DAT_00a9b868` | `0x28` | Path node stride |
| `DAT_00a9b860` | `DAT_00aa1484 + 0x1C0460` | Path node array end |

---

## Section C — MapEffect Array

Base: `DAT_00aa1484 + 0x1C1564`. Stride 10 bytes, 0x4000 entries (one per tile).
Init: `MapEffect_EntryInit` (`0061ace0`) zeroes all 10 bytes.

### Layout (stride 10 = 5 shorts)

| Offset | Type | Confidence | Role |
|--------|------|------------|------|
| `+0x00` | short | confirmed | **HappinessEffectOnCell** — per-frame happiness bonus; accumulated into peep float at `+0x1bc` (clamped 0–100). SAM field name `"HappinessEffectOnCell"` confirmed at `0x0099a6fc` in the entertainer (`PerTypeStaffConsts`) SAM class. |
| `+0x02` | short | confirmed | **IllnessEffectOnCell** — accumulated into peep `+0x1d4` (illness/nausea, clamped 0–100); confirmed from `Person_CellEffectTick` (`00619b50`) assembly: MapEffect short[1] is the illness delta, accumulated with natural per-frame illness buildup |
| `+0x04` | short | confirmed | **HungerEffectOnCell** — accumulated into peep `+0x1cc` (hunger, clamped 0–100); confirmed from `Person_CellEffectTick` assembly: MapEffect short[2] is the hunger delta; COS assembly `FLD [EBX+0x1cc]` = HungerEffect lookup (SAM `+0x204`); natural per-16-frame hunger buildup also applies to `+0x1cc` |
| `+0x06` | short | confirmed | **SecurityLevel** — read by crime/security systems; event `0xe` in `StaffEventManager_ReceiveMessage` (`006323c0`) requires it to be at least 1 before dispatching a guard. Higher = more security in the cell. |
| `+0x08` | short | confirmed | **NearbyAttractionBonus** — subtracts from effective ride distance in peep ride-selection scoring (COS); controlled by SAM field `"fireworks"` / nearby-attraction flag (`FUN_006101e0`). Debug string: `"\t- dist (inc. nearby fireworks): %d\n"` at `0x009d113c`. |

**Name evidence:** `MapEffect_SaveLoad` (`0061ad30`) uses the string `"mpEffect_i"` when logging
each entry's read/write. The save code writes 5 shorts per entry using `FUN_007cc960`/`FUN_007cc930`.

The section participates in the 0x4000-entry save loop (`FUN_005d6d40`), which iterates all three
sections simultaneously (tiles at +0x48 stride, path nodes at +0x28 stride, effects at +10 stride).
The save loop base for Section C is `param_1 + 0x1c1104` (= `+0x1c1564 - 0x460`, i.e. offset from
tile entry 0 rather than tile entry 1).

**Runtime write status:** short[0] and short[3] are actively written by staff entities.
**short[1] and short[2] are vestigial** — `Person_CellEffectTick` reads and accumulates them, but
no entity ever calls `MapEffect_AddSource(1, ...)` or `MapEffect_AddSource(2, ...)` at runtime.
All callers use only effect_type 0 (entertainer) or 3 (guard).

### Effect template table

`MapEffect_Spread` reads a 5-short template from `world+0x1e9104 + effect_type*0xc` and adds/subtracts
scaled values into all cells within a radius. The template defines which of the 5 shorts are non-zero
for each effect type. Known types:

| effect_type | Entity | Active cell slot written |
|-------------|--------|--------------------------|
| 0 | Entertainer | short[0] HappinessEffectOnCell |
| 1 | (none) | short[1] IllnessEffectOnCell — vestigial, no caller |
| 2 | (none) | short[2] HungerEffectOnCell — vestigial, no caller |
| 3 | Guard | short[3] SecurityLevel |

Template table stride: 0xc bytes per type. The table at `world+0x1e9104` begins immediately after
the end of the MapEffect array (`world+0x1c1104 + 0x4000*10 = world+0x1e9104`).

### Cell effect accumulation (peep tick)

`Person_CellEffectTick` (`00619b50`) reads all five shorts via `MapEffect_GetPtr` and accumulates
shorts[0..2] into three peep float stats per frame:

```c
// Each stat bounded [0.0, 100.0]:
peep[+0x1bc] += (float)cell[+0x00];   // happiness
peep[+0x1d4] += (float)cell[+0x02];   // illness/nausea (always 0 in practice)
peep[+0x1cc] += (float)cell[+0x04];   // hunger (always 0 in practice)

// Every 16 frames, natural buildup regardless of cell:
peep[+0x1d0] += rate_A;   // toilet need
peep[+0x1cc] += rate_B;   // hunger (natural)
peep[+0x1c8] += rate_B;   // thirst (natural)
```

Peep `+0x1bc` = happiness confirmed via `FUN_006118d0` (object-use result handler: prints
`"Person %d: Happiness changed by %d since using object %d"`).

### Effect spread system

Cell values are not written directly — they are accumulated by `MapEffect_Spread` (`005d7770`), which
reads a 5-short **effect template** from `DAT_00aa1484 + 0x1e9104 + effect_type*12` and distributes
it across all tiles within the staff member's radius, weighted by distance.

```
MapEffect_AddSource(effect_type, tile_index, radius)
  → MapEffect_Spread(add=1, effect_type, tile_index, radius)
    → for each tile in radius:
         cell[0..4] += template[0..4] / (max_dist + 1)

MapEffect_RemoveSource(effect_type, tile_index, radius)
  → MapEffect_Spread(add=0, ...)
```

Staff members call these when they move between tiles:

| Effect type | Staff type | SAM param | Shorts written |
|-------------|------------|-----------|----------------|
| 0 | Entertainer (type 6) | `HappinessEffectOnCell` | short[0] only |
| 3 | Security Guard (type 7) | hardcoded (`DAT_00a02314/18`) | short[3] only |
| 1, 2 | **unknown** — no callers found at runtime | — | short[1], short[2] |

Short[1] and short[2] have no confirmed runtime writers. They may be set during object **placement**
(not staff movement) or may be vestigial. Short[4] (NearbyAttractionBonus) is likewise not written
by the spread system — it must be set by a separate placement path.

`Staff_CalcRadius` (`0062c900`) computes the spread radius from salary level. Radius params per type:
- Entertainer: `DAT_00a022ec/f0`
- Security Guard: `DAT_00a02314/18`
- Handyman: `DAT_00a02300/04` (used for litter search, not MapEffect)

### Accessor / spread functions

| Address | Name | Role |
|---------|------|------|
| `005d7420` | `MapEffect_GetPtr` | Compute section C entry address from tile index (`base + 0x1C1564 + index * 10`) |
| `005d7770` | `MapEffect_Spread` | Core spread writer: reads 5-short template at `world+0x1e9104+type*0xc`; adds/subtracts into all cells within radius (thiscall, this=DAT_00aa1484) |
| `005d7500` | `MapEffect_AddSource` | Call Spread with add=1 |
| `005d7530` | `MapEffect_RemoveSource` | Call Spread with add=0 |
| `0062c900` | `Staff_CalcRadius` | Compute spread radius from salary (min/max params) |
| `0061ace0` | `MapEffect_EntryInit` | Zero all 5 shorts in one entry |
| `0061ad00` | `MapEffect_Compare` | Compare two entries (returns 1 if all 5 shorts equal) |
| `0061ad30` | `MapEffect_SaveLoad` | Save/load one entry (5 × 2-byte serialisation chunks; label `"mpEffect_i"`) |

### Writer functions (callers of `MapEffect_AddSource`/`MapEffect_RemoveSource`)

| Address | Name | Effect type | Role |
|---------|------|-------------|------|
| `005d11f0` | `Entertainer_StartWork` | 0 (happiness) | Place entertainer; register happiness effect; call `Entertainer_FindWork` |
| `005d1380` | `Entertainer_StartWork_Path` | 0 (happiness) | Variant with path params; also sets `entity+0x1c0` name string |
| `005d1500` | `Entertainer_Assign` | 0 (happiness) | Simpler StartWork variant (no path, no rotation) |
| `005d1960` | `Entertainer_UpdateTile` | 0 (happiness) | Remove from old tile, add to new tile on move |
| `005d1850` | `Entertainer_RemoveEffect` | 0 (happiness) | Entertainer leaving: remove happiness effect from tile |
| `005d3230` | `Guard_StartWork` | 3 (security) | Place guard; register security effect; entity+0x34=0xb; call `Guard_FindWork` |
| `005d3b40` | `Guard_UpdateTile` | 3 (security) | Remove from old tile, add to new tile on move |
| `005d3390` | `Guard_RemoveEffect` | 3 (security) | Guard leaving: remove security effect from tile |

### Reader functions (callers of `MapEffect_GetPtr`)

| Address | Role |
|---------|------|
| `StaffEventManager_ReceiveMessage` (`006323c0`) | Event `0xe`: require short[3] >= 1 before finding and dispatching a guard to the prankster |
| `FUN_005b8d10` | Security: reads short[3] (security level); misbehaviour check |
| `FUN_007c9b80` | Security: reads short[3] (security level); updates patrol path |
| `Person_COS_Score` | Ride selection: reads short[4] (nearby-attraction bonus); subtracts from distance |
| `Person_CellEffectTick` | Peep tick (type 1): reads shorts[0..2]; accumulates into three peep stat floats |

---

## PlacedEntities Catalog (SAM block 4)

The 0x22878-byte placed-entity catalog is the largest SAM block. It is not stored inside the ParkMap block — it is a separate allocation initialised by `PlacedEntities_Init` (`005ac390`).

### Slot types

| Init fn | Count | Entry size | Role |
|---------|-------|-----------|------|
| `PlacedEntity_EntryInit` (`005ac9b0`) | 0x400 (1024) | ≥ 0x79 bytes | Main entity catalog slots |
| `PlacedEntity_SpecialInit` (`005bab50`) | 4 | ~0x12 bytes | Special/reserved slots |
| `PlacedEntity_TableInit` (`005bbcb0`) | 22 | ≥ 0x3d bytes | Secondary table (capacity 50 each) |

### Main entity entry layout (1024 slots, `PlacedEntity_EntryInit`)

| Offset | Type | Value | Role |
|--------|------|-------|------|
| `+0x10` | DWORD | 0 | Type/ID flag |
| `+0x14` | float | −1,000,000.0f | World X position (sentinel = not placed) |
| `+0x18` | byte | 0 | — |
| `+0x1c` | DWORD | 0 | — |
| `+0x20` | float | −1,000,000.0f | World Z position (sentinel = not placed) |
| `+0x24` | byte | 0 | — |
| `+0x28..+0x78` | 7 × {DWORD, DWORD, byte} | {0, −999, 0} | Sub-slots (stride 0xc; −999 sentinel = vacant) |

### Config fields at start of PlacedEntities block

| Offset | Value | Role |
|--------|-------|------|
| `+0x24` | 4 | capacity tier |
| `+0x28` | 0x20 (32) | some limit A |
| `+0x2c` | 0x20 (32) | some limit B |
| `+0x30` | 0x80 (128) | some limit C |
| `+0x34` | 0x80 (128) | some limit D |

---

## Section D — Ride Rating Summary Cache

Base: `DAT_00aa1484 + 0x1E9618`. Stride **0x24 bytes**, 0x96 (150) entries. Total: 0x1548 bytes.
Per-entry init: `LAB_0040414c` (callback passed to `thunk_FUN_00418f20` in `ParkMap_Init`).

**Purpose:** Compact ride rating lookup table. Built by `RideRating_BuildCache` (`005cfeb0`),
called from `RideRating_CacheInit` (`005cfde0`) during `ParkMap_LoadSAM`.

`RideRating_BuildCache` iterates all SAM ride objects via `thunk_FUN_0043c6b0`/`thunk_FUN_0043c6d0`
(max 330 items; count at `+0x528`, cursor at `+0x934`) and writes one compact record per ride.

### Entry layout (stride 0x24 = 9 DWORDs)

| DWORD | Role |
|-------|------|
| `[0]` | Ride ID |
| `[1]` | Excitement rating |
| `[2]` | Intensity rating |
| `[3]` | Nausea rating |
| `[4]` | Has-track bool (1 = tracked ride) |
| `[5]–[8]` | Sentinel −1 values (unused / padding) |

### Weather system (SAM block 7) — separate from Section D

SAM block 7 (`0x80` bytes) calls `WeatherSystem_Construct` (`00641420`) — this operates on a
**separate 0x80-byte singleton** (not a Section D entry). Entity dispatch identifies it as type
`0x0f`; its receiver `00641f60` handles the monthly weather schedule documented in
[subsystem-weather.md](subsystem-weather.md).

| Offset | Value | Role |
|--------|-------|------|
| `+0x14` | 0 | scheduled absolute month |
| `+0x20` | 0 | scheduled duration |
| `+0x24` | 0 | scheduled-record pending byte |
| `+0x28` | −1 after constructor setup | current weather start month |
| `+0x2c` | 0 | current weather type |
| `+0x30` | 0x50 (80) | current weather value |
| `+0x34` | 0 | current weather duration |
| `+0x38` | 1 | current descriptor active byte |
| `+0x74` | **90.0f** | weather presentation parameter; exact downstream meaning pending |
| `+0x78` | **0.5f** | weather presentation parameter; exact downstream meaning pending |
| `+0x7c` | 0 | — |

---

## Simulation state words immediately before the footer

These two DWORDs are map-owned and adjacent. The separate GameTime sub-object is
at `ParkMap+0x428` (see above), not at either of these offsets.

| Offset | Type | Role | Native evidence |
|--------|------|------|-----------------|
| `+0x1EAB3C` | DWORD | Shared ParkMap RNG state used by `ParkMap_NextRandom` (`006493e0`). The map initializer stores the raw return from `00872826` at `00648166`; seed generation depends on local/system time and timezone data. Save path `FUN_0064a230` writes this 4-byte cell under `mRandomSeed` (`0064a769`–`0064a793`); load path `FUN_0064bc00` reads it under the same label (`0064c0f2`–`0064c11d`). | `docs/decompile/flyingride-rea-random.md` |
| `+0x1EAB40` | DWORD | ParkMap turn / archive label `mGameTick`; incremented by `Person_SimulationTick` at `0064945d`, then read by `GameTime_UpdateCalendar` at `006083f1`. The save and load paths persist/restore this 4-byte cell (`0064a4bd`–`0064a4e7`, `0064be19`–`0064be44`). | `docs/decompile/subsystem-simulation.md` |

On the observed creation path, `FUN_00428440` stores the constructor result in
`DAT_00aa1484` at `0x00428488`, then passes that same pointer in ECX to thunk
`0x00406230` → `FUN_00647680`; `FUN_00647680` stores it in `DAT_00ade6b0` at
`0x00647683`. `GameTime_UpdateCalendar` reads `DAT_00ade6b0 + 0x1eab40`, tying
its calendar input to this ParkMap's `mGameTick`. This proves the alias on the
observed initialization path, not that all lifecycle writers or map transitions
have been exhausted. REA Evidence: `FUN_00428440` `ev_977ceb92ba171c11e522c63db2ba61d12259c240f6abfda4432359a6d801ea50`,
`FUN_00647680` `ev_4f19343f48fc8223b0a28cb5b5aeeb28369bdd2ee3cf50976e96e11aca64aeed`,
store instruction `ev_a5388a3e9fe85046a9405602cdabe3cbcc96b3cf21ccbfe2ba51c3f00f864a01`.

## Footer (`+0x1EAB44`–`+0x1EAB90`)

> Note: The footer begins before the nominal `+0x1EAB60` boundary — `+0x1EAB44` lies physically
> inside Section D's byte range but is written by the constructor after the section D init loop.

| Offset | Type | Role |
|--------|------|------|
| `+0x1EAB44` | int | Init flag — set to `1` after construction |
| `+0x1EAB4C` | ushort | SAM block 1 load status |
| `+0x1EAB4E` | ushort | SAM block 2 load status |
| `+0x1EAB50` | ushort | SAM block 3 load status |
| `+0x1EAB52` | ushort | SAM block 4 load status |
| `+0x1EAB54` | ushort | SAM block 5 load status |
| `+0x1EAB56` | ushort | SAM block 6 load status |
| `+0x1EAB58` | ushort | SAM block 8 load status |
| `+0x1EAB5A` | ushort | SAM block 9 load status |
| `+0x1EAB5C` | ushort | SAM block 10 load status |
| `+0x1EAB6A` | ushort | SAM block 11 load status |
| `+0x1EAB6C` | ushort | SAM block 13 load status |
| `+0x1EAB72` | ushort | SAM block 12 load status |
| `+0x1EAB74` | ushort | SAM block 7 load status |
| `+0x1EAB78` | int | Sub-mode: `0`=loaded, `1`=loading (set on SAM entry), `2`=destroy, `4`=coaster editor |
| `+0x1EAB7C`–`+0x1EAB88` | ushort×7 | Flags (init = 0) |

---

## ParkMap Functions

| Address | Name | Confidence | Role |
|---------|------|------------|------|
| `00428440` | `ParkMap_Create` | confirmed | Allocates 0x1EAB90 bytes, calls Init + PostInit, stores in `DAT_00aa1484` |
| `00429ff0` | `ParkMap_Destroy` | confirmed | Frees the map block; sub-mode=2 during teardown; resets subsystem globals |
| `006474c0` | `ParkMap_Init` | confirmed | Constructor: inits 4 sections, sets accessor globals, clears footer |
| `00647680` | `ParkMap_PostInit` | confirmed | Stores accessor ptrs, registers "World_Struture" debug name |
| `004a8a80` | `Tile_GetByCoord` | confirmed | Clamps (col,row), computes tile ptr, calls tile callbacks |
| `005d8520` | `Tile_Init` | confirmed | Per-tile init: zero 72 bytes, set ID=0x423F, type=1 |
| `00638f60` | `PathNode_Init` | confirmed | Per-node init: zero 40 bytes, set type=2 |
| `005c1730` | `TileArray_SetupAccessors` | confirmed | Sets DAT_00a9b854/58/64 (tile base, end, stride) |
| `005c1770` | `PathNodeArray_SetupAccessors` | confirmed | Sets DAT_00a9b85c/60/68 (path-node base, end, stride) |
| `0061ace0` | `MapEffect_EntryInit` | confirmed | Section C (MapEffect) per-entry init: zero 5 shorts (10 bytes) |
| `0061ad00` | `MapEffect_Compare` | confirmed | Compare two MapEffect entries: returns 1 if all 5 shorts equal |
| `0061ad30` | `MapEffect_SaveLoad` | confirmed | Serialise/deserialise one MapEffect entry (5 × 2-byte I/O chunks, string "mpEffect_i") |
| `005d7420` | `MapEffect_GetPtr` | confirmed | Compute section C cell address from tile index |
| `005d7770` | `MapEffect_Spread` | confirmed | Spread effect template into radius of cells; reads template at `world+0x1e9104+type*0xc` |
| `005d7500` | `MapEffect_AddSource` | confirmed | Call MapEffect_Spread with add=1 |
| `005d7530` | `MapEffect_RemoveSource` | confirmed | Call MapEffect_Spread with add=0 |
| `005d11f0` | `Entertainer_StartWork` | confirmed | Place entertainer + add happiness MapEffect (type 0) + call Entertainer_FindWork |
| `005d1380` | `Entertainer_StartWork_Path` | confirmed | Variant with path init + name string at entity+0x1c0 |
| `005d1500` | `Entertainer_Assign` | confirmed | Minimal StartWork variant — no path, no costume rotation |
| `005d1960` | `Entertainer_UpdateTile` | confirmed | Entertainer tile move: remove old happiness effect, add new |
| `005d1850` | `Entertainer_RemoveEffect` | confirmed | Entertainer departure: remove happiness MapEffect from tile |
| `005d3230` | `Guard_StartWork` | confirmed | Place guard + add security MapEffect (type 3) + call Guard_FindWork |
| `005d3b40` | `Guard_UpdateTile` | confirmed | Guard tile move: remove old security effect, add new |
| `005d3390` | `Guard_RemoveEffect` | confirmed | Guard departure: remove security MapEffect from tile; clears patrol dest at entity+0x5d2 if arrived |
| `00648070` | `ParkMap_LoadSAM` | confirmed | Opens Standard.sam, loads 13 subsystem blocks, writes footer status ushorts |
| `00607e90` | `GameTime_Construct` | confirmed | Init 8-DWORD game-time sub-object; funny-time origin Jan 1 2000, `mFunnySecsPerRealSec`=15000 |
| `00630830` | `ParkMap_VtableInit` | confirmed | MSVC multi-inheritance vtable setup + zero sentinel slot at +0x418 |
| `004284e0` | `ParkMap_LoadSave` | suspected | Called from ParkMap_Create for save-game load path |
| `005d7260` | `Tile_BoundsCheck` | confirmed | Returns 1 if (col,row) in [0,127]×[0,127] |
| `0067eca0` | `Tile_FlagsTest` | confirmed | `__thiscall`; returns `(tile+0x0E & param) != 0` |
| `0067ed10` | `Tile_FlagsClear` | confirmed | `__thiscall`; clears bit(s) in tile+0x0E |
| `0067fde0` | `Tile_OccupancyDecrement` | confirmed | Decrements tile+0x20, triggers path-cell cleanup on underflow; clears flags at +0x0E |
| `005d9560` | `Tile_FindRideEntity` | confirmed | `__thiscall`; walks entity chain from tile+0x28, returns ptr to ride entity (type 3) |
| `0067cb70` | `Tile_SetType` | confirmed | Sets tile+0x08 type; increments tile+0x20 counter if same type; path lookup via tile+0x10 |
| `0067e320` | `Tile_CanPlaceType` | confirmed | `__thiscall`; checks if type param_2 can be placed on tile param_1 (reads +0x8, +0x0E, +0x0F, +0x10) |
| `0066c390` | `Tile_PlacementCheck` | likely | Scans tile rect, counts compatible tiles, calls `Tile_PlacementValidate` |
| `0066c690` | `Tile_PlacementValidate` | likely | Full path/ride placement validation over tile rect; calls `Tile_CanPlaceType` per tile |
| `00666be0` | `Tile_GetRideCoord` | likely | Given (col,row), finds adjacent ride tile; returns entity ID and adjusted coord |
| `0067f600` | `Tile_IsTypeTerrain9` | confirmed | `__fastcall`; returns `tile+0x8 == 9` |
| `00648b10` | `FUN_00648b10` | suspected | Partial teardown: sets sub-mode, walks entity list, clears pending entities |

---

## Terrain Functions

| Address | Name | Confidence | Role |
|---------|------|------------|------|
| `004a8430` | `Terrain_GetHeight` | confirmed | Sample height at world (X,Z): cell lookup + diagonal triangle + bilinear interp |
| `004a8120` | `Terrain_GetHeightEx` | confirmed | As above + water-tile check (`flags & 1`) and above-terrain flag |
| `004a5e30` | `Terrain_UpdatePathFlags` | confirmed | Recalculates path-connection bits in flags array over full grid after tile change |
| `004a5680` | `Terrain_UpdateVertexColors` | confirmed | Updates per-vertex shading on terrain mesh (corner shade flags → vertex colour) |
| `004c9b60` | `Terrain_GetFootprintHeightRange` | confirmed | Finds min/max heights under ride footprint; returns average — used for ride placement Z |
| `004c9ed0` | `Ride_SetWorldPosition` | confirmed | Converts tile (col,row) to world (X,Z) and writes to ride object; uses terrain origin/scale |
| `004d7c50` | `Terrain_ResetDiagonalFlags` | confirmed | Restores diagonal bits in path flags from original SAM copy (`DAT_00a2a41c+0x2c`) |
| `004a4dd0` | `Terrain_Load` | confirmed | Main terrain loader: resolves `base.md2` path, calls MD2 loader, caches `DAT_00a2b1e4` / `DAT_00a2b214`, computes diagonal normals, loads `base.lnd` textures |
| `004d6f20` | `MD2_Load` | confirmed | Reads `base.md2` (magic `0x1cd15d46`), malloc-copies raw blob, patches all self-relative pointers; returns model struct with terrain sub-object at `+0x6c` |
| `004a52c0` | `Base_MapLoad` | confirmed | Opens `<level>\Terrain\Base.map` — chunk file (magic "MAP ") containing per-tile byte flags; NOT the heightmap |

## Theme Park Inc mission land

- `005f0940` runs when a mission completes. With the flag at `+0x10dc` (read as `Completion.LoadNewHoardings`, from the order of the fields; the parser was not traced) it loads `extent.%03d` for the mission number (`+0x105c`) through `00678b00`.
- `00678b00` reads 128×128 bytes, x in the outer loop and y in the inner one. A zero byte opens the tile; the map's border tiles are skipped.
- The retail install checked does not ship `Data/extents`. An early build of the game has `extent.000, 001, 003, 005, 006, 008, 009, 011, 012, 013, 015, 016`: exactly the twelve missions with `LoadNewHoardings`.
- Those masks follow the missions' `BoundaryClicks` anchored at entrance B `+(3,2)` tiles (best fit per mission: column 50-52, row 18-19). Each mask reaches 4-8 % further than its outline; `LevelLoader.MissionPreview.cs` extends each region to the fence for that. The runtime regions have not been compared tile by tile with the masks.

## Theme Park World park fence (`tp.exe`)

Jungle, hallow, fantasy and space keep World's fence, which marks the land owned. Inc's `Game.exe` has no `HoardingClicks` string; the rules below are from World's `tp.exe` (ported in `LevelLoader.Hoardings.cs`).

- A hoarding cell is `mType` `0x19`; its drawn piece is (category 5, index, angle), chosen by `0053a540` and placed by `00522f20`. The model table is `00763608`, the mask table `00762ff0`.
- Neighbour bits: `0x01` north (row −), `0x04` east, `0x10` south (row +), `0x40` west. One neighbour is `ho_end1`, two opposite `ho_fos1`, two adjacent `ho_fob1`; angles come from the table.
- A straight piece walked south or west turns by 180°. A left turn takes `ho_fob2` (art on the outer side). Straight stretches swap in `ho_fos2` / `ho_fos3` at random.
- One piece covers 2×2 tiles (models are 20 units wide; every shipped click is even).
- Clicks are anchored at entrance B `+(3,0)`: three columns along, on the entrance's row. That is Inc's anchor (`005d7a70`, `00677cf0`); World's own reader has not been read.
- Ported as OpenTPI choices, not read natively: tiles outside the fence refuse construction and take Inc's locked-land dimming; the variant draw uses a fixed seed.
- At the two gate cells, `0053aa1d–0053aa54` ORs the neighbour mask with its opposite from `004d8c00`. The open rail therefore meets the entrance with two full straight pieces, including after land purchases.
- Damaged pieces (cell flags `+0xe & 0xf`, indices `0x1a` / `0x1b` and `+9`…`+0x12`) remain unported.


## Theme Park World land buying (`tp.exe`)

Buy Land uses features/ground.wad (101) and mode 0x39. In the French
tp.exe, 00525c4e clamps the pointer and snaps both offsets down to even
values relative to the first gate post. The cursor covers two cells on each
axis. The first click prepares a block map (00532960). The second calls
00531a50 and requires both coordinate differences to exceed two. Gate ends,
adjacent pairs of types 7 or 30, invalid corners and enclosed pockets can
reject the selection. The border checks use the existing hoardings.

00532303 scans from min + 2 inclusive to max exclusive on both axes.
Only ground cells with bit 0x40 at +0x0e add Costs.MapCell from 0078560c
(100 in Standard.sam). Exact balance passes. 005327e0 closes the perimeter,
0052ba50 retraces it and 005311c0 unlocks the interior before the charge
at 00525d6d. The separate commands in 005286a0 do not establish this path.

tools/native_world_land.py exercises validation with the Jungle posts and
a synthetic locked layer and account. The second contour is supplied to
the probe. The game test tools/test_world_land_ui.gd buys from (63,39)
to (71,47) in park coordinates and checks the actual 107 to 115 post
transition. The port still reconstructs the outline from the ownership mask
and does not project all low terrain types into that mask.

Clear Land uses groundc.wad (102) and mode 0x3a. 0052bdd0 scans an inclusive
rectangle in row order. For types 4, 9 and 10 it checks cardinal continuations
and protection through the first different neighbour before calling
00527ee0. Simple paths go through 005367a0 in a second pass. Dispatch
alone does not establish a successful removal or a refund.

The cursor's selection is lifted tile by tile onto the highest scenery there
(cliffs, banks, rocks, fence), as onto an attraction. The steps and gaps this
leaves match the original game. Cells without floor (river, walls) take the
terrain height.
