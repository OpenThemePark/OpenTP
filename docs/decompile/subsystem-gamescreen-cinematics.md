---
title: Game Screen Cinematics And ATM
summary: Attract tour mode, movie playback, and related screen-state flows for Game.exe.
kind: reference
status: active
audience: both
last_verified: 2026-04-26
source_paths:
  - OGData/Game.exe
related:
  - subsystem-gamescreen.md
  - subsystem-gamescreen-runtime.md
  - index.md
---

# Game Screen Cinematics And ATM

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
