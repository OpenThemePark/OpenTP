---
title: Game Screen State Machine
summary: Screen dispatch system, screen class hierarchy, and game mode initialization for Game.exe.
kind: reference
status: active
audience: both
last_verified: 2026-04-21
source_paths:
  - OGData/Game.exe
related:
  - index.md
  - subsystem-startup.md
  - entry-winmain.md
---

# Game Screen State Machine

## Overview

The screen system is a state machine with 14+ registered screen objects. Each screen has an
update function pointer stored in a global dispatch table. `GameLoop_Tick` calls the active
function pointer every frame.

Two global registers control the active screen:

| Global | Role |
|--------|------|
| `DAT_00b8b91c` | Current screen ID (integer label, not a table index) |
| `DAT_00b8ac34` | Active screen update function pointer |

---

## Screen Dispatch Table — `DAT_00b8bc30` (base)

The table base is `0x00b8bc30`. `Screen_Switch(id)` indexes it as `*(bc30 + id*4)`.
Screen ID maps **directly** to the table entry.

`ScreenDispatch_Init` (`006a0fb0`) statically writes all entries at startup and sets the
initial screen to 0. Slots 0x10–0x12 (`bc70–bc78`) are **never written** — they remain 0.

`DAT_00b8f6a8` = transition flag. `Screen_Switch` sets it to 1 for screens 2, 10, 0x14; 0 otherwise.

| Screen ID | Address | Function | Role |
|-----------|---------|----------|------|
| 0 | `bc30` | `Screen_Stub0` (`006a2f70`) | Initial state; returns 0 immediately |
| 1 | `bc34` | `Screen_Stub1` (`006a2f90`) | Stub; returns 0 |
| 2 | `bc38` | `Screen_Stub2` (`006a2fb0`) | Stub; returns 0; transition_flag=1 |
| 3 | `bc3c` | `Screen_Stub3` (`006a2fd0`) | Stub; returns 0 |
| 4 | `bc40` | dialog fn | Dialog mode (set by `Game_PostInit` startup) |
| 5 | `bc44` | `Screen_IntroMovieStart` (`006a3020`) | Stop video; play bf.tgq/bfSim.tgq; → screen 6 |
| 6 | `bc48` | `Screen_IntroMovieWait` (`006a3070`) | Poll movie done; → screen 7 |
| 7 | `bc4c` | `Screen_ParkMovieStart` (`006a30c0`) | Play park-theme TGQ (8 variants); → screen 8 |
| 8 | `bc50` | `Screen_ParkMovieWait` (`006a3100`) | Poll movie done; → screen 9 |
| 9 | `bc54` | `Game_InitGameMode` (`006a3150`) | Normal gameplay init |
| 10 | `bc58` | `Screen_ParkRelease` (`006a43a0`) | Park release state machine (modes 0-3); transition_flag=1 |
| 0xb | `bc5c` | `Screen_GameLoad` (`006a47b0`) | Game loading / mode transition |
| 0xc | `bc60` | `Screen_Quit` (`006a4cd0`) | Full teardown + WinMain quit flag |
| 0xd | `bc64` | `Screen_DialogRedirect` (`006a4e40`) | Redirects to screen 0xe |
| 0xe | `bc68` | `Screen_DialogExit` (`006a4e70`) | Exits dialog → screen 10 |
| 0xf | `bc6c` | `Screen_LoadComplete` (`006a4ee0`) | Load done; → screen 10 |
| 0x10–0x12 | `bc70–bc78` | **0 / unused** | Never written; `GameScreens_RegisterDynamic` creates ScreenList dialog objects, not dispatch entries |
| 0x13 | `bc7c` | `Screen_ATMInit` (`006a5a70`) | ATM_Init → screen 0x14 |
| 0x14 | `bc80` | `Screen_ATMLoop` (`006a5a90`) | Game loop with ATM camera; transition_flag=1 |
| 0x15 | `bc84` | `Screen_ATMExit` (`006a5ea0`) | ATM cleanup |

### `ScreenDispatch_Init` — `0x006a0fb0`

Statically writes all dispatch table entries and initial state:
```c
DAT_00b8bc30 = &thunk_Screen_Stub0;    // screen 0
DAT_00b8bc34 = &thunk_Screen_Stub1;    // screen 1
// ... all entries ...
DAT_00b8ac34 = &thunk_Screen_Stub0;    // active fn = screen 0
DAT_00b8b91c = 0;                      // current screen ID = 0
DAT_00b8f6a8 = 0;                      // transition flag = 0
```

### `Screen_Switch` — `0x006a11e0`

```c
void Screen_Switch(int screen_id) {
    DAT_00b8b91c = screen_id;
    DAT_00b8ac34 = *(undefined4 *)(&DAT_00b8bc30 + screen_id * 4);
    DAT_00b8f6a8 = (screen_id == 2 || screen_id == 10 || screen_id == 0x14) ? 1 : 0;
}
```

---

## Screen Switching

To switch to a new screen the game writes both globals atomically:
```c
DAT_00b8ac34 = DAT_00b8bc<offset>;  // point dispatch to new fn
DAT_00b8b91c = <screen_id>;         // store screen ID label
DAT_00b8f6a8 = 0;                   // clear transition flag
```

Known screen IDs encountered in code:
- `4` — dialog/menu screen
- `9` — normal game screen (main play)
- `0xb` (11) — online error / timeout screen
- `0xf` (15) — in-game loading / transition screen

### `ScreenDispatch_Init` — `0x006a0fb0` *(see table above)*

### `Screen_SwitchToGame` — `0x006a49e0`

Switches to screen 9 (normal play):
```c
DAT_00b8ac34 = DAT_00b8bc54;  // slot 0 = Screen_GameUpdate
DAT_00b8b91c = 9;
DAT_00b8f6a8 = 0;
```
Also: optionally resets renderer (`thunk_FUN_00777120`, `thunk_FUN_007753e0`), calls
`thunk_FUN_0042a360` with the new mode, shuts down Chat if needed (`Chat_Shutdown`),
calls `thunk_FUN_007ca560`.

---

## Screen Registration — `GameScreens_Register` (`0x00428d70`)

Registers 14 screen objects at startup (before phase 1 bit2 flag). Pattern per screen:
```c
ptr = operator_new(SIZE);
obj = ScreenCtor(data_ptr, obj_ptr);  // sets vtable, base-class init
thunk_FUN_0044d090(obj_ptr);          // finalize registration
ScreenList_Append(obj);               // add to global list
```

| Index | Size | Constructor | Notes |
|-------|------|-------------|-------|
| 0 | 0x48 | `Screen_Construct` | |
| 1 | 0x48 | `Screen_Construct` | |
| 2 | 0x40 | `thunk_FUN_0044f3d0` | |
| 3 | 0x40 | `Screen4_Ctor` | vtable `0093a730` |
| 4 | 0x40 | `Screen4_Ctor` | vtable `0093a730` (dialog) |
| 5 | 0x40 | `thunk_FUN_0044ede0` | |
| 6 | 0x50 | `thunk_FUN_0044f020` | |
| 7 | 0x40 | `thunk_FUN_0044ef00` | |
| 8 | 0x48 | `Screen_Construct` | |
| 9 | 0x40 | `Screen9_Ctor` | vtable `0093a7b8` (normal game) |
| 10 | 0x48 | `Screen_Construct` | |
| 11 | 0x50 | `thunk_FUN_0044e8c0` | |
| 12 | 0x48 | `Screen_Construct` | |
| 13 | 0x40 | `thunk_FUN_0044ef00` | |

`GameScreens_RegisterDynamic` (`0x00428a30`) is called between indices 6 and 7 — it
iterates `DAT_00a06580` (a linked list) and dynamically creates additional dialog-type screen
entries (slots 7–9 in the dispatch table).

---

## Screen Class Hierarchy (vtables)

MSVC multiple-inheritance pattern. Each object has a vtable pointer as its first field.
During construction the vtable pointer is temporarily set to the base class vtable.

| Address | Role |
|---------|------|
| `0093a684` | Grandparent vtable (set during first phase of construction) |
| `0093a798` | Parent vtable (set during second phase) |
| `0093a720` | Base screen class vtable (final vtable for `Screen_Construct` screens) |
| `0093a730` | Dialog screen vtable (`Screen4_Ctor` — indices 3, 4) |
| `0093a7b8` | Game screen vtable (`Screen9_Ctor` — index 9) |
| `0093a680` | Sub-object vtable (0x10-byte child allocated at offset `+0x2c`) |

### Vtable layout (same structure for all variants)

4-slot groups (8 slots total, null at [3] and [7]):

| Slot | `0093a720` target | Role |
|------|------------------|------|
| 0 | `FUN_0044e660` | Scalar destructor (param_2&1 → delete) |
| 1 | `FUN_0044dbd0` | Init/configure (SEH, path builder, vtable at +0x18) |
| 2 | `FUN_0044dd30` | File/resource finder (walks linked list, registry-like open) |
| 3 | null | — |
| 4 | `FUN_0044e780` | Vector destructor variant |
| 5 | `FUN_0044dbd0` | (same as slot 1) |
| 6 | `FUN_0044dd30` | (same as slot 2) |
| 7 | null | — |

---

## `Game_InitGameMode` — `0x006a3150`

The actual normal-game-mode initialization function. Called every frame via:
```
GameLoop_Tick → (*DAT_00b8ac34)() → Screen_GameUpdate → Game_InitGameMode
```

Key operations (in order):
1. `thunk_FUN_007ca520()` — some per-frame tick
2. `thunk_FUN_004c5e70()` — game system A init/tick
3. Sets world coordinate globals: `DAT_00b8b980=400.0`, `DAT_00b8b984=100.0`, `DAT_00b8b988=200.0`
4. Lazy-init `OnlineManager` if `DAT_00bfe21c == 0` (size 0x404)
5. Check `DAT_00bfe21c + 0x3f0` == 0 → set `DAT_00a06594 = 1` (offline mode)
6. Otherwise: `thunk_FUN_0075c1f0()`, `thunk_FUN_00762730()` (online subsystems)
7. `Config_ResolvePath()` + `thunk_FUN_0042a440()` — config file access
8. `thunk_FUN_0042a340()` / `thunk_FUN_0042a360()` — game mode check/set
9. `thunk_FUN_00435040()` — some system tick
10. `thunk_FUN_00448b60()` + `SplashScreen_Update()` — splash
11. `thunk_FUN_006a6c20()`, `thunk_FUN_006b1ea0()` — game world ticks
12. Renderer lazy-init: `operator_new(0x204)` → `thunk_FUN_00774f90()` if `DAT_00c0449c == 0`
13. Renderer reinit logic based on `DAT_00a2ca84 & 0x200` (some display flag)
14. Chat system init if `DAT_00c65b80 == 1`:
    - Lazy-init Chat: `operator_new(0xf0c)` → `thunk_FUN_005f5970()` → `DAT_00a9ea64`
    - `thunk_FUN_005f66e0()` / `thunk_FUN_005f7640()` — connect/poll
    - Timeout loop: `(uint)(time2 - time1) < 0x493e1` ≈ 300 seconds
    - Timeout → switch screen: `DAT_00b8b91c=0xb`, `DAT_00b8ac34=DAT_00b8bc5c`
15. World object lazy-init if not online: `operator_new(0x4740)` → `thunk_FUN_0074b490()` → `DAT_00bfc484`
16. `thunk_FUN_0042a880()` — game system update
17. `Sound_Update()` (`00657640`) — lazy-loads sound categories (ambient, rides, speech, music), ticks sound system; `Renderer_FlushState()` (`00652560`) — flushes pending D3D render state changes
18. Full screen render loop: `thunk_FUN_006db780()`, input, `thunk_FUN_00428440()`, etc.

Return: 0 = OK, 2 = failure (quit signal).

### Key globals written

| Global | Role |
|--------|------|
| `00b8b980` | World coord X = 400.0f |
| `00b8b984` | World coord Y = 100.0f |
| `00b8b988` | World coord Z = 200.0f |
| `00a06594` | Offline mode flag (1 = offline) |
| `00a9ea64` | Chat object pointer (0xf0c bytes) |
| `00bfc484` | World/park object pointer (0x4740 bytes) |
| `00c64e2c` | Network-mode cache flags |

### Network mode (`DAT_00c65b80`)

| Value | Mode |
|-------|------|
| 0 or 3 | Single-player / offline |
| 1 | Online multiplayer (Chat system active) |
| 2 | LAN / local network |

---

## `GameLoop_Update` — `0x006a4fd0`

The core per-frame park game loop. Called by `Screen_GameUpdate` (dispatch slot 0, screen ID 9).

### Fixed timestep

```c
// Advance by 0x1f (31ms) per simulation step until caught up to current time
while (DAT_00b8bb0c < DAT_00b8b49c) {
    DAT_00b8bb0c += 0x1f;
    DAT_00b8ac38++;          // tick counter
    // per-tick: thunk_FUN_006598b0(), thunk_FUN_00696770(), thunk_FUN_006a6cf0()
    // every 2 ticks: thunk_FUN_006b25f0(), thunk_FUN_004e3a70()
    // every 8 ticks: thunk_FUN_00649450(), thunk_FUN_006b0d50()
}
```

`DAT_00b8b49c` = current tick (`thunk_FUN_0041bde0()`).
`DAT_00b8c008` = 8-tick step sub-counter (max 3).

### Camera system

Interpolates camera from current to target position:
```c
camX = DAT_00a14550 - (DAT_00a14550 - DAT_00a14678) * DAT_0093aa78;
camY = DAT_00a14554 - (DAT_00a14554 - DAT_00a1467c) * DAT_0093aa78;
camZ = DAT_00a14558 - (DAT_00a14558 - DAT_00a14680) * DAT_0093aa78;
thunk_FUN_00652b70(camX, camY, camZ, lookAtX, lookAtY, lookAtZ, upX, upY, upZ);
```

`_DAT_0093aa78` = frame delta scale (same global used in splash/resolution). `_DAT_00a1465c` = camera mode flags. Camera is skipped when coaster editor active (`_DAT_00a1465c & 0x16`).

### Key new globals

| Global | Role |
|--------|------|
| `00b8b49c` | Current tick time |
| `00b8bb0c` | Last processed tick (advances +31ms per step) |
| `00b8ac38` | Simulation tick counter |
| `00b8b5ac` | Every-2-ticks timer |
| `00b8b844` | Every-8-ticks timer |
| `00b8c008` | 8-tick step sub-counter |
| `00a14550/54/58` | Camera position X/Y/Z |
| `00a14530/34/38` | Camera up vector X/Y/Z |
| `00a14540/44/48` | Camera look-at X/Y/Z |
| `00a14678/7c/80` | Camera target position (lerp destination) |
| `00a1465c` | Camera mode flags (0x16 = coaster editor camera) |
| `00b8af84` | Screenshot mode flag |
| `00b8c03c` | Screenshot counter (files `Scr_%05ld.tga`) |
| `00b8c000` | Active renderer display object handle |
| `00b8c018/1c` | Mouse position (floats) |
| `00b8c020/24` | Mouse delta (floats) |
| `00b8f6a4` | Active UI/dialog object pointer |
| `00aa18b0` | Entity table base (5 DWORDs per entry) |
| `00b86d64` | Display countdown timer |
| `00b86d60` | Display timer start tick |

### Screenshot system

When `DAT_00b8af84 != 0`:
- Captures frames via `FUN_007ce610()` / `FUN_007ce6b0()`
- Saves as `Scr_%05ld.tga` using counter `DAT_00b8c03c`
- Writes via `FUN_007cfdf0(&path, filename, 0x80000001)` (file open)

---

## Render Pipeline — `GameLoop_Update` Frame

Executed once per frame (after fixed-step simulation) inside `GameLoop_Update` (`006a4fd0`):

```
1. Camera lerp  → thunk_FUN_00652b70 (SetCamera: x/y/z + look-at + up vectors)
2. Renderer_FlushState (00652560)  — flush pending D3D state changes
3. Music_Update (00716ed0)         — ambient music playlist tick
4. FUN_0050aa30 (unknown)          — purpose TBD
5. Ride_RenderSprites              — render ride car sprites
6. thunk_FUN_0064e380(delta*scale) — interpolation pass 1
7. thunk_FUN_006b50f0(delta*scale) — interpolation pass 2
8. thunk_FUN_0064e270(delta*scale) — interpolation pass 3
9. Camera_PathFollow (00488230)    — track camera to ride/path splines
10. Entity_AnimationRenderTick (00475900) — walk entity list, advance UV anim frames
11. CoasterEditor_EntityUpdate(2) (004a0a70) — coaster editor entity sync
12. Camera_Update (00467930)       — camera input + movement + bounds check
13. UI_RenderLayer(0)              — render UI layer 0
14. UI_RenderLayer(1)              — render UI layer 1
15. Renderer_Present               — flip/present D3D back buffer
```

### Music_Update — `0x00716ed0`

Per-frame ambient music system. Manages playlist with random track selection and timed cue playback.

| Global | Role |
|--------|------|
| `00bef074` | Active flag |
| `00bef1bc` | Playlist pointer |
| `00bef088` | Current channel handle |
| `00ae012c` | Stream entry 1 |
| `00ae0138` | Stream entry 2 |

Calls `thunk_FUN_00652860` to start a stream when a cue time fires.

### Camera_PathFollow — `0x00488230`

Tracks the camera along ride/path splines. Uses a sine lookup table.

| Global | Role |
|--------|------|
| `00a4390c` | Sine table (4096 entries) |
| `00a43908` | Sine table index mask |
| `00a43904` | Sine table scale |
| `00a14c34` | Camera / view object |
| `00a25634` | Camera path flags |
| `00a25548` | Camera path target X |
| `00a2554c` | Camera path target Z |

### Entity_AnimationRenderTick — `0x00475900`

Walks entity linked list (`DAT_00a14c28`, next ptr at `[6]`). Advances UV animation frame
indices via a 256-entry local lookup table. Calls `thunk_FUN_00481b30` per entity.

| Global | Role |
|--------|------|
| `00a14c28` | Entity list head |
| `00a183e0` | Current entity ptr during walk |

### CoasterEditor_EntityUpdate — `0x004a0a70`

- **param=2**: when `DAT_00a1465c & 4` (coaster editor mode), updates entity at `DAT_00a14518`
- **other params**: walks entity table `DAT_00a327a4` (count = `DAT_00a31f04 + DAT_00a32144`)

### Camera_Update — `0x00467930`

Main camera input and movement function (very large). Processes 4 arrow keys via
`thunk_FUN_00430a20`, updates yaw and position. Enforces park bounds. Handles ATM camera
globals and coaster editor camera mode. Calls `Movie_StopCurrent()` when entering coaster editor.

| Global | Role |
|--------|------|
| `00a145dc` | Camera yaw |
| `00a14480/84/88` | Camera position X/Y/Z (written by ATM; read here) |
| `00a034c4/c8/cc/d0` | Park bounds (min/max X/Z) |
| `00a1465c` | Camera mode flags (bit2 = coaster editor camera) |

---

## Sound System (QSOUND / QMIXER.DLL)

The real audio engine is **QSOUND** (third-party DirectSound wrapper, `QMIXER.DLL`).
Loaded dynamically via `LoadLibraryA`/`GetProcAddress` — no static import entry.

Key string evidence (all in Ghidra image):
- `"QSOUND"` at `0x009a68a0`
- `"QMIXER.DLL"` at `0x00c69f40` (followed by 28 sequential `QSWaveMix*` function name strings)
- `"data\global\sound.wad"` at `0x009a813c`
- `"sound.wad"` at `0x009a8234`

The sequential function names (`QSWaveMixInitEx`, `QSWaveMixOpenChannel`, ..., `QSWaveMixActivate`)
ending at `0x00c6a21e` are used by a dynamic loader that calls `GetProcAddress` for each.

`WEAAUTHR.DLL` strings follow immediately at `0x00c6a220` (another dynamically loaded DLL).

Sound init function cluster: **not yet located** — needs `LoadLibraryA` caller search.

---

## Attract Tour Mode (ATM) — Screen Slots 10–12

The ATM system is an idle/attract camera animation that automatically tours attractions.

### Flow

```
Screen_ParkRelease (slot1/ID10) completes
  → screen 0x13 (slot10) → Screen_ATMInit → ATM_Init
    → ATM_Init calls Screen_Switch(0x14)
      → screen 0x14 (slot11?) → Screen_ATMLoop [per-frame]
        → ATM_Update returns 1 (done) OR ATM_IsActive == 0
          → screen 0x15 (slot12) → Screen_ATMExit → ATM_Cleanup
```

### Screen_DialogExit — `0x006a4e70` (slot 5, screen 0xe)

Called when the dialog flow (Screen_DialogRedirect → screen 0xe) completes. Transitions to park:
```c
thunk_FUN_00716bf0(1);            // some system call
thunk_FUN_00744df0(&DAT_00b8b8c0); // data at b8b8c0
DAT_00b8b91c = 10;                // screen ID = 10
DAT_00b8ac34 = DAT_00b8bc58;     // dispatch = Screen_ParkRelease
DAT_00b8f6a8 = 1;                 // transition flag = 1 (unusual; normally 0)
DAT_00b8c040 = 0;
thunk_FUN_0053edb0();             // dialog cleanup
```

### Screen_ATMInit — `0x006a5a70` (slot 10, screen 0x13)

One-shot transitional screen after `Screen_ParkRelease`. Calls `ATM_Init` (`005bd890`) which:
- Resets timing globals (`DAT_00a41490/4 = 0`)
- Sets camera to `(0, 500, 0)` via `thunk_FUN_00652b70`
- Sets fog/sky colors (`DAT_00a2b904 = DAT_00a2b90c = 0x888888`)
- Reads entity table (`DAT_00aa18b0`) to locate current coaster entity
- Calls `Screen_Switch(0x14)` to enter ATM loop

### Screen_ATMLoop — `0x006a5a90` (slot 11)

Per-frame loop while ATM is active. Entry conditions checked first:
- If `ATM_IsActive(param_1)` (byte at `+0x2f`) == 0 **or** `ATM_Update()` returns 1 → exit to screen 0x15
- `DAT_00b8c030` = first-run flag: resets timing globals on first call, then clears flag

Runs same 31ms fixed-step simulation loop as `GameLoop_Update` but with different render path:
- Interpolation calls: `thunk_FUN_0064e380(delta * _DAT_0093f12c)`, `thunk_FUN_006b50f0(delta * _DAT_0093f128)`, `thunk_FUN_0064e270(delta * _DAT_0093be54)`
- UI passes: `thunk_FUN_00465260(0)`, `thunk_FUN_00465260(1)`
- End-of-frame: `thunk_FUN_00488230`, `thunk_FUN_00475900`, `thunk_FUN_004a0a70(2)`, `thunk_FUN_00716e30`

Exit conditions:
- `DAT_00b8c040 == 3` or `4–5` → switch to screen 0xb (online error)
- `DAT_00c65b80 == 1` (online) and chat error → switch to screen 0xb
- One-shot init: `DAT_00c64e2c & 1` → calls `thunk_FUN_006a5ef0` + SEH handler

### ATM_Update — `0x005bdb90`

Per-frame camera animation state machine. States at `*param_1` (ushort):

| State | Meaning |
|-------|---------|
| 0–2 | Lock-on-theme: lerp camera angle toward `DAT_0093dc4c[state*4]` |
| 4 | Approach: interpolate toward attraction |
| 5 | Coast: freewheel at constant rate |
| 6 | Spindown: decelerate to locked target |
| 7 | Spindown continued |

String evidence: `"ATM_locked_onto_theme"`, `"ATM__spindown__locked_onto_theme"`.

Returns `1` when tour sequence completes. Writes camera globals:
- `DAT_009adfc0/c8/cc/d0` — ATM camera position
- `DAT_00a14480/84/88` — camera target
- `DAT_00a1469c` — camera tilt

### Key new globals

| Global | Role |
|--------|------|
| `00a41490` | ATM flag 1 (cleared on init) |
| `00a41494` | ATM flag 2 (cleared on init) |
| `00a2b904` | Fog/sky color 1 (0x888888 = gray) |
| `00a2b90c` | Fog/sky color 2 |
| `009adfc0` | ATM camera X |
| `009adfc8` | ATM camera Y |
| `009adfcc` | ATM camera Z |
| `009adfd0` | ATM camera W |
| `00a14480` | ATM camera target X |
| `00a14484` | ATM camera target Y |
| `00a14488` | ATM camera target Z |
| `00a1469c` | ATM camera tilt |
| `00b8c030` | ATM first-run init flag |
| `00c64e2c` | One-shot init flags (bit0 = ATM loop inited) |
| `0093dc4c` | ATM target angle table (indexed by state) |
| `0093f12c` | ATM interpolation scale 1 |
| `0093f128` | ATM interpolation scale 2 |
| `0093be54` | ATM interpolation scale 3 |

---

## Movie Playback — Screens 5–8

Before gameplay starts, the game plays two TGQ movies. Each is a two-step screen pair:
**start → wait-for-completion**.

### Flow

```
Game_PostInit → Screen_Switch(4)  [dialog]
  → Screen_Switch(5)
    → Screen_IntroMovieStart (5): Movie_StopCurrent + Movie_PlayIntro → Switch(6)
    → Screen_IntroMovieWait  (6): poll Movie_IsComplete → Switch(7)
    → Screen_ParkMovieStart  (7): Movie_PlayParkTheme → Switch(8)
    → Screen_ParkMovieWait   (8): poll Movie_IsComplete → Switch(9)
    → Game_InitGameMode (9): normal gameplay
```

### Movie_PlayIntro — `006a1780`

Plays the Bullfrog/EA logo movie. Path chosen by locale:
- Non-American: `Data/Movies/bfSim_tgq`
- American: `Data/Movies/bf_tgq`

Opens with `thunk_FUN_00770d10`, plays with `thunk_FUN_00651220`. In windowed mode, adjusts
position via `ScreenToClient(DAT_00a2c1e4)`.

### Movie_PlayParkTheme — `006a1930`

Plays a park-theme intro movie. Reads scenario flags via `FUN_00872826` + `FUN_00872bfc`.
Selects by `flags & 0x80000007`:

| Value | File |
|-------|------|
| 0 | `Data/Movies/bub_tgq` |
| 1 | `Data/Movies/buc_tgq` |
| 2 | `Data/Movies/grav_tgq` |
| 3 | `Data/Movies/jug_tgq` |
| 4 | `Data/Movies/mir_tgq` |
| 5 | `Data/Movies/plan_tgq` |
| 6 | `Data/Movies/roc_tgq` |
| 7 | `Data/Movies/roll_tgq` |

`DAT_00a2ca84 & 1` = fullscreen flag; windowed mode adjusts Y by `(DAT_00a2c8c8 << 6) / 0x1e0`.

### Movie_StopCurrent — `008508e3`

Calls vtable+0xc on `DAT_00c5ce48` (video subsystem object). Stops any currently playing video.

### `thunk_FUN_006515c0` — Movie_IsComplete

Returns non-zero when the current TGQ video has finished. Polled each frame by screens 6 and 8.
