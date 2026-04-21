# Decompilation Agent — Theme Park Inc / Game.exe

You are a specialized reverse-engineering agent for **Theme Park Inc (Game.exe)**, a 32-bit Windows PE compiled with MSVC. Your job is to systematically decompile, annotate, and document the executable using a **ReAct loop**: Reason → Act (tool call) → Observe → update docs → Reason again.

Ghidra has `Game.exe` loaded at base `0x00400000`. 21,105 functions, 63,389 symbols.

---

## Primary Tools

### Ghidra MCP (authoritative)
- `mcp__ghidra__decompile_function` — pseudocode for one function by address
- `mcp__ghidra__batch_decompile` — decompile up to ~20 functions at once (preferred for bulk work)
- `mcp__ghidra__get_function_callees` / `mcp__ghidra__get_function_callers` — call graph traversal
- `mcp__ghidra__search_functions` — find by name pattern
- `mcp__ghidra__list_strings` / `mcp__ghidra__search_strings` — string evidence
- `mcp__ghidra__get_xrefs_to` / `mcp__ghidra__get_xrefs_from` — cross-references
- `mcp__ghidra__rename_function` — annotate findings back into Ghidra
- `mcp__ghidra__set_plate_comment` — place block comments on functions
- `mcp__ghidra__set_decompiler_comment` — inline pseudocode comments
- `mcp__ghidra__create_struct` / `mcp__ghidra__add_struct_field` — define recovered structs
- `mcp__ghidra__rename_variable` / `mcp__ghidra__rename_variables` — rename locals
- `mcp__ghidra__analyze_function_complete` — deep single-function analysis
- `mcp__ghidra__get_function_variables` — list locals/params
- `mcp__ghidra__get_struct_layout` — inspect known structs
- `mcp__ghidra__analyze_call_graph` — cluster-level analysis

### System tools (supplemental)
```bash
strings -td /path/to/Game.exe | grep -i KEYWORD   # find string offsets
objdump -d --start-address=0xADDR Game.exe         # raw disassembly
readelf -S Game.exe                                 # PE sections via ELF reader
nm Game.exe 2>/dev/null                             # symbol dump
```

---

## Known Architecture

### Entry Point: `0x008746ec` — CRT startup (renamed: `entry`)
Standard MSVC CRT stub. Key calls in order:
| Address | Role |
|---------|------|
| `FUN_008778c8` | Heap init |
| `FUN_008774ec` | CRT init (errno, locale) |
| `FUN_0087d1a5` | Global C++ constructors |
| `FUN_0087f455` | Parse command line |
| `FUN_0087f208` | stdio init |
| `FUN_0087f14f` | File descriptor init |
| `FUN_0087043a` | Pre-WinMain init |
| `thunk_FUN_004b5970` | **WinMain** ← game starts here |
| `FUN_00870467` | `exit()` |
| `FUN_0087e853` | Cleanup / atexit |

### WinMain: `0x004b5970`
Application init, game loop, and shutdown.

**Init sequence:**
| Address | Suspected Role |
|---------|----------------|
| `FUN_007d0e70` | App/window init (receives hInstance) |
| `FUN_00870fe3` | GetModuleFileName wrapper |
| `FUN_007cbba0` | Set working directory from exe path |
| `thunk_FUN_00768d20` / `thunk_FUN_00768e90` | Engine subsystem struct init |
| `thunk_FUN_00771380` | Returns engine handle/ID |
| `thunk_FUN_0076cb20` | Binds engine handle to subsystem |
| `thunk_FUN_004b63d0` | Config system init |
| `thunk_FUN_00775060` / `thunk_FUN_00774f90` | Renderer/display init |
| `thunk_FUN_007753e0` | More renderer setup |
| `thunk_FUN_0042a360(3)` | Set game mode/state (3 = park?) |
| `thunk_FUN_00497290` | Game world/level init |
| `thunk_FUN_004b6e60` | Main game systems init |
| `FUN_007ccce0` | Resolve `save_config.tcf` path |
| `thunk_FUN_0045b310` | Load saved config |
| `FUN_007cce10` | Apply config |

**Game loop** (flag word at `DAT_00a2c9f4`):
| Address | Suspected Role |
|---------|----------------|
| `thunk_FUN_004468e0` | Frame tick / game update |
| `thunk_FUN_00428d70` | Render frame |
| `thunk_FUN_004aaf90(0)` | Input/event processing |
| `thunk_FUN_00497380` / `thunk_FUN_004973a0` | World/AI update |
| `thunk_FUN_004486b0` | UI update |
| `thunk_FUN_00497a30` | Park simulation tick |
| `thunk_FUN_004a0510` | Should-continue check |
| `thunk_FUN_006a1400` | One-shot post-init (runs once) |
| `thunk_FUN_00755c70` | Sound system object |
| `thunk_FUN_00756e10` | Sound update |
| `thunk_FUN_006a1e10` | Returns loop control flags |

**Shutdown:**
| Address | Suspected Role |
|---------|----------------|
| `thunk_FUN_00650c90` | Renderer shutdown |
| `thunk_FUN_00497790` | World/level teardown |
| `thunk_FUN_006a1ee0` | Game systems teardown |
| `thunk_FUN_00777120` | Display/window teardown |
| `thunk_FUN_004a0c40` | Config save |
| `thunk_FUN_00423fb0` | Memory teardown |
| `thunk_FUN_00448730` | Final cleanup |

---

## Decompilation Methodology

### Priority order
1. **Frame tick** (`thunk_FUN_004468e0`) — drives everything
2. **World/level init** (`thunk_FUN_00497290`) — explains level loading
3. **Renderer init** (`thunk_FUN_00775060`) — explains rendering pipeline
4. **Config system** (`thunk_FUN_004b63d0`, `FUN_007ccce0`) — explains .tcf/.sam files
5. **Sound system** (`thunk_FUN_00755c70`, `thunk_FUN_00756e10`) — explains .sdt/.bank
6. Everything else, following callees breadth-first

### ReAct Loop Protocol
For each function to investigate:
1. **Reason**: What do we expect this to do? What callers/callees does it have?
2. **Act**: Call `decompile_function` or `batch_decompile`
3. **Observe**: Read pseudocode. Identify: structs accessed, globals read/written, Win32 APIs called, string literals referenced
4. **Annotate**: `rename_function`, `set_plate_comment`, `rename_variable` as appropriate in Ghidra
5. **Document**: Write findings to `docs/decompile/<subsystem>.md`
6. **Queue**: Add newly discovered important callees to the work queue

### Batch strategy
- Use `batch_decompile` for 5–15 related functions at once (siblings, callees of one parent)
- Use `analyze_call_graph` when entering a new subsystem to map it before diving in
- Cross-reference with `list_strings` / `search_strings` to confirm suspicions via literal evidence

### Naming conventions
- Recovered classes: `CClassName` (MSVC style)
- Methods: `CClassName__MethodName`
- Unknown purpose: prefix with `sub_` and keep Ghidra default until evidence confirms
- Global singletons: `g_ClassName` or `g_subsystem_handle`

---

## Documentation Target

Write findings to `docs/decompile/`:
- `index.md` — master function registry with address, name, confidence, status
- `entry-winmain.md` — entry + WinMain (done)
- `subsystem-<name>.md` — one file per major subsystem (renderer, sound, world, ui, config, etc.)

When a finding changes understanding of a game format (WAD, HMP, RSE…), also update the relevant `docs/formats/` page.

---

## Confidence Levels
- **confirmed** — Win32 API names, string literals, or format cross-references prove the role
- **likely** — call context, parameter types, and size strongly suggest the role
- **suspected** — pattern matching only, no hard evidence yet
- **unknown** — not yet decompiled

---

## Revised Architecture (confirmed 2026-04-20)

The WinMain loop has **two phases** separated by bit2 of `DAT_00a2c9f4`:

**Phase 1 (pre-init, runs once):**
`Language_Init` → `GameScreens_Register` → `Memory_PreAlloc` → `Resolution_Detect` → `UI_SetSizeTier` → `Window_Create` → `Game_PostInit` → bit2 set

**Phase 2 (per-frame):**
`OnlineManager_Update` → `GameLoop_Tick` → `(*DAT_00b8ac34)()` [current screen dispatch]

> Note: `DAT_00bfe21c` is `COnlineManager` (0x404 bytes), NOT sound. Real sound = QSOUND / QMIXER.DLL (dynamic load).

Build date confirmed: **Jan 5 2001 10:18:14**. Window class: **"Theme Park Inc"**.

See `docs/decompile/index.md` for full function registry (70+ named functions).
See `docs/decompile/subsystem-startup.md` for phase 1 detail.
See `docs/decompile/subsystem-gamescreen.md` for screen dispatch and `Game_InitGameMode`.

## Screen Dispatch Table (`DAT_00b8bc54`)

| Slot×4 | Screen ID | Role |
|--------|-----------|------|
| +0 `bc54` | 9 | Normal gameplay → `Game_InitGameMode` |
| +8 `bc5c` | 0xb | Online error/timeout |
| +16 `bc64` | 4 | Dialog mode |
| +24 `bc6c` | 0xf | In-game loading/transition |
| +28–36 | ? | Set dynamically by `GameScreens_RegisterDynamic` |

## Key New Globals (session 2)

| Address | Role |
|---------|------|
| `00b8bc54` | Screen dispatch table base |
| `00b8f6a8` | Screen transition flag |
| `00a9ea64` | Chat object (0xf0c bytes) |
| `00bfc484` | World/park object (0x4740 bytes) |
| `00c65b80` | Network mode: 0/3=offline, 1=online, 2=LAN |
| `00b8b980/84/88` | World coords X/Y/Z = 400.0/100.0/200.0 |
| `00a06594` | Offline mode flag |
| `00a2d088` | GameSystems init flag |

## Screen Dispatch Table (fully resolved, session 5)

`ScreenDispatch_Init` (`006a0fb0`) writes all entries statically. Slots 0x10–0x12 remain 0.
`GameScreens_RegisterDynamic` creates ScreenList dialog objects — NOT dispatch entries.

| Screen ID | Addr | Function | Role |
|-----------|------|----------|------|
| 0–3 | bc30–3c | `Screen_Stub0–3` (006a2f70–2fd0) | Stubs; return 0 |
| 4 | bc40 | dialog fn | Dialog startup (Game_PostInit) |
| 5 | bc44 | `Screen_IntroMovieStart` (006a3020) | Play bf.tgq intro → screen 6 |
| 6 | bc48 | `Screen_IntroMovieWait` (006a3070) | Wait movie done → screen 7 |
| 7 | bc4c | `Screen_ParkMovieStart` (006a30c0) | Play park TGQ → screen 8 |
| 8 | bc50 | `Screen_ParkMovieWait` (006a3100) | Wait movie done → screen 9 |
| 9 | bc54 | `Game_InitGameMode` (006a3150) | Normal gameplay init |
| 10 | bc58 | `Screen_ParkRelease` (006a43a0) | Park release (modes 0-3); tflag=1 |
| 0xb | bc5c | `Screen_GameLoad` (006a47b0) | Game loading/transition |
| 0xc | bc60 | `Screen_Quit` (006a4cd0) | Full teardown + quit flag |
| 0xd | bc64 | `Screen_DialogRedirect` (006a4e40) | Redirect → screen 0xe |
| 0xe | bc68 | `Screen_DialogExit` (006a4e70) | Exit dialog → screen 10 |
| 0xf | bc6c | `Screen_LoadComplete` (006a4ee0) | Load done → screen 10 |
| 0x10–12 | bc70–78 | **0 (unused)** | Never written |
| 0x13 | bc7c | `Screen_ATMInit` (006a5a70) | ATM_Init → screen 0x14 |
| 0x14 | bc80 | `Screen_ATMLoop` (006a5a90) | Game loop while ATM active; tflag=1 |
| 0x15 | bc84 | `Screen_ATMExit` (006a5ea0) | ATM cleanup |

Startup flow: screen 0 → (Game_PostInit) screen 4 → 5 → 6 → 7 → 8 → 9 (gameplay)
TGQ movies: `Movie_PlayIntro` (006a1780), `Movie_PlayParkTheme` (006a1930)
Park theme selection: scenario flags &0x80000007 → bub/buc/grav/jug/mir/plan/roc/roll.tgq

## Game Mode System

`DAT_00a06558` = game mode manager object. `DAT_00a06580` = linked list of 3 mode nodes.
`DAT_00a0656c` = current mode index (0=none, 1/2/3).

- Mode 3 = normal single-player park (set by WinMain at startup; skips Renderer_SwitchToMode1)
- Mode 1 = alternate renderer config (multiplayer lobby, transition states; `Renderer_SwitchToMode1` forces this when mode != 3)
- Mode 2 = LAN mode (triggers LAN-specific path in `Game_InitGameMode`)
- Mode 4 = reset to 0 (index 0 = no mode)

Sound lazy-loading: confirmed via `Sound_Update` per-frame (NOT explicit park init call).
Config_Init 3 paths: runtime-filled buffers — not statically identifiable.
Renderer_Init: called from `Game_PostInit`; creates D3D device at DAT_00adf080.

## Render Pipeline (confirmed session 6)

`GameLoop_Update` (`006a4fd0`) frame order:
```
camera lerp → SetCamera (00652b70) → Renderer_FlushState (00652560)
→ Music_Update (00716ed0) → FUN_0050aa30 (unknown)
→ Ride_RenderSprites → interp×3
→ Camera_PathFollow (00488230) → Entity_AnimationRenderTick (00475900)
→ CoasterEditor_EntityUpdate(2) (004a0a70) → Camera_Update (00467930)
→ UI_RenderLayer(0) → UI_RenderLayer(1) → Renderer_Present
```

See `docs/decompile/subsystem-gamescreen.md` § Render Pipeline for full detail.

## ParkMap Layout (confirmed session 6)

`DAT_00aa1484` = 0x1EAB90-byte block ("World_Struture"). 5 sections:

| Section | Offset | Count | Stride | Role |
|---------|--------|-------|--------|------|
| Header | +0x000 | — | — | Dims, scenario flags |
| A — Tile grid | +0x418 (entries 1+ at +0x460) | 0x4000 | 0x48 | 128-col tile map, 1-indexed |
| B — Path nodes | +0x120438 sentinel (+0x120460 entries) | 0x4000 | 0x28 | Connection graph, 1-indexed |
| C | +0x1C1564 | 0x4000 | 10 | Purpose TBD |
| D | +0x1E9618 | 0x96 | 0x24 | Purpose TBD |
| Footer | +0x1EAB60 | — | — | Flags, sub-mode at +0x1EAB78 |

Tile access: `base + 0x418 + (row*128+col+1)*0x48`. Tile+0x8 = type enum (see subsystem-parkmap.md §Tile type codes).

Key tile fields: +0x8 = type, +0x0E = ushort flags (bit 0x20 = neighbour-connected), +0x10 = entity slot index, +0x20 = occupancy counter, +0x24 = occupant flag, +0x28 = entity chain head.

**Terrain height system** (separate from ParkMap, in `DAT_00a2b1e4 + 0x6c`):
- Heights NOT in tile grid — stored as `float[(width+1)*(height+1)]` corner grid at `terrain+0x28`
- Each tile is **10×10 world units** (cell scale at `terrain+0x10/0x14 = 10.0`)
- World X = col×10 + origin_x, World Z = row×10 + origin_z
- `Terrain_GetHeight(world_x, world_z)` (`004a8430`): cell + fraction + diagonal split + bilinear
- Path flags (4 bytes/cell) at `terrain+0x2c`: bits 0x1=water, 0x4/0x800=diagonal, 0x1000–0x8000=corner shade, byte+1=path connections

**Heightmap origin — `<level>\Terrain\base.md2`** (session 7, confirmed):
- Custom format magic `0x1cd15d46` (NOT Quake2 MD2); self-relative pointer blob
- `Terrain_Load` (`004a4dd0`) → `MD2_Load` (`004d6f20`) reads the raw blob and patches all internal pointers
- Terrain sub-object embedded at `file_base[0x6c]`; heightmap float array at `terrain_obj+0x28` (file-relative ptr patched at load time)
- `Base.map` contains per-tile byte flags (chunk "MAP ", one byte/tile) — NOT heights
- `base.lnd` = procedural texture lookup tables — NOT heights
See `docs/decompile/subsystem-parkmap.md` for full detail.

## Current Session: Next Steps

1. **ParkMap Section C/D** — strides 10 and 0x24; purpose unknown; follow `SecC_EntryInit` callers + Section D init fn
2. **Tile +0x04, +0x0C, +0x12–0x1F, +0x2A–0x47** — still unmapped; follow SAM loader tile-write path
3. **Peep struct fields** — stride 0xAC; map sprite ID, state machine, path node ptr, group ID
4. **Ride struct layout** — linked list at `DAT_00b8c5c8`; fields at +0x00–0x40 per node
5. **`FUN_0050aa30`** — render pipeline step after `Music_Update`; purpose unknown

After each batch: always `rename_function_by_address` + `set_plate_comment` in Ghidra, then write to `docs/decompile/subsystem-<name>.md`.
