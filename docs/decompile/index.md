---
title: Decompilation Registry
summary: Master function registry for Game.exe reverse engineering. Address, recovered name, subsystem, confidence, and status.
kind: reference
status: active
audience: both
last_verified: 2026-04-21
source_paths:
  - OGData/Game.exe
related:
  - entry-winmain.md
  - subsystem-startup.md
  - subsystem-gamescreen.md
  - subsystem-gameloop.md
  - subsystem-simulation.md
  - ../concepts/reverse-engineering.md
  - ../reference/supported-formats.md
---

# Decompilation Registry — Game.exe

x86 PE, MSVC, base `0x00400000`. 21,105 functions. Build date: **Jan 5 2001 10:18:14**.

## Legend

| Confidence | Meaning |
|------------|---------|
| confirmed | Win32 API names, string literals, or format cross-refs prove the role |
| likely | Call context and parameter types strongly suggest the role |
| suspected | Pattern matching only |
| unknown | Not yet decompiled |

---

## Entry / CRT

| Address | Name | Confidence | Doc |
|---------|------|------------|-----|
| `008746ec` | `entry` | confirmed | [entry-winmain.md](entry-winmain.md) |
| `004b5970` | `WinMain` | confirmed | [entry-winmain.md](entry-winmain.md) |
| `008778c8` | `crt_heap_init` | likely | [entry-winmain.md](entry-winmain.md) |
| `008774ec` | `crt_init` | likely | [entry-winmain.md](entry-winmain.md) |
| `0087d1a5` | `crt_global_ctors` | likely | [entry-winmain.md](entry-winmain.md) |
| `0087f455` | `crt_parse_cmdline` | likely | [entry-winmain.md](entry-winmain.md) |
| `0087f208` | `crt_stdio_init` | likely | [entry-winmain.md](entry-winmain.md) |
| `0087f14f` | `crt_fd_init` | likely | [entry-winmain.md](entry-winmain.md) |
| `0087043a` | `crt_pre_winmain` | likely | [entry-winmain.md](entry-winmain.md) |
| `00870467` | `crt_exit` | likely | [entry-winmain.md](entry-winmain.md) |
| `0087e853` | `crt_cleanup` | likely | [entry-winmain.md](entry-winmain.md) |
| `00874819` | `crt_fatal_error` | likely | [entry-winmain.md](entry-winmain.md) |

---

## Phase 1 — Pre-init Startup Sequence

| Address | Name | Confidence | Doc |
|---------|------|------------|-----|
| `004468e0` | `Language_Init` | confirmed | [subsystem-startup.md](subsystem-startup.md) |
| `00428d70` | `GameScreens_Register` | confirmed | [subsystem-startup.md](subsystem-startup.md) |
| `004aaf90` | `NullFunc_004aaf90` (NOP) | confirmed | [subsystem-startup.md](subsystem-startup.md) |
| `00497380` | `Memory_PreAlloc` | likely | [subsystem-startup.md](subsystem-startup.md) |
| `004973a0` | `Resolution_Detect` | confirmed | [subsystem-startup.md](subsystem-startup.md) |
| `004486b0` | `UI_SetSizeTier` | confirmed | [subsystem-startup.md](subsystem-startup.md) |
| `00497a30` | `NullFunc_00497a30` (NOP) | confirmed | [subsystem-startup.md](subsystem-startup.md) |
| `004a0510` | `Window_Create` | confirmed | [subsystem-startup.md](subsystem-startup.md) |
| `006a1400` | `Game_PostInit` | confirmed | [subsystem-startup.md](subsystem-startup.md) |
| `006f89b0` | `SplashScreen_Update` | confirmed | [subsystem-startup.md](subsystem-startup.md) |

---

## Phase 2 — Game Loop

| Address | Name | Confidence | Doc |
|---------|------|------------|-----|
| `006a1e10` | `GameLoop_Tick` | confirmed | [subsystem-startup.md](subsystem-startup.md) |
| `00755c70` | `Sound_Create` | suspected | todo |
| `00756e10` | `Sound_Update` | suspected | todo |

---

## Text Resources

| Address | Name | Confidence | Doc |
|---------|------|------------|-----|
| `00893910` | `TextRes_Open` | confirmed | [subsystem-startup.md](subsystem-startup.md) |
| `00893990` | `TextRes_SetLanguage` | confirmed | [subsystem-startup.md](subsystem-startup.md) |
| `00893bc0` | `TextRes_LoadMBtoUnicode` | confirmed | [subsystem-startup.md](subsystem-startup.md) |
| `00893c10` | `TextRes_LoadUnicodeToMB` | confirmed | [subsystem-startup.md](subsystem-startup.md) |
| `00893c70` | `TextRes_LoadStringTable` | confirmed | [subsystem-startup.md](subsystem-startup.md) |
| `00893cd0` | `TextRes_LoadFontTable` | confirmed | [subsystem-startup.md](subsystem-startup.md) |
| `00893fe0` | `TextRes_Finalize` | confirmed | [subsystem-startup.md](subsystem-startup.md) |

---

## App / Window

| Address | Name | Confidence | Doc |
|---------|------|------------|-----|
| `007d0e70` | `App_Init` (stores hInstance → `DAT_00c59e58`) | confirmed | [subsystem-startup.md](subsystem-startup.md) |
| `00870fe3` | `GetModuleFileName_wrapper` | suspected | todo |
| `007cbba0` | `App_SetWorkingDir` | suspected | todo |
| `00870d2b` | `Timer_Start` | likely | [subsystem-startup.md](subsystem-startup.md) |
| `0086fece` | `Object_Delete` | likely | [entry-winmain.md](entry-winmain.md) |

---

## Config System

| Address | Name | Confidence | Doc |
|---------|------|------------|-----|
| `004b63d0` | `Config_Init` | suspected | todo |
| `007ccce0` | `Config_ResolvePath` | confirmed | [entry-winmain.md](entry-winmain.md) |
| `0045b310` | `Config_Load` | suspected | todo |
| `007cce10` | `Config_Apply` | suspected | todo |
| `007cdad0` | `Engine_PostBind` | suspected | todo |
| `007cdb10` | `Engine_PostBind2` | suspected | todo |

---

## Engine / Subsystem Init

| Address | Name | Confidence | Doc |
|---------|------|------------|-----|
| `00768d20` | `Engine_StructInit` | suspected | todo |
| `00768e90` | `Engine_StructInit2` | suspected | todo |
| `00771380` | `Engine_GetHandle` | suspected | todo |
| `0076cb20` | `Engine_BindHandle` | suspected | todo |

---

## Renderer (cluster `0x0065XXXX` — thunks, not directly decompilable)

| Address | Name | Confidence | Doc |
|---------|------|------------|-----|
| `00651c00` | `Renderer_Init` (hWnd, fullscreen — creates D3D device, stores at DAT_00adf080) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `0056ab40` | `Renderer_SwitchToMode1` (called when GameMode!=3; forces mode 1 + reconfigures renderer) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `00651f30` | `Renderer_SetStepCount` (thunk) | suspected | todo |
| `00651770` | `Renderer_Setup` (thunk) | suspected | todo |
| `00652210` | `Renderer_SetMaxFPS(100)` (thunk) | suspected | todo |
| `00652240` | `Renderer_SetParam1` (thunk) | suspected | todo |
| `006522a0` | `Renderer_SetParam2` (thunk) | suspected | todo |
| `00652270` | `Renderer_SetParam3` (thunk) | suspected | todo |
| `00657550` | `Renderer_Step4` (thunk) | suspected | todo |
| `00652560` | `Renderer_Step5` (thunk) | suspected | todo |
| `006e0980` | `D3D_SetClipFOV` (1000.0f, 90.0f) | suspected | todo |

---

## Game Screen State Machine

| Address | Name | Confidence | Doc |
|---------|------|------------|-----|
| `006a0fb0` | `ScreenDispatch_Init` (statically writes full dispatch table bc30–bc84, sets initial screen 0) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `006a49e0` | `Screen_SwitchToGame` | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `006a3150` | `Game_InitGameMode` | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `00409f43` | `Screen_GameUpdate` (thunk → `Game_InitGameMode`) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `006a4fd0` | `GameLoop_Update` (slot 0: fixed 31ms steps, camera, render, screenshot) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `006a43a0` | `Screen_ParkRelease` (slot 1, park release modes 0-3) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `006a47b0` | `Screen_GameLoad` (slot 2, loading/transition) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `006a4cd0` | `Screen_Quit` (slot 3, full teardown + quit flag) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `006a4e40` | `Screen_DialogRedirect` (screen 0xd, redirect to screen 0xe) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `006a4e70` | `Screen_DialogExit` (screen 0xe, exits dialog → screen 10) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `006a4ee0` | `Screen_LoadComplete` (screen 0xf, load done → screen 10) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `006a5a70` | `Screen_ATMInit` (screen 0x13, one-shot: ATM_Init → screen 0x14) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `006a5a90` | `Screen_ATMLoop` (screen 0x14, game loop while ATM camera active) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `006a5ea0` | `Screen_ATMExit` (screen 0x15, ATM cleanup) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `006a11e0` | `Screen_Switch` (sets screen ID + dispatch ptr from bc30+id*4 table) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `006a5ef0` | `GameConfig_ResolveMode` (maps DAT_00a2ca84 bits → mode enum 0–3) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `0042a950` | `GameMode_SelectByIndex` (walks DAT_00a06580 list, activates mode by index 1–3) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `005bd890` | `ATM_Init` (ATM state init, camera reset, Screen_Switch(0x14)) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `005bdb90` | `ATM_Update` (per-frame ATM camera animation, states 0–7, returns 1 when done) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `005beee0` | `ATM_IsActive` (reads ATM object +0x2f flag) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `005be7e0` | `ATM_Cleanup` (clears ATM +0x2f flag, screen 0x15 handler) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `006a6c20` | `RSE_InitOpcodes` (one-shot, checksums opcode name table) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `006b1ea0` | `Math_InitSineTable` (one-shot, allocs 16KB fsin table) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `004c5e70` | `Game_ClearState` (zeros 1320+40960 bytes, frees ptrs) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `0042a340` | `GameMode_Get` (`__fastcall`, reads field +0x14 = current mode) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `0042a360` | `GameMode_Set` (walks linked list, selects mode at index, vtable call) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `0050bf40` | `Renderer_EnsureExists` (lazy-inits DAT_00c0449c if null) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `0044e550` | `Screen_Construct` | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `0044f2b0` | `Screen9_Ctor` (vtable `0093a7b8`, normal game) | likely | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `0044e690` | `Screen4_Ctor` (vtable `0093a730`, dialog mode) | likely | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `00428d70` | `GameScreens_Register` | confirmed | [subsystem-startup.md](subsystem-startup.md) |
| `00428a30` | `GameScreens_RegisterDynamic` (creates dialog ScreenList objects, NOT dispatch entries) | likely | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `006a2f70` | `Screen_Stub0` (screen 0 — initial state, returns 0) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `006a2f90` | `Screen_Stub1` (screen 1 — stub) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `006a2fb0` | `Screen_Stub2` (screen 2 — stub, transition_flag=1) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `006a2fd0` | `Screen_Stub3` (screen 3 — stub) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `006a3020` | `Screen_IntroMovieStart` (screen 5 — stop video, play bf.tgq → screen 6) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `006a3070` | `Screen_IntroMovieWait` (screen 6 — poll movie done → screen 7) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `006a30c0` | `Screen_ParkMovieStart` (screen 7 — play park-theme TGQ → screen 8) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `006a3100` | `Screen_ParkMovieWait` (screen 8 — poll movie done → screen 9) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `006a1780` | `Movie_PlayIntro` (bf.tgq / bfSim.tgq, locale-selected) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `006a1930` | `Movie_PlayParkTheme` (8-variant TGQ, selected by scenario flags &0x80000007) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `008508e3` | `Movie_StopCurrent` (vtable+0xc on DAT_00c5ce48 video object) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `00b8b91c` *(global)* | Current screen ID (9=game, 4=dialog, 0xb=online-err, 0xf=loading) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `00b8ac34` *(global)* | Current screen update fn pointer | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `00b8bc54` *(global)* | Dispatch table entry 0: game screen fn (`Screen_GameUpdate`) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `00b8bc64` *(global)* | Dispatch table entry 4: dialog screen fn | likely | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `00b8bc6c` *(global)* | Dispatch table entry 6: in-game loading fn | likely | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `00b8bc5c` *(global)* | Dispatch table entry 2: online error fn | likely | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `0093a720` | Screen base-class vtable | likely | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `0093a798` | Screen base constructor-phase vtable | likely | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `0093a7b8` | Screen9 vtable (normal game) | likely | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `0093a730` | Screen4 vtable (dialog mode) | likely | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `0093a684` | Screen grandparent vtable (used during construction) | likely | [subsystem-gamescreen.md](subsystem-gamescreen.md) |

---

## Simulation Ticks

| Address | Name | Confidence | Doc |
|---------|------|------------|-----|
| `006598b0` | `SFX_AnimationTick` | likely | [subsystem-simulation.md](subsystem-simulation.md) |
| `00696770` | `Peep_CollisionTick` | likely | [subsystem-simulation.md](subsystem-simulation.md) |
| `006a6cf0` | `Ride_SimulationTick` | likely | [subsystem-simulation.md](subsystem-simulation.md) |
| `006b25f0` | `PeepGroup_MovementTick` | likely | [subsystem-simulation.md](subsystem-simulation.md) |
| `00649450` | `Scene_EntityTick` | likely | [subsystem-simulation.md](subsystem-simulation.md) |

---

## Render Pipeline

| Address | Name | Confidence | Doc |
|---------|------|------------|-----|
| `00716ed0` | `Music_Update` (per-frame ambient music; playlist, random track, timed cue via thunk_FUN_00652860) | likely | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `00488230` | `Camera_PathFollow` (camera tracking along ride/path splines; sine table DAT_00a4390c) | likely | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `00475900` | `Entity_AnimationRenderTick` (walk entity list DAT_00a14c28, advance UV anim, call thunk_FUN_00481b30 per entity) | likely | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `004a0a70` | `CoasterEditor_EntityUpdate` (param=2: coaster editor entity sync; else walks entity table DAT_00a327a4) | likely | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `00467930` | `Camera_Update` (camera input + movement, 4 arrow keys, yaw, bounds, ATM/coaster-editor modes) | likely | [subsystem-gamescreen.md](subsystem-gamescreen.md) |

---

## ParkMap

| Address | Name | Confidence | Doc |
|---------|------|------------|-----|
| `00428440` | `ParkMap_Create` (alloc 0x1EAB90, init, PostInit → DAT_00aa1484) | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `00429ff0` | `ParkMap_Destroy` (sub-mode=2, walk entity list, free, reset subsystems) | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `006474c0` | `ParkMap_Init` (ctor: 4 sections, accessor globals, footer zero) | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `00647680` | `ParkMap_PostInit` (accessor ptrs, "World_Struture" debug name) | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `004a8a80` | `Tile_GetByCoord` (clamp col/row, compute tile ptr, call callbacks) | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `005d8520` | `Tile_Init` (zero 72B, ID=0x423F, type=1) | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `00638f60` | `PathNode_Init` (zero 40B, type=2) | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `005c1730` | `TileArray_SetupAccessors` (DAT_00a9b854/58/64) | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `005c1770` | `PathNodeArray_SetupAccessors` (DAT_00a9b85c/60/68) | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `0061ace0` | `SecC_EntryInit` (zero 10B) | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `00648070` | `ParkMap_LoadSAM` (opens Standard.sam, 13 subsystem blocks, footer status ushorts) | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `00607e90` | `GameTime_Init` (8-DWORD sub-obj, Jan 1 2000 default, balance=15000) | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `00630830` | `ParkMap_VtableInit` (multi-inheritance vtable + zero sentinel at +0x418) | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `004284e0` | `ParkMap_LoadSave` (save-game load path in ParkMap_Create) | suspected | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `005d7260` | `Tile_BoundsCheck` (col/row in [0,127]×[0,127]) | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `0067eca0` | `Tile_FlagsTest` (__thiscall; tile+0x0E & mask) | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `0067ed10` | `Tile_FlagsClear` (__thiscall; tile+0x0E &= ~mask) | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `0067fde0` | `Tile_OccupancyDecrement` (dec tile+0x20, cleanup on underflow) | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `005d9560` | `Tile_FindRideEntity` (__thiscall; walk chain at tile+0x28, find type-3 ride entity) | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `0067cb70` | `Tile_SetType` (set tile+0x08, inc tile+0x20 if same type) | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `0067e320` | `Tile_CanPlaceType` (__thiscall; placement validity for tile+0x8/0xE/0xF/0x10) | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `0066c390` | `Tile_PlacementCheck` (scan rect, count compatible tiles) | likely | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `0066c690` | `Tile_PlacementValidate` (full path/ride validation over tile rect) | likely | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `00666be0` | `Tile_GetRideCoord` (find adjacent ride tile, return entity ID + coord) | likely | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `0067f600` | `Tile_IsTypeTerrain9` (__fastcall; tile+0x8 == 9) | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `004a8430` | `Terrain_GetHeight` (world X/Z → bilinear height from corner grid; diagonal-split) | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `004a8120` | `Terrain_GetHeightEx` (as GetHeight + water flag + above-terrain param) | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `004a5e30` | `Terrain_UpdatePathFlags` (recalc path-connection bits full grid after tile change) | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `004a5680` | `Terrain_UpdateVertexColors` (per-vertex shading from corner shade bits) | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `004c9b60` | `Terrain_GetFootprintHeightRange` (min/max under ride footprint → avg height) | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `004c9ed0` | `Ride_SetWorldPosition` (col/row → world X/Z using terrain origin+scale) | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `004d7c50` | `Terrain_ResetDiagonalFlags` (restore diagonal bits from SAM original copy) | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `004a4dd0` | `Terrain_Load` (main: resolves base.md2, calls MD2_Load, caches scenario config + path-flags, computes normals, loads base.lnd) | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `004d6f20` | `MD2_Load` (reads base.md2 blob, magic `0x1cd15d46`, patches self-relative pointers; terrain sub-obj at model+0x6c) | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `004a52c0` | `Base_MapLoad` (opens `<level>\Terrain\Base.map` chunk "MAP "; writes per-tile byte flags — NOT heightmap) | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |

---

## Game Mode / Simulation (not yet decompiled)

| Address | Name | Confidence | Doc |
|---------|------|------------|-----|
| `0042a360` | `Game_SetMode` (arg 3 = park) | suspected | todo |
| `004b6e60` | `GameSystems_SetFlag` (sets `DAT_00a2d088=1`, trivial) | confirmed | todo |
| `004a0c40` | `Config_Save` (shutdown) | suspected | todo |
| `00423fb0` | `Memory_Teardown` | suspected | todo |
| `006a1ee0` | `GameSystems_Teardown` | suspected | todo |
| `00497790` | `World_Teardown` | suspected | todo |
| `00650c90` | `Renderer_Shutdown` | suspected | todo |
| `00777120` | `Display_Shutdown` | suspected | todo |
| `00448730` | `UI_Shutdown` | suspected | todo |

---

## Online Manager System (confirmed — was mislabeled "Sound")

> **Note:** `DAT_00bfe21c` / `0x0075XXXX` cluster is the Online/Network manager, NOT sound. Real sound uses QSOUND (`QSWaveMixGetDirectSoundBuffer`).

| Address | Name | Confidence | Doc |
|---------|------|------------|-----|
| `00755c70` | `OnlineManager_Create` | confirmed | todo |
| `00756e10` | `OnlineManager_Update` | suspected | todo |
| `00756a80` | `OnlineManager_Reset` | suspected | todo |
| `005f5970` | `Chat_Create` (0xf0c bytes, `DAT_00a9ea64`) | likely | todo |
| `005f66e0` | `Chat_Connect` | suspected | todo |
| `005f7640` | `Chat_Poll` | suspected | todo |
| `005f6ac0` | `Chat_Init_Done` | suspected | todo |
| `005f6de0` | `Chat_HasError` | suspected | todo |
| `005f6db0` | `Chat_OnTimeout` | suspected | todo |
| `0074b490` | `World_Create` (0x4740 bytes, `DAT_00bfc484`) | suspected | todo |
| `0074fbc0` | `World_IsReady` | suspected | todo |
| `0074fbe0` | `World_Load` | suspected | todo |

---

## Renderer (`006****` / `0089****` cluster)

| Address | Name | Confidence | Doc |
|---------|------|------------|-----|
| `00651c00` | `Renderer_Init` (D3D device creation, called from Game_PostInit) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `00652560` | `Renderer_FlushState` (per-frame D3D render state flush) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `0089ca00` | `D3D_CreateDevice` (allocs 0x34 device obj, vtable `PTR_FUN_00948c78`) | likely | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `00657640` | `Sound_Update` (per-frame; lazy-loads cat_ambient/rides/speech/music) | confirmed | [subsystem-sound.md](subsystem-sound.md) |
| `00651a80` | `Sound_LoadCategory` (resolves path, vtable+4 on DAT_00adf080) | confirmed | [subsystem-sound.md](subsystem-sound.md) |

Key renderer globals:

| Address | Type | Role |
|---------|------|------|
| `00adf07c` | int | Fullscreen/windowed mode flag |
| `00adf088` | int | Renderer initialized flag (1=ready) |
| `00adf080` | ptr | D3D device object (vtable `PTR_FUN_00948c78`, 0x34 bytes); also routes to QSOUND |
| `00ae0118` | arr | Renderer state table A (13 DWORDs) |
| `00ae0198` | arr | Renderer state table B (21 DWORDs) |
| `00ae01c0` | int | Pending render state change flag |
| `00ae01b8/b4/b0/bc` | float | Render parameters (fog, alpha, blend?) |
| `00ae01d8/d4/d0` | int | Render flags |
| `00a03b44` | int | Global quality/scale factor (used in scaled render params) |
| `00ae0130` | ptr | Ambient sound category handle |
| `00ae0134` | ptr | Rides sound category handle |
| `00ae0138` | ptr | Speech sound category handle |
| `00ae013c` | ptr | Music sound category handle |
| `00a10234` | int | Music enabled flag (1=music active) |

---

## Sound Asset Loading (`008a****` cluster)

Engine: QSOUND / QMIXER.DLL (dynamically loaded). See `subsystem-sound.md` for full detail.

| Address | Name | Confidence | Doc |
|---------|------|------------|-----|
| `008a6af0` | `SFX_LoadCategory` (opens SDT + SFX.map, calls SFX_LoadFull) | likely | [subsystem-sound.md](subsystem-sound.md) |
| `008a6c60` | `SFX_LoadFull` (BANK.map + SFX.map + sound data load) | likely | [subsystem-sound.md](subsystem-sound.md) |
| `008a6910` | `Bank_Load` (loads BANK resource) | suspected | [subsystem-sound.md](subsystem-sound.md) |
| `008a7b40` | `SFXMap_Process1` (first-pass SFX.map) | suspected | [subsystem-sound.md](subsystem-sound.md) |
| `008a7d80` | `SFXMap_Process2` (second-pass SFX.map) | suspected | [subsystem-sound.md](subsystem-sound.md) |
| `008a9450` | `Sound_LoadData` (loads sound data, 9 channel params) | suspected | [subsystem-sound.md](subsystem-sound.md) |
| `008a8450` | `Sound_Finalize` (finalizes SFX setup) | suspected | [subsystem-sound.md](subsystem-sound.md) |
| `008a8470` | `Sound_CheckLoaded` (checks if bank already loaded) | suspected | [subsystem-sound.md](subsystem-sound.md) |

---

## Key Global Variables

| Address | Type | Role |
|---------|------|------|
| `00a2c9f4` | DWORD | Loop state flags (bit0=running, bit1=quit, bit2=postinit, bit3=resolution) |
| `00a2ca3c` | HANDLE | hInstance |
| `00a2c564` | LPSTR | lpCmdLine |
| `00a2c1e4` | HWND | Main window handle |
| `00a2c918` | int | Screen width (pixels) |
| `00a2c8c8` | int | Screen height (pixels) |
| `00a2ba6c` | float | Screen width (float) |
| `00a2c594` | float | Screen height (float) |
| `00a03b14` | int | Language index (0–7) |
| `00a101e4` | int | Resolution enum (0–4) |
| `00a102b0` | int | Dialog mode flag |
| `00c0449c` | ptr | Renderer object (≤0x204 bytes) |
| `00bfe21c` | ptr | OnlineManager object (0x404 bytes) — News/Upload/Chat subsystems |
| `00a9ea64` | ptr | Chat object (0xf0c = 3852 bytes) |
| `00bfc484` | ptr | World/park object (0x4740 = 18240 bytes) |
| `00c65b80` | int | Network mode: 0/3=offline, 1=online(chat), 2=LAN |
| `00b8c028` | int | Post-init done flag |
| `00b8b91c` | int | Current screen ID (9=game, 4=dialog, 0xb=online-err, 0xf=loading) |
| `00b8ac34` | fn* | Current screen update function pointer |
| `00b8bc54` | fn* | Screen dispatch table base (indexed by offset, not screen ID) |
| `00b8f6a8` | byte | Screen transition flag (cleared on switch) |
| `00b8c040` | int | Load state enum: 3=goto screen0xc, 4=load mode→gameplay, 5=direct gameplay |
| `00b8ba64` | int | Target game mode (e.g., 3=park) |
| `00b8c030` | int | State-changed flag (cleared after processing in Screen_ParkRelease) |
| `00b8c004` | byte | "Check necessary" flag (triggers park slot table walk) |
| `00aa1484` | ptr | World/park data pointer (offset 0x1eab78 = game sub-mode, 4=coaster editor) |
| `00a434c0` | ptr | Unknown game object (freed in Screen_Quit via thunk_FUN_004d2480) |
| `00b8ec18` | int | Math_InitSineTable done flag |
| `00b8ebf4` | ptr | Sine table (16384 bytes = 4096 int entries) |
| `00b8c5b8` | int | RSE_InitOpcodes done flag |
| `00b8c5a8` | int | RSE opcode name checksum |
| `00a2d088` | int | GameSystems init flag (set to 1 by GameSystems_SetFlag) |
| `00b8b49c` | DWORD | Current tick time (thunk_FUN_0041bde0) |
| `00b8bb0c` | DWORD | Last processed simulation tick (+31ms per step) |
| `00b8ac38` | int | Simulation tick counter |
| `00b8c008` | int | 8-tick sub-counter (max 3) |
| `00b8c040` | int | Load state enum: 3=screen0xc, 4/5=load+gameplay |
| `00b8ba64` | int | Target game mode (3=park) |
| `00b8c000` | ptr | Active renderer display object handle |
| `00b8f6a4` | ptr | Active UI/dialog object pointer |
| `00a14550` | float | Camera position X (current) |
| `00a14554` | float | Camera position Y (current) |
| `00a14558` | float | Camera position Z (current) |
| `00a14678` | float | Camera target position X (lerp destination) |
| `00a1467c` | float | Camera target position Y |
| `00a14680` | float | Camera target position Z |
| `00a1465c` | DWORD | Camera mode flags (0x16 = coaster editor camera) |
| `00b8af84` | int | Screenshot mode flag |
| `00b8c03c` | int | Screenshot counter (Scr_%05ld.tga) |
| `00aa1484` | ptr | Park/world map data (offset 0x1eab78 = game sub-mode) |
| `00aa18b0` | arr | Entity table — stride 5 DWORDs (20B) per slot; slot[0]=entity obj ptr, [+2]=type byte (3=ride), [+0x16]=ushort field, [+0x44]=ushort coord/index |
| `00a434c0` | ptr | Unknown game object (freed in Screen_Quit) |
| `00b86d68` | DWORD | Frame delta (ms) |
| `00b86d6c` | DWORD | Last tick timestamp |
| `00b8bf84` | float | Current FPS |
| `00b8b980` | float | World coord X = 400.0 |
| `00b8b984` | float | World coord Y = 100.0 |
| `00b8b988` | float | World coord Z = 200.0 |
| `00beac88` | int | Splash screen state (0–3) |
| `00c59e58` | HANDLE | hInstance copy (App_Init) |
| `00c64e2c` | DWORD | Network-mode cache flags |

---

## Next Priority Queue

1. **`Game_InitGameMode` callees** — `thunk_FUN_004c5e70`, `thunk_FUN_00429310`, `thunk_FUN_006a6c20`, `thunk_FUN_006b1ea0` — game world / park sim inits
2. **`GameSystems_Init`** (`004b6e60`) — what game systems are created?
3. **`Config_Init`** (`004b63d0`) — understand .tcf/.sam config loading chain
4. **QSOUND / Real sound system** — search xrefs to `QSWaveMixGetDirectSoundBuffer` string to locate sound init
5. **`Game_SetMode(3)`** (`0042a360`) — what does mode 3 (park?) do?
6. **Screen dispatch table entries 1–6** (`LAB_00401514`, `LAB_004042d2`, `LAB_0040cdab`, `LAB_0040ca18`, `LAB_00405c63`, `LAB_00404453`) — identify remaining screen modes
