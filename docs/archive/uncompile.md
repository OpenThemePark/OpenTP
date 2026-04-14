# TPI_Debug.exe — Decompilation Reference

**Binary:** `TPI_Debug.exe` — debug build of Theme Park Inc (Beta_21), EA/Bullfrog 2000  
**Source root:** `c:\park2000\source\game\`  
**Loaded in:** Ghidra via MCP  
**Entry point:** `0x0163e1fd`  
**Size:** ~15 MB  

Companion to `game_exe_decompile.md` (session log). This file is the **structured reference**: methodology, source map, and findings.

---

## 1. How to Work With This Binary

### 1.1 Binary Characteristics

- **32-bit Win32 PE**, x86, MSVC circa 2000
- **Debug build** — assert strings are intact in `.rdata` and reveal source file paths, field names, and function names
- **No public symbols** — PDB not shipped; all game functions are either unnamed or bear exception-table labels
- **Hashed DLL imports** — `GetModuleHandleA` / `GetProcAddress` called at startup to resolve DLL functions at runtime; they appear as `EXT_FUN_xxxxxxxx` thunks in Ghidra
- **Obfuscated code sections** — at least some regions (`FUN_005740a0`, `Catch@00429a23`) contain deliberately corrupted instructions (I/O port reads `in(0x68)`, `halt_baddata`); this is an anti-tamper layer applied to the release over the debug build, not the debug source itself

### 1.2 Ghidra Setup

1. Load `TPI_Debug.exe` as Windows PE in Ghidra
2. Run auto-analysis (accept defaults); this will label exception handlers as `Catch@` and `Unwind@`
3. Install and start the Ghidra MCP bridge for remote tool access
4. Do **not** rely on cross-references via MCP — `get_xrefs_to` returns empty for most `.rdata` addresses because Ghidra's auto-analysis did not trace obfuscated code paths

**2026-04-09 Codex/MCP status**
- Local Codex config now points at the `bethington/ghidra-mcp` checkout via a framed stdio wrapper with explicit `GHIDRA_MCP_URL=http://127.0.0.1:8089/`
- The bridge supplements `/mcp/schema` with the headless-only project/program endpoints missing from the live schema (`list_projects`, `open_project`, `load_program_from_project`, etc.), so normal Codex use no longer needs raw HTTP fallbacks
- Headless import + auto-analysis of `TPi_Debug.exe` succeeded through the patched MCP path; current program info reports **1,842 functions**, **2,793 symbols**, and **17 memory blocks**

### 1.3 What Ghidra CAN Find

| Source | Reliability |
|--------|-------------|
| `.rdata` strings (`list_strings`) | ✅ Reliable — all assert strings intact |
| Named functions (`search_functions_by_name`) | ⚠ Still sparse after headless analysis — useful anchors remain string/source-path driven |
| `FUN_` unnamed functions | ⚠ Better than the initial string-only pass — headless analysis now finds **1,842** functions, but many gameplay regions remain partially analyzed or obfuscated |
| `Catch@` / `Unwind@` functions | ⚠ These are SEH landing pads, not game logic; some overlap obfuscated regions |
| Cross-references from code to `.rdata` | ❌ Still not resolved reliably — `analyze_data_region(0x00f600d0)` and `analyze_data_region(0x00f3934c)` both returned `xref_count=0` |
| Decompilation of game functions | ❌ Blocked by obfuscation in most tested addresses |

### 1.4 Effective Techniques

**String archaeology** — the most productive approach for TPI_Debug.exe:  
- `list_strings(filter="keyword")` finds assert conditions, format strings, and source file markers
- Source file markers (e.g. `"C:\park2000\source\game\Core\Code\TPHField.cpp"`) cluster with the assert strings from that file — everything between two file markers belongs to that source file
- Field names in assert messages (e.g. `"mNumObjectControls"`) reveal class layouts
- Even after headless auto-analysis, `.rdata` string anchors remain more reliable than xrefs for texture-generation work

**Known function addresses** — use `decompile_function_by_address` with addresses found from:
- CLAUDE.md function table (e.g. `FUN_00660d80` = path placement)
- Prior Game.exe analysis in `game_exe_decompile.md` (same source, different build)

**Game.exe as parallel target** — Game.exe (release build, `game_exe_decompile.md`) has ~20,717 analyzed functions. For any function blocked by obfuscation in TPI_Debug.exe, find the equivalent address in Game.exe.

### 1.5 Decompilation Workflow Used Here

For the terrain/proc-texture path, the working order is:

1. **Object dump / object inventory**  
   Start with memory blocks, image base, strings, and currently analyzed function count. This tells us which binary is usable for which stage:
   - `TPi_Debug.exe` is best for source-file markers and asserts.
   - `Game.exe` is best for actual function recovery.

2. **Disassembly**  
   Confirm the raw branch/call structure before trusting decompiler output, especially around wrappers and flag gates.

3. **Control-flow analysis**  
   Use `analyze_control_flow` to measure complexity, block count, and loop presence. This separates:
   - small wrappers/gates,
   - medium initialization workers,
   - large orchestration/load functions.

4. **Control-flow graph generation/reduction**  
   Treat the MCP block list as the recoverable CFG summary, then reduce it to semantic stages:
   - resource/path setup,
   - object/grid preparation,
   - per-cell terrain pass,
   - optional proc-texture path,
   - final renderer/mesh follow-up.

5. **Data-flow analysis**  
   Infer data flow from decompiler locals, pointer offsets, globals, and repeated memory accesses. In this setup the dedicated `analyze_data_flow` tool is not exposed, so this step is manual.

6. **Variable inference**  
   Infer structure roles from field offsets and usage patterns, not from current OpenTPI naming. Example:
   - terrain runtime grid at `terrainObj + 0x6c`
   - proc-texture working object at `procContext + 0x440`
   - height samples at `grid + 0x28`
   - per-cell flags at `grid + 0x2c`

This ordering matters because the original executable is the source of truth; current OpenTPI code is only a comparison aid.

---

## 2. Reconstructed Source Code Map

Derived from assert string clustering in `.rdata`. Addresses are the `.rdata` string locations, not code addresses.

### 2.1 Directory Structure

```
c:\park2000\source\game\
├── Control\Code\       ← Game logic layer (loop, input, I/O, settings)
├── Core\Code\          ← Game object layer (rides, terrain, camera, peeps)
├── World\Code\         ← Simulation layer (world state, objects, AI, economy)
├── RideAnim\Code\      ← Ride animation system
├── UI_Game\Code\       ← In-game UI panels
├── Engine2000\Code\    ← Rendering engine (DirectDraw/D3D, textures, meshes)
└── (library dirs)      ← Keeper/LB library code (0x00f7xxxx range)
```

### 2.2 Control\Code — Game Logic Layer

| File | .rdata addr | Notes |
|------|------------|-------|
| `Clock.cpp` | `0x00f2e720` | In-game time |
| `ExitErr.cpp` | `0x00f2ff9c` | Fatal error handler |
| `Game.cpp` | `0x00f30194` | Main loop; `SetupNewLevel` (see §3.1) |
| `keyboard.cpp` | `0x00f30890` | Input handling; keyboard category dispatch |
| `message.cpp` | `0x00f30ef8` | Message posting |
| `msgcntr.cpp` | `0x00f31144` | Message/subscription system |
| `RideDB.cpp` | `0x00f3166c` | Ride database; loads supplemental meshes |
| `SaveLoad.cpp` | `0x00f31c10` | Save/load orchestration (SAD_* modules) |
| `SkyObjects.cpp` | `0x00f35234` | Sky rendering |
| `TPOptions.cpp` | `0x00f35c44` | Option settings |
| `TPResource.cpp` | `0x00f35d74` | Resource management |
| `TPSettings.cpp` | `0x00f36234` | `TextureCacheSize` config key |
| `TPString.cpp` | `0x00f3634c` | String lookup |

### 2.3 Core\Code — Game Object Layer

| File | .rdata addr | Notes |
|------|------------|-------|
| `DynamicMesh.cpp` | `0x00f36524` | Animated mesh |
| `Mem.cpp` | `0x00f36598` | Memory management |
| `ParseTCT.cpp` | `0x00f366b8` | `.tct` path tile config parser; `PathTex`/`SPathTex` sections |
| `TPAdvisor.cpp` | `0x00f36810` | In-game advisor |
| `TPCamera.cpp` | `0x00f369bf` | Camera |
| `TPCoaster.cpp` | `0x00f36c07` | Coaster ride object |
| `TPCoasterCar.cpp` | `0x00f372a8` | Coaster car physics object |
| `TPCoasterCollision.cpp` | `0x00f37320` | Coaster collision |
| `TPCoasterLoad.cpp` | `0x00f373f8` | Coaster model loading |
| `TPCoasterPhysics.cpp` | `0x00f3772c` | Coaster physics |
| `TPCoasterTrack.cpp` | `0x00f37af4` | Track layout |
| `TPCoasterUI.cpp` | `0x00f37bdc` | Coaster UI |
| `TPConfig.cpp` | `0x00f38e68` | Config loading |
| `TPDialog.cpp` | `0x00f38f08` | Dialog system |
| `TPEmbed.cpp` | `0x00f38fa0` | Embedded object |
| `TPEngine.cpp` | `0x00f39134` | Core engine init |
| `TPHeap.cpp` | `0x00f39258` | Custom heap allocator |
| **`TPHField.cpp`** | **`0x00f392c4`** | **Heightfield / terrain — loads `base.lnd`; drives proc-texture (see §3)** |
| `TPHMap.cpp` | `0x00f39404` | Height map |
| `TPHoarding.cpp` | `0x00f39710` | Billboard/hoarding |
| `TPInstance.cpp` | `0x00f39788` | Placeable object instance |
| **`TPLevel.cpp`** | **`0x00f3984c`** | **Level loading — calls TPHField, TPHMap, etc.** |
| `TPLight.cpp` | `0x00f398f0` | Dynamic lighting |
| `TPMain.cpp` | `0x00f39a90` | Core entry / main tick |
| `TPMemory.cpp` | `0x00f39ad0` | Memory pool |
| `TPMesh.cpp` | `0x00f39df8` | Mesh; "Ridename texture generator" path resolution |
| `TPPointer.cpp` | `0x00f39edc` | Mouse pointer |
| `TPRide.cpp` | `0x00f39fec` | Ride object (visit queue, capacity, GTexture path) |
| `TPRide2.cpp` | `0x00f3aab8` | Extended ride; "has procedural base" export flag |
| `TPRideEffect.cpp` | `0x00f3ac58` | Ride effects |
| `TPSkirt.cpp` | `0x00f3acec` | Ride skirt geometry |
| `TPUniqueID.cpp` | `0x00f3b01c` | Unique ID system |

### 2.4 World\Code — Simulation Layer

| File | .rdata addr | Notes |
|------|------------|-------|
| `analyser.cpp` | `0x00f485e4` | Park analyser |
| `Arrival.cpp` | `0x00f48b8c` | Peep arrival |
| `BankAccount.cpp` | `0x00f49320` | Finance |
| `BlockSave.cpp` | `0x00f495dc` | Block-level save |
| `challenges.cpp` | `0x00f4999c` | Challenge/objective system |
| `CompanyEmail.cpp` | `0x00f4a60c` | In-game email |
| **`Control.cpp`** | **`0x00f4a9d8`** | **`CControlManager` — object control states (peeps/rides); `mObjectControls[]`, `MAX_CONTROL_ENTRIES`** |
| `CutsceneCtrl.cpp` | `0x00f4aabc` | Cutscene controller |
| `DelayedScript.cpp` | `0x00f4af8c` | Deferred script execution |
| `Entertainer.cpp` | `0x00f4b064` | Entertainer staff |
| `Gardener.cpp` | `0x00f4b1f4` | Gardener staff |
| `guard.cpp` | `0x00f4b388` | Guard staff |
| `Handyman.cpp` | `0x00f4b5bc` | Handyman staff |
| `Map.cpp` | `0x00f4bc58` | World map object |
| **`MapAttribReader.cpp`** | **`0x00f4c14c`** | **Reads `base.map` tile attributes (TP2M format)** |
| `MapCell.cpp` | `0x00f4c2b8` | Individual map cell |
| `MapDelta.cpp` | `0x00f4c520` | Map change delta; `MapDelta::Rotate` |
| `mechanic.cpp` | `0x00f4c5b8` | Mechanic staff |
| `MechanicHQ.cpp` | `0x00f4c978` | Mechanic HQ |
| `Object.cpp` | `0x00f4ca30` | Base object |
| `ObjectiveHQ.cpp` | `0x00f4e3e4` | Objective tracking |
| `ParkTime.cpp` | `0x00f4eb1c` | Park time management |
| `Peep.cpp` | `0x00f4ed88` | Visitor peep |
| `Person.cpp` | `0x00f4fbc8` | Person base class |
| `PersonQueue.cpp` | `0x00f509fc` | Queue management |
| `Researcher.cpp` | `0x00f51a48` | Researcher staff |
| `ResearchLab.cpp` | `0x00f51b6c` | Research lab |
| `Shares.cpp` | `0x00f5214c` | Share price system |
| `Spam.cpp` | `0x00f525d0` | Spam/messaging |
| `SpecialRides.cpp` | `0x00f52b14` | Special ride types |
| `staff.cpp` | `0x00f52ff4` | Staff base class |
| `StaffAgency.cpp` | `0x00f53b60` | Staff agency |
| `StaffHQ.cpp` | `0x00f54188` | Staff HQ |
| `TagSystem.cpp` | `0x00f549b0` | Object tagging |
| `TagTable.cpp` | `0x00f54ef8` | Tag lookup table |
| `Thing.cpp` | `0x00f54ff8` | Thing base class (`CWorld::GetThing()`) |
| `Thoughts.cpp` | `0x00f55550` | Peep thought system |
| `TrackCell.cpp` | `0x00f55660` | Track cell |
| `TrainingRoom.cpp` | `0x00f55728` | Staff training |
| `vehicle.cpp` | `0x00f55b48` | Vehicle object |
| `VehicleCallbacks.cpp` | `0x00f55e74` | Vehicle event callbacks |
| `Weather.cpp` | `0x00f5606a` | Weather system |
| `World.cpp` | `0x00f5620c` | `CWorld` — world container, `SetWorldState` |

### 2.5 RideAnim\Code

| File | .rdata addr | Notes |
|------|------------|-------|
| `RADataControl.cpp` | `0x00f3ce38` | Ride animation data controller |
| *(qickload paths)* | `0x00f3a144` | `"%s\%s\qickload.txt"`, `"%s\%s\%s\qickload.txt"` |

### 2.6 Engine2000\Code — Rendering Engine

| File | .rdata addr | Notes |
|------|------------|-------|
| `FSHReader.cpp` | `0x00f5babc` | FSH/SHPI texture atlas reader |
| `tb_clipping.cpp` | `0x00f5bd60` | View frustum clipping |
| `tb_decode_fsh.cpp` | `0x00f5c8cc` | FSH pixel decoding |
| `tb_decode_rle.cpp` | `0x00f5c954` | RLE decompression |
| `tb_decode_tqi.cpp` | `0x00f5c9f8` | TQI FMV video frame decoder |
| `tb_drawprimitive.cpp` | `0x00f5cc28` | D3D `DrawPrimitive` wrappers |
| `tb_drawprimitive_d3d.cpp` | `0x00f5d020` | D3D-specific draw primitive |
| `tb_envmap.cpp` | `0x00f5d9b8` | Environment mapping (reflection) |
| `tb_ezsprite.cpp` | `0x00f5ff6c` | Easy sprite helper |
| **`tb_gamut.cpp`** | **`0x00f60010`** | **Color gamut / palette management — feeds proc-texture generator** |
| **`tb_hfield_proctexture.cpp`** | **`0x00f601f4`** | **Procedural terrain texture generator (see §3)** |
| `tb_lightmanager.cpp` | `0x00f60edb` | Light manager |
| `tb_loaders.cpp` | `0x00f60ff8` | Asset loader wrappers |
| `tb_loadmanager.cpp` | `0x00f611b4` | Load manager / streaming |
| `tb_map.cpp` | `0x00f61684` | 2D minimap renderer |
| `tb_mapzoom.cpp` | `0x00f617c4` | Minimap zoom |
| `tb_matrix.cpp` | `0x00f61977` | Matrix math |
| `tb_memory.cpp` | `0x00f619d8` | Engine memory pool |
| `tb_mesh.cpp` | `0x00f61b78` | Mesh rendering |
| `tb_mesh_exttexture.cpp` | `0x00f61d5c` | External / generated texture pipeline; `TF_IsGeneratedTexture` flag |
| `tb_mesh_shadow.cpp` | `0x00f61eec` | Mesh shadow pass |
| `tb_printf.cpp` | `0x00f62184` | Debug printf |
| `tb_profiler.cpp` | `0x00f62234` | In-engine profiler |
| `tb_rain.cpp` | `0x00f627c4` | Rain particle system |
| `tb_renderlist.cpp` | `0x00f62950` | Render list / sort |
| `tb_rendermemory.cpp` | `0x00f62c44` | Render-frame memory |
| `tb_resource_display.cpp` | `0x00f62d1c` | `"Textures cached: %d"`, `"Texture surface usage: 256 (%d,%d) - 128 (%d,%d)"` |
| `tb_resource_system.cpp` | `0x00f62ef0` | Resource system |
| `tb_sky.cpp` | `0x00f632e4` | Sky rendering |
| `tb_splash.cpp` | `0x00f63390` | Splash/loading screen |
| `tb_sprite.cpp` | `0x00f635f0` | Sprite renderer |
| `tb_spritelist.cpp` | `0x00f636c8` | Sprite batch list |
| `tb_texture_d3d.cpp` | `0x00f63ad8` | D3D texture surface management |
| `tb_textureentry.cpp` | `0x00f64898` | Texture entry (file-to-surface mapping) |
| `tb_texturecache_core.cpp` | `0x00f64084` | Texture cache eviction |
| `tb_texturecache_init.cpp` | `0x00f64288` | Texture cache init; reads `TextureCacheSize` from SAM |
| `tb_texturecache_upload.cpp` | `0x00f64500` | Upload tiles to VRAM |
| `viewfrustrum.cpp` | `0x00f64ad4` | View frustum |

---

## 3. Terrain Texture Generation System

### 3.1 Level Load Chain

```
Game.cpp: SetupNewLevel()
  └─ TPLevel.cpp: Load()
       ├─ TPHField.cpp: Init(levelPath)      ← loads base.lnd
       ├─ TPHMap.cpp: Load()                 ← loads `Terrain\Base.map` in the release `Game.exe`
       ├─ TPLevel.cpp: LoadTerrain()
       │    └─ tb_hfield_proctexture.cpp: Init()
       │         "Attempting to initialize procedural textures"
       │         (fails gracefully: "Procedural textures not allowed...")
       └─ ParseTCT.cpp: Load(name.tct)       ← loads path tile config
```

2026-04-08 release-`Game.exe` follow-up:
- `thunk_FUN_004a52c0()` constructs `"%s\Terrain\Base.map"` and passes it into the `MAP ` chunk parser wrapper at `thunk_FUN_0064e650()`.
- `FUN_004b0530()` calls that map loader, then reads four globals via `0064e890/8b0/8d0/8f0`.
  Further tracing shows they are the active map rectangle:
  - `0xA0259C` = X start / origin offset
  - `0xA025A0` = Y start / origin offset
  - `0xA025A4` = width
  - `0xA025A8` = height
  `FUN_00647fd0()` uses width/height to clear/init only the active rectangle in the 128×128 runtime tile array, and `FUN_005d83e0()` subtracts the origin pair before copying parsed MAP bytes into runtime tile records.
- `thunk_FUN_004a4dd0()` separately loads `base.md2`, then `base.lnd`, and routes `base.lnd` into the procedural-texture path (`006ce3d0` family).
- No extra `Terrain\Base.*` filename has been recovered yet for a standalone height asset.

Inference:
- the older `TPHMap.cpp = "height map"` label likely refers to the park map/tile subsystem rather than a confirmed separate terrain-height file,
- terrain height is at least authored from the `base.md2` terrain object, while `base.map` provides tile/state data and `base.lnd` provides terrain surface generation.

### 3.1.1 Working Terrain Layer Model

Current best executable-and-asset-backed model:

1. **Static terrain mesh layer**  
   `base.MD2` and companion terrain meshes carry the authored terrain geometry and reference ordinary terrain-local textures such as:
   - `rock1.tga`, `rockblend.tga`, `rocktop.tga`
   - `cliffblend.tga`
   - `river2.tga`
   - theme-local materials such as `ww_g03a.tga` or `an_g04.tga`

   This is the first visible terrain base. It is not built from `proc_tex/base1.fsh` / `base2.fsh`.

2. **Park tile/state layer**  
   `base.map` describes the 128x128 park tile/state grid and active rectangle, not the terrain color-generation recipe.

3. **Path/queue texture layer**  
   `<theme>.tct` maps `PathTex` and `QueueTex` entries onto `terrain/pathtex/` and queue/path assets.
   This is the autotiled path surface system, separate from the terrain proc-texture system.

4. **Procedural terrain surface layer**  
   `base.lnd` plus `terrain/proc_tex/control.fsh` feed the procedural terrain generator.
   The `control.fsh` asset is confirmed SHPI `G231`, one `cont` image, `384x344`, in all tested themes.
   In at least the extracted water-theme assets, `proc_tex/` also contains:
   - `base1.fsh`, `base2.fsh`
   - `mid1.fsh`, `mid2.fsh`
   - `top1.fsh`, `top2.fsh`
   - `baseblend`, `midblend`, `topblend`
   - `basecover`, `mid1cover`, `mid2cover`, `top1cover`, `top2cover`

Best current interpretation:
- if you mean `proc_tex/base1.fsh` / `base2.fsh`, those look like **inputs to the procedural terrain generator**, not the raw static terrain base;
- the authored visible terrain base starts from `base.MD2` + ordinary terrain textures;
- path tiles are a separate `.tct`-driven overlay system again.

Practical takeaway:
- **static terrain mesh/materials first**
- **path/queue autotiles as a separate system**
- **procedural terrain colouring/blending on top of the terrain runtime**

### 3.2 CTPHField — Heightfield Class (`Core\Code\TPHField.cpp`)

Owns the terrain geometry and the `base.lnd` file:

```cpp
// Path format confirmed from assert strings:
sprintf(path, "%sbase.lnd", levelTerrainPath);
// e.g. "Data\levels\science\terrain\base.lnd"
```

**LND file role:**
- Binary file; version byte `0x03` at offset 0
- Bytes `[0x01..0x0A]`: 10-parameter gradient ramp config
- `[0x14..0x413]`: 256-entry RGBA palette (1024 bytes) — **palette entry 1 = grass base colour**
- `[0x414+]`: 3 channel blocks × 13 image sub-blocks each (procedural texture blend channels)
- The palette and channel blocks feed `tb_gamut.cpp` (color gamut) and then `tb_hfield_proctexture.cpp`

**Confirmed:** the LND is NOT a tile-index map. It drives a *procedural texture generator* that runs at level load time to bake terrain surface textures onto the mesh.

Release-`Game.exe` confirmation:
- `thunk_FUN_004a4dd0()` opens `base.md2` before its `base.lnd` path build.
- `thunk_FUN_004a4dd0()` calls `FUN_00461000()` to load `Terrain\<theme>.tct`, then later calls `FUN_006ce3d0(base.lnd, mode)` for procedural textures.
- `FUN_004a5330()` clones the terrain object's internal `+0x6c` grid into a separate heap structure, copying:
  - header fields,
  - a float height row array at `+0x28`,
  - a per-cell flag array at `+0x2c`.
- `FUN_004a4ed6()` then walks that runtime grid using literal `10.0f` spacing between neighbouring samples, derives slope vectors, and writes terrain-cell flags back into the copied structure.
- This strengthens the split:
  - `base.md2` = terrain geometry source for a runtime heightfield/grid,
  - `base.lnd` = procedural terrain surface generation,
  - `.tct` = path texture config.

Executable-backed function roles:
- `FUN_004a4dd0()` is the high-level terrain loader/orchestrator.
  Control-flow metrics from MCP:
  - 29 basic blocks
  - cyclomatic complexity 38
  - 2 loops
  - 25 calls
- The function reduces into five stages:
  1. build/open `Terrain` path and load `base.md2`
  2. resolve the terrain object and cache `terrainObj->grid`
  3. call `FUN_00461000()` for `<theme>.tct`
  4. walk the runtime grid and set per-cell terrain flags from neighbouring height samples
  5. clone the grid, optionally run `base.lnd` procedural textures, then finish renderer-side setup

- `FUN_004a5330()` is not a renderer; it is a grid-clone helper for the terrain runtime data.
  Control-flow metrics:
  - 15 basic blocks
  - cyclomatic complexity 11
  - no loops detected by MCP, but two bounded copy regions are visible in the decompiler
  It copies:
  - a 0x30-byte header,
  - the array referenced from slot `+0x28` / index 10,
  - the array referenced from slot `+0x2c` / index 11.

Executable-backed LND parsing details:
- `FUN_006bba20()` is a strong candidate for the core `base.lnd` parser used by the proc-texture system.
  It:
  - opens the file path passed in from the proc-texture worker,
  - requires leading version byte `0x03`,
  - reads the next 10 config bytes into the proc-texture context,
  - builds several 256-entry ramp/lookup tables from those bytes,
  - then iterates **3 channel blocks** and **13 sub-blocks per block**.
- `FUN_006b9410()` is the small helper used when the currently selected block should actually be consumed rather than skipped.
  It reads one 4-byte field, one 1-byte field, then advances over **13** image payloads.
- This matches the asset-side structure already inferred from `base.lnd`:
  - version byte,
  - 10-byte parameter block,
  - 3 x 13 image-sub-block grouping.

### 3.3 Procedural Texture Generator (`Engine2000\Code\tb_hfield_proctexture.cpp`)

The engine's terrain surface baking system. Profiler labels confirm the pipeline stages:

| Profiler label | Stage |
|---------------|-------|
| `" (hfield,mapwho,switch)"` | Per-frame dispatch — heightfield, object-map, switching |
| `" - gamut"` | Color gamut lookup (palette → target color space) |
| `" - - procedural"` | Procedural texture sample / blend |
| `" - - hfield draw"` | Terrain mesh draw pass |
| `" - - hfield light"` | Per-vertex lighting on terrain |

**System can be disabled at runtime** — when `enginedebug.txt` has the disable flag:
```
"Procedural textures not allowed, refer to enginedebug.txt for possible explaination"
```

**2026-04-09 MCP/headless confirmation**
- `search_strings("procedural")` still resolves the key proc-texture anchors at:
  - `0x00f600d0` — `"Procedural textures not allowed, refer to enginedebug.txt for possible explaination"`
  - `0x00f60134` — `"Attempting to initialize procedural textures"`
  - `0x00f63168` — `"Using procedural textures: %d"`
- `search_strings("tb_hfield_proctexture\\.cpp|TPHField\\.cpp|TPSettings\\.cpp|Using procedural textures")` confirms the source-file cluster:
  - `0x00f36234` — `TPSettings.cpp`
  - `0x00f392c4` — `TPHField.cpp`
  - `0x00f601f4` — `tb_hfield_proctexture.cpp`
  - `0x00f63168` — `"Using procedural textures: %d"`
- This strengthens the runtime split already inferred from string archaeology:
  - `TPSettings.cpp` holds the `TextureCacheSize` / runtime-config side,
  - `TPHField.cpp` holds the `base.lnd` load side,
  - `tb_hfield_proctexture.cpp` holds the terrain proc-texture bake path itself

Executable-backed worker split from release `Game.exe`:
- `FUN_006ce3d0()` is the proc-texture **gate**, not the heavy worker.
  - 6 basic blocks
  - cyclomatic complexity 5
  - checks `_DAT_00be2380 & 0x10000000`
  - if allowed and `DAT_00b8fa58 != 0`, forwards to `FUN_006cec50()`
  - otherwise, if debug logging is enabled, emits `"Procedural textures not allowed..."`
- `FUN_006cec50()` is the real proc-texture **initialization/apply worker**.
  - 19 basic blocks
  - cyclomatic complexity 19
  - 10 calls
  - allocates/frees working state at `param_1 + 0x440`
  - logs `"Attempting to initialize procedural textures"` when the debug bit is set
  - validates/initializes subordinate state via `006d4300/006d4360`
  - applies the requested work via `006d4780(param_2)`
  - cleans up and clears `+0x440` on failure

Current best variable inference from executable truth:
- `param_1` = proc-texture owner/context object
- `param_2` = required input/work descriptor
- `param_3` = setup/config handle passed into subordinate initialization
- `param_1 + 0x440` = cached proc-texture runtime object

Proc-texture quality / allocation path:
- `FUN_006d4360()` sets up the working proc-texture slots and may reduce requested quality from `0x40` to `0x20` or `0x10` based on runtime memory thresholds.
- `FUN_006b9830()` maps those values onto an internal quality mode and allocates a square RGBA scratch buffer of:
  - `64 x 64` for `0x40`
  - `32 x 32` for `0x20`
  - `16 x 16` for `0x10`
- This lines up with the repo-side note that original proc-texture output quality was configurable around 16 / 32 / 64 pixels per tile.

Proc-texture asset family observations from extracted theme data:
- `terrain/proc_tex/control.fsh` is a single-entry SHPI `G231` image named `cont`, size **384 x 344**, in all tested themes.
- In extracted water-theme assets, `terrain/proc_tex/` also contains six single-entry SHPI `G231` images:
  - `base1.fsh`, `base2.fsh`
  - `mid1.fsh`, `mid2.fsh`
  - `top1.fsh`, `top2.fsh`
  all at **128 x 128**.
- Their companions:
  - `baseblend.tga`, `basecover.tga`
  - `midblend.tga`, `mid1cover.tga`, `mid2cover.tga`
  - `topblend.tga`, `top1cover.tga`, `top2cover.tga`
  are also **128 x 128** grayscale images.

Best current interpretation:
- `control.fsh` is the low-resolution terrain-control map spread over the park in TPI-era data,
- `base/mid/top` are procedural source layers,
- `blend/cover` images are mask-like companions for compositing those layers,
- so `proc_tex/base1.fsh` / `base2.fsh` are part of the procedural terrain recipe, not the original static terrain-mesh base.

**2026-04-10 TPW cross-check (`tp.exe` / Theme Park World assets):**
- TPW `terrain.wad` files tested for `hallow` and `space` contain `base.lnd` and `base.map`, but no external `terrain/proc_tex/control.fsh` entry.
- Their `base.map` boundary rectangle is `x=4..88`, `y=0..95` (`85 x 96` cells), matching the SAM `HeightfieldWidth=95` / `HeightfieldHeight=84` values when treated as inclusive extents with swapped map axes.
- Their `base.MD2` still has a mesh named `heightfield`, but it has `0` vertices and `0` faces. This keeps supporting a runtime-generated buildable heightfield surface rather than a visible MD2 floor mesh.
- Space `base.MD2` contains the base texture family in its texture frame list: `sfl_bas2`, `sfl_bas6`, `sfl_bas1`, `sfl_bas5`, `sfl_bas3`, `sfl_bas4`.
- Halloween `base.MD2` contains the matching base-rock family: `hrk_bas1`, `hrk_bas2`, `hrk_bas3`, `hrk_bas6`, `hrk_bas4`, `hrk_bas5`.
- Static mesh material assignments mostly use one member of that family on cliffs (`sfl_bas2` for Space, `hrk_bas1` for Halloween), while the empty `heightfield` marker implies the buildable park surface is generated separately and can select among the family variants.
- Therefore `base.lnd` should not be described as *only* final colour data. It appears to carry the terrain-surface control/selector data that works with the base texture family to alternate buildable-ground tile variants.
- Space original-game sample, first buildable column with game-style origin `(0,0)` at bottom-left and the first coordinate increasing toward top-left: `0,0=sfl_bas1`, `1,0=sfl_bas2`, `2,0=sfl_bas2`, `3,0=sfl_bas6`, `4,0=sfl_bas2`, `5,0=sfl_bas1`, `6,0=sfl_bas5`, `7,0=sfl_bas2`, `8,0=sfl_bas2`, `9,0=sfl_bas2`, `10,0=sfl_bas2`, `11,0=sfl_bas2`, `12,0=sfl_bas1`, `13,0=sfl_bas2`, `14,0=sfl_bas1`, `15,0=sfl_bas2`, `16,0=sfl_bas3`, `17,0=sfl_bas6`.
- Negative decoder check: treating `base.lnd` body bytes at `0x414` as a raw RGBA tile plane/signature map does **not** reproduce that sample. The current heuristic matched only 6 of 18 entries and the same raw RGB signature mapped to different original variants, so that path is not a valid `bas1..bas6` decoder.
- `tp.exe` and Space data make a direct `base.map = bas index` interpretation unlikely: Space `base.map` only stores attribute classes (`0x00`, `0x01`, `0x08`, `0x11`, `0x90`, `0x94`), while `tp.exe` has separate xrefs for `Base.map` and `base.lnd` and no hardcoded `sfl_bas*` strings.
- The Space texture family is asset-side: `base.MD2` stores `sfl_bas2.TGA`, `sfl_bas6.TGA`, `sfl_bas1.TGA`, `sfl_bas5.TGA`, `sfl_bas3.TGA`, `sfl_bas4.TGA`. The unknown remaining step is the selector/compositor that maps procedural terrain control to that family order.

**Texture flag `TF_IsGeneratedTexture`** (from `tb_mesh_exttexture.cpp` assert):
```cpp
assert((*cst)->GetsTexture() && (*cst)->GetsTexture()->us_TextureFlags & TF_IsGeneratedTexture);
```
Meshes flagged with this get their surface generated by the proc-texture system at runtime rather than sampling a static FSH atlas.

### 3.4 Color Gamut (`Engine2000\Code\tb_gamut.cpp`)

The gamut system converts the LND palette into a lookup table used during proc-texture blending. Startup check:
```
" (gamut,matrix,drawprimitive ok)"  ← profiler / startup assert
```

Additional confirmed anchors from MCP string search:
- `0x00f60010` — `c:\park2000\source\game\engine2000\code\tb_gamut.cpp`
- `0x00f603d0` — `" (gamut,matrix,drawprimitive ok)"`
- `0x00f6269c` — `" - gamut"`

### 3.5 Ride Procedural Textures (`Core\Code\TPRide.cpp`, `TPRide2.cpp`)

Rides can also use procedural textures (for animated signs/name boards):
- Texture path: `"%s\GTexture"` — `{rideWadPath}\GTexture\` directory
- Exporter flag required: `"Ride %s has not been exported with 'has procedural base' selected"`
- If `"Ridename texture generator: Could not find local path"` — GTexture dir missing for that ride

### 3.6 Path Tile Textures (`Core\Code\ParseTCT.cpp`)

TCT files define which FSH textures map to which autotile combination:
- Section `PathTex` — primary path texture set
- Section `SPathTex` — secondary path texture set (activated by a game flag)
- 16 base entries (autotile patterns 0–15), + special entries 16–21 (baseblue, arrows, dark, straight, edge variants)
- `FUN_00461000()` picks the active section name at runtime:
  - defaults to `PathTex`,
  - switches to `SPathTex` when `FUN_004091d3()` returns true,
  - then tokenizes `levels/{name}/terrain/{name}.tct` and resolves entry filenames into terrain texture paths.
- `FUN_00461000()` is a path-texture loader wrapper, not the autotile placement state machine.
  Control-flow metrics:
  - 9 basic blocks
  - cyclomatic complexity 14
  - 10 calls
  - no loops
  Its concrete job is:
  1. choose `PathTex` vs `SPathTex`,
  2. build `"%s\\Terrain\\%s.tct"`,
  3. load/parse the TCT text,
  4. build the final terrain path prefix,
  5. hand the resolved section data to `004d7f60(...)`.
- The extracted `.tct` files still expose `QueueTex` sections rather than `SPathTex`; this mismatch is now an explicit open question rather than a settled rename.

Latest MCP string search still confirms the key parse tokens:
- `0x00f36670` — `PathTex`
- `0x00f3673c` — `SPathTex`

### 3.7 Texture Cache (`Engine2000\Code\tb_texturecache_*.cpp`)

- `TextureCacheSize` — SAM/options key that sets VRAM texture cache size
- Cache logs: `"Textures cached: %d"`, `"Texture surface usage: 256 (%d,%d) - 128 (%d,%d)"`
- `"Using procedural textures: %d"` — logged after init; 0 = disabled, nonzero = count of proc-texture surfaces

---

## 4. CControlManager (`World\Code\Control.cpp`)

**Not related to texture generation.** This manages game object "control states" (which AI/script owns a peep or ride at any given moment):

```cpp
class CControlManager {
    SomeControlEntry  mObjectControls[MAX_CONTROL_ENTRIES];
    int               mNumObjectControls;
    // ...
    SomeControlEntry* GetObjectControl(id);  // logs "id key not found 8-(" on miss
};
```

States referenced in strings: `"UNDER GUARD CONTROL"`, `"UNDER OBJECT CONTROL"`.  
Save module: `"mControlManager"` (serialized as part of world save).

---

## 5. Decompilation Blockers

| Issue | Detail |
|-------|--------|
| Code obfuscation | Several code regions (`0x005740a0`, `0x00429a23`) contain bad instruction data — `in(0x68)` port reads, `halt_baddata`; Ghidra cannot decompile these |
| xrefs not resolved | `get_xrefs_to` returns nothing for `.rdata` addresses; probably because the obfuscated code paths reference them via computed addresses |
| Function list incomplete | Only 71 `FUN_` entries in the main code range (mostly CRT/loader); true game functions are NOT auto-analyzed |
| SEH label confusion | Ghidra labels all exception landing pads as `Catch@` — these are scattered throughout the code range but are not the function bodies |

**Workaround:** Use `Game.exe` (release build, `game_exe_decompile.md`) for actual function decompilation. It has ~20,717 analyzed functions. All key addresses in that binary are already known (WAD loader, weather, RSE, language loader).

---

## 6. Key Addresses (TPI_Debug.exe)

| Address | Label | Description |
|---------|-------|-------------|
| `0x0163e1fd` | `entry` | PE entry — resolves KERNEL32/USER32 imports, calls `FUN_0163e280` |
| `0x0163e280` | `FUN_0163e280` | Import resolver (hashed DLL table) |
| `0x005740a0` | `FUN_005740a0` | Obfuscated; references `RAMain.cpp` string; do not attempt decompile |

**From Game.exe (equivalent functions, same source):**

| Game.exe address | Description |
|-----------------|-------------|
| `0x007FAC90` | WAD archive mounter |
| `0x00824100` | WAD TOC parser |
| `0x00660D80` | Path tile placement state machine (~115 KB) |
| `0x00641510` | Weather state serializer |
| `0x007CC930` | Stream read |
| `0x007CC960` | Stream write |
| `0x00441DA0` | Field tag emitter `(size, name_ptr, rw_flag)` |

---

## In-Game Tile Struct (from `FUN_00660d80` / `FUN_005c18b0`)

Tiles are 72-byte structs (0x48 bytes each):

```
Base address: DAT_00aa1484 + 0x418 + tileIndex * 0x48
tileIndex = y * 128 + x + 1   (1-based; index 0 = sentinel)

+0x04  mMeshInstance   uint32  — rendered quad mesh handle
+0x08  mType           uint32  — tile type enum (see below)
+0x0C  mNeighbours     uint8   — connected directions bitmask
+0x0D  mDirection      uint8   — tile orientation
+0x0E  mFlags          uint16
+0x10  mParentID       uint16  — index into mesh object table
+0x14  mTileData       12 bytes — tile display data (UV / world pos)
+0x20  mOverlapCounter uint16
+0x22  mHoardingNeighbours uint8
```

**mType enum** (different from base.map bytes):
`0`=empty, `7`=?, `0xB`(11)=path, `0x10`(16)=water, `0x19`(25)=?

**mNeighbours direction bits** (confirmed from switch in `FUN_00660d80`):
```
bit 0 (0x01) = North
bit 2 (0x04) = East
bit 4 (0x10) = South
bit 6 (0x40) = West
```
Bits 1,3,5,7 appear unused.

Second mesh table: `DAT_00aa1484 + 0x120438 + meshIndex * 0x28` (40 bytes/entry), indexed via `mParentID`.

`FUN_005d83e0()` fills the tile-state array from parsed MAP bytes after rebasing through the active rectangle globals:
- subtracts `0xA0259C` / `0xA025A0` from parsed map coordinates,
- writes the MAP attribute byte into each tile record,
- only affects cells that fall inside the 128×128 runtime array.

---

## Path Tile Texture Selection (TCT Autotiling)

`mNeighbours` (4 usable bits → 16 combinations) selects a TCT index for texture lookup:

- Textures from `terrain.wad/pathtex/` (or `spathtex/` when `FUN_006a13b0()` returns true)
- TCT file: `levels/{name}/terrain/{name}.tct` → `PathTex` section = index→filename map
- `SPathTex` section = secondary path texture map
- TCT indices 0–15 = autotile patterns (N+E+S+W combinations)
- TCT indices 16–21 = special: baseblue, arrows, dark, variant straight/edge
- Exact mNeighbours→TCT index lookup not yet found in Ghidra; `FUN_00660d80` is the placement state machine (~115 KB decompiled)
- The current Godot loader does not implement this pipeline yet; it loads `pathtex/` and `spathtex/` into cache but never parses `.tct` or maps neighbour masks onto those textures.
