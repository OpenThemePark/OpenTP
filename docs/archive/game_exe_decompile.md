# Game Executable Decompilation Progress

**Files:**
- `Game.exe` — Beta_21 release build (5MB, `.text` @ `0x00401000`, ~20,717 functions)
- `TPI_Debug.exe` — **currently loaded in Ghidra MCP** — debug build (~15MB, entry @ `0x0163e1fd`); same source, different link options; uses hashed runtime DLL imports (`EXT_FUN_xxx` via `GetProcAddress`)

**Source root (confirmed from assert strings):** `c:\park2000\source\`  
**Started:** 2026-03-31

---

## Binary Overview

| Property | Value |
|----------|-------|
| Format | Win32 PE (x86, 32-bit) |
| Entry segment | `.text` @ `0x00401000–0x0091DFFF` |
| Code size | ~5 MB |
| Total functions | ~20,717 |
| Named functions | ~4,653 (mostly CRT/MFC/DirectX — game code is unnamed FUN_xxx) |
| Compiler | MSVC (circa 2000, no debug symbols) |

### Memory Segments

| Name | Range | Notes |
|------|-------|-------|
| `.text` | `0x00401000–0x0091DFFF` | Main code |
| `CSEG` | `0x0091E000–0x00939FFF` | Secondary code segment |
| `.rdata` | `0x0093A000–0x0096FFFF` | Read-only data, strings |
| `.data` | `0x00970000–0x00C6739F` | Mutable globals |
| `.idata` | `0x00C68000–0x00C6BFFF` | Import table |
| `DSEG` | `0x00C6C000–0x00C6DFFF` | Secondary data |
| `UVA_DATA` | `0x00C6E000–0x00C73FFF` | Video upsampling tables |
| `IDCT_DAT` | `0x00C74000–0x00C75FFF` | MPEG IDCT tables |
| `TQIA_DAT` | `0x00C76000–0x00C76FFF` | TQIA data (video?) |
| `GRPOLY_D` | `0x00C77000–0x00C77FFF` | Graphics poly data |
| `LBMPEG_D` | `0x00C78000–0x00C78FFF` | LBMPEG video decoder data |
| `.rsrc` | `0x00C79000–0x00C7CFFF` | Resources |
| `.reloc` | `0x00C7D000–0x00CD3FFF` | Relocations |

### Key Imports
- `kernel32.dll` — file I/O, memory, threading
- `DirectDrawCreate`, `DirectDrawEnumerateA` — DirectDraw (2D/3D rendering)
- `DirectInputCreateA` — DirectInput (controls)
- `Uniscribe` (`ScriptString*`) — complex text layout
- `IMMxxx` — IME input

---

## Subsystems Identified

### Weather System (`0x00641510` area)
Fields serialized (read/write) via a stream interface:
- `mQuality`, `mLength`, `mCurrentDrops`, `mTargetDrops`
- `mLightning`, `mLightningCountdown`, `mLightningNumThisPeriod`
- `mThunderCountdown`, `mLastLightningLocation`
- `mRainSoundHandle`, `mPType`, `mType`
- `mWindDir`, `mWindForce`, `mOverridden`

Serializer pattern: `thunk_FUN_00441da0(size, field_name_ptr, read/write_flag)` then `FUN_007cc930/007cc960` for read/write.

### String/Data Globals (`0x0093A000–`)
- `"MISSING STRING"` @ `0x0093A490`
- `"Data\Language\"` @ `0x0093A604`
- `"Testbed"` @ `0x0093A81C`
- Encoded string table @ `0x0093A4D4`: `"DLRWCSPSTRAPSSEMKART..."` (language/feature flags?)
- `"AnonymousCPU"` @ `0x0093F298`
- zlib 1.1.3 (`deflate`/`inflate`) @ `0x00941F38` / `0x00943538` — compressed data support
- Extensive game strings: ride stats, research, advisor text, tutorials

### Ride / Park Subsystem
Strings found: `ScorePerWornRide`, `ScorePerBrokenRide`, `IdealNumberOfRidesPerMechanic`, `RideBreakDown`, `RideCondemned`, `ResearchRideResearched`, `PerfectRide`, `GoodRide`, `CannotRide`, `RideExitBlocked`, `FirstPersonSprites`

### Sprite / Animation
Strings: `SPRITESHADOW`, `OverrideSpriteID`, `KidSpriteID`, `ParentSpriteID`, `GrandparentSpriteID`, `SpriteTest`, `RideHandlesSprite`

---

## Targets for Decompilation

Priority order based on CLAUDE.md next steps:

### 1. WAD Archive Loader ✅ FOUND
- Magic check: `FUN_007fac90` @ `0x007FAC90` — mounts a WAD, verifies `0x42465744` (DWFB) + version < 3
- TOC parser: `FUN_00824100` @ `0x00824100` — reads 0x58-byte header, builds in-memory VFS tree
- Entry inserter: `FUN_008245c0` @ `0x008245C0` — stores filename + data info into VFS node

**WAD Header Layout (0x58 bytes):**
```
[+0x00] uint32 magic       = 0x42465744 (DWFB)
[+0x04] uint32 version     = 0, 1, or 2
[+0x08] ...unknown 0x40 bytes...
[+0x48] uint32 file_count  = number of entries
[+0x4C] uint32 str_offset  = string table offset (v2 compact layout)
[+0x50] uint32 str_size    = string table size in bytes
[+0x54] ...padding...
```

**Entry Structure (0x28 = 40 bytes each):**
```
[+0x00] uint32 hash_or_extra  — passed to VFS as extra metadata
[+0x04] uint32 filename_offset — index into string table
[+0x08] uint32 filename_length
[+0x0C] uint32 ?
[+0x10] uint32 data_size_or_offset (used when compression_flag == 0)
[+0x14] uint32 compression_flag  (0 = raw, non-0 = compressed)
[+0x18] uint32 data_size_compressed (used when compression_flag != 0)
[+0x1C] uint32 ?
[+0x20] uint32 ?
[+0x24] uint32 ?
```

**VFS node (in-memory, after parsing):**
```
[+0x00] char*  filename_ptr   (either copy or pointer into string table)
[+0x04] byte   owns_name      (1 if allocated copy, 0 if pointer into WAD)
[+0x08] uint32 data_size
[+0x0C] uint32 data_offset    (= 0x58 + entry_index * 0x28 in current code — TBC)
[+0x10] uint32 hash_or_extra
```

### 2. RSE Bytecode VM ✅ FORMAT DECODED
- Magic: `RSSEQ` (`0x52 0x53 0x53 0x45 0x51`)
- OpenTPW's RideVM is already cloned into `OpenTWI/VM/`
- Status: **Format fully documented below; VM opcode dispatcher still TODO in binary**

**RSE File Format:**
```
[0x00] "RSSEQ" (5 bytes magic)
[0x05] byte  0x0F (constant, unknown)
[0x06] uint16 0x0001 (version = 1?)
[0x08] uint32 variable_count   (e.g. 14 for a script with 14 variables)
[0x0C] uint32 stack_size       (= #setstack N in source)
[0x10] uint32 0x00000032 = 50  (constant in all files, likely format/compiler version)
[0x14] uint32 limbo_size       (= #setlimbo N in source)
[0x18-0x1F] zeros (8 bytes)
[0x20-0x2F] "Pad Pad Pad Pad " (16 bytes literal padding marker)
[0x30] uint32 instruction_count (number of instruction words that follow)
[0x34] instruction words × count (4 bytes each)
[0x34 + count*4] string table (variable names, script name)
```

**String table entry format:**
```
uint32  length  (includes null terminator)
char[]  string  (null terminated)
```

**Instruction word encoding (4 bytes each):**
- High byte flags: `0x80` = opcode, `0x40` = opcode with var operand, `0x20` = immediate operand, `0x10` = ???
- Low 3 bytes: opcode ID (bits 0-7) when it's an opcode word; or integer value when it's an operand word
- Examples: `0x80000006` = ENDSLICE (no operands), `0x8000001F` = BRANCH (+ operand), `0x20000000` = operand(0)
- Total opcodes: **210** (0-105 documented in `Opcode.cs`, 106-209 unknown)

**Opcode table** (0-105, from `OpenTWI/VM/Opcode.cs`):
`NOP=0, CRIT_LOCK=1, CRIT_UNLOCK=2, COPY=3, SETLV=4, SUB=5, ENDSLICE=6, GETTIME=7, ADDOBJ=8, ADDOBJ_EXT=9, KILLOBJ=10, FADEOBJ=11, SETOBJPARAM=12, EVENT=13, EVENT_EXT=14, FLUSHANIM=15, TRIGANIM=16, WAITANIM=17, LOOPANIM=18, TRIGWAITANIM=19, GETANIM=20, TRIGANIMSPEED=21, FLUSHANIM_CH=22, TRIGANIM_CH=23, WAITANIM_CH=24, LOOPANIM_CH=25, TRIGWAITANIM_CH=26, GETANIM_CH=27, RAND=28, JSR=29, RETURN=30, BRANCH=31, BRANCH_Z=32, BRANCH_NZ=33, BRANCH_NV=34, BRANCH_PV=35, DBGMSG=36, NAME=37, TEST=38, CMP=39, PUSH=40, POP=41, HUSH=42, HOP=43, WAIT=44, WAITABS=45, WAIT4ANIM=46, ADD=47, MULT=48, DIV=49, MOD=50, TURBO=51, END=52, TOUR=53, BUMP=54, COAST=55, ADDHEAD=56, DELHEAD=57, LIMBO=58, UNLIMBO=59, FORCEUNLIMBO=60, INLIMBO=61, LIMBOSPACE=62, SPAWNCHILD=63, SPAWNSOUND=64, REMOVECHILD=65, SETVARINCHILD=66, GETVARINCHILD=67, SETVARINPARENT=68, GETVARINPARENT=69, BOUNCESETNODE=70, BOUNCESETBASE=71, BOUNCE=72, UNBOUNCE=73, FORCEUNBOUNCE=74, BOUNCING=75, WALKON=76, WALKOFF=77, WALKGET=78, WALKST_FLOAT=79, WALKFLOATSTAT=80, WALKFLOATSTOP=81, ENABLELIGHT=82, DISABLELIGHT=83, SETLIGHT=84, COLOURLIGHT=85, STARTSCREAM=86, STOPSCREAM=87, SINGLESCREAM=88, SCREAMLEVEL=89, FINDSCRIPTRAND=90, GETREMOTEVAR=91, SETREMOTEVAR=92, REPAIREFFECT=93, GETCUSTPTCLCODE=94, SETTIMER=95, GETTIMER=96, YEAR=97, MONTH=98, DAY=99, HOUR=100, MIN=101, SEC=102, SETREVERB=103, DIPMUSIC=104, SPARK=105`

### 3. TPC/FPC Sprite Loader
- Known format (fully documented in CLAUDE.md)
- Find where frames are decoded / blitted to DirectDraw surfaces
- Status: **TODO**

### 4. ESP Animation Player
- Magic: `ESP_FILE2.00`
- Animation table format still TBD
- Status: **TODO**

### 5. BF4 Font Format
- Magic: `F4FB`
- Status: **TODO**

### 6. Map Loader (`.map`)
- No magic known
- OpenTPW's reader may work — needs testing
- Status: **TODO**

### 7. Main Loop / WinMain
- Entry point not yet identified
- First functions in `.text` are thunks starting at `0x00401005`
- Status: **TODO**

---

## Function Address Notes

| Address | Name / Description |
|---------|-------------------|
| `0x0059C680` | Small init — calls `FUN_0085049F(DAT_00A6C354, 4, 0, 0)` |
| `0x00641510` | Weather state serializer (read/write) |
| `0x007CC930` | Stream read (returns pointer, checks size) |
| `0x007CC960` | Stream write (returns pointer, checks size) |
| `0x00441DA0` | Field tag emitter `(size, name_ptr, rw_flag)` |
| `0x007D7F90` | `CRect` constructor |
| `0x0086E370` | `DirectDrawCreate` thunk |
| `0x0086E3AC` | `DirectInputCreateA` thunk |

---

## Session Log

### 2026-03-31 — Session 1
- Connected Ghidra MCP successfully
- Confirmed Game.exe loaded: 20,717 functions, `.text` at 0x401000
- Identified custom video segments (UVA_DATA, IDCT_DAT, LBMPEG_D) — LBMPEG is an old EA video codec
- zlib 1.1.3 present → compressed data in WADs likely uses zlib (not just RefPack)
- Weather system partially decompiled
- File format magic bytes (`DWFB`, `RSSEQ`, etc.) not in string table — they are raw byte comparisons in code, need hex search
- Next: find WAD reader by searching for `0x42465744` constant

### 2026-03-31 — Session 2
- **WAD loader fully traced** — `FUN_007fac90` mounts WAD, `FUN_00824100` parses TOC
- VFS architecture confirmed: vtable-based polymorphism, two backends — directory and WAD archive
- Directory backend: `FUN_007fa000`–`FUN_007fa5e0` (uses `FindFirstFileA`/`FindNextFileA`)
- WAD backend: `FUN_007fab50`–`FUN_007faf90` (reads DWFB header, builds in-memory tree)
- WAD entry table is 0x28 bytes/entry; field offsets documented above
- WAD header is 0x58 bytes; file count at +0x48, string table at +0x4C/+0x50
- zlib 1.1.3 present — compression in WADs uses zlib (in addition to RefPack from OpenTPW)
- Language/string loader: `FUN_004468E0` loads 30+ named string tables from `Data\Language\`
- String table IDs: KEYBOARD=0x40B, ERRORMSG=0x3E9, UITEXT=0x3EF, THOUGHTS=0x3EC, etc.
- Game classes found: `ccRideInfo`, `ccParkInfo`, `ccServerInfo`, `ccThemeInfo` etc. — online/community system
- Custom video segments: `LBMPEG_D` = LBMPEG (EA video codec), `IDCT_DAT` = MPEG IDCT tables
- Next: find RSE VM opcode dispatcher
- RSE format decoded from `TEST.RSE` and `Null.RSE` samples (see §2 above)
- Balance/config parser found: `FUN_00419CD0` — reads `.sam`-style key=value balance files
- AR_replay system found: `FUN_0041DDD0` — records/replays game actions (uses category dispatch table at `param_1+0x34+opcode*4`)

### 2026-04-03 — Session 3 (TPI_Debug.exe — current Ghidra target)
- Switched Ghidra database to `TPI_Debug.exe` (debug build; entry `0163e1fd`, ~15MB)
- Confirmed source path `c:\park2000\source\` from assert strings
- **VFS category names confirmed** (from string table): Levels, Fonts, Movies, SharedTex, Small_SharedTex, GlobalAdvisor, Rides, Sprites, Language, Generic, Postcard, Terrain, Upgrades, Shops, Sideshow, Features, Facilities, Obstacles, GlobalSounds, GlobalSpeech, LocalSounds_, LocalSpeech_, LocalMusic_, LocalAdvisor, Dynamic, Hoarding, MiscMesh, Missions, extents
- **New WAD paths confirmed**: `Queue.wad`, `Dynamic.wad`, `Advisor.wad` per level; `Lobby.wad` and `2DMap.wad` global
- **New SAM files confirmed**: `sound.sam`, `online.sam`, `onlineoverride.sam`, `online_rides.sam`, `med.sam`, `high.sam`, `custom.sam`, `Resolution.sam`
- **Save system modules**: full ordered list in CLAUDE.md Save Game Modules section
- **Particle system**: `Data\Particle\Tp2.plb` — fixed-record particle library with a secondary trailing auxiliary-effect table; scalar field semantics still incomplete
- **Action recorder** (`gms.dat`): ACTION_SET_MODE=0, ACTION_SET_RIDE=5, ACTION_SET_RIDE_ROTATION=10, ACTION_LMB_DOWN=15, ACTION_LMB_UP=20, ACTION_SET_MODE_NR=25, ACTION_SET_RIDE_TRACK=30, ACTION_SET_RIDE_QUEUE=35, ACTION_LMB_DOWN_MODIFIED=40, ACTION_LMB_UP_MODIFIED=45, ACTION_SET_SELECTED_OBJ=50, ACTION_COASTER_PLACENORMAL=55, ACTION_COASTER_PLACESPECIAL=56, ACTION_COASTER_LOFT=57, ACTION_COASTER_ROTATE=58, ACTION_COASTER_WOBBLE=59, ACTION_COASTER_MOVE=60, ACTION_COASTER_STACKUP=61, ACTION_COASTER_STACKDOWN=62, ACTION_COASTER_DELETEMULTI=63, ACTION_COASTER_BACKTRACK=65, ACTION_COASTER_GENERATETRACK=67, ACTION_COASTER_SETEDIT=68, ACTION_SET_RIDE_NAME_A=70, ACTION_SET_RIDE_NAME_B=75, ACTION_SET_RIDE_NAME_A_WITH_MAPID=80, ACTION_SET_RIDE_NAME_B_WITH_MAPID=85
- **UI screens** (from keyboard categories): train, message, debugpanel, postcard, peeploc, research, entryprice, loans, financeinfo, allpeeps, allstaff, allitems, parkstatus, backtrack, abortcoaster, toghelp, pause

---

## How to Search in Ghidra

To find the WAD magic check:
1. In Ghidra: Search → For Scalar Values → `0x42465744` (or `DWFB` as bytes)
2. Alternatively: Search → Memory → `44 57 46 42` (bytes)
3. Cross-references from that location will lead to the archive reader

To find RSE VM:
1. Search for `RSSEQ` as bytes: `52 53 53 45 51`
2. Or search scalar `0x51455353`

### 2026-04-04 — Session 4 (TPI_Debug.exe — texture generation investigation)

**Goal:** Find how terrain texture generation works, starting from assert string `"C:\park2000\source\game\World\Code\Control.cpp"` at `0x00f4a9d8`.

**Findings:**

- `Control.cpp` is **not** the texture generator — it is `CControlManager` (object control states for peeps/rides): fields `mObjectControls[]`, `mNumObjectControls`, `MAX_CONTROL_ENTRIES`. States: `UNDER GUARD CONTROL`, `UNDER OBJECT CONTROL`.

- **Actual texture generation** lives in `Engine2000\Code\tb_hfield_proctexture.cpp` (`0x00f601f4`):
  - Strings: `"Attempting to initialize procedural textures"` (`0x00f60134`), `"Procedural textures not allowed, refer to enginedebug.txt"` (`0x00f600d0`), `"Using procedural textures: %d"` (`0x00f63168`)
  - `TF_IsGeneratedTexture` flag on mesh texture entries routes rendering through the proc-texture path (from `tb_mesh_exttexture.cpp` assert at `0x00f61da8`)

- **LND loading** is in `Core\Code\TPHField.cpp` (`0x00f392c4`):
  - Format string `"%sbase.lnd"` at `0x00f39358` confirms `CTPHField` loads `base.lnd` via sprintf
  - LND palette entry 1 = grass base colour; LND channel blocks feed `tb_gamut.cpp` for proc-texture blending

- **Color gamut** (`Engine2000\Code\tb_gamut.cpp`, `0x00f60010`) — palette → color space conversion; startup profiler label `"(gamut,matrix,drawprimitive ok)"`

- **Profiler pipeline stages** (from `tb_profiler.cpp` labels): `"(hfield,mapwho,switch)"` → `"- gamut"` → `"- - procedural"` → `"- - hfield draw"` → `"- - hfield light"`

- **Ride proc textures** — `TPRide.cpp` uses `"%s\GTexture"` path; `TPRide2.cpp` requires "has procedural base" export flag; error: `"Ridename texture generator: Could not find local path"`

- **Path tile textures** — `ParseTCT.cpp` parses `PathTex` / `SPathTex` sections from `.tct` files; 16 autotile patterns + 6 special entries (baseblue, arrows, dark, variants)

- **Texture cache** — `TextureCacheSize` SAM key; cache init in `tb_texturecache_init.cpp`; 256×256 and 128×128 surface pools

- **Full source tree reconstructed** from assert string clustering — see `docs/uncompile.md` §2

**Decompilation blockers discovered:**
- Code obfuscation in TPI_Debug.exe: `FUN_005740a0` and `Catch@00429a23` both contain `in(0x68)` port reads and `halt_baddata` — Ghidra cannot decompile
- `get_xrefs_to` returns empty for all `.rdata` addresses; cross-references not resolved
- Only 71 `FUN_` entries found in function list; game functions are not auto-analyzed
- **Recommendation:** Use Game.exe for actual function decompilation; use TPI_Debug.exe only for string archaeology

### 2026-04-08 — Session 5 (Game.exe — terrain/map split confirmation)

**Goal:** Check whether park height comes from a separate height file, and verify how `base.md2`, `base.map`, `base.lnd`, and `.tct` divide responsibilities.

**Findings:**

- `thunk_FUN_004a4dd0()` is the terrain-side loader:
  - opens `"%s\Terrain"` and loads `base.md2`
  - calls `FUN_00461000()` to load `Terrain\<theme>.tct`
  - later builds `"%sbase.lnd"` and routes it into `FUN_006ce3d0()`

- `thunk_FUN_004a52c0()` is the `base.map` loader:
  - builds `"%s\Terrain\Base.map"`
  - passes the file into `thunk_FUN_0064e650()`
  - `0064e650()` is a `MAP ` chunk parser wrapper

- `FUN_004b0530()` calls the `base.map` loader and then reads four globals via:
  - `0064e890()`
  - `0064e8b0()`
  - `0064e8d0()`
  - `0064e8f0()`
  Further tracing shows these are plain getters for `0xA0259C/0xA025A0/0xA025A4/0xA025A8`, used as:
  - active map X start / origin offset,
  - active map Y start / origin offset,
  - active map width,
  - active map height.
  `FUN_00647fd0()` uses the width/height pair to clear/init only the active rectangle of the 128×128 runtime tile array, while `FUN_005d83e0()` subtracts the origin pair before copying parsed MAP bytes into tile records.

- `FUN_005d83e0()` writes parsed map values into a 128×128 tile-state structure with offsets, which supports the interpretation that `base.map` is park tile/state data rather than the procedural terrain-texture input.

- `FUN_00461000()` confirms path tile visuals come from `Terrain\<theme>.tct`.
  It selects `PathTex` by default, switches to `SPathTex` when a runtime flag (`FUN_004091d3()`) is set, then tokenizes the text file and resolves per-entry filenames into terrain texture paths.
  The extracted data files still expose `QueueTex` sections, so `QueueTex` vs `SPathTex` naming is still unresolved.

- `FUN_006ce3d0()` and related `006ce3xx` functions belong to the procedural-texture system. `base.lnd` flows into that path, not into the `base.map` parser.

### 2026-04-09 — Session 6 (Codex MCP parity + TPI_Debug.exe headless verification)

**Goal:** Make the local `bethington/ghidra-mcp` setup work cleanly from Codex without raw-HTTP fallbacks, then verify the texture-generation trail on `TPi_Debug.exe`.

**Setup / MCP findings:**

- Codex MCP config now launches the local bridge checkout through the framed stdio wrapper with an explicit server URL:
  - bridge: `/home/bazzite/Téléchargements/ghidra-mcp-main/bridge_mcp_ghidra.py`
  - server URL: `http://127.0.0.1:8089/`
- The bridge now accepts both `GHIDRA_MCP_URL` and the older `GHIDRA_SERVER_URL` naming.
- `/mcp/schema` from the headless server still omits some project/program routes even though the HTTP server exposes them (`/list_projects`, `/open_project`, `/load_program_from_project`, etc.).
- Patched the bridge to supplement its MCP tool registry from the repo's `tests/endpoints.json` for the headless-safe project/program endpoints.
- Verified via MCP:
  - `list_projects` is callable and returns both `TPWINC.gpr` and `OpenTPI.gpr`
  - `check_tools(...)` reports `list_projects`, `open_project`, `load_program_from_project`, `list_open_programs`, `get_current_program_info`, `analyze_data_region`, and `search_strings` as callable

**`TPi_Debug.exe` headless verification:**

- Launched `GhidraMCPHeadlessServer` with `--file "/home/bazzite/Téléchargements/Theme Park Inc Beta/TPi_Debug.exe" --port 8089`
- Headless auto-analysis completed far enough for MCP program introspection to report:
  - `function_count = 1842`
  - `symbol_count = 2793`
  - `memory_block_count = 17`
- `list_open_programs` / `get_current_program_info` now work cleanly through MCP and confirm `TPi_Debug.exe` is the active program

**Texture-path confirmations through MCP:**

- `search_strings("procedural")` confirms the proc-texture anchor set:
  - `0x00f600d0` — `"Procedural textures not allowed, refer to enginedebug.txt for possible explaination"`
  - `0x00f60134` — `"Attempting to initialize procedural textures"`
  - `0x00f63168` — `"Using procedural textures: %d"`
- `search_strings("enginedebug|PathTex|SPathTex|gamut|procedural base")` confirms:
  - `0x00f36670` — `PathTex`
  - `0x00f3673c` — `SPathTex`
  - `0x00f3add4` — `"Ride %s has not been exported with 'has procedural base' selected..."`
  - `0x00f5c818` — `enginedebug.txt`
  - `0x00f60010` — `tb_gamut.cpp`
  - `0x00f603d0` — `" (gamut,matrix,drawprimitive ok)"`
  - `0x00f6269c` — `" - gamut"`
- `search_strings("tb_hfield_proctexture\\.cpp|TPHField\\.cpp|TPSettings\\.cpp|Using procedural textures")` confirms the source cluster:
  - `0x00f36234` — `TPSettings.cpp`
  - `0x00f392c4` — `TPHField.cpp`
  - `0x00f601f4` — `tb_hfield_proctexture.cpp`
  - `0x00f63168` — `"Using procedural textures: %d"`
- `search_strings("base\\.lnd")` still yields:
  - `0x00f3934c` — `base.lnd`
  - `0x00f39358` — `%sbase.lnd`

**Limitations still present:**

- Even after headless auto-analysis, `analyze_data_region(0x00f600d0)` and `analyze_data_region(0x00f3934c)` report `xref_count=0`; string-anchor archaeology is still more reliable than `.rdata` xrefs for this binary.
- The heavy obfuscation / bad-instruction regions remain a real decompilation blocker; the improved MCP flow fixes tooling parity, not the underlying binary pathologies.

- `FUN_004a5330()` clones the terrain object's internal `+0x6c` grid structure into a separate heap allocation, including a float height array at `+0x28` and per-cell flag bytes at `+0x2c`.
  `FUN_004a4ed6()` then walks that runtime grid with literal `10.0f` spacing, computes slope/light-facing vectors from neighbouring height samples, and sets cell flags from the result.
  That means terrain height is not only sampled directly from `base.md2` triangles at draw time; it is copied into a runtime heightfield-style structure first.

- Release-EXE string sweep result:
  - found: `base.md2`, `"%sbase.lnd"`, `"%s\Terrain\Base.map"`, `"%s\Terrain\%s.tct"`
  - not found: any additional `Terrain\Base.*` filename that clearly looks like a standalone height asset

**Current best read:**
- terrain height originates from the terrain object loaded from `base.md2`, then gets copied into a runtime heightfield/grid structure
- `base.map` supplies park tile/state data plus active-rectangle origin/size
- `base.lnd` supplies procedural terrain surface color/blend data
- `<theme>.tct` supplies path autotile texture mapping

**Open question:**
- The old `TPHMap.cpp = "height map"` label may have referred either to the park map subsystem or to this runtime-derived terrain grid. The release EXE still has not yielded a separate on-disk height filename beyond `base.md2`, `base.map`, and `base.lnd`.

### 2026-04-09 — Session 7 (Game.exe — control-flow reduction of terrain/proc-texture path)

**Goal:** Continue the actual uncompilation passes in executable order: object inventory, disassembly, control-flow analysis, CFG reduction, then manual data/variable inference from the original binary.

**Object / target state:**

- MCP reports both programs loaded:
  - `Game.exe` — 21,080 functions, 62,253 symbols, 17 memory blocks
  - `TPi_Debug.exe` — 1,842 functions, 2,793 symbols, 17 memory blocks
- `TPi_Debug.exe` remains the best source for file names and asserts.
- `Game.exe` remains the best source for decompilation of the actual loader and proc-texture functions.

**Important MCP/tooling note:**

- `analyze_control_flow` is available and useful.
- `analyze_data_flow`, `identify_parameters`, and `identify_variables` are **not** exposed by the current server/tool set, so data-flow and variable inference below are manual reductions from the decompiler/disassembly output.

**Function reductions from the original executable:**

- `FUN_00461000()` — path-texture section/path loader
  - decompiler confirms it picks `PathTex` by default and switches to `SPathTex` when `FUN_006a13b0()` returns nonzero
  - builds `"%s\\Terrain\\%s.tct"`
  - loads/parses the TCT file and hands results to `004d7f60(...)`
  - control-flow metrics:
    - 9 basic blocks
    - cyclomatic complexity 14
    - 10 calls
    - no loops
  - reduced role: wrapper that selects the active TCT section and resolves the path-texture data source

- `FUN_006ce3d0()` — procedural-texture gate
  - disassembly and decompiler agree that it first checks `_DAT_00be2380 & 0x10000000`
  - if the gate is open and `DAT_00b8fa58 != 0`, it forwards to `FUN_006cec50(param_1,param_2)`
  - otherwise, with debug logging enabled, it emits `"Procedural textures not allowed..."`
  - control-flow metrics:
    - 6 basic blocks
    - cyclomatic complexity 5
    - 2 calls
  - reduced role: guard/log wrapper, not the real worker

- `FUN_006cec50()` — procedural-texture initialization/apply worker
  - logs `"Attempting to initialize procedural textures"` when a debug bit is set
  - frees any old object at `param_1 + 0x440`
  - allocates a new `0x10014`-byte working object and initializes it through `006d4300`
  - validates/initializes subordinate state through `006d4360(DAT_00be645c,param_3)`
  - applies the requested work through `006d4780(param_2)`
  - frees and clears `param_1 + 0x440` on failure
  - control-flow metrics:
    - 19 basic blocks
    - cyclomatic complexity 19
    - 10 calls
    - 3 returns
  - manual variable inference:
    - `param_1` = proc-texture owner/context object
    - `param_2` = required input/work descriptor
    - `param_3` = setup/config handle
    - `param_1 + 0x440` = cached proc-texture runtime object

- `FUN_004a5330()` — terrain runtime-grid clone helper
  - allocates `((ushort @ +6) + (ushort @ +4)) * 4 + 0x30` bytes for a duplicate of the terrain object's `+0x6c` structure
  - copies a 0x30-byte header
  - rewrites output pointers to local copies
  - copies two variable-length arrays from source slots 10 and 11
  - writes the clone through `*param_2`
  - control-flow metrics:
    - 15 basic blocks
    - cyclomatic complexity 11
    - 1 call
  - reduced role: heap clone of the runtime terrain grid/state, not a renderer

- `FUN_004a4dd0()` — terrain load/orchestrator
  - loads `base.md2`
  - resolves the terrain object, then caches the object's `+0x6c` runtime grid
  - calls `FUN_00461000()` for `<theme>.tct`
  - walks the height/grid arrays:
    - width at `+0x18`
    - height at `+0x1c`
    - sample array at `+0x28`
    - per-cell flags at `+0x2c`
    - literal `10.0f` spacing in the neighbour-vector calculations
  - marks cells with flag bit `|= 8` based on the vector/dot-product style threshold test
  - clones the grid through `FUN_004a5330()`
  - optionally builds `base.lnd` and routes it into `FUN_006ce3d0(...)`
  - then performs renderer-side post-load follow-up
  - control-flow metrics:
    - 29 basic blocks
    - cyclomatic complexity 38
    - 2 loops
    - 25 calls
  - reduced CFG stages:
    1. terrain path/resource setup
    2. terrain object extraction
    3. TCT load
    4. terrain grid flag-generation loop
    5. grid clone
    6. optional procedural-texture initialization
    7. renderer/mesh follow-up

**Current executable truth:**

- `base.md2` is the source object for terrain geometry and the runtime grid derivation
- `<theme>.tct` controls path texture section/file resolution
- `base.lnd` feeds the procedural terrain surface path
- the proc-texture path is guarded by `006ce3d0()` and actually performed by `006cec50()`
- the current OpenTPI implementation should be compared against these roles, not used to redefine them

**Additional proc-texture detail from the same chain:**

- `FUN_006d4360()` is the main proc-texture working-set allocator:
  - it downgrades requested quality from `0x40` to `0x20` or `0x10` when memory thresholds are not met
  - it allocates per-slot `0x10`-byte link records plus per-slot `0x5c` helper objects
- `FUN_006b9830()` translates those quality values into an internal mode and allocates a square RGBA scratch buffer:
  - `0x40` -> `64 x 64`
  - `0x20` -> `32 x 32`
  - `0x10` -> `16 x 16`
- `FUN_006bba20()` is a strong candidate for the actual `base.lnd` parser used by the proc-texture path:
  - opens the file passed to it
  - requires first byte `0x03`
  - reads the next 10 bytes as proc-texture config
  - builds 256-entry lookup/ramp tables from those values
  - iterates 3 blocks of 13 sub-blocks, matching the reconstructed LND structure
- `FUN_006b9410()` is the small helper used for the selected block and advances over 13 image payload entries

**Asset-side correlation:**

- `terrain/proc_tex/control.fsh` in tested themes is SHPI `G231`, one `cont` image, `384 x 344`
- water-theme `terrain/proc_tex/` additionally contains:
  - `base1/base2`
  - `mid1/mid2`
  - `top1/top2`
  all as `128 x 128` SHPI images
- companion masks/blends (`baseblend`, `basecover`, `midblend`, `mid1cover`, `mid2cover`, `topblend`, `top1cover`, `top2cover`) are also `128 x 128`

**Best current read:**

- static terrain appearance starts from `base.MD2` plus ordinary terrain materials,
- `control.fsh` + `base.lnd` + the `base/mid/top` families define the procedural terrain compositing recipe,
- those `base1/base2/...` assets should currently be treated as procedural inputs, not as proof that the original engine's first terrain layer was a simple fixed tile sheet.

**2026-04-10 TPW terrain cross-check:**

- Theme Park World `hallow` and `space` terrain WADs confirm the same high-level split:
  - `base.map` is the park/build mask and render/obstacle classification input,
  - `base.lnd` is terrain-surface control/procedural input,
  - `base.MD2` carries authored surrounding terrain plus an empty `heightfield` marker mesh.
- In both checked TPW levels, the `base.map` boundary rectangle is `x=4..88`, `y=0..95` (`85 x 96` cells). This matches the SAM `HeightfieldWidth=95` / `HeightfieldHeight=84` values as inclusive extents with the map axes swapped.
- Space `base.MD2` texture frames contain the base floor family `sfl_bas1..6`; Halloween contains `hrk_bas1..6` in a similar frame-list pattern.
- The visible MD2 materials use only some of those base variants on cliff/gate meshes, while `heightfield` itself has no geometry. That points to the buildable park ground being generated by the runtime heightfield system, with `base.lnd` supplying selector/control data for the base variant family rather than acting as a standalone tile mesh.
- A known original-game Space sample for the first buildable column is now the decoder target: `sfl_bas1, sfl_bas2, sfl_bas2, sfl_bas6, sfl_bas2, sfl_bas1, sfl_bas5, sfl_bas2, sfl_bas2, sfl_bas2, sfl_bas2, sfl_bas2, sfl_bas1, sfl_bas2, sfl_bas1, sfl_bas2, sfl_bas3, sfl_bas6`.
- A raw-`base.lnd` RGBA/signature interpretation failed against that target. This rules out the current simple plane/signature heuristic; the real selection likely comes from the structured `base.lnd` proc-texture block parser and/or renderer-side generated-texture setup, not a direct byte-to-variant table.
- Direct `tp.exe` cross-check without Ghidra MCP:
  - the executable contains generic terrain strings (`"%s\\Terrain\\Base.map"`, `"%sbase.lnd"`, `"%s\\Terrain\\%s.tct"`, `PathTex`) but no hardcoded `sfl_bas*`, `hrk_bas*`, or `jgr_bas*` strings;
  - `"%s\\Terrain\\Base.map"` is referenced around `0x00450911`, which builds and parses the attribute map separately;
  - `"%sbase.lnd"` is referenced around `0x004507cc`, in the terrain/procedural-texture path;
  - Space `base.map` active-rect values are only gameplay/render classes (`0x00`, `0x01`, `0x08`, `0x11`, `0x90`, `0x94`), so it does not directly encode `sfl_bas1..6` as tile IDs.
