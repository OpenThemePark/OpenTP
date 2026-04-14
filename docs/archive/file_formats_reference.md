# Binary File Format Reference

Detailed binary specs for formats referenced in `CLAUDE.md`. All multi-byte values little-endian.

---

## TPC / FPC Frame Format

Used for peep sprites (TPC) and floor/foreground sprites (FPC). Parsers: `TPCFile.cs`, `FPCFile.cs` (OpenTWI.Files).

```
[0x00] uint16 cols          — sprite grid columns
[0x02] uint16 rows          — sprite grid rows
[0x04] uint32 frame_count
[0x08] 256×RGBA palette     — 1024 bytes; index 0 = transparent
[0x408] sequential frames:
  uint32 data_size
  uint16 width, uint16 height
  int16  center_x, int16 center_y  (pivot, usually 128,128)
  int32  draw_offset_x, int32 draw_offset_y
  byte[data_size]  — PackBits-compressed palette indices

PackBits decode:
  n = 128 → no-op (skip)
  n ≤ 127 → copy next n+1 literal bytes
  n ≥ 129 → repeat next byte (257-n) times
```

---

## BF4 Font Format (Bullfrog Font)

Magic: `F4FB` (bytes `46 34 46 42`). 180 files in `fonts.wad`. Parser: `BF4Reader.cs` (not yet implemented).

```
Header:
  [0x00] uint32 magic = F4FB
  [0x04] uint8  max_width       — widest character in pixels
  [0x05] uint8  max_height      — tallest character in pixels
  [0x06] uint16 offset_count    — number of font entries
  [0x08] uint16[offset_count]   — byte offsets to each font entry (from end of offset list)

Font entry (variable length):
  [+0x00] uint16 character      — Unicode code point
  [+0x02] uint16 unknown
  [+0x04] uint32 data_size      — size of pixel data
  [+0x08] uint32 unknown
  [+0x0C] uint16 width
  [+0x0E] uint16 height
  [+0x10] uint8  offset_x       — render x bearing
  [+0x11] uint8  offset_y       — render y bearing
  [+0x12] uint16 outer_width    — advance width (including kerning)
  [+0x14] byte[data_size]       — pixel data (format TBD — likely indexed or alpha)
```

---

## RSE Bytecode Format

Magic: `RSSEQ`. Parser: `OpenTWI/VM/` (not yet wired to Godot). See also `docs/uncompile.md` for opcode list.

```
[0x00]  "RSSEQ" (5 bytes)
[0x05]  0x0F (constant)
[0x06]  uint16 version = 1
[0x08]  uint32 variable_count
[0x0C]  uint32 stack_size       — #setstack N in source
[0x10]  uint32 0x32             — compiler version marker (50 decimal)
[0x14]  uint32 limbo_size       — #setlimbo N in source
[0x18]  8 zero bytes
[0x20]  "Pad Pad Pad Pad "      — 16 bytes padding marker
[0x30]  uint32 instruction_count
[0x34]  instruction_count × 4-byte words
[0x34 + count*4]  string table: uint32 length + null-terminated strings

Instruction encoding:
  bit 31    = opcode present
  bit 30    = variable-ref follows
  bits 29/28 = immediate operand size
  Opcodes 0–209 (210 total); 0–105 documented in OpenTWI/VM/Opcode.cs
```

### RSSE VM Standard Variable Set

Every ride script must declare these (features are exempt):

| Index | Name | Meaning |
|-------|------|---------|
| 0 | VAR_LETMEON | First visitor ID in queue ready to board |
| 1 | VAR_LETMEOFF | First visitor wanting to exit |
| 2 | VAR_CAPACITY | Max simultaneous visitors |
| 3 | VAR_DURATION | Ride duration (DurationUnit) |
| 4 | VAR_BREAKSTAT | Status: 1=broken, 0=working |
| 5 | VAR_ONRIDE | Current visitor count on ride |
| 6 | VAR_RIDECLOSED | 0=open, 1=closed |
| 7 | VAR_BROKEN | 0=ok, 1=broken |
| 8 | VAR_WORN | Wear level (0–WorkingLife) |
| 9 | VAR_RUNNING | 0=stopped, 1=running |
| 10 | VAR_PAD | Unused padding |
| 11 | VAR_PARAM | Sideshow outcome: 1=win, 0=lose |

Flags: Sign (negative result), Zero (zero result).

### EVENT opcode semantics

`EVENT type, param, value` — dispatches a typed event to the global event bus. Type determines the subsystem; param and value are subsystem-specific.

Known event types decoded from wIntro/obstacles/camera.RSE and wIntro RSE corpus:

| Type | param | value | Meaning |
|------|-------|-------|---------|
| 2 | 11–14 | duration | Camera path: advance camera to named path node, transition over `duration` ticks |
| 2 | 1 | 89 | Camera path: unknown (fade / end-of-path signal) |
| 4 | 65535 | X | Gate/obstacle event (seen in gates.RSE — values 115, 126–128 correspond to gate phase IDs) |
| 5 | 1 | dialog_id | **Speech/dialog trigger**: dispatched to `TPDialog` subsystem; `dialog_id` selects the speech line from `global/Speech/speechHD.SDT`. Param=1 = global speech channel. |
| 5 | 65535 | dialog_id | Speech trigger broadcast to all listeners (seen in bellows.RSE) |

**Speech dialog_id → SDT mapping**: `dialog_id` is a **0-based position index** into `speechHD.SDT`, so `dialog_id = N` plays the file at SDT position N, whose name is `SP_{N+1:D4}.mp2`. Example: `EVENT 5, 1, 224` → SDT[224] = `SP_0225.mp2`.

The mapping is handled by the `TPDialog` subsystem (`C:\park2000\source\game\Core\Code\TPDialog.cpp`, rdata `0x00F38F08` in `TPi_Debug.exe`). A `dialog.tcf` config file is referenced but not present in this build; the runtime lookup table cannot be statically decoded from the obfuscated .text section.

**wIntro/obstacles/camera.RSE speech events** (complete list):

| dialog_id | Resolves to | Phase |
|-----------|-------------|-------|
| 224 | SP_0225.mp2 | Phase 1 (intro) |
| 242 | SP_0243.mp2 | Phase 1 |
| 250 | SP_0251.mp2 | Phase 1 / Phase 2 |
| 245 | SP_0246.mp2 | Phase 2 |
| 252 | SP_0253.mp2 | Phase 3 (×2) |
| 253 | SP_0254.mp2 | Phase 3 |
| 254 | SP_0255.mp2 | Phase 2 |

Note: the RSE dialog_id values are all in the 224–254 range; SP_1018 and similar high-numbered files are NOT referenced by camera.RSE.

### Camera path obstacle variables (wIntro/obstacles/camera.RSE)

This obstacle uses a non-standard variable set (no standard ride variables):

| Index | Name | Meaning |
|-------|------|---------|
| 0 | VAR_OBSTACLETRIG | Written to 1 externally to start the sequence; script resets to 0 on completion |
| 1 | VAR_OBSTACLEFLAG | Written to 1 by script when sequence completes |
| 2 | VAR_TEMP2 | Internal scratch variable |
| 3 | VAR_SPEECHSTATUS | Speech phase: 0=idle, 1=first speech block, 2=second speech block, 3=final speech block |

Script flow: poll VAR_OBSTACLETRIG → trigger camera animation (TRIGANIM 5,0,0) → fire speech events interleaved with camera path node events → set VAR_OBSTACLEFLAG=1 → loop idle.

---

## LND Format (Terrain Surface Control / Procedural Texture — Partial)

**Not a simple one-byte-per-tile index map.** It drives the ground colour/blend system via palette + image/control sub-blocks, but newer TPW asset checks show it also carries terrain-surface selector/control data that influences which base ground variant is used over the buildable heightfield.

```
[0x00]  byte version = 0x03
[0x01]  10 parameter bytes (gradient ramp config)
[0x14]  256×RGBA palette (1024 bytes)
          → palette entry 1 = grass base colour used by BuildTileFloor() placeholder
[0x414] 3 channel blocks × 13 image sub-blocks each
```

Real ground texture requires the LND control data plus the theme terrain texture family. TPI also uses `proc_tex/control.fsh` (SHPI G231, ~384×344 px); TPW terrain WADs tested so far do not expose that external `proc_tex/control.fsh` file, so more of the selector/control data appears to live inside `base.lnd`.

Release-`Game.exe` confirmation from 2026-04-08:
- `base.lnd` is loaded by the same terrain-side path that also opens `base.md2`.
- `base.lnd` is handed to the procedural-texture subsystem (`006ce3d0` path in the release decompile), not to the `base.map` parser.
- The only confirmed `Terrain\Base.*` filename in the release EXE is `"%s\Terrain\Base.map"`.
- No separate `Terrain\Base.*` height asset name has been recovered yet beyond `Base.map`, `base.md2`, and `base.lnd`.

Current best read:
- terrain height originates from the terrain runtime built from `terrain.wad` data and the `base.md2` heightfield marker/terrain object,
- tile/state/buildability data plus active-rectangle origin/size come from `base.map`,
- terrain surface colour/blend and base-variant control come from `base.lnd`,
- base terrain texture variants are named in `base.MD2`'s texture frame list and loaded from `textures/` / `stexture/`,
- path autotile visuals come from `Terrain\<theme>.tct` (`PathTex` / `SPathTex`).

---

## TPWS Save File Format

Save files: `OGData/save/users/2OpenTP/{level}/*.TPWS`
Also seen: `restart.TPWI` and online/upload-style `.LAYS`.

```
[0x000–0x624]  header + copyright + park metadata
[0x625]        "BILZ" (4 bytes)
[0x629–0x640]  BILZ header (compressed size + metadata)
[0x641]        zlib stream (78 9C) → ~1.7 MB decompressed

Decompressed layout:
  - [0x004] uint32 total object count
  - [0x008] uint32 secondary count / marker (0xE7 in current science samples)
  - Path graph: 3A 00 delimited groups, 0F/14 XY tile-coord pairs
  - Variable-length path graph, then object pool:
      328 bytes per path tile
      2868+ bytes per complex object (ride, shop, etc.)
```

Current parser/editor status in this repo:
- `source/OpenTWI.Files/Formats/Save/TpwsSaveFile.cs` parses `TPWS` / `TPWI` / `LAYS`, scans for `BILZ` instead of assuming a fixed offset, and round-trips the file by recompressing the payload.
- `scripts/Data/TpwsSaveLoader.cs` now reuses that parser instead of doing hard-coded zlib extraction.
- FileTools has a structured save preview with editable candidate state fields and a `Save Copy...` action.

Current reverse-engineering notes:
- The object-pool start is found by scanning forward from the path graph until the first `03 00 00 00` record marker.
- The first state block immediately after that marker changes between milestone saves and appears to carry high-level park/scenario state.
- The repo currently exposes three editable heuristic fields from that block:
  - `+0x08`  `CurrentOperationCandidate` (`uint32`)
  - `+0x0C` low 16 bits `SharePercentageCandidate`
  - `+0x0C` high 16 bits `ScenarioPhaseCandidate`
- These names are intentionally marked as candidates. The values are stable enough to surface and round-trip, but the exact in-game semantics still need confirmation from more saves / decompilation.
- Comparing `EmptyScienceClosed.TPWS` against `EmptyScienceOpened26.TPWS` shows that most of the ~1.69 MB decompressed payload is unchanged. The first differences begin inside the early path/object region (`0x03D0`), while the bulk of save-to-save churn sits near the end of the payload (`~0x161D00+`). That makes `TPWS` look like a full runtime snapshot for the loaded park, not a small delta file.
- The decompressed payload also embeds many level-local object/resource strings such as `data\levels\science\Features\...` and ride paths. So far this supports "`TPWS` contains live park/object state plus references back to the authored level", but does **not** yet prove a dedicated persisted terrain-height array.
- A naive search for the raw `science/terrain/base.map` tile payload does **not** find an exact embedded copy inside `TPWS`. There are approximate 16 KB windows with high similarity, but they do not yet line up cleanly enough to claim "`TPWS` stores a plain 128×128 `base.map` clone".

## GMS Global Save Notes

Files such as `OGData/save/users/2OpenTP/EmptyScienceOpened26.GMS` are much smaller (~18 KB) and look different from `TPWS`:

- no `BILZ` compressed payload was found,
- the file begins with a compact fixed-width table of small integers,
- level names such as `arabian`, `science`, `wIntro`, and `water` appear in-place,
- only a handful of bytes differ between `EmptyScienceClosed.GMS` and `EmptyScienceOpened26.GMS`.

Current interpretation:

- `GMS` behaves like a global/profile meta-save or index over scenarios/slots,
- it likely records unlock/progress/slot metadata,
- it is **not** currently the leading candidate for persisted per-tile terrain height.

Reference saves in `OGData/save/users/2OpenTP/science/`:
- `EmptyScienceClosed.TPWS` — 8 entrance tiles only
- `ScienceThreeHorizRoads5wide.TPWS` — + 3 horizontal roads
- `ScienceThreeRoadsOneCoaster.TPWS` — + one coaster
- `ScienceFirstChallengeDone.TPWS` — first challenge done

Save modules (fixed-size, order-dependent): `SAD_GAMESYS → SAD_CLOCK → SAD_VANILLA_TIME → SAD_MESSAGE → SAD_AI → SAD_PARTICLES → SAD_SPRITE_SCRIPTS → SAD_RSSE → SAD_RIDESYS → SAD_TRACK → SAD_FLYERS → SAD_COASTERS → SAD_CAMERA → SAD_SOUND → SAD_ADV → SAD_ADV_SCORING → SAD_CHEAT → SAD_UI`
