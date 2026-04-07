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

### 1.3 What Ghidra CAN Find

| Source | Reliability |
|--------|-------------|
| `.rdata` strings (`list_strings`) | ✅ Reliable — all assert strings intact |
| Named functions (`search_functions_by_name`) | ❌ Almost none — only `entry`, `__itoa`, `xtoa`, one thunk |
| `FUN_` unnamed functions | ⚠ Partial — 71 found; most in `0x00b3xxxx`/`0x0163xxxx` range (CRT/loader) |
| `Catch@` / `Unwind@` functions | ⚠ These are SEH landing pads, not game logic; some overlap obfuscated regions |
| Cross-references from code to `.rdata` | ❌ Not resolved by MCP |
| Decompilation of game functions | ❌ Blocked by obfuscation in most tested addresses |

### 1.4 Effective Techniques

**String archaeology** — the most productive approach for TPI_Debug.exe:  
- `list_strings(filter="keyword")` finds assert conditions, format strings, and source file markers
- Source file markers (e.g. `"C:\park2000\source\game\Core\Code\TPHField.cpp"`) cluster with the assert strings from that file — everything between two file markers belongs to that source file
- Field names in assert messages (e.g. `"mNumObjectControls"`) reveal class layouts

**Known function addresses** — use `decompile_function_by_address` with addresses found from:
- CLAUDE.md function table (e.g. `FUN_00660d80` = path placement)
- Prior Game.exe analysis in `game_exe_decompile.md` (same source, different build)

**Game.exe as parallel target** — Game.exe (release build, `game_exe_decompile.md`) has ~20,717 analyzed functions. For any function blocked by obfuscation in TPI_Debug.exe, find the equivalent address in Game.exe.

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
       ├─ TPHMap.cpp: Load()                 ← loads height map
       ├─ TPLevel.cpp: LoadTerrain()
       │    └─ tb_hfield_proctexture.cpp: Init()
       │         "Attempting to initialize procedural textures"
       │         (fails gracefully: "Procedural textures not allowed...")
       └─ ParseTCT.cpp: Load(name.tct)       ← loads path tile config
```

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

---

## Path Tile Texture Selection (TCT Autotiling)

`mNeighbours` (4 usable bits → 16 combinations) selects a TCT index for texture lookup:

- Textures from `terrain.wad/pathtex/` (or `spathtex/` when `FUN_006a13b0()` returns true)
- TCT file: `levels/{name}/terrain/{name}.tct` → `PathTex` section = index→filename map
- `SPathTex` section = secondary path texture map
- TCT indices 0–15 = autotile patterns (N+E+S+W combinations)
- TCT indices 16–21 = special: baseblue, arrows, dark, variant straight/edge
- Exact mNeighbours→TCT index lookup not yet found in Ghidra; `FUN_00660d80` is the placement state machine (~115 KB decompiled)
