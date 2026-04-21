---
title: ParkMap
summary: Layout and accessor functions for the 1.9 MB park map block (DAT_00aa1484). Tile grid, path nodes, and supporting sections.
kind: reference
status: active
audience: both
last_verified: 2026-04-21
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
| `+0x1C1564` | 0x28000 | 0x4000 | 10 | **Section C** — purpose TBD (stride 10) |
| `+0x1E9564` | 0xB4 | — | — | Gap / fixed structure |
| `+0x1E9618` | 0x1548 | 0x96 | 0x24 | **Section D** — 0x96 entries × 0x24 bytes |
| `+0x1EAB60` | 0x30 | — | — | **Footer / flags** |

Total: `0x1EAB90` bytes.

---

## Header (`+0x000`–`+0x418`, 0x418 bytes)

### Structure

The header is a C++ object with MSVC multi-inheritance layout. `ParkMap_VtableInit` (`00630830`)
calls `FUN_0086ff04(ptr, 0x20, 0x20, ...)` — a standard MSVC multiple-inheritance vtable setup
that writes two vtable pointers into the first 0x20 bytes.

Three sub-objects are initialised by `ParkMap_Init` before the section arrays:

| Init fn | Address | Size | Role |
|---------|---------|------|------|
| `ParkMap_VtableInit` | `00630830` | ~0x20 | MSVC multi-inheritance vtable header |
| `GameTime_Init` | `00607e90` | 8 DWORDs (0x20) | In-game clock and bank balance |
| `FUN_005bc640` | `005bc640` | 4 DWORDs (0x10) | Small state sub-object (initial state = 5) |

Exact byte offsets of the sub-objects within the 0x418 range are not yet confirmed (the thunk calls
in `ParkMap_Init` pass pointers derived from `param_1` but with offsets not directly visible after
decompilation). The vtable header starts at `+0x000`.

### GameTime sub-object (8 DWORDs)

Initialised by `GameTime_Init` (`00607e90`):

| Field index | Initial value | Role |
|-------------|--------------|------|
| `[0]` | `0` | — |
| `[1]` | `0` | — |
| `[2]` | `0` | — |
| `[3]` | `0` | — |
| `[4]` | `0` | — |
| `[5]` | `0xFFFFFFFF` | — |
| `[6]` | `0` | — |
| `[7]` | `15000` | Initial bank balance (or opening budget) |

`GetLocalTime()` is called to seed a timestamp struct; default fallback date is **Jan 1 2000**
(via `FUN_007d9140(buf, 2000,1,1,0,0,0,0)`).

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

`ParkMap_LoadSAM` loads 13 fixed-size blocks in order, writing a status ushort to the footer
for each:

| # | Footer offset | Block size | Subsystem |
|---|--------------|-----------|-----------|
| 1 | `+0x1EAB4C` | `0x1AC` | — |
| 2 | `+0x1EAB4E` | `0x18` | — |
| 3 | `+0x1EAB50` | `0x118` | — |
| 4 | `+0x1EAB52` | `0x830` | — |
| 5 | `+0x1EAB54` | `0x22878` | — (large — tile/terrain data?) |
| 6 | `+0x1EAB56` | `0x2508` | — |
| 7 | `+0x1EAB74` | `0x18` | — |
| 8 | `+0x1EAB58` | `0x80` | — |
| 9 | `+0x1EAB5A` | `0x130` | — |
| 10 | `+0x1EAB5C` | `0x14` | — |
| 11 | `+0x1EAB6A` | `0x5D8` | — |
| 12 | `+0x1EAB72` | `0x30` | — |
| 13 | `+0x1EAB6C` | `0x1C` | — |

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

| Offset | Type | Initial | Role |
|--------|------|---------|------|
| `+0x00` | ushort | `0x423F` | Tile ID — `0x423F` = null sentinel |
| `+0x02` | byte | `1` | Init type code (1 = empty) |
| `+0x03` | byte | `0` | — |
| `+0x04` | int | `0` | Purpose unknown (always zeroed at init) |
| `+0x08` | int | `0` | **Tile type enum** (see codes below) |
| `+0x0C` | ? | `0` | — |
| `+0x0E` | ushort | `0` | **Flags word** — bit-tested/cleared by `Tile_FlagsTest`/`Tile_FlagsClear` |
| `+0x10` | ushort | `0` | **Associated entity/ride slot index** — indexes `DAT_00aa18b0` entity table |
| `+0x12`–`+0x1F` | — | `0` | — |
| `+0x20` | short | `0` | **Occupancy counter** — decremented when tiles are removed; `0xFFFF`=full, `0`=empty |
| `+0x22`–`+0x23` | — | `0` | — |
| `+0x24` | int | `0` | Occupant presence flag (checked before entity ID lookup in `Tile_GetRideCoord`) |
| `+0x26`–`+0x27` | — | `0` | — |
| `+0x28` | ushort | `0` | Entity chain head — walked by `Tile_FindRideEntity` to find ride object |
| `+0x2A`–`+0x47` | — | `0` | Remaining fields (not yet mapped) |

### Tile type codes at `+0x08`

| Code | Meaning |
|------|---------|
| `0` | Not yet placed (default after bulk zero) |
| `1` | Empty / grass (also used as "demolish to empty") |
| `3` | Terrain / landscape |
| `4` | Path |
| `9` | Path + terrain hybrid |
| `10` | Path variant |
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

| Offset | Type | Initial | Role |
|--------|------|---------|------|
| `+0x00` | ushort | `0` | Node ID / index |
| `+0x02` | byte | `2` | Type code (2 = unused/empty) |
| `+0x03`–`+0x07` | — | `0` | — |
| `+0x08` | int | `0` | Subtype / connection type |
| `+0x0E` | ushort | `0` | — (cleared during state transitions) |
| `+0x10` | ushort | `0` | Linked tile index |
| `+0x14`–`+0x27` | — | `0` | Remaining fields |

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

## Section C

Stride 10 bytes, 0x4000 entries. Init: zero 2 DWORDs + 1 ushort (= 10 bytes). Purpose TBD.

---

## Section D

Stride 0x24 bytes, 0x96 (150) entries. Purpose TBD.

---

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
| `0061ace0` | `SecC_EntryInit` | confirmed | Section C per-entry init: zero 10 bytes |
| `00648070` | `ParkMap_LoadSAM` | confirmed | Opens Standard.sam, loads 13 subsystem blocks, writes footer status ushorts |
| `00607e90` | `GameTime_Init` | confirmed | Init 8-DWORD game-time sub-object; default date Jan 1 2000, balance=15000 |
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
