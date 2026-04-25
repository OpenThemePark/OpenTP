---
title: Current State
summary: Cross-project snapshot of what is implemented, what is partial, and which implementation paths are active.
kind: summary
status: active
audience: both
last_verified: 2026-04-24
source_paths:
  - scripts/App/Main.cs
  - scripts/Runtime/Loading/LevelLoader.cs
  - source/OpenTP.Files
  - source/OpenTP.FileTools
related:
  - ../index.md
  - page-catalog.md
  - ../reference/supported-formats.md
---

# Current State

OpenTP currently has one primary runtime path and one primary desktop inspection tool:

- Primary runtime: the Godot 4 C# project at repo root.
- Primary parser library: `source/OpenTP.Files`.
- Primary desktop inspection tool: `source/OpenTP.FileTools`.
- Archived editor experiment: `source/Archive/OpenTWI.ModKit`.

## Implemented

- Level bootstrapping through `Main` and `LevelLoader`.
- Runtime-facing clock, animation, and terrain interactions now sit behind explicit module contracts so UI and interaction systems no longer need the full loader type for post-load work.
- Level category scans, per-WAD installation, runtime attachment wiring, and interactor binding now live in dedicated helper classes, with `LevelLoader` acting as the stable load-time façade.
- Terrain perimeter loading from `terrain.wad` plus `base.map` tile classification.
- Terrain height now comes from the baked corner grid embedded in `terrain/base.MD2` via the shared `OpenTP.TerrainHeightField` parser, while `base.lnd` remains only partially decoded on the runtime side.
- Tile-floor rendering now uses fixed theme-to-default-texture bindings for the supported park themes instead of a single shared fallback probe.
- The real ground layer now emits one runtime tile instance per `base.map` cell instead of one merged floor mesh, which enables per-tile brightness control.
- Floor tiles now read their 4 corner heights directly from the parsed `base.MD2` heightfield, so the ownership/ground underlay follows authored cliffs and slopes instead of staying perfectly flat.
- Path overlays, tile-center queries, cursor projection, and placed-object Y now reuse those same stored floor heights instead of a separate flat or mesh-sampled terrain path.
- Path and entrance tiles now keep their terrain underlay so the park entrance no longer leaves a floor gap beneath overlaid path surfaces.
- Shared texture caching with override precedence.
- Obstacle, feature, ride, shop, and fixed-layout loading paths in `LevelLoader` partials.
- Shared MD2 mesh transform composition for runtime model spawning.
- Runtime MD2 hierarchy composition now supports both translation-only child links and parent-basis child links, depending on the asset's mesh-attachment pattern.
- Hidden MD2 helper nodes are collapsed into visible mesh locals during parsing, and transform-track playback now uses helper-collapsed local bases directly instead of the static spawn sanitizer path.
- Base MD2 parsing now tolerates unresolved material frame offsets instead of failing the whole mesh load, which allows advisor-style assets with sentinel material entries to open in FileTools.
- Mixed-origin ride models now normalize corner-based `base...` footprint roots against center-based sibling meshes during spawn.
- Near-corner footprint roots with centered child-body meshes now use the same recentering path, which fixes offset kiosk/shop assets such as `drinks`.
- Footprint-root matching now also handles shop bases whose name merely contains `base` and whose flat footprint occupies a non-positive single quadrant, which fixes water kiosk variants such as `costshop` / `brolly` without a bespoke rule.
- Static ride-body meshes inside articulated hierarchies now keep authored 90°/quarter-turn local bases during spawn. The shared static-basis sanitizer is restricted to roots and helper-collapsed meshes, so FileTools and the runtime stay aligned without flattening visible child bodies.
- Multi-root assemblies that share one authored quarter-turn basis now keep that basis across the whole root family. This fixes gate-style features where sparks, locks, and support meshes were being split apart by partial basis cleanup.
- Supplemental meshes can be anchored through a full transform delta when the asset set provides a stable attachment point, instead of using position-only snapping.
- Park HUD ride previews now prefer authored paired `p...` preview families when present, so tracked rides can show their compact showcase model instead of the full in-park assembly.
- If a ride ships multiple paired `p...` preview families, Park HUD now prefers the exact ride-name preview and skips numbered alternates such as `pwalrus2`.
- SGN sign rendering now groups split sign families such as `sign1` / `sign2`, spans rendered text across the combined sign width, and runs in Park HUD previews as well as the main park scene.
- Compact animation parsing and playback for supported MD2 companion layouts.
- Companion animation files can now queue against base meshes that appear later in `qickload.txt`, instead of requiring the base mesh to have spawned first.
- `m`-suffix compact animation companions now loop as idle animations during runtime playback.
- Transform-track compact animations now use authored track ranges for loop/seek timing, avoiding long static holds at the end of short motion clips.
- HMP and RSE parsing, with runtime animation/VM integration paths present. The RSE `EVENT` opcode (13) is confirmed to be a **positioned 3D sound trigger only** — `RSE_EVENT_Dispatch` (`006ad3c0`) maps `eventType` 1–10 to audio category banks (`cat_rides`, `cat_ambient`, `cat_kids`, etc.) and plays the sound at the 3D position of the named spline node. Previous annotations that `EVENT 5` = speech trigger and `EVENT 2` = camera path movement were incorrect. See `docs/decompile/subsystem-rse.md`.
- `Camera_PathFollow` (`0x00488230`) fully decompiled: per-frame tile-space X/Z constraint clamping with optional sine-table yaw rotation, ride-entity path-node advancement, and audio delta accumulation. No spline in this function — world lerp is in `Camera_Update`.
- RSE decoding and interpreter semantics now live in shared `OpenTP.Files` types (`RseProgram`, `RseMachine`) instead of only inside the Godot node wrapper, and the repo now has dedicated parser/VM regression tests plus a small real-asset `.RSE` corpus.
- `RseMachine` now implements 20 previously-stubbed opcodes: `HUSH`/`HOP` (LIFO inter-opcode value stack), `GETANIM`/`GETANIM_CH` (animation state query → -1 when idle), `TURBO` (bypass every-8-tick stagger), `LIMBO`/`UNLIMBO`/`FORCEUNLIMBO`/`INLIMBO`/`LIMBOSPACE` (timed peep-group queue), `BOUNCESETNODE`/`BOUNCESETBASE`/`BOUNCE`/`UNBOUNCE`/`FORCEUNBOUNCE`/`BOUNCING` (trampoline state), and `WALKON`/`WALKOFF`/`WALKGET`/`WALKST_FLOAT`/`WALKFLOATSTAT`/`WALKFLOATSTOP` (path-waypoint segments). All game-side opcodes dispatch through `IRseRuntimeHost` default-interface methods (no-op by default; Godot host can override).
- Entity animation slot layout confirmed (stride 0x38 at `entity+0x10`, state `0xc` = idle, bit 2 = idle for GETANIM). Per-frame visual interpolation pipeline fully named: `Ride_PosInterp` (`0064e380`), `FlyingRide_PeepGroupInterp` (`006b50f0`), `Entity_PosInterp` (`0064e270`). Entity type byte confirmed: 1=peep, 3=ride/rider, 4–8/0x12/0x14=staff. `AnimScheduler_Tick` (`004e3a70`) identified as every-2-tick timed sequence scheduler. Corrected label error: `00755c70`/`00756e10` are `OnlineManager_Reset`/`OnlineManager_UploadTick`, not sound functions.
- **Compact animation function cluster mapped**: `Anim_InterpolateTrack` (`004ddae0`) is the per-track vertex keyframe interpolator (SOA output, AABB update, sound/texture-swap flags). `Anim_InterpolateBones` (`004e1fa0`) is the bone keyframe interpolator (timestamp table lookup, 2-float output per bone). `Anim_WriteTransform` (`004db400`) writes 3 direction vectors into a stride-4 SOA bone transform; `Anim_NormalizeTransform` (`004dae20`) renormalizes them. `Math_Transform3x3_SOA` (`004dceb0`) applies a 3×3 matrix to a stride-4 SOA block in-place. `Entity_AnimPlay` (`00465440`) / `Entity_AnimStop` (`004653a0`) toggle bit 0x10 on WAD model animation sections. `Music_AnimSyncTick` (`00716e30`) is the per-frame music-animation sync hook; `Music_TrackAdvance` (`00715ed0`) dispatches QSOUND calls based on `DAT_00bef068` mode flags; `Music_SyncSceneryAnim` (`00715cf0`) triggers scenery animations on music cue change (ride-type IDs 0x31–0x38, cue dispatch table at `DAT_009dd1e4`/`009dd2a4`).
- **Ride sign subsystem fully mapped**: `RideSign_Render` (`004cac10`) uses Windows GDI (`GetDC`/`ReleaseDC` + `thunk_FUN_007b9b00`) to rasterize the ride name (split on space across two lines) into `sign1.tga`/`sign2.tga` texture slots in the ride model. Pre-rendered `.sgn` image cache is checked first (by name hash, then literal name). `RideSign_LoadAll` (`004cb870`) walks the park entity list at park load; `RideSign_LoadBySlot`/`LoadBySlotNamed` (`004cb640`/`004cb760`) are per-ride variants. Fonts loaded from `<exedir>Data\Fonts`. Sign system gated by `DAT_00a101e0`. See `docs/decompile/subsystem-sign.md`.
- HMP-only feature asset sets now bind through the same runtime controller path as RSE-backed features, so multi-part feature animations load completely and idle-loop by default.
- Fixed feature assets now auto-play their bound compact animations in the main park view by default, matching the expected always-animated showcase behavior.
- Placeable-object SAM loading now inherits category-folder defaults from top-level files such as `Rides.sam` and `Shops.sam`, matching the structure used by the original game data.
- Placement-time compact construct animations are now partially reconstructed: `c`-suffix companions such as `rock_mc` bind as finished-by-default build clips and can be rewound for one-shot play when an object is placed.
- Animation bind failures and unresolved texture-swap companions now leave diagnostic metadata nodes that the debug inspector lists by animation file name.
- Right-click object interaction now includes a dedicated `[DEBUG] Animations` window for per-object animation control and richer runtime diagnostics.
- The F1 debug menu now includes a dedicated Advisor tab that previews `global/Advisor`, lists advisor compact companion animations, and lets us play/stop/seek those states without leaving the game.
- FileTools previews for mesh, texture, text, map, save, sound, HMP, RSE, SGN, and PLB files. The PLB path now uses a structured particle inspector with palette-driven visuals and per-record word inspection, and the RSE preview shows a full annotated disassembly instead of raw hex words.
- TPC/FPC sprite decoding now uses the verified row-packed Bullfrog run-length variant instead of the earlier PackBits assumption, which fixes gardener-style sprite sheets that previously rendered as horizontal stripe noise.
- Runtime and loader sprite consumers now auto-composite matching `.fpc` companion frames on top of `.tpc` body frames when both are present.
- The repo now has an Astro-based docs site in `docs-site/` that renders the canonical markdown under `docs/`, plus a validation script that checks frontmatter and section coverage before site builds.
- Canonical format docs for `WAD`, `FSH/FSHPI`, `MD2`, `HMP`, and `RSE` are now split into dedicated pages instead of one shared render-assets overview.
- The canonical docs set now includes a dedicated runtime roadmap that prioritizes mesh correctness, animation parity, and RSE behavior over lower-priority format expansion.
- The repo-backed `OpenTP` Ghidra project plus the `tools/ghidra/` scripts are now the authoritative reverse-engineering path for reproducible executable-side verification.
- Ride struct is now nearly fully mapped (prev ptr doubly-linked, trigger/waypoint segment array at +0x2c, sound handles at +0xcc/0xd0/0xd4); `Ride_Remove`, `Ride_FindById`, `Ride_UpdateTriggers`, and `Ride_DeactivateById` confirmed. All 13 SAM block handlers fully identified by role: **SecurityGuard** (SAMBlock1, ch 9 — dispatches guards to prankster peeps, event 0xe), **MusicSystem** (SAMBlock2), **RideTypeTable** (SAMBlock3), **PlacedEntities** (SAMBlock4), **Research** (SAMBlock6, ch 0xe — manages scientists/researchers, ride-unlock; "Too tired to research" staff AI), **RidePhysics** (SAMBlock7), **AdmissionFee** (SAMBlock8), **EventSystem** (SAMBlock9), **Challenges** (SAMBlock10, loads `data/challenges.sam`, 10 slots × 0x90B), **ShowcaseAnim** (SAMBlock11, ch 0x16 — plays featured-ride animation when park opens, game modes 0–3), **ParkEntry/Gate** (SAMBlock12). **Section D** at ParkMap+0x1E9618 is the Ride Rating Summary Cache: 150 entries × 0x24 bytes, built by `RideRating_BuildCache` (`005cfeb0`), storing ride ID + excitement/intensity/nausea ratings + has-track bool per ride. See `docs/decompile/subsystem-ride.md` and `subsystem-parkmap.md`.
- **Tile struct fully mapped** (stride 0x48): all fields named from `Tile_CoreSaveLoad` (`005c18b0`) and `Tile_LitterSaveLoad` (`005d8580`): `mMeshInstance`/+0x04, `mType`/+0x08, `mNeighbours`/+0x0c, `mDirection`/+0x0d, `mFlags`/+0x0e, `mParentID`/+0x10, `mTileData`(12B)/+0x14, `mOverlapCounter`/+0x20, `mHoardingNeighbours`/+0x22, `mIsObstacle`/+0x24, `mWho`/+0x28, `mStatusFlags`/+0x2a, `mLitterScript`/+0x2c, `mLitter`/+0x30, `mLitterCollector`/+0x34, `mTimeMarkedForLitterCollection`/+0x38, secondary litter/burn script/+0x3c, `mPylonIndex`/+0x44. Path nodes share the same +0x00–+0x23 base header, with path-node-only `mSegmentNumber`/+0x24. See `docs/decompile/subsystem-parkmap.md`.
- **Staff system mapped**: 6 staff types (0=Mechanic, 1=Handyman, 2=Guard, 3=Entertainer, 4=Researcher, 5=Gardener). `Staff_InitSlot` slot layout confirmed: +0x00=type, +0x08=hire cost, +0x0c=salary tier, +0x10=sprite variant, +0x11=init flag, +0x18=morale/capacity, +0x1c=salary. Salary globals documented at `DAT_00a021a4–b4` (base salaries by type), `DAT_00a02424/0x20` (tier tables), `DAT_00a02260` (max salary cap). Sprite IDs: Mechanic=9, Handyman=10, Guard=8, Entertainer=11, Researcher=12, Gardener=18. See `docs/decompile/subsystem-peep.md` §Staff Slots.
- **Staff AI system mapped (ParkMap block 5)**: `Research_Init` block manages all 6 staff types. `Research_Tick` (`0061b620`) drives an 8-state machine per staff slot. Struct fields confirmed from +0x02 to +0x5dc: `+0x02`=action type byte (4/5/6/7/8/0x14), `+0x1a0`=strike flag, `+0x1b4`=state, `+0x210`=salary, `+0x230`=progress float [0–100], `+0x238`=morale float, `+0x24c/250/254/258`=patrol zone rect, `+0x5d8/5dc`=nav targets. `Staff_DispatchWork` (`0062d810`) routes to per-type work tick by byte at `+0x02`: Mechanic (`005da3d0`), Handyman (`005d52a0`), Entertainer (`005d1a30`), Guard (`005d3c10`), Researcher (`0061b820`), Gardener (`005d28c0`). Patrol zone functions: `Staff_IsInPatrolZone` (`0062c610`), `Staff_FindPatrolTile` (`0062c720`), `Peep_SetRandomDest` (`00609f70`). SecurityGuard event semantics confirmed: 0xc=UpdateLevel, 0xe=dispatch guard, 0x21/0x2a=AssignToZone, 0x23/0x24=Recall, 0x2b=increment counter. See `docs/decompile/subsystem-research.md`.
- **Advisor system mapped**: `Advisor_LoadSAM` (`0071b6b0`) loads `data/advisor/advisor.sam`. `CAdvisor_ReceiveMessage` (`00719470`) dispatches messages 5/8/0xe/0x11/0x13/0x17. `Advisor_QueueMessage` (`00718820`) manages an 8-slot priority queue. `Advisor_BuildMessage` (`0071a930`) constructs the 0x16-byte message struct. Response table at `DAT_00a13ab4`, stride 0xb0.
- **Kart ride system mapped**: Track array at `DAT_00b8a280` (stride 0xd0), count at `DAT_00b8a284`. Key race-state field at `[0x14]` (0=closed, 1=waiting, 2=running, 4=over). Kart vehicles are peep entities (stride 0xAC at `DAT_00b8a288`) with `[0x27]` pointing back to their track. Physics runs through `Peep_CollisionTick`. 10 kart-specific functions named: `Kart_OpenRide`, `Kart_CloseRide`, `Kart_StartBumpRide`, `Kart_GetPeepCount`, `Kart_ResetRace`, `Kart_Remove`, `KartRides_LoadAssets`, `KartRides_Destroy`, `KartRides_ClearAll`, `KartRides_LoadSave`. See `docs/decompile/subsystem-kart.md`.
- **Roller coaster system mapped**: Coaster linked list at `DAT_00a14c28` (next `[0x06]`); each entry holds a car list (`[0x15]`), pylon flat array (`[0x4a]`), and spline handle (`[0x05]`). Ride asset ID at `[0x04]`. Cars have a segment short array at car+0xb4. Pylons carry cross-sections with float spline arrays. `Coasters_LoadSave` write/load confirmed; load path calls `Coaster_InitCar` + `Coaster_SetupTrack` + `Coaster_BuildSpline` to rebuild geometry. **Simulation tick now found**: `Coaster_SimTick` (`004765e0`) is called from `GameLoop_Update`; it iterates the coaster list, calls `Coaster_AdvanceCarSegment` (`004769e0`) on the active car when it is ready (car flag `0x8000`), manages the dispatch queue at coaster`[0x1a]`, and triggers `Coaster_StartRide` on queued ride segments. New struct fields: `[0x02]`=active car count, `[0x07]`=first segment ptr, `[0x09]`=tail segment ptr, `[0x1a]`=dispatch queue slot, `[0x1b]`=active car ptr. Five additional helper functions named: `Coaster_FindSegmentAtPos`, `Coaster_FindSegmentByTile`, `Coaster_GetSplineByTag`, `Coaster_FindByAssetID`, `Coaster_GetLeadCarFrame`. See `docs/decompile/subsystem-coaster.md`.
- **Flying rides system fully mapped**: Two distinct objects confirmed. (1) **Island simulation struct** (0x122c bytes): allocated by `IslandSim_Create` (`006b1f40`), stored in `DAT_00b8ec28` (99-slot ptr array). Header (island+0x00–+0x5f) holds walk speed, destination XYZ, heading, bounding radius, entity slot index (USHORT at +0x58), and type flag. Body = 20 peep sub-slots × 0xe4 bytes (island+0x60–+0x122c): each slot has target/from XYZ position + 3-axis heading, velocity XYZ, interpolated heading (written each frame), active flag (+0x7c), asset slot index (+0xbc), sound handle (+0xc0), and transition flag (+0xc4). `FlyingRide_PeepGroupInterp` (`006b50f0`) lerps from→target per frame; `IslandSim_FreeAll` (`006b58f0`) cleans up. (2) **Island visual entity** (0x74 bytes, `Island_Construct` `007a3e10`): script-driven sky colors (+0x64/0x68/0x6c), lightning/rain handles (+0x5c/0x60). Flying mesh = 0x5c bytes (`FlyingMesh_Construct` `007999a0`). See `docs/decompile/subsystem-flyingride.md`.
- `CSPS` TPWS save chunk (`FUN_004e4300`) identified as `ParkScriptVM_SaveState`: secondary scripting VM with inner magic `TPCS`, 100 slots × 0x118 bytes, PC at `[0x08]`, opcode table at `[0x14]`, states 1/3/4. The `SVDA` chunk (`FUN_00717370`) identified as `Advisor_SaveState`: inner magic `ADV_`, writes 0x17c bytes of advisor state from `DAT_00bef068`; the "Coasters" log label was a copy-paste error in the game code.
- Save/load system fully mapped for both file formats. **TPWS** (per-park): `SaveGame_WriteFile` (`0043ee20`) writes data into a memory stream via `SaveGame_Write` (`00441060`), BILZ-compresses it (`BILZ_Compress` `007cff80`), and writes the result to disk; `SaveGame_ReadFile` (`0043f370`) inverts this. `SaveGame_Write` emits 17 subsystem chunks in fixed order (GActionRec, World/`DLRW`, scripts/`CSPS`, PAR status/`TRAP`, MessageCentre/`SSEM`, Clock/`KOLC`, VanillaTime/`TNAV`, GameSystem/`SYSG`, RidePhysics/`SYSR`, KartRides/`KART`, FlyingRides/`RYLF`, RSSE/`ESSR`, Camera/`EMAK`, Coasters/`SAOC`, Sound/`NUOS`, Cheat/`STHC`, AdvisorScoring/`CSDA`, UI) with sync markers written after each chunk. **GMS** (global profile): `GMS_WriteFile` (`0074c8f0`) / `GMS_ReadFile` (`0074d110`) delegate to `GMS_SerializeBody` (`0074d840`) which handles STAT/AMTA/MEHT/DTOT/RAHS/MAPS sections in a single read/write function parameterised by direction. `Park_LoadFromFile` (`007451e0`) coordinates loading by reading GMS first, then TPWS. See `docs/decompile/index.md` §Save/Load.
- `OpenTP.Files` TPWS parsing is now chunk-aware on the read path: it BILZ-decompresses the save body, validates the fixed sync-marker sequence, exposes the marker-delimited chunk table, and surfaces confirmed `World`, `Clock`, and `Camera` chunk views plus the older path-tile/object-pool convenience fields. The earlier guessed TPWS gameplay-state fields were removed so FileTools no longer labels object-pool bytes as mission/share data.
- `GmsFile` now exposes the fixed STAT/AMTA/MEHT/DTOT/RAHS/MAPS section order as explicit section records. FileTools now reads the player-facing share fields from `DTOT` (`NumberOwned`, percentage, company name, current value) and keeps `RAHS` visible only as raw data until its semantics are confirmed.
- Park load completion now includes a simple showcase-animation hook for release-mode parks: it resolves the featured ride by known SAM/tile ID, points the park camera at a mode-specific intro framing, triggers the ride's existing HMP/compact animation controller, then restores the previous camera view after the intro window.
- Sequential music playback from level `musichd.sdt` archives via `MusicPlayer` component (ffmpeg-based MP2→WAV conversion).
- Parsers for the currently supported formats listed in [supported formats](../reference/supported-formats.md).

## Partial

- Ground/floor texturing now has theme-specific default tile bindings, but it is still not a full procedural terrain recreation.
- Runtime terrain height uses the confirmed `base.MD2` corner grid, but the exact original diagonal split semantics and full cell-flag naming are still not completely documented.
- SGN sign support is parsed and attached in both park and preview views, but full in-game sign text parity is not complete and the current runtime still uses a temporary debug text string.
- ESP, LND, OMP, and some save/state-related formats are only partially understood or partially integrated.
- Sprite frame decoding and basic composition are now working, but full `.esp` animation semantics and the exact original TPC/FPC naming intent are still being refined.

## Missing

- Full Bullfrog font (`.bf4`) implementation.
- Full procedural terrain texture recreation from `base.lnd` and related control textures.
- Complete coaster/material/video format support for `.cos`, `.mtr`, `.tgq`, and full particle runtime playback beyond `.plb` parsing.
- Music progression tied to player movement and park state (currently plays sequentially by track name only).
- A more polished public docs theme and deployment path for the new Astro site.

## Active Structure

- `scripts/App` contains scene bootstrapping and one-shot intro flow.
- `scripts/Runtime/Loading` contains `LevelLoader` and closely related load/bind helpers, including `MusicPlayer`.
- `scripts/Runtime/Loading/Installers` contains load-time installer services used by `LevelLoader`.
- `scripts/Runtime/Modules` contains shared runtime module contracts that separate post-load systems from the loader itself.
- `scripts/Runtime/Rendering`, `Animation`, `UI`, `Data`, and `VM` group the runtime by subsystem.
- `source/OpenTP.Files/Formats` is the parser home; `Public` remains the outward-facing wrapper layer.
- `source/OpenTP.FileTools` is the only active desktop inspection tool path.
- `docs-site/` is the generated documentation web front end for the canonical markdown tree.

## Update Rule

When a new feature lands or a file format understanding changes:

- update the affected canonical page,
- update [supported formats](../reference/supported-formats.md) if support status changed,
- update [page catalog](page-catalog.md),
- update this page if the overall project state changed.
