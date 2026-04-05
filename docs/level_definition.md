# Level Definition

This document describes how a Theme Park Inc / OpenTWI level is defined in data, and how the current code loads it.

## Data layout

A level lives under `OGData/Data/levels/`.

Example level folders:
- `OGData/Data/levels/arabian/`
- `OGData/Data/levels/science/`
- `OGData/Data/levels/water/`
- `OGData/Data/levels/wIntro/`

Each theme folder contains:
- `global.sam` — main theme/level settings and fixed layout data
- `terrain.wad` — terrain model archive used by the renderer
- `terrain/<theme>.tct` — path/queue texture correspondence table. Maps `PathTex` / `QueueTex` indices to actual `.tga` filenames under `terrain/pathtex/` / `terrain/spathtex/`.
- `terrain/base.lnd` — binary terrain land data used by the original level renderer. Likely encodes tile-level ground texture assignment beyond the `base.map` attributes.
- `Standard.sam` — standard balance/level file for that theme
- `Online_Standard.sam` — online/alternate version balance file
- `shops/`, `rides/`, `features/`, `upgrades/`, `facilities/`, `sideshow/` — category SAM files listing available objects
- `Hoardings.sam`, `EndHoardings.sam`

There are also top-level files under `OGData/Data/levels/` such as:
- `Standard.sam`
- `Online_Standard.sam`

These appear to be generic theme/global balance files used before a specific theme is loaded.

## What the code currently loads (Godot renderer)

The primary renderer is now the Godot 4 project at the repo root.

### `scripts/LevelLoader.cs` (Godot project)

`LevelLoader.Load(levelName)` does the following:

1. **Texture cache** — builds a global `Dictionary<string, ImageTexture>` in priority order:
   - `levels/{name}/sharetex.wad` (flat root — shared textures for rides/shops)
   - `levels/{name}/miscmesh.wad/stexture/` (overlay TGAs: Hoarding, Closed, Condemn, Upgrade)
   - `levels/{name}/terrain.wad/stexture/` (terrain-specific FSH overrides)
   - `levels/{name}/terrain.wad/pathtex/` (path/road textures)

2. **Terrain meshes** — reads `levels/{name}/terrain.wad/qickload.txt`, loads each MD2 in order, batches surfaces by texture name, emits one `MeshInstance3D` per texture batch.

3. **Obstacles** — enumerates `levels/{name}/obstacles/*.wad` via the real filesystem, loads meshes from each WAD the same way.

4. **Hoardings** — loads `levels/{name}/hoarding.wad` meshes with its own `stexture/` TGA textures.

5. **Compact MD2 animation companions** (e.g. `basem.MD2`, `lakem1.MD2`, `install1m.MD2`) are now parsed separately from render meshes. `LevelLoader` associates them with the nearest base mesh by stem and supports two currently recovered playback families:
   - vertex-morph companions such as `basem.MD2`
   - transform-track companions such as `install1m.MD2`
   See `docs/md2_animation.md`.

Required files per level (Godot renderer):
- `levels/<theme>/terrain.wad` — must contain `qickload.txt`
- `levels/<theme>/sharetex.wad` — shared texture pool (flat)
- Obstacle WADs under `levels/<theme>/obstacles/` (optional)

### Tile grid

`scripts/Data/TileGrid.cs` — parses the `base.map` file from `terrain.wad`:
- 128×128 tile attribute grid (8 world-units per tile)
- Call `TileGrid.FromBytes(data)` with the raw bytes from the VFS
- Tile values: `0x00`=buildable, `0x01`=boundary, `0x03`=path, `0x08`=entrance, `0x10/0x11`=water, `0x90–0x95`=obstacle

### Save state

`scripts/Data/TpwsSaveLoader.cs` — loads structured `TPWS` / `TPWI` / `LAYS` save data:
- Call `TpwsSaveLoader.ApplyToGrid(savePath, grid)` to overlay saved paths onto a TileGrid
- Or `TpwsSaveLoader.LoadPathTiles(savePath)` for raw tile positions
- Or `TpwsSaveLoader.LoadSave(savePath)` / `LoadGameState(savePath)` for the parsed save and candidate high-level game-state fields

## `SAM` file format

SAM files are parsed by:
- `source/OpenTPW.Files/Public/SettingsFile.cs`
- `source/OpenTPW.Files/Formats/String/SAMParser.cs`

The parser is simple:
- file is read as ASCII text
- `#` starts a comment until end of line
- each non-comment entry is a key/value pair
- keys and values are separated by whitespace
- keys can contain dots and array indexes, e.g. `MapInfo.HeightfieldWidth` or `TicketBooth[0].PosX`

Example from `water/global.sam`:
```text
Tickets.CanEarnTicketsInTheme 1
ParkInfo.AvailableFromStart 0
ParkName.GateObjectId 2601
```

Example from `water/Standard.sam`:
```text
MapInfo.HeightfieldXStart 0
MapInfo.HeightfieldYStart 0
MapInfo.HeightfieldWidth 9
MapInfo.HeightfieldHeight 8
```

## Typical `global.sam` contents

`global.sam` contains theme-level and level-specific settings such as:
- ticket and park unlock rules
- fixed object counts and positions (`TicketBooth`, `BusStopA`, `EntranceA`, etc.)
- weather and season probabilities
- engine rendering values like fog and ambient light

It is the main configuration file for the level as loaded by the engine.

## Other per-theme files

A theme folder also contains additional SAM files used for game data and balance:
- `rides/Rides.sam`
- `rides/Online_Rides.sam`
- `shops/Shops.sam`
- `upgrades/Upgrades.sam`
- `facilities/facilities.sam`
- `features/Features.sam`
- `sideshow/SideShow.sam`

Those files define the available ride, shop, facility, upgrade, feature, and sideshow objects for that theme.

## Summary

A level is defined by:
- the level folder under `OGData/Data/levels/<theme>/`
- `global.sam` for the main theme/level settings
- `terrain.wad` containing `qickload.txt`, MD2 meshes, `stexture/` FSH textures, and `base.map` tile grid
- `sharetex.wad` / `ssharete.wad` for shared object textures
- `obstacles/`, `features/`, `rides/`, `shops/`, etc. WADs for placeable objects
- `hoarding.wad` for park boundary billboard meshes
- `.sam` files in subfolders for object definitions (cost, footprint, AI parameters)

**Godot renderer currently loads:** terrain meshes + obstacles + features + rides + hoardings + texture cache, including first-pass compact MD2 companion playback.  
**Not yet loaded:** shops, facilities, sideshow, sky, water plane, peep sprites.  
**Data classes implemented:** `TileGrid` (base.map), `PlacementValidator` (SAM shapes), `TpwsSaveLoader` (structured save + path tiles), `SamLoader` (SAM object/level/mission data).
