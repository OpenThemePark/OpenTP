---
title: Decompilation Registry
summary: Master function registry for Game.exe reverse engineering. Address, recovered name, subsystem, confidence, and status.
kind: reference
status: active
audience: both
last_verified: 2026-04-25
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

**Reimplementation contracts:** [reviewed function cards](../projects/function-status.md) · [address → working symbol](../projects/native-symbols.json). The 50 reviewed entries are synchronized with OpenTP.gpr (48 renames, 2 existing names, 50 function comments). The current pinned inventory and the historical registry below use different scopes.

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
| `004468e0` | `Language_LoadAllTables` | confirmed | [subsystem-startup.md](subsystem-startup.md) |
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
| `00755c70` | `OnlineManager_Initialize` (**not sound** — resets online manager sub-objects; strings: "ONLINE_NEWS__Releasing", "ONLINE_FTPDOWNLOAD__Reseting"; allocates `News`, `Upload`, FTP download handler) | confirmed | — |
| `00756e10` | `OnlineManager_UploadTick` (**not sound** — per-frame upload/download state machine; handles `Upload::GetCurrentMessage`, FTP download completion callbacks) | confirmed | — |

---

## Text Resources

| Address | Name | Confidence | Doc |
|---------|------|------------|-----|
| `00893910` | `TextRes_Open` | confirmed | [subsystem-startup.md](subsystem-startup.md) |
| `00893990` | `TextRes_SetLanguage` | confirmed | [subsystem-startup.md](subsystem-startup.md) |
| `00893bc0` | `TextRes_LoadMBtoUnicode` | confirmed | [subsystem-startup.md](subsystem-startup.md) |
| `00893c10` | `TextRes_LoadUnicodeToMB` | confirmed | [subsystem-startup.md](subsystem-startup.md) |
| `00893c70` | `Language_BindTable` (was `TextRes_LoadStringTable`) | confirmed | [subsystem-startup.md](subsystem-startup.md) |
| `00893cd0` | `TextRes_LoadFontTable` | confirmed | [subsystem-startup.md](subsystem-startup.md) |
| `00893fe0` | `TextRes_Finalize` | confirmed | [subsystem-startup.md](subsystem-startup.md) |
| `00500f60` | `UIText_GetString` (`(uint index, char unicode_flag) -> wchar_t*`; ECX=`[DAT_00a0d5fc]` UITEXT table; calls `StringTable_GetEntry`; converts MB→Unicode via `[DAT_00a0d5e4]`; primary static buf at `DAT_00a4e56c`) | confirmed | [subsystem-research.md](subsystem-research.md) |
| `008935a0` | `StringTable_GetEntry` (`__thiscall (ccStringTable*, uint index) -> char*`; bounds-check vs `this+0x8`; array at `*(this+0xC)`; entry format: `byte[0]=0x01` marker, `byte[1]=length`, then string data) | confirmed | [subsystem-research.md](subsystem-research.md) |
| `00894590` | `StringTable_ConvertMBtoUnicode` (`__thiscall`; MB→Unicode conversion using converter object) | confirmed | [subsystem-research.md](subsystem-research.md) |

---

## App / Window

| Address | Name | Confidence | Doc |
|---------|------|------------|-----|
| `007d0e70` | `App_Init` (stores hInstance → `DAT_00c59e58`) | confirmed | [subsystem-startup.md](subsystem-startup.md) |
| `00870fe3` | `GetModuleFileName_wrapper` | suspected | todo |
| `007cbba0` | `App_SetWorkingDir` | suspected | todo |
| `00870d2b` | `_srand` (MSVC CRT state seed; called by `Game_PostInit` with `GetTickCount`) | confirmed | [subsystem-startup.md](subsystem-startup.md) |
| `00870d38` | `_rand` (MSVC CRT recurrence `state*0x343fd+0x269ec3`, returns bits 16–30) | confirmed | [subsystem-peep.md](subsystem-peep.md) |
| `0086fece` | `Object_Delete` | likely | [entry-winmain.md](entry-winmain.md) |

---

## Config System

| Address | Name | Confidence | Doc |
|---------|------|------------|-----|
| `004b63d0` | `Config_Init` | suspected | todo |
| `007ccce0` | `Config_ResolvePath` | confirmed | [entry-winmain.md](entry-winmain.md) |
| `0045b310` | `Config_LoadGraphicsBlock` (defaults + file open + `Options_LoadGraphicsSettings`) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `0045b1d0` | `Config_SaveGraphicsBlock` (file open + `Options_LoadGraphicsSettings` in save mode) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `00459520` | `Config_InitDefaults` (seed graphics/gameplay defaults, copy baseline block, honor safemode) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `004596e0` | `Config_ClassifyPendingChanges` (compare current vs baseline, raise apply/restart severity) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `004597c0` | `Config_ApplyGraphicsSettings` (evaluate pending changes, rebind renderer/device paths, persist graphics block) | likely | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `00459d80` | `Config_ProbeGraphicsDeviceChange` (probe selected device/mode and upgrade apply severity) | likely | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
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
| `00651c00` | `Sound_InitDevice` (calls 0089ca00 with output 00adf080; other duties unverified) | partial | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `0056ab40` | `Renderer_SwitchToMode1` (called when GameMode!=3; forces mode 1 + reconfigures renderer) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `00651f30` | `Renderer_SetStepCount` (thunk) | suspected | todo |
| `00651770` | `Renderer_Setup` (thunk) | suspected | todo |
| `00652210` | `Renderer_SetMaxFPS(100)` (thunk) | suspected | todo |
| `00652240` | `Renderer_SetParam1` (thunk) | suspected | todo |
| `006522a0` | `Renderer_SetParam2` (thunk) | suspected | todo |
| `00652270` | `Renderer_SetParam3` (thunk) | suspected | todo |
| `00657550` | `Sound_CategoryInit` | confirmed | `006a158e` calls audio setup; six cat_* literals at `009d5ab8..009d5af4` |
| `00652560` | `Sound_SubmitMixerCommands` | partial | Non-thunk; guarded by 00adf07c and 00adf088 |
| `006e0980` | `D3D_SetClipFOV` (1000.0f, 90.0f) | suspected | todo |

---

## Game Screen State Machine

| Address | Name | Confidence | Doc |
|---------|------|------------|-----|
| `006a0fb0` | `ScreenDispatch_Init` (statically writes full dispatch table bc30–bc84, sets initial screen 0) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `006a49e0` | `Screen_SwitchToGame` | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `006a3150` | `Game_InitGameMode` | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `006a6110` | `Scape_Load` (`scape.omp` sounds and particles) | confirmed | [subsystem-sound.md](subsystem-sound.md) |
| `00652a90` | `Sound_PlayAtPosSized` (positioned request with a seventh argument) | confirmed | [subsystem-sound.md](subsystem-sound.md) |
| `006530e0` | `Sound_SetArea` (X/Z rectangle of a voice) | confirmed | [subsystem-sound.md](subsystem-sound.md) |
| `008a5c00` | `MusicVoice_NextGroup` (range of the current group that holds parameter 4) | confirmed | [subsystem-music.md](subsystem-music.md) |
| `008a3cd0` | `MusicVoice_NextTrack` (weighted draw, no immediate repeat) | confirmed | [subsystem-music.md](subsystem-music.md) |
| `00657050` | `Music_SetLevel` | confirmed | [subsystem-music.md](subsystem-music.md) |
| `005b05a0` | `ParkStatistics_MusicLevel` (visitors on foot / 2) | confirmed | [subsystem-music.md](subsystem-music.md) |
| `0089d1d0` | `Sound_StoreVoiceArea` (stores rectangle, flag `0x1000`) | confirmed | [subsystem-sound.md](subsystem-sound.md) |
| `00409f43` | `Screen_GameUpdate` (thunk → `Game_InitGameMode`) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `006a4fd0` | `GameLoop_Update` (slot 0: fixed 31ms steps, camera, render, screenshot) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `004df810` | `GameLoop_UpdateDeltaTime` (compute frame delta: `(cur−prev_tick) × scale → DAT_00a485f0; also writes DAT_00a485e8`) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `006f2a00` | `ATM_FocusTick` (per-frame ATM input focus: GetFocus vs window handle; incr DAT_00be1880; vtable call if focused) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `006b0d50` | `Music_SelectFromRide` (iter ride list; call thunk_FUN_006534c0 with ride theme or default DAT_00a02888) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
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
| `0044f2b0` | `Screen9_Ctor` (allocates/initializes 0x40-byte gameplay screen object, helper at slot 0x0b, vtable `0093a7b8`) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `0044e690` | `Screen4_Ctor` (allocates/initializes 0x40-byte dialog screen object, helper at slot 0x0b, vtable `0093a730`) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `00428d70` | `GameScreens_Register` | confirmed | [subsystem-startup.md](subsystem-startup.md) |
| `00428a30` | `GameScreens_RegisterDynamic` (walks mode list, allocates 0x40-byte screen/dialog objects via `Screen4_Ctor`, wires them into dynamic registries) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `00508d40` | `UI_PrimitivePreloadFromHere2000` (walks `data\\ui\\here2000.txt`, loads generic/slider/delete primitive assets, returns failure count) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `0045a130` | `Options_LoadGameplaySettings` (serialize gameplay/UI settings: AdvisorOn, TutorialOn, TooltipsOn, ConfirmDeleteOn, RMBScrollOn, AnimateMenus, GameSpeed, zoom, FPS clip, MusicEnabled, volumes) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `0045aa10` | `Options_LoadGraphicsSettings` (serialize graphics/audio settings: resolution, VideoCard, MovieVolume, SoundQuality) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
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
| `00696770` | `Peep_CollisionTick` | confirmed | [subsystem-peep.md](subsystem-peep.md) |
| `006a6cf0` | `Ride_SimulationTick` | confirmed | [subsystem-ride.md](subsystem-ride.md) |
| `006b25f0` | `PeepGroup_MovementTick` | confirmed | [subsystem-peep.md](subsystem-peep.md) |
| `00649450` | `Person_SimulationTick` | confirmed | [subsystem-peep.md](subsystem-peep.md) |
| `00607e90` | `GameTime_Construct` (ParkMap+0x428; 1 Jan 2000 funny-time origin; last month/day/year = 0/-1/0; scale = 15000) | confirmed | [subsystem-economy-advisor.md](subsystem-economy-advisor.md) |
| `00607f70` | `GameTime_SaveLoad` (six fields persisted individually through ParkMap wrapper `005d6500` at +0x428) | confirmed | [subsystem-economy-advisor.md](subsystem-economy-advisor.md) |
| `006083d0` | `GameTime_UpdateCalendar` (ordered day `0x0b`, month `0x0c`, year `0x0d` transitions) | confirmed | [subsystem-economy-advisor.md](subsystem-economy-advisor.md) |
| `005d65e0` | `UpdateSubobjectsEveryHundredTicks` (end of each turn: visitor arrival, staff pool, calendar; awards every 100 turns) | confirmed | [subsystem-economy-advisor.md](subsystem-economy-advisor.md) |
| `0054b410` | HUD date label (widget `0x78`, `UITEXT` 956, `MONTHS.str`, two-digit year) | confirmed | [subsystem-economy-advisor.md](subsystem-economy-advisor.md) |
| `0042a170` | `Game_BeginPause` (freezes scaled and raw clocks) | confirmed | [subsystem-economy-advisor.md](subsystem-economy-advisor.md) |
| `004e3a70` | `ParkScriptVM_SchedulerTick` (even ticks; execute eligible script records or free eligible state-4 slots) | confirmed | — |
| `004ddae0` | `Anim_InterpolateTrack` (per-track keyframe interpolation: lerps vertex XYZ between frames at `*(*(param5+0x28)+8)`, SOA output at `param4[0x18]` in 0x30-byte groups of 4; updates AABB at param4[0x1e–0x23]; track flags 0x8=sound, 0x200/0x400=texswap, 0x10000=bone/morph, 0x4000=additive blend) | confirmed | — |
| `004e1fa0` | `Anim_InterpolateBones` (per-bone keyframe lerp; bone timestamps at puVar6[3]; data at puVar6[4] stride 8; SOA output at entity+0x3c+0x68, stride 0x20 per 4-bone group; param3=0 overwrite/1 additive) | confirmed | — |
| `004db400` | `Anim_WriteTransform` (write 3 float-triple direction vectors into stride-4 SOA bone transform: dst[0..2]/[4..6]/[8..10]) | confirmed | — |
| `004dae20` | `Anim_NormalizeTransform` (normalize 3 column vectors of stride-4 SOA bone transform to prescribed lengths) | confirmed | — |
| `004dceb0` | `Math_Transform3x3_SOA` (3×3 col-major matrix × 3 stride-4 SOA vectors in-place; param1=float[9] matrix, param2=float[12] SOA block) | confirmed | — |
| `00715cf0` | `Music_SyncSceneryAnim` (sync scenery anims to music cue: 0x31–0x38 ride-type via tables DAT_009dd1e4/009dd2a4; 0/2=stop 0x13/14; 3–7/9/10/0xb/0xd/0x18=play 0x13/14; 0xe=play 0x15; -1=walk DAT_00bef1d0 table) | confirmed | — |
| `004653a0` | `Entity_AnimStop` (clear bit 0x10 on anim section: looks up section in DAT_00a13ab4[param2×0xb0] entity's WAD model; param1=section ID, param2=entity index) | confirmed | — |
| `00465440` | `Entity_AnimPlay` (set bit 0x10 on anim section: same lookup as Entity_AnimStop; param1=section ID, param2=entity index) | confirmed | — |

---

## Render Pipeline

| Address | Name | Confidence | Doc |
|---------|------|------------|-----|
| `00716ed0` | `AdvisorMusic_Update` (cursor 00bef184 indexes 00bef134) | confirmed | [subsystem-sound.md](subsystem-sound.md) |
| `00716e30` | `Music_AnimSyncTick` (checks animation entity at DAT_00bef07c via Entity_AnimSlotQuery; on slot state=0xc calls Music_TrackAdvance + clears DAT_00bef094/98; always calls thunk_FUN_007baac0 QSOUND update) | confirmed | — |
| `00715ed0` | `Music_TrackAdvance` (QSOUND dispatch on DAT_00bef068 mode flags 0x3e0000: 0x20000=stop, 0x40000=fade-in, 0x80000=hard-cut, 0x100000=fade-out, 0x200000=silence; clears/sets 0x10 on ride material; walks DAT_00bef0a8 material table) | confirmed | — |
| `0050aa30` | `UI_CursorUpdate` (drain keyboard/mouse events, dispatch UI, render software cursor) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `0064e380` | `Ride_PosInterp` (per-frame ride visual position interpolation between physics ticks; type-3 entity handler at `entity+0x30`) | likely | — |
| `006b50f0` | `FlyingRide_PeepGroupInterp` (per-frame flying-ride peep group lerp; frac=(cur−last_2tick)×scale) | confirmed | [subsystem-flyingride.md](subsystem-flyingride.md) |
| `0064e270` | `Entity_PosInterp` (per-frame peep/staff visual interpolation; dispatch by entity type: 1/4–8/0x12/0x14 → peep interp, 3 → ride-rider interp) | likely | — |
| `004df880` | `Entity_AnimIsComplete` (poll per-entity animation slots at `entity+0x10`; returns true when all slot states==0xc) | confirmed | — |
| `004e09a0` | `Entity_AnimSlotQuery` (read animation slot record at `entity+0x10 + slot×0x38`; returns state flags, writes slot[1]/slot[2] to out-ptrs) | confirmed | — |
| `005082d0` | `UI_LoadPrimitiveBundle` (loads generic UI primitive asset set: `!frame`, `!window`, `!tooltip`, lists, optionbox, etc.; builds 0x88-byte runtime object) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `00508a70` | `UI_LoadToolbarDeletePrimitives` (loads/registers delete / bomb-delete toolbar primitive set plus small-shadow widget path) | likely | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `00508860` | `UI_CreateSliderWidget` (loads `!slider`, builds 0x88-byte slider runtime object) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `00503090` | `UI_CreateCButtonWidget` (allocates 0x1a8 widget, resolves `!cbut`, applies themed button visual, stores callback at `+0x90`) | likely | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `00501e70` | `UI_CreateLoLightPanel` (allocates 0x1bc widget, sets text/content fields, resolves `lolight` primitive) | likely | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `00518ed0` | `UI_CreateRandomLoLightRoot` (allocates base 0x144 widget, attaches `lolight`, stores owner/context slot) | likely | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `0053ee30` | `UI_ShowLocalizedModalDialog` (destroy previous modal, size/center content, create 0x1a8 dialog skin, present localized popup content) | likely | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `0050afc0` | `UI_ShowPromptDialogA` (localized modal prompt wrapper using string IDs `0x399/0x39a`) | likely | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `0050b330` | `UI_ShowPromptDialogB` (localized modal prompt wrapper using string ID `0x39b`) | likely | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `0050b520` | `UI_CreateCenteredDialogShell` (measure content block, center dialog, apply themed shell/title resources) | likely | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `00550bd0` | `UI_ToggleOverlayWidget` (toggle transient overlay widget `DAT_00a60118`) | likely | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `00550cc0` | `UI_IsOverlayWidgetVisible` (returns `DAT_00a6015c`) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `0055e4d0` | `Options_TabsHandleSelection` (switch active tab content root for IDs `0x17363/64/65`) | likely | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `0055e890` | `Options_PageAUpdateDiscreteControls` (update page-A slider/discrete labels for IDs `0x1733b/3f`) | likely | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `0055ea10` | `Options_PageBUpdateSliders` (update four percentage-style sliders for IDs `0x17328..2b`) | likely | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `0055ed00` | `OptionsDialog_HandleEvent` (top-level options dialog callback; control `0x17367` applies graphics settings) | likely | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `0055ef70` | `Options_PageAHandleEvent` (page-A event handler for radio/slider-backed display controls) | likely | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `0055f0e0` | `Options_PageCHandleEvent` (gameplay-page event handler; checkbox/radio controls plus bounded `10..400` slider) | likely | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `0055f2c0` | `Options_PageABuild` (build page-A controls around IDs `0x1732d..1742`) | likely | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `0055fdd0` | `Options_PageBBuild` (build page-B audio/volume-style controls around IDs `0x1731c..2b`) | likely | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `00560720` | `Options_PageCBuild` (build gameplay-page controls around IDs `0x17344..61`) | likely | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `005615b0` | `OptionsDialog_Build` (create tab host, build three option pages, wire tab buttons `0x17363/64/65`) | likely | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `004f7f60` | `UI_RunBootstrapCluster` (thin wrapper: `0050a210` + reset of `DAT_00a595f8/5fc/600`) | likely | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `004f8d80` | `UI_ShowPromptDialogA_Wrapper` (thin wrapper around `0050afc0`) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `004f8db0` | `UI_ShowPromptDialogB_Wrapper` (thin wrapper around `0050b330`) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `0050f5a0` | `UI_ResetTransientGlobals` (zero `DAT_00a595f8/5fc/600`) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `00517400` | `UI_SetupTooltipWidget` (sizes/positions tooltip, resolves `!tooltip`, installs runtime callback state) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `0084fbdf` | `UIInput_Init` (create 0x144-byte root UI element, event queues, ShowCursor(0)) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `0084be91` | `UIWidget_CreateChild` (generic widget factory / child-linker; creates typed widget objects 1..0xd and appends to parent child list) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `00849c8d` | `UIWidget_BaseCtor` (constructs base 0x144 UI element; sets bounds, links, flags, and posts event `0x15`) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `0084b186` | `UIWidget_SetPrimaryVisual` (attach primitive visual at widget `+0x98`) | likely | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `0084b2de` | `UIWidget_SetSecondaryVisual` (attach primitive visual at widget `+0x9c`) | likely | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `00858808` | `UIWidget_SetLoLightVisual` (attach `lolight`-style visual object at widget `+0x16c`) | likely | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `006beae0` | `DisplayManager_EnsureInit` (allocates `DAT_00b8f6a4` 0x790-byte DirectDraw/display manager and calls DirectDraw init) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `006bee10` | `DisplayManager_InitDirectDraw` (enumerates DirectDraw devices, creates primary/backbuffer/clipper surfaces, fullscreen/windowed setup) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `006bfcc0` | `DisplayManager_ReleaseSurfaces` (releases DirectDraw interfaces/surfaces owned by `DAT_00b8f6a4`) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `006bec10` | `DisplayManager_Shutdown` (releases and frees `DAT_00b8f6a4`) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `006c9920` | `DisplayManager_PushError` (appends `(severity, code)` entries into display-manager error list at `+0x200`) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `006adbd0` | `Ride_RenderSprites` (queue ride car sprites for render, per-frame) | confirmed | [subsystem-ride.md](subsystem-ride.md) |
| `00488230` | `Camera_PathFollow` (per-frame X/Z tile-space constraint + ride-follow node advance; sine-table yaw rotation) | confirmed | [subsystem-camera.md](subsystem-camera.md) |
| `00488f80` | `Camera_ComputeAudioDelta` (audio timing delta for ride proximity) | likely | [subsystem-camera.md](subsystem-camera.md) |
| `004890b0` | `Camera_FinalizeRideMount` (post-mount finalization: sound, entity links) | likely | [subsystem-camera.md](subsystem-camera.md) |
| `004894f0` | `Camera_PathNode_ClearHighlight` (clears 0x1000000 on path segment nodes) | confirmed | [subsystem-camera.md](subsystem-camera.md) |
| `00489560` | `Camera_PathNode_SetHighlight` (sets 0x1000000 on segment, marks camera dirty) | confirmed | [subsystem-camera.md](subsystem-camera.md) |
| `004732d0` | `PathNode_FindAtTile` (finds path node at tile col/row via entity slot list) | confirmed | [subsystem-camera.md](subsystem-camera.md) |
| `00473c20` | `Entity_SetDirtyFlag` (sets bit 0x1/0x1000 on entity flags word) | confirmed | [subsystem-camera.md](subsystem-camera.md) |
| `00473d60` | `Camera_TryMoveTo` (validates camera movement to tile; range + capacity check) | likely | [subsystem-camera.md](subsystem-camera.md) |
| `004857d0` | `Camera_FindRideEntityForType` (finds ride entity matching scene object type) | confirmed | [subsystem-camera.md](subsystem-camera.md) |
| `00487c60` | `Camera_MoveToTile` (moves camera to new tile, unlinks/relinks path node) | likely | [subsystem-camera.md](subsystem-camera.md) |
| `0048d2f0` | `Camera_CalcSoundDist` (weighted euclidean+angular sound distance camera↔ride) | confirmed | [subsystem-camera.md](subsystem-camera.md) |
| `004da4b0` | `Math_Atan2_XZ` (fpatan of X/Z components) | confirmed | [subsystem-camera.md](subsystem-camera.md) |
| `006748d0` | `Audio_AddTime` (DAT_00b1a2e4 += param; global audio time accumulator) | confirmed | [subsystem-camera.md](subsystem-camera.md) |
| `00485d00` | `CamMode1_RideFollow_Init` (initialises mode-1 Z-constrain targets/ranges/scale) | confirmed | [subsystem-camera.md](subsystem-camera.md) |
| `00486280` | `CamMode2_ConstrainX_Init` (initialises mode-2 X-constrain) | confirmed | [subsystem-camera.md](subsystem-camera.md) |
| `00486480` | `CamMode4_ConstrainXZ_Init` (initialises mode-4 XZ-constrain or heading-follow) | confirmed | [subsystem-camera.md](subsystem-camera.md) |
| `00489940` | `Camera_SetConstrainMode` (dispatcher: flags&0x3f → mode Init fn, clears dirty bits) | confirmed | [subsystem-camera.md](subsystem-camera.md) |
| `0048ab40` | `Camera_SetMode` (top-level mode setter: bitmask → mode word + SetConstrainMode) | confirmed | [subsystem-camera.md](subsystem-camera.md) |
| `0048c0a0` | `Camera_RSE_ModeHandler` (RSE script camera event handler, resolves ride entity) | confirmed | [subsystem-camera.md](subsystem-camera.md) |
| `0048c640` | `Camera_StartRideFollow` (begins ride-follow: DAT_00a256a8, flags 0x100, highlight chain) | confirmed | [subsystem-camera.md](subsystem-camera.md) |
| `004748c0` | `Camera_UpdateViewBounds` (recomputes camera tile view min/max bounds) | confirmed | [subsystem-camera.md](subsystem-camera.md) |
| `00475900` | `Entity_AnimationRenderTick` (walk entity list DAT_00a14c28, advance UV anim, call thunk_FUN_00481b30 per entity) | likely | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `004a0a70` | `CoasterEditor_EntityUpdate` (param=2: coaster editor entity sync; else walks entity table DAT_00a327a4) | likely | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `00467930` | `Camera_Update` (camera input + movement, 4 arrow keys, yaw, bounds, ATM/coaster-editor modes) | likely | [subsystem-gamescreen.md](subsystem-gamescreen.md) |

---

## Peep & Ride Simulation

| Address | Name | Confidence | Doc |
|---------|------|------------|-----|
| `00696770` | `Peep_CollisionTick` (31ms: O(n²) peep vs peep collision; path-follow; floor bounce) | confirmed | [subsystem-peep.md](subsystem-peep.md) |
| `006b25f0` | `PeepGroup_MovementTick` (every-2-tick: 9-state AI for 100 groups × 20 peeps) | confirmed | [subsystem-peep.md](subsystem-peep.md) |
| `006a6cf0` | `Ride_SimulationTick` (31ms: advance cars on spline, sound, slave-sync, effects) | confirmed | [subsystem-ride.md](subsystem-ride.md) |
| `006adbd0` | `Ride_RenderSprites` (per-frame: queue car sprites from seat array) | confirmed | [subsystem-ride.md](subsystem-ride.md) |
| `006adf70` | `Ride_UpdateTriggers` (per-frame: trigger/waypoint segment state machine; types 1/2/4, states 0–4) | confirmed | [subsystem-ride.md](subsystem-ride.md) |
| `004c3710` | `PlacedObject_Create` (height from footprint, base deformation, tile rewrite) | probable | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `004cf450` | `PlacedObject_CollectBaseRim` (footprint boundary edges, recorded base vertices) | probable | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `004ce470` | `PlacedObject_ConformToTerrain` (applies the recorded vertices at placement) | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `004ce600` | `Mesh_ConformToTerrain` (collect or apply, recursive over child meshes) | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `004a8d60` | `Hoarding_BuildPanels` (10 x 10 status panels round a footprint) | confirmed | [subsystem-ride.md](subsystem-ride.md) |
| `004aa490` | `Hoarding_FollowTerrain` | likely | [subsystem-ride.md](subsystem-ride.md) |
| `004aa740` | `Hoarding_Animate` (staggered rise, alternate heights) | confirmed | [subsystem-ride.md](subsystem-ride.md) |
| `004aae10` | `Hoarding_Tick` (progress by elapsed seconds) | confirmed | [subsystem-ride.md](subsystem-ride.md) |
| `004aa970` | `Hoarding_Show` (picture 1/2/4/8 and raise) | confirmed | [subsystem-ride.md](subsystem-ride.md) |
| `004aac90` | `Hoarding_Lower` | probable | [subsystem-ride.md](subsystem-ride.md) |
| `005e5160` | `Ride_SetState` (closed, condemned; sets `VAR_RIDECLOSED`) | probable | [subsystem-ride.md](subsystem-ride.md) |
| `005e5960` | `Ride_OnBreakdown` (broken down or condemned) | probable | [subsystem-ride.md](subsystem-ride.md) |
| `0065cd80` | `Queue_LoadModels` (queue.wad piece table `009d6048`) | probable | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `0065cea0` | `Queue_PlacePiece` (piece index, rotation, `PlacedObject_Create` flags `0x33a`) | probable | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `0067ee90` | `PathTile_SelectPiece` (neighbour mask to piece and angle; queue and path tables) | probable | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `005e4ae0` | `Ride_FlashUnconnectedQueue` (square face past the queue end) | probable | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `005e0940` | `Ride_IsQueueConnected` | partial | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `00687970` | `DynamicFace_AddSquare` (kind 1 blinks) | probable | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `00499720` | `ModelInstance_InitNodeFlags` (per-node table bits to mesh instance flags) | probable | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `004c9ed0` | `Ride_SetWorldPosition` (tile col/row → world X/Z via terrain origin) | confirmed | [subsystem-ride.md](subsystem-ride.md) |
| `006af510` | `Ride_DeactivateById` (find by ID, play departure sound, Ride_Remove; removes slaves) | confirmed | [subsystem-ride.md](subsystem-ride.md) |
| `006ae8b0` | `Ride_Remove` (doubly-linked list removal; frees 9 heap ptrs + effect list + sound handles) | confirmed | [subsystem-ride.md](subsystem-ride.md) |
| `006b0740` | `Ride_FindById` (walk DAT_00b8c5c8 list, match [0x02]==id) | confirmed | [subsystem-ride.md](subsystem-ride.md) |
| `00697170` | `FUN_00697170` (peep path-follow state machine, anim frame advance) | likely | [subsystem-peep.md](subsystem-peep.md) |
| `00699c60` | `FUN_00699c60` (peep floor/wall collision + velocity reflection) | likely | [subsystem-peep.md](subsystem-peep.md) |
| `00693270` | `FUN_00693270` (peep AI init: sine table + GlobalAlloc collision buffers) | likely | [subsystem-peep.md](subsystem-peep.md) |
| `0061ace0` | `MapEffect_EntryInit` (Section C init: zero 5-short MapEffect entry) | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `0061ad00` | `MapEffect_Compare` (compare two MapEffect entries) | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `0061ad30` | `MapEffect_SaveLoad` (serialise/deserialise one MapEffect entry) | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `004cac10` | `RideSign_Render` (GDI text → sign1.tga/sign2.tga texture slots; GetDC + thunk_FUN_007b9b00; .sgn cache lookup; sets 0x8000 on material flags) | confirmed | [subsystem-sign.md](subsystem-sign.md) |
| `004cb5c0` | `RideSign_BuildFontPath` (build `<exedir>Data\Fonts` path; separator-aware) | confirmed | [subsystem-sign.md](subsystem-sign.md) |
| `004cb640` | `RideSign_LoadBySlot` (load sign for ride at index in DAT_00a327a4; guards on DAT_00a101e0) | confirmed | [subsystem-sign.md](subsystem-sign.md) |
| `004cb760` | `RideSign_LoadBySlotNamed` (like RideSign_LoadBySlot but accepts explicit name line 1/2 params) | confirmed | [subsystem-sign.md](subsystem-sign.md) |
| `004cb870` | `RideSign_LoadAll` (walk entity list at ParkMap+0x1eab88; load sign for each ride entity missing 0x8000000) | confirmed | [subsystem-sign.md](subsystem-sign.md) |

---

## Park end

| Address | Name | Confidence | Doc |
|---------|------|------------|-----|
| `00649e60` | `Park_Lose` (park mode 4, game over screen, ride breakdowns, gates close) | confirmed | [park-end.md](park-end.md) |
| `0064a0b0` | `Park_Win` (instantiates the `End` catalog object, win screen) | confirmed | [park-end.md](park-end.md) |
| `0064a1f0` | `Park_RemoveEndObject` | confirmed | [park-end.md](park-end.md) |
| `0064f640` | `Park_SetEntranceGateCommand` | confirmed | [park-end.md](park-end.md) |
| `005c47d0` | `Objectives_CheckWorldWon` (popup type 7 when the counter reaches 0) | confirmed | [park-end.md](park-end.md) |
| `00526960` | popup dismissal dispatch (`0x5d` win, `0x5e` bankrupt, `0x5f` dismissed) | confirmed | [park-end.md](park-end.md) |
| `00527420` | popup dismissal dispatch (same message types) | confirmed | [park-end.md](park-end.md) |
| `0050ace0` | `GameOverScreen_Dismiss` | confirmed | [park-end.md](park-end.md) |
| `0050ae00` | `WinScreen_Dismiss` | confirmed | [park-end.md](park-end.md) |
| `006a832a` | `RSE_TRIGANIMSPEED` | confirmed | [park-end.md](park-end.md) |

---

## Finance

| Address | Name | Confidence | Doc |
|---------|------|------------|-----|
| `005bfd50` | finance object save/load (`mBalance`, `mBatchBalance`, `mWithdrawalsEnabled`, `mAdmissionFee`, red-entry turn, yearly profit, 8×0x20-byte loans) | confirmed | [subsystem-economy-advisor.md](subsystem-economy-advisor.md) |
| `005c08e0` | `Finance_ReceiveMessage` (`0xc` closes accounting period, `0xd` resets yearly profit, `0x13` handles lifecycle/reset state) | confirmed | [subsystem-economy-advisor.md](subsystem-economy-advisor.md) |
| `005c0740` | `Finance_GetBalance` | confirmed | [subsystem-economy-advisor.md](subsystem-economy-advisor.md) |
| `005c0760` | `Finance_AddIncome` (32-bit balance/statistics/year-profit increment) | confirmed | [subsystem-economy-advisor.md](subsystem-economy-advisor.md) |
| `005c07b0` | `Finance_Withdraw` (honors withdrawals flag; records first negative transition and expenditure) | confirmed | [subsystem-economy-advisor.md](subsystem-economy-advisor.md) |
| `005db1b0` | `ParkObject_ConstructType3` (charges `Upgrades[0].CostOfUpgrade` unless special or obstacle) | confirmed | [subsystem-economy-advisor.md](subsystem-economy-advisor.md) |
| `00660d80` | `ParkMap_DispatchToolAction` (places object footprints with the free-tile flag `00b13736`) | confirmed | [subsystem-economy-advisor.md](subsystem-economy-advisor.md) |
| `0065e170` | `ParkMap_DispatchCellContext` (placement preview; accumulated cost above the balance is invalid) | confirmed | [subsystem-economy-advisor.md](subsystem-economy-advisor.md) |
| `0057fb10` | catalogue selection (refused with sound `0x1d` when the price is above the balance) | confirmed | [subsystem-economy-advisor.md](subsystem-economy-advisor.md) |
| `00595130` | catalogue selection, second entry (same balance test) | confirmed | [subsystem-economy-advisor.md](subsystem-economy-advisor.md) |
| `005de780` | `ParkObject_CleanupOnRemoval` (credits the resale amount) | confirmed | [subsystem-economy-advisor.md](subsystem-economy-advisor.md) |
| `005e75f0` | resale rate in percent (age, use, condemned state, watered objects) | confirmed | [subsystem-economy-advisor.md](subsystem-economy-advisor.md) |
| `005e7890` | `Ride_ComputeBaseCostRefund` (rate × base cost / 100) | confirmed | [subsystem-economy-advisor.md](subsystem-economy-advisor.md) |
| `00666da0` | `ParkMap_RemoveObjectAtCell` (queue removal and the free-entrance deduction) | confirmed | [subsystem-economy-advisor.md](subsystem-economy-advisor.md) |
| `0054af60` | `UI_RefreshBalanceLabel` (money text and colour) | confirmed | [subsystem-economy-advisor.md](subsystem-economy-advisor.md) |
| `005c0b10` | `Finance_CloseAccountingPeriod` (flush batch balance; post each active loan installment; update principal/interest contribution) | confirmed | [subsystem-economy-advisor.md](subsystem-economy-advisor.md) |
| `005b05d0` | park score from the open attractions (ported, `NativeParkScore`) | confirmed | [subsystem-visitor-arrival.md](subsystem-visitor-arrival.md) |
| `005bcb10` | arrival object tick (timer, transport, one visitor per turn) | confirmed | [subsystem-visitor-arrival.md](subsystem-visitor-arrival.md) |
| `005bcd60` | busload size | confirmed | [subsystem-visitor-arrival.md](subsystem-visitor-arrival.md) |
| `005bcf90` | spawn one visitor on the drop-off tile | confirmed | [subsystem-visitor-arrival.md](subsystem-visitor-arrival.md) |
| `0060c3f0` | visitor constructor (starting values and first destination; ported) | partial | [subsystem-visitor-arrival.md](subsystem-visitor-arrival.md) |
| `006157d0` | admission fee judgement (ported, oracle) | confirmed | [subsystem-visitor-arrival.md](subsystem-visitor-arrival.md) |
| `00615e90` | state 4: pay or leave at the gate | confirmed | [subsystem-visitor-arrival.md](subsystem-visitor-arrival.md) |
| `00609f70` | random destination along paths | confirmed | [subsystem-visitor-arrival.md](subsystem-visitor-arrival.md) |
| `0063e3a0` | route setup (waypoint window) | confirmed | [subsystem-visitor-arrival.md](subsystem-visitor-arrival.md) |
| `00640cc0` | path search (ported, `NativePathSearch`) | confirmed | [subsystem-visitor-arrival.md](subsystem-visitor-arrival.md) |
| `005d7b60` | closed tile edge test (ported, `NativeTileEdges`) | confirmed | [subsystem-visitor-arrival.md](subsystem-visitor-arrival.md) |
| `0063dd20` | steering step of a mover (ported, `NativeWalker`) | confirmed | [subsystem-visitor-arrival.md](subsystem-visitor-arrival.md) |
| `0067f970` | tile record from a `base.map` byte (ported, oracle) | confirmed | [subsystem-visitor-arrival.md](subsystem-visitor-arrival.md) |
| `00615a80` | state 2: walk to the booth | confirmed | [subsystem-visitor-arrival.md](subsystem-visitor-arrival.md) |
| `00615b40` | state 3: wait for the gates | confirmed | [subsystem-visitor-arrival.md](subsystem-visitor-arrival.md) |
| `00616790` | state 5: cross the gate | confirmed | [subsystem-visitor-arrival.md](subsystem-visitor-arrival.md) |
| `00614a40` | state 6: decide what to do in the park | confirmed | [subsystem-visitor-arrival.md](subsystem-visitor-arrival.md) |
| `0060b460` | walk step and sprite frame time (ported, `NativeAnimation`) | confirmed | [subsystem-visitor-arrival.md](subsystem-visitor-arrival.md) |
| `00638960` | thought and its bubble (ported, `NativeThought`) | confirmed | [subsystem-visitor-arrival.md](subsystem-visitor-arrival.md) |
| `006388f0` | bubble expiry (ported) | confirmed | [subsystem-visitor-arrival.md](subsystem-visitor-arrival.md) |
| `0060fc60` | thought from needs and mood (ported) | confirmed | [subsystem-visitor-arrival.md](subsystem-visitor-arrival.md) |
| `0060be90` | play a `cat_kids` sound at a person | confirmed | [subsystem-visitor-arrival.md](subsystem-visitor-arrival.md) |
| `00657080` | crowd murmur level (ported) | confirmed | [subsystem-visitor-arrival.md](subsystem-visitor-arrival.md) |
| `00599400` | visitor card (`00599b80` fills it) | confirmed | [subsystem-visitor-arrival.md](subsystem-visitor-arrival.md) |
| `0051e4a0` | List All Visitors window | likely | [subsystem-visitor-arrival.md](subsystem-visitor-arrival.md) |
| `00618620` | state 0x16: walk to the bus stop | confirmed | [subsystem-visitor-arrival.md](subsystem-visitor-arrival.md) |
| `00618790` | state 0x1e: wait for the bus | confirmed | [subsystem-visitor-arrival.md](subsystem-visitor-arrival.md) |
| `0064f640` | park open and close (`park+0x1eab44`) | confirmed | [subsystem-visitor-arrival.md](subsystem-visitor-arrival.md) |
| `005c0e10` | `AdmissionFee_Collect` | confirmed | [subsystem-economy-advisor.md](subsystem-economy-advisor.md) |
| `005c0fc0` | `Loan_Take` | confirmed | [subsystem-economy-advisor.md](subsystem-economy-advisor.md) |
| `005c10f0` | `Loan_PayOff` | confirmed | [subsystem-economy-advisor.md](subsystem-economy-advisor.md) |
| `005c1230` | `Loan_GetRemainingPayoff` | confirmed | [subsystem-economy-advisor.md](subsystem-economy-advisor.md) |
| `005c1270` | `Loan_FindSmallestPayoff` | confirmed | [subsystem-economy-advisor.md](subsystem-economy-advisor.md) |
| `005c1300` | `Loan_GetTotalRemainingPayoff` | confirmed | [subsystem-economy-advisor.md](subsystem-economy-advisor.md) |
| `00435890`/`00435900`/`00435970` | day/month/year message constructors (`0x0b`/`0x0c`/`0x0d`) | confirmed | [subsystem-economy-advisor.md](subsystem-economy-advisor.md) |
| `00436dd0` | `MessageBus_Broadcast` (event-code-indexed subscriber traversal) | confirmed | [subsystem-economy-advisor.md](subsystem-economy-advisor.md) |
| `00436ac0` | `MessageBus_Subscribe` (unsigned-identity-ordered receiver set per message code) | confirmed | [subsystem-economy-advisor.md](subsystem-economy-advisor.md) |
| `00637970` | `Entity_DispatchMessage` (routes entity types `1..0x17` to their receivers) | confirmed | [subsystem-economy-advisor.md](subsystem-economy-advisor.md) |
| `006265c0` | `Staff_ReceiveBaseMessage` (`0x0c`: wage debit, wage statistic, salary effects) | confirmed | [subsystem-economy-advisor.md](subsystem-economy-advisor.md) |
| `0062cda0` | `Staff_ApplyMonthlySalaryEffects` | confirmed | [subsystem-economy-advisor.md](subsystem-economy-advisor.md) |
| `005ded90` | `Ride_ReceiveMessage` (`0x0c`: monthly operating cost and statistics rollover, only once the object has been open) | confirmed | [subsystem-economy-advisor.md](subsystem-economy-advisor.md) |
| `005e9dc0` | `RideStatistics_Construct` (13 histories of 30 entries, then 6 histories of 144 entries) | confirmed | [subsystem-ride.md](subsystem-ride.md) |
| `005ea020` | `RideStatistics_SaveLoad` | confirmed | [subsystem-ride.md](subsystem-ride.md) |
| `005eb090` | `UnsignedStatHistory144_TryGetRelative` | confirmed | [subsystem-ride.md](subsystem-ride.md) |
| `005eb320`/`005ba700` | unsigned/signed 144-entry history append helpers | confirmed | [subsystem-ride.md](subsystem-ride.md) |
| `005aec00` | `ParkStatistics_ReceiveMessage` (`0x0c` routes to global monthly rollover) | confirmed | [subsystem-economy-advisor.md](subsystem-economy-advisor.md) |
| `005af220` | `ParkStatistics_RollMonthly` (ordered snapshot/clear/derived-history sequence) | confirmed | [subsystem-economy-advisor.md](subsystem-economy-advisor.md) |
| `005bc4a0` | `IntegerStatHistory_SumRecent` (bounded recent signed-DWORD sum) | confirmed | [subsystem-economy-advisor.md](subsystem-economy-advisor.md) |
| `005b0210` | `ParkStatistics_CountType1Matching0060be00` (cached ordered entity count) | confirmed | [subsystem-economy-advisor.md](subsystem-economy-advisor.md) |
| `005b02e0` | `ParkStatistics_CountType3Config0600Zero` (cached ordered entity/config count) | confirmed | [subsystem-economy-advisor.md](subsystem-economy-advisor.md) |
| `005af940` | `ParkStatistics_ComputeType1Value01bcAverage` (masked x87 entity-field average) | confirmed | [subsystem-economy-advisor.md](subsystem-economy-advisor.md) |
| `005affb0` | `ParkStatistics_ComputeMapAndRideValue` (cached weighted map/ride aggregation) | confirmed | [subsystem-economy-advisor.md](subsystem-economy-advisor.md) |
| `005b81f0` | `ParkStatistics_ComputeCompositeScore` (eleven ordered capped components) | confirmed | [subsystem-economy-advisor.md](subsystem-economy-advisor.md) |
| `00622490` | `ScalarInt_GetValue` (returns object DWORD `+0x00`) | confirmed | [subsystem-economy-advisor.md](subsystem-economy-advisor.md) |
| `005b5590` | `ParkStatistics_CountRidesByConfig0600` (ordered type-3/config count) | confirmed | [subsystem-economy-advisor.md](subsystem-economy-advisor.md) |
| `006242f0` | `RideIdExclusion_IsAbsent` (scan global ID table, stride `0xf4`) | confirmed | [subsystem-economy-advisor.md](subsystem-economy-advisor.md) |
| `005b2db0` | `ParkStatistics_CountActiveSupportedEntityType` (005b2de3..005b2e0e: +2 in 4–8 or 20, matches full DWORD argument and +3 is zero; returns count in EAX) | confirmed | [subsystem-economy-advisor.md](subsystem-economy-advisor.md) |

---

## ParkMap

| Address | Name | Confidence | Doc |
|---------|------|------------|-----|
| `00428440` | `ParkMap_Create` (alloc 0x1EAB90, init, PostInit → DAT_00aa1484) | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `00632270` | `StaffEventManager_Construct` (staff strikes and guard/security events; subscribes 0xc/0xe/0x2a/0x2b/0x21/0x23/0x24) | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `006323c0` | `StaffEventManager_ReceiveMessage` (0xc=monthly strike cadence; 0xe=find guard+sic on pranker; 0x21/0x2a=AssignToZone; 0x23/0x24=Recall; 0x2b=incident counter) | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `006343c0` | `SecurityGuard_FindAvailable` (walk 7 guard slots; return first available guard entity) | likely | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `005d3960` | `SecurityGuard_DispatchToPerp` (set guard destination to prankster peep coords) | likely | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `00634730` | `SecurityGuard_AssignToZone` (assign guard patrol zone for entity slot) | likely | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `00634d20` | `SecurityGuard_Recall` (recall guard to idle; clear assignment) | likely | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `00632c20` | `StaffStrike_ProcessMonthly` (six-category populated/turn guards, then consider/advance or end strike) | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `006330b0` | `StaffStrike_ConsiderAdvance` (time/morale-dependent strike state machine and notifications) | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `006342b0` | `StaffStrike_End` (clear active flag; optionally broadcast subtype-5 message) | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `005da920` | `SAMBlock1b_Init` (SecurityGuard sub-block: registers event queue ch.7; zeros +0x14; object 0x18 bytes) | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `00717650` | `MusicSystem_Init` (block 2: 8-track music slots stride 0x18; zeros +0xe0/0xe8/0x100) | likely | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `00635180` | `RideTypeTable_Init` (block 3: 900-byte ride-type objects at DAT_00a09728; indices 0x18/0x19/0x1b) | likely | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `005ac390` | `PlacedEntities_Init` (block 4: 0x400+4+22 entity slots; −1M.0f unplaced sentinel; config +0x24–+0x34) | likely | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `005ac9b0` | `PlacedEntity_EntryInit` (per-entry: −1M.0f X/Z sentinels, 7 sub-slots {0,−999,0}) | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `005bab50` | `PlacedEntity_SpecialInit` (4 special slots: ushort=0, DWORD=-1, DWORD=3, byte=0) | likely | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `005bbcb0` | `PlacedEntity_TableInit` (22 table entries: byte=0, DWORD=-1 sentinel, DWORD=50 cap) | likely | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `0061bb30` | `Research_Init` (**Research** system, block 5: 2×20-WORD sub-arrays at +0x24/+0x4c; 7-slot research-category pool at +0x2480; manages scientists/researchers, research rooms, ride/shop unlock) | confirmed | [subsystem-research.md](subsystem-research.md) |
| `006399b0` | `SAMBlock6b_Init` (Research sub-block: calls thunk_FUN_00637100(1,0x17); sets +0x14=3 (initial state); object 0x18 bytes) | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `00641420` | `WeatherSystem_Construct` (block 7: type-`0x0f` weather singleton; subscribes to monthly message `0x0c`) | confirmed | [subsystem-weather.md](subsystem-weather.md) |
| `00641f60` | `WeatherSystem_ReceiveMessage` (monthly scheduled-weather apply/generate/advisor routing) | confirmed | [subsystem-weather.md](subsystem-weather.md) |
| `00642230` | `WeatherSystem_Tick` (intensity/render, lightning/thunder, reset orchestration) | confirmed | [subsystem-weather.md](subsystem-weather.md) |
| `00642550` | `WeatherLightning_GenerateGeometry` (four-RNG ground/upper bolt points) | confirmed | [subsystem-weather.md](subsystem-weather.md) |
| `00642770` | `WeatherSystem_GenerateScheduledWeather` (seasonal probability/RNG scheduler) | confirmed | [subsystem-weather.md](subsystem-weather.md) |
| `00642a80` | `WeatherSystem_ApplyScheduledWeather` (copy descriptor and apply weather presentation state) | confirmed | [subsystem-weather.md](subsystem-weather.md) |
| `00642ed0` | `WeatherSystem_SetEffectMode` (mode transition, intensity reset, ambient sound handle lifecycle) | confirmed | [subsystem-weather.md](subsystem-weather.md) |
| `006edc50` | `Renderer_EnqueueLightningBolt` (16-entry renderer queue producer) | confirmed | [subsystem-weather.md](subsystem-weather.md) |
| `005bfb70` | `AdmissionFee_Init` (block 8: entrance fee tiers; log "Admission fee set to %d"; 3 event queues) | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `0063a060` | `EventSystem_Init` (block 9: 13-channel event dispatch hub) | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `005c7400` | `SAMBlock10_Init` (**Challenges** system: 10 challenge slots × 0x90 bytes at +0x18; 4 event queues ch 0x20/0xb/0x11/0x7; calls `Challenges_LoadFromSAM` to populate from `data/challenges.sam`) | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `005c7630` | `Challenges_LoadFromSAM` (loads `data/challenges.sam`; slots keyed by `DAT_00a02914`; copies 0x90 bytes per slot; guard string `"Loading challenges.sam went horribly wrong! Shout at Bjarne!"`) | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `005c75c0` | `Challenges_ValidatePrerequisites` (walk 10 slots; clear any slot whose prereq ID has no matching peer) | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `005d0090` | `ShowcaseAnim_Init` (**Park Showcase Animation** controller, block 11: ch 0x16; `DAT_00a9d230` = playing flag; 0x30 bytes) | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `005d0400` | `ShowcaseAnim_Play` (play featured-ride animation for park opening; mode 1=slow/0.7× speed, mode 2=race/1.0×; `DAT_00a9d255`=race-mode flag; called from `Screen_ParkRelease` for game modes 0–3 with tile IDs 0xed6/0x706/0xaee/0x12be) | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `005d0770` | `ShowcaseAnim_IsPlaying` (returns `DAT_00a9d230 != 0`) | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `005eedd0` | `SAMBlock12_Init` (**Park Entry/Gate** system: ch 0x15; 5 event queues ch 0x23–0x26/0x29; sets +0x1a=1; mode-gated `ParkEntrance_PostInit` at `005eef60`; 0x1c bytes) | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `005eef60` | `ParkEntrance_PostInit` (mode-gated: sets up 5 entrance configs from table via `thunk_FUN_0074c580(0–4)`; creates World object `DAT_00bfc484` 0x4740B; allocates `DAT_00a09728` ride-type table; fires event 0x1e3) | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `0061bbd0` | `SAMPostBlock_Init` (after blocks: ch 0x11/0x27/0x21; checks entity count type-8 via `ParkStatistics_CountActiveSupportedEntityType(8)`; calls `ParkRating_BuildRideList` + `ParkRating_ScoreByCategory`; park attraction tracker) | likely | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `0061c9e0` | `ParkRating_BuildRideList` (iterates ride-type table; scores rides by excitement/intensity; computes 7-slot weighted percentage breakdown at `+0x2478`) | likely | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `0061cd80` | `ParkRating_ScoreByCategory` (for 6 categories: cap at 100; find best-rated ride per category; write result to 0x10-byte per-category slots at `+0x2484`) | likely | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `00620930` | `SharesGame_Init` (after blocks: **"Shares Game Init"**; stock market for online mode) | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `00429ff0` | `ParkMap_Destroy` (sub-mode=2, walk entity list, free, reset subsystems) | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `006474c0` | `ParkMap_Init` (ctor: 4 sections, accessor globals, footer zero) | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `00647680` | `ParkMap_PostInit` (accessor ptrs, "World_Struture" debug name) | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `004a8a80` | `Tile_GetByCoord` (clamp col/row, compute tile ptr, call callbacks) | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `005d8520` | `Tile_Init` (zero 72B, ID=0x423F, type=1) | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `005c18b0` | `Tile_CoreSaveLoad` (save/load core tile fields: mDirection/+0xd, mFlags/+0xe, mMeshInstance/+0x04, mNeighbours/+0x0c, mOverlapCounter/+0x20, mParentID/+0x10, mTileData/+0x14 12B, mType/+0x08, mHoardingNeighbours/+0x22) | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `005d8580` | `Tile_LitterSaveLoad` (save/load litter/obstacle fields: mIsObstacle/+0x24, mWho/+0x28, mStatusFlags/+0x2a, mLitterScript×2/+0x2c+0x3c, mLitter/+0x30, mLitterCollector/+0x34, mTimeMarkedForLitterCollection/+0x38, mPylonIndex/+0x44) | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `005d6d40` | `TileGrid_SaveLoad` (iterate 0x4000 tile/path-node/MapEffect entries; status-byte-compressed skip for unchanged entries; logs "Saved %d map/track/RE cells as default") | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `00638f60` | `PathNode_Init` (zero 40B, type=2) | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `00638fb0` | `PathNode_SaveLoad` (calls Tile_CoreSaveLoad for shared header; then mSegmentNumber/+0x24 2B) | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `005c1730` | `TileArray_SetupAccessors` (DAT_00a9b854/58/64) | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `005c1770` | `PathNodeArray_SetupAccessors` (DAT_00a9b85c/60/68) | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `0061ace0` | `MapEffect_EntryInit` (zero 10B / 5 shorts; Section C "mpEffect") | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `00648070` | `ParkMap_LoadSAM` (opens Standard.sam; 13 blocks in order: StaffEventManager, SAMBlock1b, MusicSystem, RideTypeTable, PlacedEntities, Research, SAMBlock6b, RidePhysics, AdmissionFee, EventSystem, Challenges, ShowcaseAnim, ParkEntry; then SAMPostBlock + SharesGame; writes status ushorts to footer +0x1eab4c–+0x1eab74) | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `00607e90` | `GameTime_Construct` (8-DWORD sub-obj, Jan 1 2000 funny-time origin, `mFunnySecsPerRealSec`=15000) | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |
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
| `005b2db0` | `ParkStatistics_CountActiveSupportedEntityType` (walk entity slot list; count active slots of matching type byte; types 4/5/6/7/8/20 checked) | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `005c21e0` | `ChallengeEntry_Create` (24-param factory; packs challenge fields into 0x90-byte slot) | likely | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `005cfde0` | `RideRating_CacheInit` (zero 0x549 DWORDs then call RideRating_BuildCache) | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |
| `005cfeb0` | `RideRating_BuildCache` (iterate all SAM ride objects; write compact record per ride into Section D: ride ID, excitement, intensity, nausea, has-track, sentinel −1s; 0x24-byte stride × 150 entries) | confirmed | [subsystem-parkmap.md](subsystem-parkmap.md) |

---

## Staff System

| Address | Name | Confidence | Doc |
|---------|------|------------|-----|
| `00631f30` | `Staff_GenerateOpeningPool` (spawn opening staff pool; types 0–5: Handyman, Mechanic, Entertainer, Guard, Researcher, Gardener) | confirmed | [subsystem-peep.md](subsystem-peep.md) |
| `006302c0` | `Staff_InitSlot` (agency selection, randomized experience, wage computation, sprite and timeout initialization; +0x08=wage, +0x1c=experience) | confirmed | [subsystem-peep.md](subsystem-peep.md) |
| `0062cd30` | `Staff_ComputeMonthlyWage` (fixed-point experience/max-experience scaling against role MaxWage; round down to 20, minimum 10) | confirmed | [subsystem-peep.md](subsystem-peep.md) |
| `006902f0` | `Staff_PickSpriteVariant` (lookup sprite variant count from `DAT_009d7008[type*3]`; return `(random>>2) % count`) | confirmed | [subsystem-peep.md](subsystem-peep.md) |
| `006300f0` | `Staff_GenerateUniqueName` (ParkMap RNG name index; retry while name exists, at most 15 retries) | confirmed | [subsystem-peep.md](subsystem-peep.md) |
| `00631a30` | `Staff_IsNameInUse` (checks active staff slots and staff entities) | confirmed | [subsystem-peep.md](subsystem-peep.md) |
| `00631b40` | Hiring pool update: candidate expiry and periodic refill | confirmed | [subsystem-peep.md](subsystem-peep.md) |
| `00630d10` | `Staff_SelectHiringCandidate` (hold a candidate on the placement cursor) | confirmed | [subsystem-peep.md](subsystem-peep.md) |
| `006319e0` | `Staff_ClearCandidateSelection` (remove the placed candidate, keep a cancelled one) | confirmed | [subsystem-peep.md](subsystem-peep.md) |
| `004d4eb0` | Staff placement handler (tile types 0, 1, 3, 9 and some buildings) | likely | [subsystem-peep.md](subsystem-peep.md) |
| `00540940` | Hire Staff list rows (name, experience, wage, agency) | likely | [subsystem-peep.md](subsystem-peep.md) |
| `00630220` | Candidate experience as a percentage of `MaxExperience` | confirmed | [subsystem-peep.md](subsystem-peep.md) |
| `00608d50` | `GameTime_ElapsedSinceTurn` (turns to 100 ns funny time) | confirmed | [subsystem-economy-advisor.md](subsystem-economy-advisor.md) |
| `00549750` | `LoanMenu_PopulateRows` (available and outstanding loan lists) | likely | [subsystem-economy-advisor.md](subsystem-economy-advisor.md) |
| `00549300` | `LoanMenu_PreparePayoffDialog` | likely | [subsystem-economy-advisor.md](subsystem-economy-advisor.md) |
| `005d83e0` | `MAP ` chunk handler: one byte per tile into tile `+0x2a` | confirmed | [subsystem-economy-advisor.md](subsystem-economy-advisor.md) |
| `006493e0` | `ParkMap_NextRandom` (map-owned RNG cell at ParkMap+0x1eab3c; archived/restored as 4-byte `mRandomSeed`; stores LCG+rotate state, returns signed absolute value) | confirmed | [subsystem-peep.md](subsystem-peep.md) |
| `00609f70` | `Peep_SetRandomDest` (find valid adjacent tile; for staff type byte 4/5/6/7/8/0x14 uses patrol-zone check; else random adjacent; writes dest to param+0x28/+0x2a; "Peep can't SetRandomDest anywhere") | confirmed | [subsystem-peep.md](subsystem-peep.md) |
| `005d0f90` | `Staff_SetNavMode` (set staff navigation/animation mode; called by all per-type state setters) | likely | [subsystem-research.md](subsystem-research.md) |
| `0060b3f0` | `Staff_SetMoving` (0=stop, 1=start movement for staff entity) | likely | [subsystem-research.md](subsystem-research.md) |
| `005da150` | `Mechanic_SetState` (states 0x15=fix-ride approach, 0x16=pay-based work; param+0x5d4=pay value; else generic setter) | confirmed | [subsystem-research.md](subsystem-research.md) |
| `005d5630` | `Handyman_SetState` (states 0xf/0x11/0x13=move+anim, 0x10/0x12/0x14=timer from ParkMap tick; else generic) | confirmed | [subsystem-research.md](subsystem-research.md) |
| `005d3e70` | `Guard_SetState` (0=reset target slot; 0x1a/0x1e=set navigation dest; 0x1c/0x1d=stop; case 10=patrol-zone bounce) | confirmed | [subsystem-research.md](subsystem-research.md) |
| `005d1d30` | `Entertainer_SetState` (state setter for entertainer AI) | confirmed | [subsystem-research.md](subsystem-research.md) |
| `005d2dc0` | `Gardener_FindPlant` (find nearest entity with flag 0x10 at +0x43 dry-plant bit; salary-scaled search radius) | confirmed | [subsystem-research.md](subsystem-research.md) |
| `0062c610` | `Staff_IsInPatrolZone` (check tile against patrol rect at param+0x24c/0x250/0x254/0x258; returns 1 if inside) | confirmed | [subsystem-research.md](subsystem-research.md) |
| `0062c720` | `Staff_FindPatrolTile` (pick random reachable tile in patrol zone rect; up to 30 tries; "Could not find or reach a destination in patrol area") | confirmed | [subsystem-research.md](subsystem-research.md) |
| `005b19c0` | `Staff_CountInRect` (count/find staff by action type byte in tile rect; param4=0 for count, ≠0 for first-match; reads entity chains via DAT_00aa18b0) | confirmed | [subsystem-research.md](subsystem-research.md) |
| `006bc430` | `Obj_SetName` (copy string into obj+0xc inline buf; write back-ptr at obj+0x8c) | likely | — |

---

## Research System

| Address | Name | Confidence | Doc |
|---------|------|------------|-----|
| `0061bb30` | `Research_Init` (block 5 in ParkMap_LoadSAM; alloc struct; 2×20-WORD item arrays at +0x24/+0x4c; 7-slot category pool at +0x2480) | confirmed | [subsystem-research.md](subsystem-research.md) |
| `0061b620` | `Research_Tick` (per-tick 8-state machine: idle→active research→rest→advance progress; fires events 0xa8/0xa9; manages fatigue, salary, strike) | confirmed | [subsystem-research.md](subsystem-research.md) |
| `0062a1c0` | `Research_AdvanceProgress` (state 3: advance +0x230/+0x234/+0x238 with salary+tier bonuses; at 100.0 calls `Staff_DispatchWork`) | confirmed | [subsystem-research.md](subsystem-research.md) |
| `0062bba0` | `Research_UpdateFatigue` (shared for all staff: tiredness check; triggers strike; routes to rest area or research room) | confirmed | [subsystem-research.md](subsystem-research.md) |
| `00629ef0` | `Research_TryRest` (state 2: navigate to rest area; join if capacity available; penalise progress on blocked path) | confirmed | [subsystem-research.md](subsystem-research.md) |
| `0062d810` | `Staff_DispatchWork` (dispatch to per-type work tick: byte +0x02 = 4/5/6/7/8/0x14 = Mechanic/Handyman/Entertainer/Guard/Researcher/Gardener) | confirmed | [subsystem-research.md](subsystem-research.md) |
| `005da3d0` | `Mechanic_FindWork` (find broken ride; "Mechanic: found a ride that needs..."; Advisor msg 0x43) | confirmed | [subsystem-research.md](subsystem-research.md) |
| `005d52a0` | `Handyman_FindWork` (find dirty loo or burning bin; "Handyman found dirty loo: walkin...") | confirmed | [subsystem-research.md](subsystem-research.md) |
| `005d1a30` | `Entertainer_FindWork` (find attraction; "Too tired to entertain"; park mode branch) | confirmed | [subsystem-research.md](subsystem-research.md) |
| `005d3c10` | `Guard_FindWork` (park mode flag check; state via `FUN_005d3e70`) | confirmed | [subsystem-research.md](subsystem-research.md) |
| `0061b820` | `Researcher_FindWork` (find research room; "Too tired to research"; decrement progress; state 0x19) | confirmed | [subsystem-research.md](subsystem-research.md) |
| `005d28c0` | `Gardener_FindWork` (find dry plant; "Gardener found dry plant: walkin..."; state 0x1f) | confirmed | [subsystem-research.md](subsystem-research.md) |
| `0062ca10` | `Staff_CheckIdleWork` (state 0: map tick strictly exceeds adjusted +0x23c → `Staff_DispatchWork`) | shared idle gate | [subsystem-research.md](subsystem-research.md) |
| `0062b3e0` | `Research_ProgressNoStaff` (update +0x230 and +0x238 from `(1 − salary/max)` factor when no staff) | likely | [subsystem-research.md](subsystem-research.md) |
| `0062e0e0` | `Research_FindRoom` (walk entity list from ParkMap +0x1eab88; find first entity flag 0x200 research-room marker) | likely | [subsystem-research.md](subsystem-research.md) |
| `00575570` | `ResearchScreen_Open` (open Research Lab UI window; loads layout blob `DAT_009c2c24`; sets title via `UIText_GetString(0x11D)`; populates 6 category buttons with indices 0x11D–0x122/0x126) | confirmed | [subsystem-research.md](subsystem-research.md) |
| `00503630` | `Entity_OnClick` (entity click dispatch: type 3 → SAM mode branch → `entity.flags&0x200` → `ResearchScreen_Open`; type 1 → `Peep_OnClick`; type 3+SAM mode 3/5 multi-branch) | confirmed | [subsystem-research.md](subsystem-research.md) |
| `005725a0` | `ResearchScreen_EventHandler` (window event handler for research screen: event 0x100 with param 0xdbc05 → `ResearchScreen_Open`; param 0xdbc06 → check staff count then `ResearchScreen_Open` or open staff-needed dialog) | confirmed | [subsystem-research.md](subsystem-research.md) |

---

## Advisor System

| Address | Name | Confidence | Doc |
|---------|------|------------|-----|
| `0071b6b0` | `Advisor_LoadSAM` (loads `data/advisor/advisor.sam`; lazy init via `DAT_00c64dc7 & 1` singleton guard; vtable at `PTR_LAB_0093a590`) | confirmed | — |
| `00719470` | `CAdvisor_ReceiveMessage` (dispatch: msg 5=wait, 8=action anim, 0xe=ride-unlock speech×8 game modes, 0x11=research-category advice×6, 0x13/0x17=other) | confirmed | — |
| `0071a930` | `Advisor_BuildMessage` (build 0x18-byte message: subject, two context values, response ID, resolved/explicit priority, active/filter/explicit flags) | confirmed | [subsystem-economy-advisor.md](subsystem-economy-advisor.md) |
| `00718190` | `Advisor_UpdateScheduler` (automatic selection, variant selection, presentation start, and response-history updates) | confirmed | [subsystem-economy-advisor.md](subsystem-economy-advisor.md) |
| `0071a9f0` | `Advisor_StartDynamicResponse` (re-evaluates score and callback context before starting a non-explicit queue record) | confirmed | [subsystem-economy-advisor.md](subsystem-economy-advisor.md) |
| `0071ad10` | `Advisor_StartExplicitPriorityResponse` (starts an explicit-priority queue record without dynamic score rejection) | confirmed | [subsystem-economy-advisor.md](subsystem-economy-advisor.md) |
| `00718820` | `Advisor_QueueMessage` (8 slots at obj+0x1c stride 0x18; strict higher-priority replacement; returns success without replacement on equal/lower priority) | confirmed | [subsystem-economy-advisor.md](subsystem-economy-advisor.md) |
| `00718b40` | `Advisor_PassesQueueFilter` (type-1, unsigned repeat-time, history, slap, duplicate-count, and descriptor +0x28/+0x2c gates) | confirmed | [subsystem-economy-advisor.md](subsystem-economy-advisor.md) |
| `0071b770` | `Advisor_FindResponseDescriptor` (linear search of `DAT_009de020`, stride 0x38, count `DAT_009e7198`; response ID at descriptor+0x04) | confirmed | [subsystem-economy-advisor.md](subsystem-economy-advisor.md) |
| `0071b7e0` | `Advisor_ResolvePriority` (validates response descriptor then calls its priority callback) | confirmed | [subsystem-economy-advisor.md](subsystem-economy-advisor.md) |
| `0071b940` | `Advisor_GetBaseCueId` (returns descriptor +0x24; missing response returns cue 0x3f6) | confirmed | [subsystem-economy-advisor.md](subsystem-economy-advisor.md) |
| `0071b9c0` | `Advisor_GetVariantCount` (returns descriptor +0x28) | confirmed | [subsystem-economy-advisor.md](subsystem-economy-advisor.md) |
| `0071ba40` | `Advisor_GetMaxQueuedCount` (returns descriptor byte at +0x20 after lookup) | confirmed | [subsystem-economy-advisor.md](subsystem-economy-advisor.md) |
| `0071bac0` | `Advisor_GetMessageGroupRepeatThreshold` (selects authored MinTimeSameMessage1/2/3/X by response-history +0x10) | confirmed | [subsystem-economy-advisor.md](subsystem-economy-advisor.md) |
| `0071bb90` | `Advisor_MessageGroupSayOnlyOnce` (reads group +0x10 for the response descriptor type) | confirmed | [subsystem-economy-advisor.md](subsystem-economy-advisor.md) |
| `0071bc20` | `Advisor_GetVariantSelectionMode` (returns descriptor +0x2c; missing response returns 5) | confirmed | [subsystem-economy-advisor.md](subsystem-economy-advisor.md) |
| `0071bca0` | `Advisor_GetResponseType` (returns descriptor field at +0x08; missing response follows the type-10 path) | confirmed | [subsystem-economy-advisor.md](subsystem-economy-advisor.md) |
| `0071bd20` | `Advisor_MessageGroupDiscardAfterSlaps` (tests non-zero group +0x14 against response-history +0x0c) | confirmed | [subsystem-economy-advisor.md](subsystem-economy-advisor.md) |
| `0071bdc0` | `Advisor_IsResponseModeAvailable` (matches descriptor +0x0c against current game/scenario mode) | confirmed | [subsystem-economy-advisor.md](subsystem-economy-advisor.md) |
| `0071c030` | `Advisor_IsResponseType1` (tests whether resolved response type is 1; queue uses this before filtering to save the special message) | confirmed | [subsystem-economy-advisor.md](subsystem-economy-advisor.md) |
| `00729530` | `Advisor_InitResponseDescriptors` (straight-line initializer for 665×0x38-byte records at `DAT_009de020`; final state-2 sentinel) | confirmed | [subsystem-economy-advisor.md](subsystem-economy-advisor.md) |
| `00465330` | `Advisor_InitialCall` (logs "Initial advisor call"; resolves the stride-0xb0 entity/WAD slot at `DAT_00a13ab4[param_2]` for playback) | confirmed | — |

---

## Kart Rides & Bumper Cars

| Address | Name | Confidence | Doc |
|---------|------|------------|-----|
| `0065cfa0` | `KartRides_LoadAssets` (load go-kart mesh assets from `rides/gokarts/`; pointer table at `009d60ac`) | confirmed | [subsystem-kart.md](subsystem-kart.md) |
| `006931c0` | `Math_InitSineTable` (fills 0x180-entry sine table at `DAT_00b89a78`) | confirmed | [subsystem-kart.md](subsystem-kart.md) |
| `006933a0` | `KartRides_Destroy` (full teardown; sets all state=4; frees all allocs; zeros all kart globals) | confirmed | [subsystem-kart.md](subsystem-kart.md) |
| `00693550` | `KartRides_ClearAll` (clear all active tracks and peeps; reset collider pool) | confirmed | [subsystem-kart.md](subsystem-kart.md) |
| `00693810` | `Kart_OpenRide` (open a track: find start node, set state 1 or 2 by type) | confirmed | [subsystem-kart.md](subsystem-kart.md) |
| `00693a20` | `Kart_CloseRide` (close a track: merge segment lists; release peeps for non-racing types) | confirmed | [subsystem-kart.md](subsystem-kart.md) |
| `006940b0` | `Kart_StartBumpRide` (transition state 1→2; kick peeps out of collider; start bump audio) | confirmed | [subsystem-kart.md](subsystem-kart.md) |
| `006944b0` | `Kart_GetPeepCount` (return `track[0x17]`) | confirmed | [subsystem-kart.md](subsystem-kart.md) |
| `006946b0` | `Kart_ResetRace` (end race: remove all peeps, compact animation list, free segment lists) | confirmed | [subsystem-kart.md](subsystem-kart.md) |
| `006948d0` | `Kart_Remove` (full track removal: remove peeps, free all sub-lists, zero slot) | confirmed | [subsystem-kart.md](subsystem-kart.md) |
| `00694be0` | `Kart_SetTrackPosition` (write position data to track; update count) | suspected | [subsystem-kart.md](subsystem-kart.md) |

---

## Roller Coasters

| Address | Name | Confidence | Doc |
|---------|------|------------|-----|
| `00477870` | `Coasters_LoadSave` (write) | confirmed | [subsystem-coaster.md](subsystem-coaster.md) |
| `004782e0` | `Coasters_LoadSave` (load) | confirmed | [subsystem-coaster.md](subsystem-coaster.md) |
| `004765e0` | `Coaster_SimTick` (per-frame sim: iterate list, advance car segments, manage dispatch queue, trigger ride events; called from `GameLoop_Update`) | confirmed | [subsystem-coaster.md](subsystem-coaster.md) |
| `004769e0` | `Coaster_AdvanceCarSegment` (advance active car to next segment; update segment ptrs; decrement active count) | confirmed | [subsystem-coaster.md](subsystem-coaster.md) |
| `004a0a70` | `CoasterEditor_EntityUpdate` (render-loop per-frame update, called with arg 2) | confirmed | [subsystem-coaster.md](subsystem-coaster.md) |
| `004cbd10` | `Coaster_BuildSpline` (builds spline from pylon/section data; result stored at `coaster[0x05]`) | suspected | [subsystem-coaster.md](subsystem-coaster.md) |
| `00477120` | `Coaster_InitCar` (init car/train from asset data) | suspected | [subsystem-coaster.md](subsystem-coaster.md) |
| `00476e10` | `Coaster_SetupTrack` (setup track geometry) | suspected | [subsystem-coaster.md](subsystem-coaster.md) |
| `00481b10` | `Coaster_Activate` (set flags 0x1001) | suspected | [subsystem-coaster.md](subsystem-coaster.md) |
| `0047d500` | `Coaster_PostLoad` (post-load fixup: rebuild geometry, update segment ptrs) | suspected | [subsystem-coaster.md](subsystem-coaster.md) |
| `004733a0` | `Coaster_FindSegmentAtPos` (find segment at terrain-grid position; walk all coasters + segment lists) | likely | [subsystem-coaster.md](subsystem-coaster.md) |
| `004761d0` | `Coaster_FindSegmentByTile` (find segment by tile position; return segment ptr) | likely | [subsystem-coaster.md](subsystem-coaster.md) |
| `0047c330` | `Coaster_GetSplineByTag` (find coaster by tag at `[0x09]`; return spline handle) | likely | [subsystem-coaster.md](subsystem-coaster.md) |
| `00476ae0` | `Coaster_FindByAssetID` (find coaster by asset ID at `[0x04]`; return coaster ptr) | likely | [subsystem-coaster.md](subsystem-coaster.md) |
| `00476b10` | `Coaster_GetLeadCarFrame` (find coaster by asset ID; return lead car animation frame when flag `0x800` set) | likely | [subsystem-coaster.md](subsystem-coaster.md) |

---

## Flying Rides

| Address | Name | Confidence | Doc |
|---------|------|------------|-----|
| `007a8700` | `FlyingRide_ParseScript` (parse island script: ISLAND/FLYINGMESH/LIGHTNING/RAINY/SKYCOLOUR cmds) | confirmed | [subsystem-flyingride.md](subsystem-flyingride.md) |
| `007a73c0` | `FlyingRides_LevelInit` (sky/cloud setup; registers `FlyingRide_ParseScript` as load callback; called once per level) | confirmed | [subsystem-flyingride.md](subsystem-flyingride.md) |
| `007a78e0` | `FUN_007a78e0` (walk island list; call `FlyingRide_ParseScript` per entry) | likely | [subsystem-flyingride.md](subsystem-flyingride.md) |
| `007a3e10` | `Island_Construct` (island entity ctor; 0x74-byte object; vtable `PTR_LAB_00940e3c`; sets entity handle, speed scale, sky colors, position params) | confirmed | [subsystem-flyingride.md](subsystem-flyingride.md) |
| `007999a0` | `FlyingMesh_Construct` (flying mesh ctor; 0x5c-byte object; population = `(DAT_00a03aec × count) / 100`, at least 1; registers in `DAT_00c07da0` mesh manager) | confirmed | [subsystem-flyingride.md](subsystem-flyingride.md) |
| `007a40a0` | `Island_PostInitCheck` (if `island+0x10 == 0`: call `thunk_FUN_00797040`, set init flag = 1) | confirmed | [subsystem-flyingride.md](subsystem-flyingride.md) |
| `00797140` | `DAT_00a327a4_SetVector` (write float triple to copied descriptor record through table owner; called by island construction and flying-mesh updates) | confirmed | [subsystem-flyingride.md](subsystem-flyingride.md) |
| `004082f1` | `FlyingRides_LoadSave` (write: magic "FLY_"; island data, park bounds, per-entry 0x122c-byte save blocks) | confirmed | [subsystem-flyingride.md](subsystem-flyingride.md) |
| `0040cb35` | `FlyingRides_LoadSave` (read: same layout; lazy-init sine table + 100-slot pointer array; restore island sim structs) | confirmed | [subsystem-flyingride.md](subsystem-flyingride.md) |
| `007a93b0` | `LobbyManager_Construct (global `0xc0a7ec`)` | confirmed | [lobby-rendering.md](lobby-rendering.md) |
| `007a95c0` | `LobbyManager_BuildScreens` | confirmed | [lobby-rendering.md](lobby-rendering.md) |
| `00799230` | `LobbyFlyer_Construct (random start and goal)` | confirmed | [lobby-rendering.md](lobby-rendering.md) |
| `00799650` | `LobbyFlyer_Update (eased flight)` | confirmed | [lobby-rendering.md](lobby-rendering.md) |
| `00799cd0` | `LobbyFlock_Update (gradual spawn)` | confirmed | [lobby-rendering.md](lobby-rendering.md) |
| `007a4320` | `LobbyScreen_Construct (arrows, Enter, free camera box)` | confirmed | [lobby-rendering.md](lobby-rendering.md) |
| `007a4cd0` | `LobbyScreen_Update (free flight, orbit, align, dive, sky colour, lightning, rain, calls)` | confirmed | [lobby-rendering.md](lobby-rendering.md) |
| `007a62c0` | `LobbyScreen_NextIsland` | confirmed | [lobby-rendering.md](lobby-rendering.md) |
| `007a63e0` | `LobbyScreen_PreviousIsland` | confirmed | [lobby-rendering.md](lobby-rendering.md) |
| `007a7260` | `IslandLobby_Update (HUD refresh)` | confirmed | [lobby-rendering.md](lobby-rendering.md) |
| `007a7300` | `IslandLobby_Cancel` | confirmed | [lobby-rendering.md](lobby-rendering.md) |
| `007a77a0` | `IslandLobby_BeginEntry` | confirmed | [lobby-rendering.md](lobby-rendering.md) |
| `007a77c0` | `IslandLobby_LoadPark` | confirmed | [lobby-rendering.md](lobby-rendering.md) |
| `006b1f40` | `IslandSim_Create` (alloc 0x122c-byte simulation struct; init header nav fields; zero 20 sub-slot active flags at stride 0xe4; store ptr in DAT_00b8ec28) | confirmed | [subsystem-flyingride.md](subsystem-flyingride.md) |
| `006b50f0` | `FlyingRide_PeepGroupInterp` (per-frame lerp for island peep sub-slots; lerps pos/heading from from→target; writes to DAT_00b8ec14/ebf0/ebec; applies to sprite via DAT_00a327a4) | confirmed | [subsystem-flyingride.md](subsystem-flyingride.md) |
| `006b58f0` | `IslandSim_FreeAll` (free all island simulation structs; advance sprite anim per sub-slot; zero DAT_00b8ec28 entries; free sine table) | confirmed | [subsystem-flyingride.md](subsystem-flyingride.md) |
| `006b6b60` | `IslandSim_UpdateAssets` (walk all island sub-slots; refresh asset slot index at sub+0xbc via entity table + DAT_00ae0144 asset lookup) | confirmed | [subsystem-flyingride.md](subsystem-flyingride.md) |
| `006b4df0` | `IslandSim_GetDistanceCost` (candidate X/Z cost: extended-outside → 100000; within 10000 of live island → 30000; strict-outside terrain → 0; otherwise trunc(sampled vector middle + height byte×100/255) × 300) | confirmed | [subsystem-flyingride.md](subsystem-flyingride.md) |

---

## Save / Load

Two file formats: **TPWS** (per-park, BILZ-compressed, chunked) and **GMS** (global player profile, plain binary sections).

### TPWS — Per-park save

`SaveGame_Write` (`00441060`) writes chunks in order; `SaveGame_Load` (`0043fad0`) reads them. Chunks are delimited by 4-byte sync markers written **after** each subsystem's data (markers serve as end-of-chunk integrity points, not headers). The load side calls subsystems in the same fixed order and validates each marker.

| Address | Name | Write marker | Confidence |
|---------|------|-------------|------------|
| `0043f370` | `SaveGame_ReadFile` (open TPWS, BILZ-decompress, call `SaveGame_Load`) | — | confirmed |
| `0043ee20` | `SaveGame_WriteFile` (run `SaveGame_Write` into mem stream, BILZ-compress, write file) | — | confirmed |
| `0043fad0` | `SaveGame_Load` (fixed-order dispatch, validates sync markers) | — | confirmed |
| `00441060` | `SaveGame_Write` (fixed-order write, emits subsystem data + sync marker per chunk) | — | confirmed |
| `007cff80` | `BILZ_Compress` | — | confirmed |
| `007451e0` | `Park_LoadFromFile` (create World obj, call `GMS_ReadFile` then `SaveGame_ReadFile`) | — | confirmed |
| `00745720` | `Park_SaveGame` (backup copy logic, then `SaveGame_WriteFile`) | — | confirmed |
| `006a2ad0` | `Park_AutoSaveIfNew` (create initial save if file absent) | — | confirmed |
| `0041c6d0` | `GActionRec_LoadSave` (global action record; written first, no preceding marker) | — | confirmed |
| `0064a230` | `World_LoadSave` | `DLRW` (=WRLD) | confirmed |
| `004e4300` | `ParkScriptVM_SaveState` (secondary park scripting VM; inner magic `TPCS`=`0x53435054`; dynamic slot array of 0x118-byte records; `[0x08]`=PC, `[0x14]`=opcode table, state 1/3/4; loader rebinds `+0x14` to `009afb08`) | `CSPS` | confirmed |
| `006586b0` | `PAR_SaveStatus` (park status / placed-object scripts) | `TRAP` | confirmed |
| `00437020` | `MessageCentre_LoadSave` | `SSEM` (=MESS) | confirmed |
| `0041b850` | `Clock_LoadSave` | `KOLC` (=CLOK) | confirmed |
| `0041be70` | `VanillaTime_LoadSave` | `TNAV` (=VANT) | confirmed |
| `006a2160` | `GameSystem_Save` | `SYSG` (=GSYS) | confirmed |
| `006a2390` | `GameSystem_Load` | validates `SYSG` upstream | confirmed |
| `004c4f80` | `RidePhysics_LoadSave` | `SYSR` (=RSYS) | confirmed |
| `006912e0` | `KartRides_LoadSave` ("TrackRides") | `KART` | confirmed |
| `006b6510` | `FlyingRides_LoadSave` | `RYLF` (=FLYR) | confirmed |
| `006af820` | `RSSE_LoadSave` | `ESSR` (=RSSE) | confirmed |
| `00469fa0` | `Camera_LoadSave` | `EMAK` (=KAME) | confirmed |
| `00477870` | `Coasters_LoadSave` | `SAOC` (=COAS) | confirmed |
| `00717370` | `Advisor_SaveState` (inner magic `ADV_`=`0x5f564441`; writes 0x17c bytes of advisor state from `DAT_00bef068`; "SVDA" marker is reversed `ADVS`) | `SVDA` | confirmed |
| `00652d70` | `Sound_LoadSave` | `NUOS` (=NUOS) | confirmed |
| `00423cc0` | `Cheat_LoadSave` | `STHC` (=CHTS) | confirmed |
| `0071c340` | `AdvisorScoring_LoadSave` | `CSDA` (=ADSC) | confirmed |
| `004f8630` | `UI_LoadSave` (last TPWS UI slot; currently a no-op stub) | — | confirmed |

> Marker bytes are the literal 4-byte string written to file (e.g. `KART` = bytes `4B 41 52 54`). The "= NAME" column shows the human-readable name when the bytes are read as a 4-char ASCII tag.

### GMS — Global player profile

Flat binary; no BILZ compression. Sections appear in fixed order:

| Address | Name | Confidence |
|---------|------|------------|
| `0074d110` | `GMS_ReadFile` (open GMS, read GameMode + body size, call `GMS_SerializeBody`) | confirmed |
| `0074c8f0` | `GMS_WriteFile` (open GMS, write GameMode + 0x0C, call `GMS_SerializeBody`) | confirmed |
| `0074d840` | `GMS_SerializeBody` (read/write: STAT sections, AMTA, MEHT, DTOT, RAHS, MAPS) | confirmed |
| `0074f4b0` | `GMS_GetThemeInfo` (get or create per-theme 0xf8-byte slot by theme index) | confirmed |

GMS section order: header fields → 8-byte name block × loop → `STAT`/`0x53544154` (15 × DWORD stats) → `AMTA`/`0x41544d41` (theme name count + per-theme strings + per-theme data) → `MEHT`/`0x5448454d` (admission fee data) → `DTOT`/`0x544f5444` (player/company share state; see `00620a30` / `00620e30` "Shares Game Save/Load") → `RAHS`/`0x53484152` (separate raw share-related structure; semantics still being mapped) → `MAPS`/`0x5350414d` (saved maps).

> The magic DWORD stored in the file (e.g. `0x53544154`) equals the ASCII tag read as little-endian; the human readable reversed form is `TATS`, `AMTA`, `THEM`, etc.

---

## Game Mode / Simulation (not yet decompiled)

| Address | Name | Confidence | Doc |
|---------|------|------------|-----|
| `0042a360` | `GameMode_Set` | confirmed | If +14h changes, follow +28h list via +4h and dispatch virtual +18h; both paths continue at 0042a386 |
| `004b6e60` | `GameSystems_SetFlag` (sets `DAT_00a2d088=1`, trivial) | confirmed | todo |
| `004a0c40` | `Config_Save` (shutdown) | suspected | todo |
| `00423fb0` | `Memory_Teardown` | suspected | todo |
| `006a1ee0` | `GameSystems_Teardown` | suspected | todo |
| `00497790` | `World_Teardown` | suspected | todo |
| `00650c90` | `Renderer_Shutdown` | suspected | todo |
| `00777120` | `Display_Shutdown` | suspected | todo |
| `00448730` | `UI_Shutdown` (destroys large UI manager pointer table / owned dialog objects) | confirmed | [subsystem-gamescreen.md](subsystem-gamescreen.md) |

---

## Online Manager System (confirmed — was mislabeled "Sound")

> **Note:** `DAT_00bfe21c` / `0x0075XXXX` cluster is the Online/Network manager, NOT sound. Real sound uses QSOUND (`QSWaveMixGetDirectSoundBuffer`).

| Address | Name | Confidence | Doc |
|---------|------|------------|-----|
| `00755c70` | `OnlineManager_Initialize` | confirmed | ECX receives allocated storage at `004b5beb`; see startup |
| `00756e10` | `OnlineManager_UploadTick` | confirmed | Same receiver at `004b5bfe` |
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
| `00651c00` | `Sound_InitDevice` (audio wrapper setup; see subsystem-sound) | partial | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `00652560` | `Sound_SubmitMixerCommands` (via 0089c8b0; D3D attribution unverified) | partial | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `0089ca00` | `D3D_CreateDevice` (allocs 0x34 device obj, vtable `PTR_FUN_00948c78`) | likely | [subsystem-gamescreen.md](subsystem-gamescreen.md) |
| `00657640` | `Sound_Update` (per-frame; lazy-loads cat_ambient/rides/speech/music) | confirmed | [subsystem-sound.md](subsystem-sound.md) |
| `00651a80` | `Sound_LoadCategory` (resolves path, vtable+4 on DAT_00adf080) | confirmed | [subsystem-sound.md](subsystem-sound.md) |

Key renderer globals:

| Address | Type | Role |
|---------|------|------|
| `00adf07c` | int | Fullscreen/windowed mode flag |
| `00adf088` | int | Renderer initialized flag (1=ready) |
| `00adf080` | ptr | Sound wrapper on volume path; D3D sharing unverified |
| `00ae0118` | arr | Renderer state table A (13 DWORDs) |
| `00ae0198` | arr | Renderer state table B (21 DWORDs) |
| `00ae01c0` | int | Pending render state change flag |
| `00ae01b8/b4/b0/bc` | DWORD | Mixer parameters (DWORD inputs; see subsystem-sound) |
| `00ae01d8/d4/d0` | int | Mixer command inputs; exact semantics open |
| `00a03b44` | int | Global quality/scale factor (used in scaled render params) |
| `00ae0130` | ptr | Ambient sound category handle |
| `00ae0134` | ptr | Rides sound category handle |
| `00ae0138` | ptr | Speech sound category handle |
| `00ae013c` | ptr | Music sound category handle |
| `00a10234` | int | Music enabled flag (1=music active) |

---

## RSE VM — Ride Script Engine

See `subsystem-rse.md` for full detail on the EVENT dispatch table and sound category globals.

| Address | Name | Confidence | Doc |
|---------|------|------------|-----|
| `006a73a0` | `RSE_VM_Step` (fetch-decode-dispatch; jump table at `DAT_006ab5f0`, 110 entries; all 106 opcode handlers confirmed) | confirmed | [subsystem-rse.md](subsystem-rse.md) |
| `006a6cf0` | `Ride_SimulationTick` (walks `DAT_00b8c5c8` list, calls `RSE_VM_Step` per context) | confirmed | [subsystem-rse.md](subsystem-rse.md) |
| `006a6c20` | `RSE_InitOpcodes` (one-shot checksum init, guard at `DAT_00b8c5b8`) | confirmed | [subsystem-rse.md](subsystem-rse.md) |
| `006ad3c0` | `RSE_EVENT_Dispatch` (eventType 1–10 → positioned sound; see table in subsystem-rse.md) | confirmed | [subsystem-rse.md](subsystem-rse.md) |
| `006acbd0` | `RSE_LookupNodePosition` (resolves 3D pos+dir from ride asset spline node) | confirmed | [subsystem-rse.md](subsystem-rse.md) |
| `006a942d` | `RSE_op_TURBO` (TURBO 51: set context+0xb8 always-update byte) | confirmed | [subsystem-rse.md](subsystem-rse.md) |
| `006a9464` | `RSE_op_TOUR` (TOUR 53: IslandSim flying-ride control, 16 sub-cmds) | confirmed | [subsystem-rse.md](subsystem-rse.md) |
| `006a97f0` | `RSE_op_BUMP` (BUMP 54: kart/bumper-car control, 17 sub-cmds) | confirmed | [subsystem-rse.md](subsystem-rse.md) |
| `006a9b1e` | `RSE_op_COAST` (COAST 55: coaster control, 8 sub-cmds incl bind via case 8) | confirmed | [subsystem-rse.md](subsystem-rse.md) |
| `006a9e0a` | `RSE_op_LIMBO` (LIMBO 58: queue peep group for N seconds, context+0x24 slot array) | confirmed | [subsystem-rse.md](subsystem-rse.md) |
| `006aa555` | `RSE_op_BOUNCE` (BOUNCE 72: peep bounce/trampoline state, context+0x28 slot array) | confirmed | [subsystem-rse.md](subsystem-rse.md) |
| `006aa7b7` | `RSE_op_WALKON` (WALKON 76: 7-param peep-walk waypoint using RSE_LookupNodePosition×2) | confirmed | [subsystem-rse.md](subsystem-rse.md) |
| `006a8f92` | `RSE_op_HUSH` (HUSH 42: push value into context FIFO buffer context+0x20) | confirmed | [subsystem-rse.md](subsystem-rse.md) |
| `006a9009` | `RSE_op_HOP` (HOP 43: pop value from HUSH FIFO buffer) | confirmed | [subsystem-rse.md](subsystem-rse.md) |
| `006a82b4` | `RSE_op_GETANIM` (GETANIM 20: read animation state from entity; -1=idle) | confirmed | [subsystem-rse.md](subsystem-rse.md) |
| `006aec50` | `RSE_Script_Load` (loads .rse file, allocs 0xf4 context, links into ride list) | confirmed | [subsystem-rse.md](subsystem-rse.md) |
| `006afd90` | `Ride_LoadSave` (save/restore RSE state from savegame stream) | confirmed | [subsystem-rse.md](subsystem-rse.md) |
| `00657550` | `Sound_CategoryInit` (loads cat_rides/ambient/ui/kids/staff/speech handles) | confirmed | [subsystem-rse.md](subsystem-rse.md) |
| `006576c0` | `Sound_Update` (per-frame; loads secondary category handles) | confirmed | [subsystem-rse.md](subsystem-rse.md) |
| `0065bd10` | `Particle_Spawn` (emitter of definition < 105; EVENT type 1, scape type 2) | confirmed | [subsystem-rse.md](subsystem-rse.md) |
| `0065b6e0` | `Particle_SpawnDirected` (with direction; EVENT type 2) | confirmed | [subsystem-rse.md](subsystem-rse.md) |
| `00652860` | `Sound_PlayAtPos` (positioned sound from category bank; EVENT types 3–10) | confirmed | [subsystem-rse.md](subsystem-rse.md) |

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
| `00b8c5c4` | DWORD | Ride list count (decremented by `Ride_Remove`) |
| `00b8c5a8` | int | RSE opcode name checksum |
| `00a2d088` | int | GameSystems init flag (set to 1 by GameSystems_SetFlag) |
| `00b8b49c` | DWORD | Current tick time (thunk_FUN_0041bde0) |
| `00b8bb0c` | DWORD | Last processed simulation tick (+31ms per step) |
| `00b8ac38` | int | Simulation tick counter |
| `00b8b5ac` | DWORD | Last even-tick time; saved both absolute and relative to current time |
| `00b8b844` | DWORD | Last 8-tick time; saved both absolute and relative to current time |
| `00b8b4a0` | DWORD | Unknown timing-adjacent value; initialized to zero and serialized in `SYSG` |
| `00b8c008` | int | 8-tick sub-counter (max 3) |
| `00b8c040` | int | Load state enum: 3=screen0xc, 4/5=load+gameplay |
| `00b8ba64` | int | Target game mode (3=park) |
| `00b8c000` | ptr | Active renderer display object handle |
| `00b8f6a4` | ptr | DirectDraw / display manager singleton (`0x790` bytes) |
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

## Renderer — Transparency

| Address | Name | Confidence | Doc |
|---------|------|------------|-----|
| `006b73a0` | `Texture_PaletteHasAlpha` | confirmed | [subsystem-renderer.md](subsystem-renderer.md) |
| `006c0a50` | `Texture_OpenFsh` | confirmed | [subsystem-renderer.md](subsystem-renderer.md) |
| `006c1da0` | `Batch_Close` | confirmed | [subsystem-renderer.md](subsystem-renderer.md) |
| `006c21a0` | `Batch_DrawIfImmediate` | confirmed | [subsystem-renderer.md](subsystem-renderer.md) |
| `006c3860` | `Renderer_InitStates` | confirmed | [subsystem-renderer.md](subsystem-renderer.md) |
| `006c49d0` | `Renderer_ApplyState` | confirmed | [subsystem-renderer.md](subsystem-renderer.md) |
| `006c51c0` | `Renderer_SetBlendFactors` | confirmed | [subsystem-renderer.md](subsystem-renderer.md) |
| `006c5240` | `Renderer_SetBlendEnable` | confirmed | [subsystem-renderer.md](subsystem-renderer.md) |
| `006d9040` | `Texture_Load` | confirmed | [subsystem-renderer.md](subsystem-renderer.md) |
| `006d96d0` | `Texture_ConvertAndClassify` | confirmed | [subsystem-renderer.md](subsystem-renderer.md) |
| `006d9de0` | `Texture_BuildFlags` | confirmed | [subsystem-renderer.md](subsystem-renderer.md) |
| `006daaf0` | `Material_LoadTextures` | confirmed | [subsystem-renderer.md](subsystem-renderer.md) |
| `006ee050` | `Mesh_BuildVertices` | confirmed | [subsystem-renderer.md](subsystem-renderer.md) |
| `006efc10` | `Mesh_BuildStateWord` | confirmed | [subsystem-renderer.md](subsystem-renderer.md) |
| `006f04b0` | `Mesh_QueueBatches` | confirmed | [subsystem-renderer.md](subsystem-renderer.md) |
| `006f1900` | `Renderer_FlushSorted` | confirmed | [subsystem-renderer.md](subsystem-renderer.md) |
| `006ef310` | `Mesh_IsFrontFacing` | confirmed | [subsystem-renderer.md](subsystem-renderer.md) |
| `006f16a0` | `Renderer_SortAscending` | likely | [subsystem-renderer.md](subsystem-renderer.md) |
| `006f17d0` | `Renderer_SortDescending` | likely | [subsystem-renderer.md](subsystem-renderer.md) |
| `00706630` | `Texture_StateWord` | confirmed | [subsystem-renderer.md](subsystem-renderer.md) |

---

## Next Priority Queue

1. **Vehicle type strings** at `DAT_00ad40a0`, `DAT_00aa15f8`, `DAT_00aa1118`, `DAT_00aa14f0` — read by `ParkMap_LoadSAM` to classify ride subsystem types 0xd–0x10; write side not found via static xrefs or byte-pattern search; populated through ride-type-registration mechanism before `ParkMap_LoadSAM` runs, likely via C++ static ctors or vtable-call registration — not a direct global MOV.
2. **IslandSim sub-slot gaps** — sub-slot fields at +0x48..+0x7b, +0x7d..+0x87, +0x89..+0xbb, and +0xc5..+0xd3 within each 0xe4-byte slot are not yet mapped.
3. **Coaster ride-state sub-object** at `car[0x40]` (+0x100): fields `+0x18` (ride ID), `+0x30` (active queue count ≤ 2), `+0x34` (inline 2-slot queue); accessed by `Coaster_SimTick` and `Coaster_StartRide`; full layout not yet mapped.
4. **Staff struct full stride** — confirmed fields from +0x02 to +0x5dc (action type, state, salary, patrol zone +0x24c–+0x258, nav targets +0x5d8/0x5dc); bytes +0x00–+0x01 and gaps between known fields not yet mapped; struct size not confirmed.
5. **FlyingRides SAM init path** — `FlyingRides_LevelInit` (`007a73c0`) is triggered per level; the top-level system init (type registration in SAM/TCF) is not yet traced. Not yet found as a function in Ghidra — may require `create_function` at that address first.
6. **Music system globals** — `DAT_00bef07c` (main ride entity index), `DAT_00bef068` (playback mode flags), `DAT_00bef0a8` (material index table ×5), `DAT_00bef0d0` (volume lookup table), `DAT_00bef18c` (active material count), `DAT_00bf7240/41` (transition flags) — all named in `Music_TrackAdvance`; the system object owner not yet traced.
7. **`thunk_FUN_004dceb0`** — second sound-trigger variant in `Anim_InterpolateTrack` flag 0x8 path (flag 0x4 on entity+0x30); not yet decompiled.
8. **`thunk_FUN_007ba870`/`007ba960`/`007baa30`** — QSOUND API wrappers called by `Music_TrackAdvance`; parameter semantics partially inferred (channel, mode, volume/pan) but not yet confirmed against QMIXER docs.
8. **animId suffix table entries 1/2/3/4/6/7/8** — suffixes D/I/L/S/E/U/W still listed as Unknown in WAD loader; write path not found.
