---
title: Game Screen State Machine
summary: Screen dispatch system, screen class hierarchy, and game mode initialization for Game.exe.
kind: reference
status: active
audience: both
last_verified: 2026-04-25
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

## How Screens Are Described

Current executable-backed conclusion:

- **Screens themselves are described in code**, not by a discovered standalone layout file format.
- The executable registers screen objects through explicit constructors in `GameScreens_Register`
  and switches them through the dispatch table at `DAT_00b8bc30`.
- Dialog/gameplay variants have distinct vtables (`Screen4_Ctor`, `Screen9_Ctor`) and dynamic
  dialog screens are allocated at runtime by `GameScreens_RegisterDynamic`.

What remains uncertain:

- `OGData/Game.exe` does contain the strings `dialog.tcf`, `[[[[ Starting layout replay ]]]]`,
  `[[[[ Finished layout replay ]]]]`, and `Couldn't open minimenu because mouse context did not
  agree with UI selection`.
- Those strings suggest some dialog/startup/minimenu path may use a compact replay/config helper,
  but they do **not** currently outweigh the stronger constructor/dispatch evidence above.
- No extracted `dialog.tcf` file is present in this repo snapshot.

Negative evidence from the available `.tcf` file:

- The only extracted `.tcf` file currently present is `OGData/save/Config.tcf`.
- It is a **32-byte binary blob** with no printable strings, consisting of eight 32-bit values.
- This strongly suggests at least one `.tcf` family member is a compact settings/config block,
  not a declarative screen layout description.

Strict interpretation:

- Treat code constructors + dispatch-table registration as the source of truth for screen
  description.
- Treat `dialog.tcf` / `layout replay` as an unresolved auxiliary path until a matching loader or
  file body is traced.

## Executable-only UI Screen Constructor Trail

This section stays strictly on the `Game.exe` side: entry thunks, constructor functions, widget
builders, and attached MD2/TGA-backed assets.

### Confirmed entry thunks into higher-level UI constructors

The executable contains direct jump thunks that route into several higher-level screen/dialog
 constructors:

| Entry thunk | Target constructor | Notes |
|-------------|--------------------|-------|
| `0x0040c55e` | `0x00519d70` | List/detail style screen with five sub-pages |
| `0x00404ff2` | `0x0051b090` | Closely related list/detail style screen with five sub-pages |
| `0x0040191f` | `0x0051ff90` | Status/options-style screen with `happygrad.tga` / `ridestatbar.tga` assets |
| `0x0040cbad` | `0x00554cb0` | Minimenus / contextual pop-up builder path |

These are stronger than the earlier generic “screens are code-built” conclusion because they tie
real exported/dispatch-reachable entry points to concrete UI constructor bodies.

### Confirmed constructor pattern

The recovered screen constructors follow a repeatable pattern:

1. create or reuse a root dialog/widget object
2. call `0x8554e0` with two function pointers:
   - a child-widget/page builder
   - a deeper content builder
3. toggle page availability with repeated `0x8551be` calls
4. resolve/attach a primitive through `0x851fbf` then `0x8549ce`
5. populate child slots with repeated `0x84b8e6` lookups and text/image attachment calls

This is the clearest executable-backed answer so far to “where are screen definitions?”:
the screen definition lives in these constructor bodies and their helper callbacks, not in a
recovered external layout file.

### Constructor family: `0x00519d70` -> `0x0051a420` / `0x0051a6b0`

Confirmed:

- `0x00519d70` seeds a screen object, stores it at `[esi+0xc]`, then calls:
  - `0x8554e0(..., 0x0051a420, 0x0051a6b0)`
- It enables five page indices with `0x8551be` for IDs `1..5`.
- It resolves a primitive from `0x009b1ad4` via `0x851fbf`; the data at that address begins with
  the ASCII stem `hilight`.
- Its page/body code uses text IDs `0x15b`, `0x15c`, `0x15d`, `0x15e`, plus `0x00ac`.
- The child-page callback family at `0x0051a120` / `0x0051a550` reads through `0x00aa18b0`,
  the same peep/person table already seen elsewhere in executable analysis.

Inference:

- This is very likely a peep/visitor-facing list/detail screen family.
- The peep-table coupling is strong evidence, but the exact user-facing title string has not yet
  been recovered from the executable.

### Constructor family: `0x0051b090` -> `0x0051b3e0` / `0x0051b510`

Confirmed:

- `0x0051b090` has the same overall scaffold as `0x00519d70`, but stores a different mode value
  (`[esi+0x10] = 2`) before building the screen.
- It calls `0x8554e0(..., 0x0051b3e0, 0x0051b510)`.
- It enables the same five page indices, but the later body builder uses a different text-ID set:
  `0x164`, `0x165`, `0x166`, `0x169`, plus `0x0089` and `0x00ac`.
- The top-level five-button scaffold is not identical to `0x519d70`; page 4 / 5 are configured
  with different argument patterns.

Inference:

- This is a sibling list/detail screen built from the same framework as `0x519d70`, but for a
  different entity family.
- Because the first family already leans peep/visitor, this second family is a plausible
  staff/employee-family candidate, but that is not proven yet by a recovered title string.

### Constructor family: `0x0051ff90`

Confirmed:

- `0x0051ff90` is entered through thunk `0x0040191f`.
- It creates a root object via `0x84dea0(..., 0x009b33f4, 0x00403896)` and then a major child at
  slot `0x753c`.
- It calls `0x8554e0(..., 0x00520b90, 0x00520d00)` and then enables multiple page/option indices.
- Its content builder reads from:
  - `0x009b33e4`, whose backing bytes begin with `happygrad.tga`
  - `0x009b2ff4`, whose backing bytes begin with `ridestatbar.tga`
- It builds several labeled child slots (`0xea`, `0xeb`, `0x2b9`, `0x2ba`, `0xc2`, `0xed`) and
  then checks feature/state bitmasks `2`, `4`, `8`, `0x10`, `0x20`, `0x10000` to choose an active
  option.
- Its outer page builder at `0x00520b90` is not a pure fixed-layout clone of the peep/staff
  families:
  - it reads `0x009b380c`
  - asks an object returned by `0x401997` for a dimension/value
  - scales that value against `WORD PTR [0x00c5ce06]`
  - stores the resulting count in `0x00a59ca0`
  - then creates the top-level child widgets using that computed count
- The deeper body builder at `0x00520d00` allocates several nested panels in sequence, repeatedly
  attaches `ridestatbar.tga` and `happygrad.tga`, and wires a group of mutually exclusive state
  choices before caching the selected mode in `0x00a59c9c`.

Inference:

- This is a status/statistics-style screen rather than a simple list/detail entity browser.
- The `ridestatbar.tga` and `happygrad.tga` attachments make it a strong ride-status or
  park-status candidate, but the exact screen name is still unresolved from executable evidence
  alone.

### Relationship between the recovered families

Confirmed:

- `0x00519d70` and `0x0051b090` are sibling constructors that share the same general dialog/list
  scaffold:
  - same `0x8554e0`-driven two-stage build pattern
  - same five-page enable loop
  - same highlight primitive attachment path
  - same child-widget creation style
- `0x0051ff90` differs materially:
  - different entry thunk family
  - different asset payload (`happygrad.tga`, `ridestatbar.tga`)
  - dynamic page/count computation in `0x00520b90`
  - state-bit probing and selected-mode caching in `0x00520d00`
- `0x00519d70` and `0x0051b090` are also selected side-by-side by a higher-level five-way branch
  at `0x00519a87`:
  - jump table at `0x00519b28`
  - branch targets use IDs `0x9480..0x9484`
  - one branch calls `0x404ff2 -> 0x0051b090`
  - another branch calls `0x40c55e -> 0x00519d70`
- A second selector at `0x0051d786` repeats that sibling relationship:
  - jump table at `0x0051d988`
  - one branch calls `0x40c55e -> 0x00519d70`
  - another branch calls `0x404ff2 -> 0x0051b090`
  - nearby handlers cache per-branch state into `[esi+0x14]`, `[esi+0x18]`, `[esi+0x1c]`,
    `[esi+0x20]`, and `[esi+0x24]`
- `0x0051ff90` is reachable from a different, wider dispatcher at `0x0054f4f0`:
  - jump tables at `0x0054f898` and `0x0054f8b0`
  - branch `0x0054f52b` calls `0x0040191f -> 0x0051ff90`

Additional executable clue:

- One neighboring branch in that wider dispatcher (`0x0054f543`) walks the peep/person table at
  `0x00aa18b0`, filters entries using bit `0x400` in `WORD PTR [entry+0x42]`, follows the linked
  chain via `WORD PTR [entry+0x14]`, and passes the chosen entry into another subsystem at
  `0x00a6c128`.
- That does not identify `0x0051ff90` by name, but it does show the broader dispatcher is
  operating in a people/entity-selection neighborhood rather than being a random unrelated menu.

Inference:

- The executable appears to contain at least two broad in-game UI construction families:
  - entity/list-detail screens
  - status/options/statistics screens
- That split is better supported now than earlier guesses about any one exact screen name.
- The two list/detail constructors are very likely sibling categories inside one common browser or
  selection flow, rather than standalone top-level screens.

### Minimenus: `0x00554cb0`

Confirmed:

- `0x00554cb0` is reached through thunk `0x0040cbad`.
- It emits the string:
  `Couldn't open minimenu because mouse context did not agree with UI selection`
- It lazily creates a persistent popup container, iterates available mini-menu entries, and
  instantiates per-entry widgets through repeated `0x84b8e6`, `0x84b544`, and `0x84ad1a` calls.
- The supporting strings at `0x009be3b0` / `0x009be3e4` include:
  - `Error: hidden option!`
  - `Error: hidden title!`

This is now the clearest confirmed executable path for context-sensitive in-game popup menus.

## Current Godot Runtime Mapping

The current OpenTP runtime does not yet mirror the original screen-state machine one-to-one, but
the in-game UI structure is now clear enough to map the implemented Godot layers against the
decompiled executable model:

| Godot runtime node | Current role | Closest original-system analogue |
|--------------------|--------------|----------------------------------|
| `Main` | Boots level/runtime systems, then instantiates the selected game UI style | startup + post-init path before the active gameplay/dialog screen takes over |
| `GameUiRoot` | Switches between `ThemeParkInc` and `ThemeParkWorld` UI trees | high-level screen-family selector |
| `IncUi` | Root coordinator for the implemented TPI in-game UI | current approximation of gameplay HUD/dialog composition |
| `IncBuildLayer` | Bottom build bar plus attract/build dialog | gameplay toolbar + build/catalog dialog layer |
| `IncHudOverlay` | Tool palette, status, compass/date overlay | always-on gameplay HUD widgets |
| `IncAttractDialog` | Tabbed build catalog with 3-D preview | dialog/menu family built from primitive-backed widgets in the original game |
| `ThemeParkWorldUi` | Placeholder only; logs a stub message | no real runtime equivalent yet |

Observed current status in code:

- `scripts/Runtime/UI/General/GameUiRoot.cs` selects `ThemeParkInc` vs `ThemeParkWorld` at runtime.
- `scripts/Runtime/UI/Inc/IncUi.cs` is the only fully wired in-game UI entrypoint today.
- `scripts/Runtime/UI/World/ThemeParkWorldUi.cs` is still a placeholder and does not yet recreate
  the Theme Park World-specific UI flow.

Implication:

- OpenTP's current in-game UI work is converging on the same broad shape as the original
  executable findings: code-built UI composition with reusable art/widget assets, rather than a
  declarative external layout format.
- The biggest remaining runtime/UI gap is not primitive loading; it is recreating the missing
  screen/dialog families and the TPW-specific branch.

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
| `00b8f6a4` | DirectDraw / display manager singleton (`0x790` bytes) |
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
1.  Camera lerp  → thunk_FUN_00652b70 (SetCamera: x/y/z + look-at + up vectors)
2.  Renderer_FlushState (00652560)  — flush pending D3D state changes
3.  Music_Update (00716ed0)         — ambient music playlist tick
4.  UI_CursorUpdate (0050aa30)      — process keyboard/mouse input, fire UI events, render software cursor
5.  Ride_RenderSprites (006adbd0)   — render ride car sprites
6.  Ride_PosInterp (0064e380, frac=(cur−last_31ms)×scale1) — smooth ride-entity visual positions
7.  FlyingRide_PeepGroupInterp (006b50f0, frac=(cur−last_2tick)×scale2) — lerp flying-ride peep sub-slots
8.  Entity_PosInterp (0064e270, frac=(cur−last_8tick)×scale3) — smooth peep/staff visual positions
9.  Camera_PathFollow (00488230)    — track camera to ride/path splines
10. Entity_AnimationRenderTick (00475900) — walk entity list, advance UV anim frames, queue render sprites
11. CoasterEditor_EntityUpdate(2) (004a0a70) — coaster editor entity sync
12. Camera_Update (00467930)        — camera input + movement + bounds check
13. UI_RenderLayer(0) (00465260)    — render UI layer 0
14. UI_RenderLayer(1) (00465260)    — render UI layer 1
15. thunk_FUN_00716e30              — secondary music tick (post-UI; purpose TBD)
16. Coaster_SimTick (004765e0)      — roller coaster physics step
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

### UI_CursorUpdate — `0x0050aa30`

Per-frame UI input processing and software cursor render. Called immediately after `Music_Update`.

Sequence:
1. `thunk_FUN_004f5000` — flush completed async load queue (calls `Object_Delete` on finished items)
2. `FUN_00853da2` — iterate UI event-callback linked list (`DAT_00c5ce68/6c`), fire pending callbacks
3. Cache cursor object state (`DAT_00a4dab4/dc14 = FUN_0085c5c6()`)
4. `thunk_FUN_005721e0` — decrement screenshot countdown `DAT_00a67324`; returns 1 when hits 0
5. `thunk_FUN_00571eb0` — on countdown expiry: re-init screen render buffers, `GetTempPathA`,
   reset UI elements (screenshot flush sequence)
6. `FUN_00850542(0x400)` — drain up to 0x400 keyboard events from DirectInput ring buffer
7. `FUN_0085064b()` — sample current mouse button state
8. `FUN_008503cc(root, 2, 0, 0)` — post mouse-move event (type 2) to root UI element
9. `FUN_0085066c()` — dispatch all queued UI events to widget handlers
10. If `DAT_00a48838 != 0` (cursor enabled): update software cursor position, send hover events
    via `FUN_0084ffef(cursor_x >> 0xb / res_x, cursor_y * 0x600 / res_y)`
11. `FUN_007cb870(&DAT_00a4e4e0, 0, 0, 0)` — render software cursor sprite
    (also pumps Windows `PeekMessageA`/`DispatchMessageA` loop when param4 == 0)
12. `FUN_0085060b(0x1000)` — advance DirectInput ring-buffer write pointer
13. `thunk_FUN_004f7b00` — update focused widget (scroll list highlight, selection state)

Key globals:

| Global | Role |
|--------|------|
| `DAT_00c5ce18` | Root UI element (0x144-byte object; created by `UIInput_Init`) |
| `DAT_00a48838` | Software cursor enabled flag |
| `DAT_00a4e4e0` | Software cursor sprite state |
| `DAT_00c5ce08/06` | Screen resolution X/Y (for cursor coordinate scaling) |
| `DAT_00a5670c` | Screenshot-sequence once-flag (bit 0) |
| `DAT_00a4ddc8/cc` | Cached cursor X/Y position |
| `DAT_00a67324` | Screenshot countdown (set to 3 by `FUN_00572220`, decremented here) |
| `DAT_00a67364` | Screenshot-sequence enabled flag |

`UIInput_Init` (`0084fbdf`) — called from `FUN_00509d80` (UI mesh load + input setup).
Creates the 0x144-byte root UI element, two event queues (`DAT_00c5ce30/34`), and
a button-state buffer (`DAT_00c5ce38`). Also calls `ShowCursor(0)` to hide OS cursor.

`FUN_00509d80` — UI system bootstrap:

- Calls `FUN_007d3bb0(*DAT_00b8f6a4)` before `UIInput_Init`.
- Initializes the root UI element, cursor resources, primitive bundles, video object state, and
  assorted UI meshes.
- This now points to a dependency on the display manager / renderer object rather than an "active
  dialog" object.

### Dialog / game screen objects

Fresh constructor decompilation confirms that the original UI is built around small screen/dialog
objects allocated directly in code, not from a known standalone layout file.

#### `GameScreens_RegisterDynamic` — `0x00428a30`

- Walks the game-mode linked list at `DAT_00a06580`.
- Allocates multiple `0x40`-byte objects with `operator_new(0x40)`.
- Instantiates them through `Screen4_Ctor` (`0044e690`), then wires them into mode-specific
  lists/registries through vtable calls and helper functions like `thunk_FUN_0044d090`,
  `thunk_FUN_004554e0`, and `thunk_FUN_007712a0`.
- This matches the earlier hypothesis that dynamic screens/dialogs are created as live objects,
  rather than through dispatch-table entries or a declarative resource.

#### `Screen4_Ctor` — `0x0044e690`

- Constructs a `0x40`-byte dialog-mode screen object.
- Initializes two inherited sub-objects via vtable calls at `[+0x04]` and `[+0x18]`.
- Zeroes fields at `[0x0b]` through `[0x0f]`.
- Allocates a secondary `0x10`-byte helper object and stores it at `[0x0b]`.
- Final vtable installed: `0093a730` (dialog screen vtable).

#### `Screen9_Ctor` — `0x0044f2b0`

- Same base object layout and helper allocation pattern as `Screen4_Ctor`.
- Final vtable installed: `0093a7b8` (normal gameplay screen vtable).

Implication:

- The executable clearly owns the UI/screen object graph in code.
- We still do not have evidence for a separate binary "window layout" format analogous to `.sam`
  or `.rse`.
- UI visuals are likely combined from executable-side object construction plus texture/font/string
  assets.

### UI roots vs display manager

One earlier hypothesis needed correction:

- `DAT_00c5ce18` is the root UI element created by `UIInput_Init`.
- `DAT_00b8f6a4` is a separate DirectDraw / display manager singleton, not an active dialog
  pointer.

#### `FUN_006beae0` — display manager ensure/init

- Lazily allocates `DAT_00b8f6a4` with `operator_new(0x790)`.
- Zeroes key slots and initializes control fields at `+0x1e0..+0x1e3`.
- Stores the game window handle in `DAT_00be2338`.
- Calls `thunk_FUN_006bee10(...)` to initialize DirectDraw devices / surfaces.
- On failure, tears the object down via `thunk_FUN_006bfcc0()` and frees it.

#### `FUN_006bee10` — DirectDraw / primary-surface initialization

- Enumerates DirectDraw devices unless forced-single-device mode is enabled.
- Creates DirectDraw interfaces and display surfaces for fullscreen or windowed mode.
- Sets cooperative level / display mode in fullscreen mode.
- Creates primary / backbuffer / clipper style objects in windowed mode.
- Records errors through `thunk_FUN_006c9920(...)`.

#### `FUN_006bfcc0` — display manager release surfaces

- Releases owned DirectDraw interfaces / surfaces at slots `0..6`.
- Clears fullscreen ownership bit `+0x1e0` when needed.

#### `FUN_006bec10` — display manager shutdown

- Calls `thunk_FUN_006bfcc0()`, frees the `DAT_00b8f6a4` singleton, and clears the global.

#### `FUN_006c9920` — display manager error queue append

- Appends `(severity, code)` pairs into an internal error list on the `DAT_00b8f6a4` object at
  offset `+0x200`.

### UI save/load / shutdown

#### `UI_LoadSave` — `0x004f8630`

- Decompiled to an empty stub (`return;`).
- Although TPWS reserves a final UI chunk slot, the current binary implementation contributes no
  meaningful load logic here.
- This strongly suggests that the TPWS trailing UI chunk is currently unused or vestigial.

#### `UI_Shutdown` — `0x00448730`

- Walks a large object table on the owning UI manager object, repeatedly calling each child's
  virtual destructor if non-null, then zeroing the pointer.
- The first teardown pass is a nested `14 × 5` grid walk over pointers starting at `this + 0x0c`,
  stepping by `0x54` DWORDs inside each row and `+6` DWORDs between rows.
- Afterwards it tears down a long linear run of additional pointers at indices `0x1bf` through
  `0x1e3` (with a few gaps / reordered slots).
- Ends with `FUN_00893960(&local_4)`, likely part of associated text/UI resource cleanup.

Implication:

- The original UI manager owns a large in-memory table of widget/dialog/resource pointers.
- This is more evidence for a code-built UI object model rather than a compact external layout
  description.

### Generic UI primitive assets

Executable-side string evidence now ties the code-built UI system to a small reusable set of
generic UI primitive assets stored in `ui.wad` / `Data/ui/`.

Observed generic asset stems in the binary:

- `!frame`
- `!f_plain`
- `!cbut`
- `!tablist`
- `!listnarrow`
- `!list`
- `!window`
- `!tooltip`
- `!window_s`
- `!listshort`
- `!optionbox`
- `!slider`

Matching extracted assets exist in `extracted/Data/ui/` as `.MD2` files, for example:

- `!window.MD2`
- `!tooltip.MD2`
- `!slider.MD2`
- `!optionbox.MD2`
- `!tablist.MD2`

Current OpenTP runtime alignment is now visible in code and extracted assets:

- `scripts/Runtime/UI/General/GameUiTextures.cs` resolves live UI textures by stem from
  `ui.wad/textures/*.fsh`.
- The extracted asset snapshot under `extracted/Data/ui/` contains the same generic primitive
  families (`!cbut`, `!window`, `!window_s`, `!tooltip`, `!tablist`, `!slider`, `!optionbox`).
- OpenTP also already consumes the original toolbar/button stem families rather than inventing a
  separate naming scheme:
  - bottom gizmo bar: `giz_attract`, `giz_staff`, `giz_visitors`, `giz_finance`, `giz_park`,
    `giz_maps`
  - left tool palette: `tb_pointer`, `tb_path`, `tb_bombdelete`, `tb_camera`, `tb_postcard`
  - standard buttons: `b_*` through `IncButton`

Implication:

- Primitive loading is no longer hypothetical on the OpenTP side; the current runtime is already
  built around the same texture-stem families that the executable-side UI system appears to use.
- The remaining gap is mostly higher-level widget composition/behavior fidelity, not asset naming
  or basic art hookup.

#### `FUN_005082d0` — generic UI primitive bundle loader / widget style bootstrap

- Resolves a resource base path, then repeatedly loads the generic primitive set above.
- Uses `thunk_FUN_0045be90` to probe/load each primitive by stem name.
- If the full primitive bundle is available, creates an `0x88`-byte object via
  `thunk_FUN_004e7060(...)`.
- Calls `FUN_00851e47(newObj, *(...+0x54))`, suggesting the created runtime UI object is then
  associated with one of the loaded primitive resources / style entries.

Interpretation:

- `FUN_005082d0` appears to bootstrap a shared visual/widget skin set for the UI system.
- The original executable does not just "draw everything manually"; it combines code-built widgets
  with a reusable primitive asset library.

#### `FUN_00508860` — slider widget creator

- Explicitly loads `!slider`.
- Creates an `0x88`-byte object via `thunk_FUN_004e74f0(...)`.
- Calls `FUN_00851e47(iVar4, s__slider_009b207c)`, directly tagging/associating the runtime object
  with the `!slider` primitive.

Interpretation:

- `!slider` is not just a loose art asset; it is a first-class generic widget primitive referenced
  directly by code.

#### `FUN_00517400` — tooltip widget setup

- Computes tooltip box dimensions/placement from screen height (`DAT_00c5ce06`).
- Resolves `!tooltip` via `FUN_00851fbf(s__tooltip_009b202c)`.
- Wires the result into a runtime object and marks the tooltip active with field writes and
  callback registration.

Interpretation:

- Tooltip behavior is code-defined, but its visual shell is driven by the generic `!tooltip`
  primitive asset.

#### `FUN_00851e47` / `FUN_00851fbf` — UI primitive registry

These two functions make the primitive-asset model much clearer.

`FUN_00851e47(int widgetObj, char* stem)`:

- Hashes the primitive stem with `FUN_0084ffb6(stem, 0x2f)`.
- Stores `(widget object pointer, stem text, stem hash)` in a linked list rooted at `DAT_00c5ce50`.
- Allocates `0x18` bytes per registry entry.
- Prevents duplicate registration by hash.

`FUN_00851fbf(stem)`:

- Hashes the requested stem the same way.
- Looks it up in the linked list at `DAT_00c5ce50`.
- If found, calls the registered widget object's virtual method at `+0x20` and returns the result.

Implication:

- The executable maintains a runtime registry of generic UI primitives keyed by names like
  `!tooltip` and `!slider`.
- Higher-level UI code can resolve these primitives by stem name without directly referring to
  `.MD2` filenames.

#### `FUN_0084be91` — generic widget factory / child-linker

- Creates one of several widget object classes based on a small integer type ID.
- Observed widget cases:
  - `1` → alloc `0x144`, ctor `FUN_00849c8d`
  - `2` → alloc `0x16c`, ctor `FUN_0085aff3`
  - `3` → alloc `0x168`, ctor `FUN_0085d529`
  - `4` → alloc `0x164`, ctor `FUN_00852194`
  - `5` → alloc `0x178`, ctor `FUN_0085824d`
  - `6` → alloc `0x14c`, ctor `FUN_00860280`
  - `7` → alloc `0x184`, ctor `FUN_00854042`
  - `8` → alloc `0x148`, ctor `FUN_0085ac58`
  - `9` → alloc `0x160`, ctor `FUN_0085fff0`
  - `10` → alloc `0x15c`, ctor `FUN_0085f950`
  - `0xb` → alloc `0x174`, ctor `FUN_0085f200`
  - `0xc` → alloc `0x168`, ctor `FUN_0085cb50`
  - `0xd` → alloc `0x148`, ctor `FUN_0085f070`
- Appends the new widget into the parent object's child linked list via `+0x54/+0x58`.

Interpretation:

- This is the clearest evidence yet that the original UI is assembled from a family of runtime
  widget classes, not from a declarative layout blob.

#### `FUN_00849c8d` — base UI element constructor

- Builds the common `0x144`-byte widget object with vtable `00943f40`.
- Stores flags, rectangle bounds, parent pointer, depth, and callback slots.
- Initializes child list links, local handler table storage, and default state fields.
- If `(flags & 1) != 0`, triggers additional setup through `FUN_008500f9()`.
- Immediately posts event `0x15` to the new widget via `FUN_008503cc(...)`.

Interpretation:

- This appears to be the fundamental base widget / panel object used by the rest of the UI
  system.

#### `FUN_0084b186` / `FUN_0084b2de` — attach widget visuals

Both functions attach a resolved primitive object to a widget and invoke that primitive's virtual
method at `+0x0c` with a small render/setup payload:

- `FUN_0084b186(widgetVisual)` stores the primitive at widget `+0x98`
- `FUN_0084b2de(widgetVisual)` stores the primitive at widget `+0x9c`

Interpretation:

- Widgets can own at least two distinct visual primitive layers, likely foreground/background or
  frame/content style slots.

#### `FUN_00503090` — `!cbut`-backed button widget helper

- Allocates a `0x1a8` widget object via `FUN_00512330`.
- Resolves `!cbut` through `FUN_00851fbf(s__cbut_009b1fd8)`.
- Attaches it as the widget visual via `FUN_0084b186(...)`.
- Selects a theme entry from the `DAT_00a0cf04` table when `param_3 < 0xe`.
- Writes a callback / payload pointer to widget offset `+0x90`.

Interpretation:

- This is a strong candidate for a generic clickable button constructor used throughout the
  original menus.

#### `FUN_00501e70` — `lolight`-backed label / lowlight panel helper

- Allocates a `0x1bc` widget object via `FUN_00514f20`.
- Configures text / resource data with `FUN_00515350(param_5)`.
- Chooses a theme entry from `DAT_00a0cf04` when `param_2 < 0xe`.
- Stores content dimensions through `FUN_0085854c(param_3, param_4 - 1)`.
- Resolves and attaches `lolight` via `FUN_00851fbf(s_lolight_009b19a4)` and `FUN_00858808(...)`.

Interpretation:

- This appears to build a text-bearing lowlight panel / label control, likely a common decorative
  field used in menus and dialogs.

#### `FUN_00518ed0` — random-seeded `lolight` root panel helper

- Lazily allocates a `0x144` base widget with `FUN_00849c8d(0, 1, rand*rand+rand, ...)`.
- Attaches `lolight` as its main visual through `FUN_0084b186(...)`.
- Writes a callback / user value into slot `0` via `FUN_0084c7ee(0, in_ECX)`.
- Optionally stores `param_2` into the helper object itself.

Interpretation:

- This looks like another `lolight`-style helper, probably for a simple framed panel or root
  decorative widget with an associated owner/context pointer.

#### `FUN_00508a70` — toolbar/delete-widget primitive helper

- Rejects resource names beginning with `!`, then special-cases `w_small_shadow.md2`.
- Also probes delete-themed texture sets including:
  - `tb_delete*.tga`
  - `tb_bombdelete*.tga`
- Builds one or two `0x88` primitive objects and registers them through `FUN_00851e47(...)`.

Interpretation:

- This is likely part of the UI tool/toolbar icon pipeline rather than a full dialog/window
  constructor.

### Higher-level modal dialog helpers

The `0050afc0`–`0050b520` cluster appears to sit above the generic widget layer and below the
screen system, building shared modal dialog shells and localized prompt content.

#### `FUN_0053ee30` — localized modal dialog presenter

- Destroys any previous modal widget in `DAT_00a5ea2c`.
- Creates a content widget via `thunk_FUN_004f4470(...)`.
- Measures a provided localized text block via `thunk_FUN_005186d0(...)`.
- Recenters the dialog rectangle around the screen midpoint.
- Allocates a `0x1a8` dialog visual object via `thunk_FUN_00515dc0`.
- Applies a themed dialog skin and invokes the content widget's vtable `+0x28` method with the
  prepared text/content.

Interpretation:

- This is a shared message / modal popup presenter used by higher-level UI code once text and
  flags have already been prepared.

#### `FUN_0050afc0` / `FUN_0050b330` — localized prompt dialog wrappers

Shared behavior:

- Tear down or suspend several existing in-game UI layers.
- Clear root widgets `DAT_00a60110` / `DAT_00a60114`.
- Create a fresh base widget with `FUN_0084be91(1,1,0x7472,...)`.
- Resolve a localized string ID through `FUN_008935a0(...)`.
- Format it into `DAT_00a4e56c` when language resources are available.
- Present it through `thunk_FUN_0053ee30(...)`.

Differences:

- `FUN_0050afc0` uses string ID `0x399` or `0x39a` depending on the boolean parameter.
- `FUN_0050b330` uses string ID `0x39b`.

Interpretation:

- These are likely specific modal prompt helpers, probably confirmation / warning / status dialogs
  that differ only by localized message ID and a small behavior flag.

#### `FUN_0050b520` — centered framed dialog shell helper

- Measures a text/resource block from `u_v_8_88_009b2484`.
- Creates a centered base widget with explicit bounds.
- Allocates a `0x1a8` visual object via `FUN_00512330` and attaches it as a secondary visual.
- Applies a theme entry from `DAT_00a0cf94 + DAT_00a0ceec * 0x150`.
- Sets the dialog title/resource to `u_v_2_0_009b2474`.

Interpretation:

- This appears to be a reusable centered framed window / shell helper, likely used by one of the
  modal or menu families.

#### `FUN_00550bd0` / `FUN_00550cc0` — modal widget visibility toggle

- `FUN_00550cc0` returns state flag `DAT_00a6015c`.
- `FUN_00550bd0` toggles that state and lazily creates or destroys widget `DAT_00a60118`.
- When enabling, it creates a base widget with token `0xddf22` and binds callback `LAB_00404840`.

Interpretation:

- This looks like a small show/hide toggle for a transient overlay widget rather than a whole
  screen.

### Thin wrapper entry points

Several nearby exported/registered functions are now confirmed to be just thin wrappers around the
real UI helpers:

- `FUN_004f7f60` calls `thunk_FUN_0050a210()` then clears three globals via `thunk_FUN_0050f5a0()`
- `FUN_004f8d80` forwards directly to `thunk_FUN_0050afc0(...)`
- `FUN_004f8db0` forwards directly to `thunk_FUN_0050b330(...)`
- `FUN_0050f5a0` itself only zeros `DAT_00a595f8/5fc/600`

Interpretation:

- The meaningful UI behavior for this cluster still lives in the `0050a210`, `0050afc0`, and
  `0050b330` bodies already documented above; the `004f7f60` / `004f8d80` / `004f8db0` layer is
  just a call-routing veneer.

#### `thunk_FUN_004e7060` / `thunk_FUN_004e74f0`

- Both wrap a shared base initializer `thunk_FUN_004e6550(param_1)`.
- `004e7060` then installs vtable `0093b9a8`.
- `004e74f0` installs vtable `0093b9d4`.

Interpretation:

- These appear to be two closely related `0x88`-byte UI primitive/widget object classes.
- `004e7060` is used by the generic primitive bundle path.
- `004e74f0` is used by the slider-specific path, so it is likely a more specialized widget class.

Overall conclusion:

- The original UI definition is hybrid:
  - **structure / behavior** in executable code
  - **visual primitives** in reusable assets (`ui.wad` / `Data/ui/*.MD2`, matching textures)
- We still do not have evidence for a standalone declarative layout file format, but we now do have
  concrete proof of an asset-backed widget primitive layer.

#### `FUN_00508d40` — UI primitive preload from `data\\ui\\here2000.txt`

- Calls `thunk_FUN_00455910()` to resolve/open `data\\ui\\here2000.txt`.
- Iterates entries via `thunk_FUN_0044e140()` / `thunk_FUN_0044d370()`.
- For each token, builds a candidate stem/path via `thunk_FUN_00508f20(...)`.
- Tries three primitive/widget loaders in order:
  - `thunk_FUN_005082d0()` for the generic primitive bundle path
  - `thunk_FUN_00508860()` for slider primitives
  - `thunk_FUN_00508a70()` for delete/bomb-delete toolbar primitives
- Returns the number of failed entries.

Interpretation:

- This is not an options dialog constructor.
- It is the preload/bootstrap path for the reusable UI primitive asset set, using the text list in
  `data\\ui\\here2000.txt` as the source of truth.
- The current repo snapshot does not include `here2000.txt`, but the extracted primitive assets it
  appears to enumerate are present under `extracted/Data/ui/`, including `!window.MD2`,
  `!tooltip.MD2`, `!slider.MD2`, `!optionbox.MD2`, `!tablist.MD2`, and the delete toolbar assets.

### `qickload.txt` manifest evidence

A second extracted text manifest gives more executable-side context for how the UI asset set is
grouped on disk:

- `extracted/Data/ui/qickload.txt` is present in the repo snapshot and contains **172** asset
  entries.
- Its contents include not only the generic primitives above, but also a much broader UI set:
  - generic primitives: `!cbut`, `!frame`, `!list`, `!optionbox`, `!slider`, `!tablist`,
    `!tooltip`, `!window`, `!window_s`
  - bottom-bar gizmos: `giz_attract`, `giz_finance`, `giz_maps`, `giz_message`, `giz_park`,
    `giz_staff`, `giz_visitors`
  - left-toolbar tools: `tb_camera`, `tb_delete`, `tb_path`, `tb_pointer`, `tb_postcard`
  - attract/staff/visitor tabs: `tab_arides`, `tab_ashops`, `tab_asshows`, `tab_afacility`,
    `tab_afeatures`, `tab_s*`, `tab_v*`
  - standard buttons/widgets: many `b_*` entries including `b_options`, `b_options2`, `b_close`,
    `b_cancel`, `b_okay`, `b_play`, `b_fire`
  - other UI helpers: `checkbox`, `filebox`, `filetab`, `firstperson`, `toolbox`, `viewfinder`,
    `datebox`

Executable string evidence ties this manifest family to a distinct quickload path:

- `OGData/Game.exe` contains path patterns `%s\\%s\\qickload.txt` and `%s\\%s\\%s\\qickload.txt`.
- Nearby strings include:
  - `Could not find ride '%s' - check registry paths and quickload indexes`
  - `WARNING!  Quickloading currently requires qickload.txt files in both or none directories - this ride will likely not get animations`

Interpretation:

- `qickload.txt` appears to be a broader quickload/preload manifest mechanism than `here2000.txt`,
  likely used to enumerate MD2-backed assets for a directory or object family.
- Because the warning strings reference ride lookup and animation quickload behavior, this should
  not be conflated with the narrower `here2000.txt` primitive bootstrap path above.
- Even so, it is strong evidence that the original UI art families (`giz_*`, `tb_*`, `tab_*`,
  `b_*`, generic primitives) were grouped and discoverable through executable-managed manifest
  lists rather than by ad-hoc one-off loads alone.

### Executable-backed MD2 UI families

Without using the current OpenTP runtime as evidence, the original executable plus extracted asset
manifests already support two concrete MD2-backed UI families that matter for gameplay screens.

#### Attract / build family

Confirmed from extracted `Data/ui` assets and `qickload.txt` membership:

- bottom gizmos:
  - `giz_attract`
  - `giz_finance`
  - `giz_maps`
  - `giz_message`
  - `giz_park`
  - `giz_staff`
  - `giz_visitors`
- build/tool palette:
  - `tb_pointer`
  - `tb_path`
  - `tb_delete`
  - `tb_camera`
  - `tb_postcard`
- attract-category tabs:
  - `tab_arides`
  - `tab_ashops`
  - `tab_asshows`
  - `tab_afacility`
  - `tab_afeatures`
- related buttons:
  - `b_options`
  - `b_options2`

Confirmed supporting evidence:

- `OGData/Game.exe` contains direct strings for `tb_delete.md2` plus the matching
  `tb_delete*.tga` / `tb_bombdelete*.tga` family.
- `FUN_00508a70` is already tied to delete/bomb-delete toolbar primitive loading.
- `qickload.txt` membership shows these attract/build stems were part of a larger executable-known
  MD2 manifest set, not isolated loose files.

Inference:

- This is strong evidence for a distinct gameplay build/toolbar asset family, but not yet enough to
  prove the exact final screen layout or which constructor binds each individual gizmo/tab/button.

#### Staff / employee family

Confirmed from extracted `Data/ui` assets and `qickload.txt` membership:

- staff category tabs:
  - `tab_scleaner`
  - `tab_sengnr`
  - `tab_sentertnr`
  - `tab_sgardenr`
  - `tab_sguard`
  - `tab_sscientst`
- staff category buttons/icons:
  - `b_scleaner`
  - `b_sengnr`
  - `b_sentertnr`
  - `b_sgardener`
  - `b_sguard`
  - `b_sscientst`
- roster/detail visuals:
  - `mugshot`
  - `playerbox`
  - `staffass`
  - `staffinlay`
  - `effort`
  - `effortslid`

Confirmed supporting evidence:

- `OGData/Game.exe` contains the string `effort`.
- These stems are present in the same extracted manifest family as the generic primitives, tabs,
  and standard buttons.

Inference:

- This is strong evidence for a dedicated staff/employee UI family built from MD2 widgets and
  overlays.
- It does not yet prove whether the staff screen was a single dialog, a tab inside another screen,
  or a hybrid overlay/dialog flow.

#### Construction model supported by executable evidence

Confirmed:

- The UI system builds runtime widget objects in code (`FUN_0084be91`, `FUN_00849c8d`).
- Visual primitives are registered/resolved by stem (`FUN_00851e47` / `FUN_00851fbf`).
- Visuals are attached to widgets as primary/secondary layers (`FUN_0084b186`, `FUN_0084b2de`).
- Generic primitive stems such as `!window`, `!tooltip`, `!tablist`, `!slider`, `!optionbox`,
  and `!cbut` are part of that system.

Inference:

- The attract/build and staff/employee MD2 families above were almost certainly composed through
  the same widget-plus-primitive pipeline, rather than being hardcoded as one-off fullscreen meshes.
- The exact composition tree for those families still needs more function-level decompilation before
  it can be stated as confirmed.

### Options/config-backed setting blocks

While this is still not the actual options-screen constructor, the executable does contain explicit
defaults, dirty-state tracking, and serialized option/config blocks that strongly match the
original in-game settings menus.

#### `FUN_00459520` — initialize config/settings defaults

- Seeds a settings object with default booleans for graphics/gameplay options.
- Defaults `GameSpeed` to `100`.
- Seeds zoom/FPS clip defaults (`mZoomMin`, `mZoomMax`, `mFPSClip`).
- Copies the current values into a shadow/original block at `+0x17`.
- Applies `safemode` overrides from the command line/config list if present.

Interpretation:

- This is the baseline config/options default initializer, not a UI function.
- The duplicated block explains why later code can compare current vs original values and decide
  whether graphics/device changes require a stronger apply/restart path.

#### `FUN_004596e0` — compare config changes and raise apply/restart flags

- Compares current values against the shadow/original copy initialized by `FUN_00459520`.
- Calls `FUN_00459d80()` when the graphics-device selection changed.
- Raises a change-severity word at `+0xd4`:
  - `1` for lighter device/display changes
  - `2` for heavier changes
- Sets bit `1` in the flag word at `+0xd8` when resolution/fullscreen-range changes are detected.

Interpretation:

- This is the settings dirty-state / “what kind of apply is needed?” evaluator.
- It is strong evidence that the original options flow distinguished between lightweight runtime
  changes and changes that required a more disruptive renderer/device refresh.

#### `FUN_0045a130` — gameplay/options settings block serialize

Reads/writes a settings block containing confirmed option keys:

- `SpeechVolume`
- `MovieVolume`
- `AdvisorOn`
- `TutorialOn`
- `TooltipsOn`
- `ConfirmDeleteOn`
- `RMBScrollOn`
- `RMBCancelOn`
- `IsometricOn`
- `AnimateMenus`
- `GameSpeed`
- one additional 1-byte option at `009adce0` (string not yet resolved cleanly)
- `mZoomMin`
- `mZoomMax`
- `mFPSClip`
- `MusicEnabled`

Interpretation:

- This is a strong match for the original gameplay/options menu backing store.
- It confirms that several options already discussed for OpenTP were real shipped settings in the
  original game.

#### `FUN_0045aa10` — graphics/audio settings block serialize

Reads/writes a second settings block containing confirmed option keys:

- resolution fields
- `VideoCard`
- `MovieVolume`
- `SoundQuality`

It also logs `Set Resolution: %d` during load.

Interpretation:

- The original options system appears split into at least two persisted blocks:
  gameplay/UI behavior settings and graphics/audio settings.
- This is consistent with a tabbed or multi-page options UI, even though the concrete dialog
  constructor still needs tracing.

#### `FUN_0045b310` / `FUN_0045b1d0` — config file load/save wrappers for graphics block

- `FUN_0045b310`:
  - initializes defaults via `FUN_00459520()`
  - opens the target file
  - reads a leading block length
  - passes the payload to `FUN_0045aa10(..., load=0, ...)`
- `FUN_0045b1d0`:
  - opens/creates the target file
  - writes a leading block length of `1`
  - passes the stream to `FUN_0045aa10(..., load=1, ...)`

Interpretation:

- These are config persistence wrappers around the graphics/audio settings block.
- They should be understood as config file I/O, not the options UI itself.

#### `FUN_004597c0` / `FUN_00459d80` — apply graphics config and detect renderer-impacting changes

- `FUN_004597c0`:
  - runs `FUN_004596e0()` first to classify pending changes
  - may trigger renderer/device teardown-reinit paths when the change severity requires it
  - persists the graphics block back through `FUN_0045aa10(..., save)`
  - reapplies time scale / runtime toggles after the renderer side settles
- `FUN_00459d80`:
  - probes the selected display/device mode
  - compares probed values against globals like `DAT_00a03a84`, `DAT_00a03aac`, `DAT_00a03ab4`
  - upgrades the same change-severity word when renderer-impacting differences are detected

Interpretation:

- This is the “apply graphics settings” path, not the options menu constructor.
- It further confirms that the original game treated some option changes as simple runtime updates
  and others as renderer/device changes.

### Concrete options dialog structure

The options UI is no longer just inferred from config serialization. The `0055e4d0`–`005615b0`
cluster is now strong evidence for a real three-tab options dialog with page-specific builders and
event handlers.

### Current OpenTP options-menu mapping

The current Godot runtime has a working shared `OptionsMenuDialog` opened from `PauseMenu`, but it
is still an approximation of the original options flow rather than a one-to-one recreation.

Observed current runtime structure:

- `scripts/Runtime/UI/PauseMenu.cs` provides the pause overlay/menu and opens
  `scripts/Runtime/UI/OptionsMenuDialog.cs`.
- `OptionsMenuDialog` currently exposes **five** tabs: `Graphics`, `Sound`, `Game`, `Language`,
  and `Keyboard`.
- The original executable evidence in this page still points to a **three-tab** options dialog
  (`FUN_005615b0` with tab IDs `0x17363`–`0x17365`).

Current mapping against confirmed original settings:

| Current OpenTP control | Current runtime status | Closest original/decompiled counterpart |
|------------------------|------------------------|-----------------------------------------|
| `Fullscreen`, `VSync`, `Graphics quality` | implemented and applied | graphics/display page approximation |
| `Master volume`, `Music volume`, `UI volume` | implemented and applied | audio/settings page approximation |
| `Effects volume` | persisted in config/UI but not currently applied to a runtime bus/system | likely part of original sound page, but still incomplete in OpenTP |
| `EnableAdvisor`, `Tooltips`, `Confirmations`, `Animate menus`, `GameSpeed` | implemented and persisted | directly matches confirmed gameplay/UI settings block members |
| `Rotation mode`, `Scrolling mode` | implemented for current camera behavior | OpenTP-specific approximation, not yet tied to a confirmed original control label |
| `Language` | persisted only; runtime translation hooks still incomplete | original game definitely had language-dependent resources, but this tab is an OpenTP convenience layer |
| `Keyboard` | display-only placeholder; rebinding not implemented | OpenTP-only placeholder, not from current decompilation evidence |

Important current caveats from code:

- `GameOptions.Apply()` currently applies game speed via `Engine.TimeScale`, not through the
  level-local `LevelLoader.GameSpeedMultiplier` path.
- `GameOptions.Apply()` updates music and UI sound volume on discovered runtime nodes, but does not
  currently route `EffectsVolumePercent` anywhere.
- The shared Godot options dialog is used for both `Theme Park Inc` and `Theme Park World`, while
  the original executable evidence documented here is still centered on the TPI screen/dialog
  system.

### Current OpenTP HUD / pause-menu mapping

The gameplay HUD/build layers are now close enough to the extracted asset set to map them more
concretely against the decompiled toolbar/widget evidence:

| Current runtime element | Current implementation | Original/decompiled connection |
|-------------------------|------------------------|--------------------------------|
| `IncBottomBar` | uses `giz_*` texture stems and a centered bottom gizmo strip | consistent with original bottom toolbar/gizmo asset family |
| `IncToolPalette` | uses `tb_*` stems for pointer/path/delete/camera/postcard tools | strong match for the original toolbar/delete-widget asset path described around `FUN_00508a70` |
| `IncAttractDialog` | tabbed catalog, preview viewport, custom tab textures, texture-backed header cells | modern Godot reconstruction of a primitive-backed dialog/catalog family |
| `PauseMenu` quick pause | text-only overlay with BIGLA font | functional approximation, not yet tied to confirmed original widget primitives |
| `PauseMenu` full menu | text-button list with Godot style boxes | functional approximation, not yet a primitive-faithful recreation |

Observed current caveats:

- `IncAttractDialog` uses original texture stems and a preview of the extracted UI window asset,
  but its layout is still authored directly in Godot containers rather than through a recreated
  primitive/widget registry.
- `PauseMenu` and `OptionsMenuDialog` currently favor readable modern Godot controls over
  primitive-faithful `!window` / `!cbut` / `!optionbox` composition.
- Extracted assets include additional stems such as `giz_message`, `b_options`, and `b_options2`
  that are not yet obviously wired into the current runtime menus.

#### `FUN_005615b0` — options dialog shell / tab host

- Lazily creates a root dialog object and initializes top-level UI state.
- Creates three tab buttons with control IDs:
  - `0x17363`
  - `0x17364`
  - `0x17365`
- Calls three page builders in sequence:
  - `FUN_0055f2c0()`
  - `FUN_0055fdd0()`
  - `FUN_00560720()`
- Builds additional title/heading widgets and selects one of the tab content roots by default.

Interpretation:

- This is the clearest options-dialog shell found so far.
- The original options UI is tabbed, not a single flat settings page.

#### `FUN_0055e4d0` — options tab-switch event handler

- Handles widget event `0x101` (selection-style event) for the three tab IDs:
  - `0x17363`
  - `0x17364`
  - `0x17365`
- Swaps the active page root stored in `DAT_00a64b6c` to one of the three page objects:
  - `DAT_00a64b78`
  - `DAT_00a64b70`
  - `DAT_00a64b74`

Interpretation:

- This is the tab-selection callback for the options dialog shell above.

#### `FUN_0055ed00` — options dialog root event handler

- Handles top-level widget event `0x100`.
- Control ID `0x17367` triggers:
  - `FUN_004597c0()` (`Config_ApplyGraphicsSettings`)
  - runtime time-scale refresh through `thunk_FUN_0041c000(...)`
  - an additional refresh path when `DAT_00a10218 == 0`
- Control ID `0x17319` and sentinel `-2` trigger UI-state reset paths instead.
- Event `0x14` toggles a separate mode/overlay path.

Interpretation:

- This appears to be the root options/pause-dialog callback.
- `0x17367` is the strongest current candidate for the dialog’s “Apply” action.

#### `FUN_0055f2c0` — options page A builder (graphics/display-style page)

- Builds a page rooted around control groups `0x1732d`–`0x17342`.
- Creates several option/radio groups and two slider-like controls:
  - `0x1733b`
  - `0x1733f`
- Uses current globals:
  - `DAT_00a101e0`
  - `DAT_00a101e4`
  - `DAT_00a101e8`
  - `DAT_00a101ec`
  - `DAT_00a10230`

Interpretation:

- This page is tied to graphics/display-style configuration.
- Exact field labels are still partially unresolved, but the linked handlers below confirm it owns
  several renderer/display choice controls rather than gameplay checkboxes.

#### `FUN_0055ef70` — options page A event handler

- Handles:
  - event `0x800` by delegating to `FUN_0055e890(...)`
  - event `0x101` for radio IDs `0x1733d/0x1733e` and `0x17341/0x17342`
- Updates config globals through:
  - `thunk_FUN_00459cc0(...)`
  - `thunk_FUN_00459d20(...)`

Interpretation:

- This is the event handler for the graphics/display-style page built by `FUN_0055f2c0()`.

#### `FUN_0055e890` — options page A slider/selection updater

- Handles control IDs:
  - `0x1733b`
  - `0x1733f`
- Maps slider positions into discrete option states through:
  - `thunk_FUN_00459d50(...)`
  - `thunk_FUN_00459ce0(...)`
- Refreshes adjacent label widgets with localized string IDs:
  - `0x321`–`0x323`
  - `0x31b`–`0x31d`

Interpretation:

- This confirms page A includes at least two slider-backed/discrete-choice controls whose labels
  are updated live.

#### `FUN_0055fdd0` — options page B builder (audio/volume page)

- Builds a page rooted around control groups `0x1731c`–`0x1732b`.
- Creates four numeric slider controls:
  - `0x17328`
  - `0x17329`
  - `0x1732a`
  - `0x1732b`
- Initializes them from:
  - `DAT_00a10214`
  - `thunk_FUN_00459660()`
  - `thunk_FUN_00459680()`
  - `thunk_FUN_004596a0()`

Interpretation:

- This is strongly consistent with an audio/volume settings page.
- Each slider is displayed as a numeric percentage-style label beside its control.

#### `FUN_0055ea10` — options page B slider updater

- Handles IDs `0x17328`–`0x1732b`.
- Updates the underlying config values through:
  - `thunk_FUN_0045ba40(...)`
  - `thunk_FUN_0045b9a0(...)`
  - `thunk_FUN_0045b9e0(...)`
  - `thunk_FUN_0045ba00(...)`
- Rewrites the visible numeric label text after each change.

Interpretation:

- This is the event/update helper for the audio/volume page above.

#### `FUN_00560720` — options page C builder (gameplay page)

- Builds a page rooted around control groups `0x17344`–`0x17361`.
- Creates one bounded slider:
  - `0x1735e`, displayed through label `0x17361`
  - clamped to `10..400`
- Creates several checkboxes/radio groups:
  - `0x17353`
  - `0x17354`
  - `0x17355`
  - `0x1735c`
  - `0x1735d`
  - `0x17357/0x17358`
  - `0x1735a/0x1735b`
- Initializes them from globals:
  - `DAT_00a10210`
  - `DAT_00a10218`
  - `DAT_00a1021a`
  - `DAT_00a1021b`
  - `DAT_00a1021c`
  - `DAT_00a1021e`
  - `DAT_00a1021f`
  - `DAT_00a10220`

Interpretation:

- This is a gameplay/options page.
- The `10..400` slider is a strong match for game-speed style configuration.
- The boolean/radio controls align well with the already confirmed gameplay/UI setting block.

#### `FUN_0055f0e0` — options page C event handler

- Handles:
  - event `0x100` for several checkbox IDs
  - event `0x101` for radio groups
  - event `0x800` for the bounded `10..400` slider
- Updates gameplay/UI globals:
  - `DAT_00a10218`
  - `DAT_00a1021a`
  - `DAT_00a1021b`
  - `DAT_00a1021c`
  - `DAT_00a1021e`
  - `DAT_00a1021f`
  - `DAT_00a10220`
  - `DAT_00a10210`

Interpretation:

- This is the concrete gameplay-page callback.
- Together with `FUN_00560720()`, it is the strongest current evidence for the original game’s
  gameplay/options tab structure.

### Camera_PathFollow — `0x00488230`

Full decompilation in **`docs/decompile/subsystem-camera.md`**.

Per-frame camera path/ride-follow constraint update. Reads `DAT_00a25634` (flags) to determine
active constraint mode. Applies X/Z target clamping with optional sine-table yaw rotation (bit
0x2000). For ride-follow mode (bit 0x100), advances the camera's path node when the tile changes
and updates the audio delta accumulator. Does **not** perform spline interpolation — world-space
lerp happens in `Camera_Update` + `SetCamera` earlier in the frame.

RSE `EVENT 2` triggers ride-follow: sets `DAT_00a256a8` to the ride entity, sets flag bit 0x100,
and initialises constraint range globals. See `subsystem-camera.md §6` for the full EVENT 2 mapping.

| Global | Role |
|--------|------|
| `00a4390c` | Sine table (4096 entries) |
| `00a43908` | Sine table index mask |
| `00a43904` | Sine table scale |
| `00a14c34` | Camera / view object |
| `00a25634` | Camera path flags (full bit table in subsystem-camera.md §2) |
| `00a25548` | Camera path target X (tile units) |
| `00a2554c` | Camera path target Z (tile units) |
| `00a255b0` | Active ride entity (constrain modes 1/2/4) |
| `00a256a8` | Active ride entity (ride-follow mode 0x100) |
| `00a2550c` | Camera mode word (1=walk, 2=ride-follow, 4=free-scroll…) |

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
- Interpolation calls: `Ride_PosInterp(delta * _DAT_0093f12c)`, `FlyingRide_PeepGroupInterp(delta * _DAT_0093f128)`, `Entity_PosInterp(delta * _DAT_0093be54)`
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
| `0093f12c` | `Ride_PosInterp` fractional scale (ride entity smoothing) |
| `0093f128` | `FlyingRide_PeepGroupInterp` fractional scale (flying-ride peep smoothing) |
| `0093be54` | `Entity_PosInterp` fractional scale (peep/staff entity smoothing) |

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
