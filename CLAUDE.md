# OpenTWI — Claude Session Notes

## Project Overview
OpenTWI is a reimplementation of **Theme Park Inc** (2000, EA/Bullfrog), forked from OpenTPW (Theme Park World). Both games share the same engine and file formats.

- **Game:** Theme Park Inc (Beta_21), EA / Bullfrog 2000
- **Levels:** `arabian`, `science`, `water`, `wIntro` (+ demo)
- **Game data:** `OGData/` — read-only, never modify
- **Extracted assets:** `extracted/` — generated, safe to delete

## Strategy: Clone & Adapt OpenTPW
When adding features, find the equivalent in `/var/home/bazzite/Documents/repos/OpenTPW/source/`, copy into OpenTWI (same folder structure), adapt namespace (`OpenTPW` → `OpenTWI` where needed). Only write new parsers for formats NOT in OpenTPW (TPC, ESP, FPC, BF4, RSE, BANK.map, SFX.map).

## Directory Layout
```
OpenTPI/                     ← repo root = Godot project root
├── OGData/Data/             ← original game files (read-only)
│   ├── *.wad                ← global WADs
│   ├── levels/{name}/       ← per-level folders
│   ├── Language/{lang}/     ← MBToUni.dat, UniToMB.dat, residx.dat
│   └── global/Speech/       ← lips.wad
├── extracted/               ← WAD-extracted mirrors (generated)
├── source/                  ← .NET 8 solution — see source/CLAUDE.md
├── project.godot            ← Godot 4.6.1 (C#, Mobile renderer)
├── OpenTPGodot.csproj       ← references OpenTWI.Files only
├── addons/tpi_loader/       ← TpiLoader.cs — parser-to-Godot bridge
├── scenes/main.tscn         ← root scene
├── scripts/                 ← Godot C# scripts
│   ├── Main.cs              ← entry point
│   ├── LevelLoader.cs       ← terrain, floor, obstacles, features rendering
│   ├── ParkCamera.cs        ← free-fly camera (RMB + WASD/QE + scroll)
│   ├── SkyBox.cs            ← inverted cube with unlit.gdshader
│   └── Data/
│       ├── TileGrid.cs      ← base.map (TP2M) parser, 128×128 grid
│       ├── SamLoader.cs     ← SAM config loader
│       ├── TpiObjectInfo.cs / TpiLevelInfo.cs / TpiMissionInfo.cs
│       ├── PlacementValidator.cs
│       └── TpwsSaveLoader.cs
├── shaders/
│   ├── terrain.gdshader     ← terrain + obstacles; uniform vec2 Scroll for UV anim
│   ├── water.gdshader
│   └── unlit.gdshader       ← sky box
└── docs/
    ├── index.html           ← asset browser (open in browser)
    ├── level_definition.md
    ├── sam_reference.md
    ├── sound_formats.md       ← SDT / BANK.map / SFX.map / MBToUni binary specs
    ├── file_formats_reference.md ← TPC/FPC, BF4, LND, TPWS, RSE binary specs
    ├── animation_pipeline.md  ← M-file / HMP / RSE dependency graph + implementation status
    ├── game_exe_decompile.md  ← Ghidra session log (Game.exe)
    └── uncompile.md           ← TPI_Debug.exe reference + in-game structs
```

## Build & Run

### Godot (primary renderer)
```bash
export PATH="/home/linuxbrew/.linuxbrew/opt/dotnet@8/bin:$PATH"
export DOTNET_ROOT="/home/linuxbrew/.linuxbrew/opt/dotnet@8/libexec"
cd /var/home/bazzite/Documents/repos/OpenTPI
dotnet build OpenTPGodot.csproj    # verify first; then F5 in Godot 4.6.1
# OPENTPI_DATA env var overrides default OGData/Data path
```

### .NET solution (parsers + FileTools)
```bash
export PATH="/home/linuxbrew/.linuxbrew/opt/dotnet@8/bin:$PATH"
export DOTNET_ROOT="/home/linuxbrew/.linuxbrew/opt/dotnet@8/libexec"
cd /var/home/bazzite/Documents/repos/OpenTPI/source
dotnet build OpenTWI.sln
```

## Level Directory Structure

```
levels/{name}/
├── terrain.wad              ← terrain meshes + textures (PRIMARY render)
│   ├── qickload.txt         — ordered MD2 load list
│   ├── stexture/            — SHPI texture atlases (.fsh), scaled-down thumbs - DONT USE IT too low res
│   ├── textures/            — full-res textures (override stexture/)
│   ├── pathtex/             — path tile textures (base1.fsh = default)
│   ├── spathtex/            — secondary path textures
│   ├── base.map             — 128×128 tile attribute grid (TP2M)
│   └── base.lnd             — procedural terrain texture generator
├── obstacles/{Name}.wad/    ← static obstacles
├── features/{name}.wad/     ← decorative items
├── rides/ shops/ sideshow/ Facilities/ upgrades/
├── sharetex.wad             ← shared textures (root + stexture/ + textures/)
├── ssharete.wad             ← secondary shared (deprecated)
├── miscmesh.wad
├── hoarding.wad             ← billboards (skipped for science/water/arabian)
├── queue.wad / dynamic.wad / advisor.wad
├── sky/                     ← sky.tga, sky_cyl.tga, sky_rgb.tga
├── Music/                   ← MusicHD.sdt, cat_musicBANK.map, cat_musicSFX.map,
│                              cat_rideBANK.map, cat_rideSFX.map
├── Sound/                   ← AmbientHD.sdt, RideHD.sdt, cat_ambientBANK.map,
│                              cat_ambientSFX.map, cat_ridesBANK.map, cat_ridesSFX.map,
│                              sound.wad, speech.wad, music.wad
├── Standard.sam / global.sam / sound.sam / online*.sam
├── 2dmap.tga / hoardings.map / hoardings.sam / scape.omp
└── endhoardings.sam / cem_hoardings.sam
```

**Global data:**
```
OGData/Data/
├── esprites.wad / fonts.wad / ui.wad / language.wad / 2DMap.wad
├── Particle/Tp2.plb / Config.sam / Ver.txt
├── Language/{lang}/MBToUni.dat — multibyte→Unicode table (BFMU magic)
├── Language/{lang}/UniToMB.dat — reverse table (BFMU magic)
├── Missions/ / Lobby/ / generic/ / Postcard/
└── global/speech/lips.wad + sound.wad + speech.wad + advisor.wad
```

Science obstacles: Bridge, Camera, dlake, falltree, gatesobstacle, lake, NS2WWgate  
Arabian obstacles: Bridge, Camera, cliff, Rock, Tunnel

## Godot Renderer — Current State

### What renders
- **Terrain mesh** — `base.MD2` only (from `qickload.txt`); newenv.MD2 is a legacy artefact, skip
- **Floor tile grid** (`base.map`) — 6 groups: empty, entrance, path, water, obstacle, boundary; only `empty`+`entrance` visible by default; hidden groups togglable; Label3D coords node (hidden) shows `(rtx,rty)` every 4 tiles
- **Obstacles** — all WADs in `levels/{name}/obstacles/`
- **Features** — all WADs in `levels/{name}/features/`; `water.wad` rotated `(90,0,90)`, `swamp.wad` `(90,0,0)`
- **Hoardings** — skipped for `science`, `water`, `arabian`
- **Sky box** — inverted cube with `unlit.gdshader`

### Texture cache (LevelLoader)
Priority lowest→highest: `sharetex.wad` → `ssharete.wad` → `miscmesh.wad` → `terrain.wad`.  
`LoadAllTexturesFromWad` scans five subdir variants (`""`, `stexture/`, `textures/`, `pathtex/`, `spathtex/`) with **last-write-wins** (`=` not `TryAdd`) — `textures/` (full-res) correctly overrides `stexture/` (thumbs).

### Three fixed texture gotchas
1. **Per-vertex TextureIndex** — each MD2 vertex stores `TextureIndex`; must use `mesh.Vertices[i].TextureIndex`, NOT always index 0
2. **Subdir priority** — scan order ensures `textures/` beats `stexture/` (last-write-wins)
3. **UV vertical flip** — MD2 Y=0 is bottom (OpenGL); Godot expects Y=0 top: `new Vector2(uv.X, 1.0f - uv.Y)`

### Coordinate conventions
- MD2→Godot: `(X, Y, Z)` → `(X, Y, -Z)` (flip Z, Y-up right-hand)
- Tile→world: `X = rty * TS`, `Z = -(rtx * TS)` where `rtx/rty` are park-relative, `TS = 10`
- FileTools display only: `(tx,ty) → (ty, 127-tx)` (90° CCW rotation)

### base.map facts
- Header: `TP2M` magic, 32-byte string, `MAP ` chunk, 128×128, 5×uint32=8, then 16384 tile bytes
- Stray artefact: `(tx=0, ty=0) = 0x08` in all maps — ignore
- Tile values: `0x00`=empty, `0x01`=boundary, `0x03`=path, `0x08`=entrance, `0x10`=water, `0x11`=water-edge, `0x80+`=obstacle
- Science bounding box (boundary tiles): `tx=[4..88] ty=[0..95]`, park size ≈ 85×96

### Terrain system
TPI has **no per-tile height or texture map**. Height = MD2 vertex Y. Texture = UV + FSH atlas.  
`BuildTileFloor()` is a placeholder using LND palette entry 1 (grass colour). Real ground texture requires LND + `proc_tex/control.fsh` procedural system (not yet implemented).

## File Formats Quick Reference

| Ext | Magic | Status | Parser / Notes |
|-----|-------|--------|----------------|
| `.wad` | `DWFB` | ✅ Done | `WadArchive.cs` (OpenTWI.Files) |
| `.fsh` | `SHPI` | ✅ Done | `TextureFile.cs` (OpenTWI.Files) |
| `.MD2` | binary | ✅ Done | `ModelFile.cs` (OpenTWI.Files) |
| `.sam` | text | ✅ Done | `SAMParser.cs` + `SamLoader.cs` |
| `.str` | `BFST` | ✅ Done | `BFSTReader.cs` (OpenTWI.Files) |
| `.sdt` | binary | ✅ Done | `SDTArchive.cs`; FileTools viewer shows track list |
| `*BANK.map` | `E9612C01` LE | ✅ Done | `SoundCatBankFile.cs`; FileTools shows archive path |
| `*SFX.map` | `E9612C00` LE | ✅ Done | `SoundCatSfxFile.cs`; FileTools shows indices + spatial |
| `MBToUni.dat` | `BFMU` | ✅ Done | `BFMUReader.cs`; FileTools shows char mapping table |
| `.TPC` | binary | ✅ Done | `TPCFile.cs` (OpenTWI.Files) — peep sprites |
| `.FPC` | binary | ✅ Done | `FPCFile.cs` (OpenTWI.Files) — floor sprites |
| `.ESP` | `ESP_FILE2.00` | ⚠ Partial | `ESPFile.cs` — header done; animation table TBD |
| `.TPWS` / `.TPWI` / `.LAYS` | `F4 01 00 00` + `BILZ` | ✅ Structured parse | `TpwsSaveFile.cs` parses/decompresses save state; FileTools shows editable candidate game-state fields and path tiles |
| `.RSE` | `RSSEQ` | ✅ Done | `RseFile.cs` parses bytecode; `GodotRideVM.cs` interprets in Godot |
| `.rss` | text | ✅ Readable | plain-text RSE source (`.sam` syntax + `#set*` directives) |
| `.lnd` | binary | ⚠ Partial | palette entry 1 = grass colour; full decode complex |
| `base.map` | `TP2M` | ✅ Done | `TileGrid.cs` (Godot) |
| `.bf4` | `F4FB` | ❌ Not started | Bullfrog Font — see `docs/file_formats_reference.md` |
| `.wct` | binary | ❌ Not started | YCbCr + zlib/LZSS terrain texture |
| `.cos` | binary | ❌ Not started | coaster track, 51 files |
| `.tgq` | binary | ❌ Not started | EA FMV — pre-convert: `ffmpeg -i x.tgq x.ogv` |
| `.plb` | binary | ❌ Not started | Particle Library `Data\Particle\Tp2.plb` |
| `.mtr` | binary | ❌ Not started | Material file (format unknown) |
| `.omp` | `OBJ_` | ⚠ Partial | ambient sound/particle placements; `INCL` section = C++ header paths |
| `hoardings.map` | binary | ❌ Unknown | 128×128 grid, byte meaning TBD |

Full binary specs for TPC/FPC, BF4, RSE, TPWS, LND → `docs/file_formats_reference.md`  
Sound format specs (SDT, BANK.map, SFX.map, MBToUni) → `docs/sound_formats.md`  
In-game tile/path structs from Ghidra → `docs/uncompile.md`

## SAM File Format
Plain-text key=value; defines all placeable objects, level geometry, missions.
- Full reference: `docs/sam_reference.md`
- C# classes: `scripts/Data/TpiObjectInfo.cs`, `TpiLevelInfo.cs`, `TpiMissionInfo.cs`
- Loader: `scripts/Data/SamLoader.cs` — `LoadObject()`, `LoadLevel()`, `LoadMission()`
- **SAM is NOT used for rendering** — footprints, costs, IDs, visitor rules. Needed for gameplay.

## Ghidra — TPI_Debug.exe
Debug build of TPI, loaded in Ghidra via MCP. Entry @ `0x0163e1fd`, ~15MB.  
Source root: `c:\park2000\source\`. Runtime DLL imports via `GetProcAddress` → `EXT_FUN_xxx`.  
Key tools: `mcp__ghidra__search_functions_by_name`, `mcp__ghidra__decompile_function`, `mcp__ghidra__list_strings`.  
Full reference: `docs/uncompile.md` (methodology + known addresses). Session log: `docs/game_exe_decompile.md`.

Key modules confirmed via assert strings: `BalanceLoader.cpp`, `Clock.cpp`, `Game.cpp`, `SaveLoad.cpp`, `RideDB.cpp`, `msgcntr.cpp`, `keyboard.cpp`.

Save module order: `SAD_GAMESYS → SAD_CLOCK → SAD_VANILLA_TIME → SAD_MESSAGE → SAD_AI → SAD_PARTICLES → SAD_SPRITE_SCRIPTS → SAD_RSSE → SAD_RIDESYS → SAD_TRACK → SAD_FLYERS → SAD_COASTERS → SAD_CAMERA → SAD_SOUND → SAD_ADV → SAD_ADV_SCORING → SAD_CHEAT → SAD_UI`

## OpenTPW Base Library
`/var/home/bazzite/Documents/repos/OpenTPW/source/OpenTPW.Files/` — WAD, FSH, MD2, SAM, BFST, MP2, SDT parsers.

## Next Steps

### Renderer (active)
- [ ] **Terrain alignment** — verify floor tile world positions align with MD2 vertices
- [ ] **Rides / shops** — extend `LevelLoader` to walk `rides/`, `shops/` WADs, spawn static meshes
- [ ] **Water shader** — animated surface from `WaterStartPos.X/Y/Z` in Standard.sam

### Animation (active)
- ✅ Morph compact animation (blend shape / CPU lerp)
- ✅ Transform compact animation (rotation keyframes)
- ✅ Texture-swap animation (`TextureSwapAnimator`, inspector play/stop)
- ✅ **HMP per-frame state table** — `HmpFile.IdleTable/TransitionTable/HeldTable`; 1 byte per part per step
- ✅ **HmpAnimator** — Godot Node cycling idle/transition/held states; `SeekAnimation(fraction)` drives M-files
- ✅ **GodotRideVM** — RSE interpreter in `scripts/GodotRideVM.cs`; ENDSLICE=yield, TRIGANIM→HmpAnimator, WAIT/WAITANIM
- [ ] **HMP channel→M-file mapping** — `TRIGANIM channel` (e.g. ch=5 in Gates.RSE) needs exact M-file index resolution
- [ ] **M-file static fallback** — when parse fails, extract frame-0 geometry so moving parts are at least visible

### Audio (partially addressed)
- [ ] **NLayer MP2 decode** → `AudioStreamWAV` (add NLayer NuGet to OpenTPGodot.csproj)
- [ ] **Wire SDT to Godot** — use `SdtArchive` + `SoundCatBankFile` to stream music/ambient

### Format RE (ongoing)
- [ ] **ESP animation table** — decode sequence table at 0x100+ (frame ranges per direction)
- [ ] **`.cos` coaster track** — 51 files, format unknown; check Ghidra
- [ ] **`.bf4` font** — structure known (docs/file_formats_reference.md); implement `BF4Reader.cs`
- [ ] **`.wct`** — YCbCr + zlib/LZSS; see opentpw.gu3.me/formats/wct/
- [ ] **`hoardings.map`** — cross-check byte values against `hoardings.sam` coordinates
- [ ] **`.plb`** — Particle Library, format unknown

### Gameplay (later)
- [ ] **Peep sprites** — `TpiLoader.LoadTpcFrame()` → `Sprite3D` + `ESPFile` animation
- [ ] **TPWS object pool** — decode `SAD_RIDESYS` records for placed rides/shops
