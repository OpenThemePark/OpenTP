---
title: Startup Subsystem
summary: Pre-init and post-init startup sequence for Game.exe. Language loading, screen registration, resolution detection, window creation, and D3D setup.
kind: reference
status: active
audience: both
last_verified: 2026-04-20
source_paths:
  - OGData/Game.exe
related:
  - index.md
  - entry-winmain.md
  - subsystem-gameloop.md
---

# Startup Subsystem

## Overview

Game startup runs in two phases separated by the WinMain loop bit2 flag (`DAT_00a2c9f4`).

**Phase 1 (pre-init):** Runs on the first WinMain loop iteration. All of these complete synchronously:

| Order | Address | Name | Role | Confidence |
|-------|---------|------|------|------------|
| 1 | `004468e0` | `Language_Init` | Load 30+ string tables from `Data\Language\` | confirmed |
| 2 | `00428d70` | `GameScreens_Register` | Register 14 game screen objects (0x40–0x50 bytes each) | confirmed |
| 3 | `004aaf90` | `NullFunc_004aaf90` | No-op (empty function) | confirmed |
| 4 | `00497380` | `Memory_PreAlloc` | Pre-allocate 4KB heap via `FUN_004dc860(0x1000)` | likely |
| 5 | `004973a0` | `Resolution_Detect` | Detect and set screen width/height globals | confirmed |
| 6 | `004486b0` | `UI_SetSizeTier` | Map width → detail tier 0–4, store at `(this+4)` | confirmed |
| 7 | `00497a30` | `NullFunc_00497a30` | No-op (empty function) | confirmed |
| 8 | `004a0510` | `Window_Create` | Create Win32 window + D3D init | confirmed |
| 9 | `006a1400` | `Game_PostInit` | Full renderer init, load `data_init`, set start screen | confirmed |

After step 9: `DAT_00a2c9f4 |= 4` — phase 2 begins.

**Phase 2 (game loop):** Every frame after bit2 is set:

| Address | Name | Role |
|---------|------|------|
| `00755c70` | `OnlineManager_Initialize` | Initializes allocated storage at `004b5bed`; NEWS/FTP strings `009e96e0`, `009e96bc` |
| `00756e10` | `OnlineManager_UploadTick` | `004b5bfe` uses the manager stored at `00bfe21c`; checks +104h and +324h |
| `006a1e10` | `GameLoop_Tick` | Frame timing + screen dispatch via `(*DAT_00b8ac34)()` |

---

## Language_Init — `0x004468e0`

`__fastcall`, receives text resource object in ECX. Called via thunk from WinMain.

Loads from `Data\Language\` using language index `DAT_00a03b14` (0–7 map to different font sets):

### String tables loaded (IDs in hex)

| Member field | Table name | ID |
|---|---|---|
| `+0x1c0` | *(unicode→MB)* | — |
| `+0x1bf` | *(MB→unicode)* | — |
| `+0x1c1` | mShortcutKeys (KEYBOARD) | 0x40b |
| `+0x1c2` | mErrorMsgs (ERRORMSG) | 0x3e9 |
| `+0x1c3` | mIngredients (INGREDIENT) | 0x3ea |
| `+0x1c4` | mTagSystem (TAG_SYSTEM) | 0x3eb |
| `+0x1c5` | mUIText (UITEXT) | 0x3ef |
| `+0x1c6` | mUIHelpText (UIHELPTEXT) | 0x3fb |
| `+0x1c7` | mUIThoughts (THOUGHTS) | 0x3ec |
| `+0x1c8` | mUIKidStates (KIDSTATES) | 0x3ed |
| `+0x1c9` | mUIStaffStates (STAFFSTATES) | 0x3ee |
| `+0x1ca` | mHandymanNames (HANDYMAN_NAMES) | 0x401 |
| `+0x1cb` | mGardenerNames (GARDENER_NAMES) | 0x402 |
| `+0x1cc` | mMechanicNames (MECHANIC_NAMES) | 0x403 |
| `+0x1cd` | mEntertainerNames (ENTERTAINER_NAMES) | 0x404 |
| `+0x1ce` | mGuardNames (GUARD_NAMES) | 0x405 |
| `+0x1cf` | mResearcherNames (RESEARCHER_NAMES) | 0x406 |
| `+0x1d0` | mFemaleNames (FEMALE_NAMES) | 0x407 |
| `+0x1d1` | mStaffTypes (STAFF_TYPES) | 0x40a |
| `+0x1d2` | mLenderNames (LOANNAMES) | 0x409 |
| `+0x1d3` | mChatCommands (CHAT_COMMANDS) | 0x3fc |
| `+0x1d4` | mObjectNames (OBJECT_NAMES) | 0x3fe |
| `+0x1d5` | mObjectDescriptions (OBJECT_DESC) | 0x3ff |
| `+0x1d6` | mObjectTypeNames (ITEMTYPES) | 0x408 |
| `+0x1d7` | mThemeNames (THEMENAMES) | 0x3fd |
| `+0x1d8` | mAbilities (ABILITIES) | 0x3f1 |
| `+0x1d9` | mObjectiveDesc (MISSION_DESC) | 0x3f2 |
| `+0x1da` | mGotPromoObjectiveDesc (MISSION_DESC_GOTPROMO) | 0x3f3 |
| `+0x1db` | mOperation (OPERATION) | 0x3f4 |
| `+0x1dc` | mPromotions (PROMOTIONLEVELS) | 0x3f0 |
| `+0x1dd` | mChallengeTitles (CHALLENGE_TITLES) | 0x3f7 |
| `+0x1de` | mStatTitles (STAT_TITLES) | 0x3fa |
| `+0x1df` | mChallengeSpecific (CHALLENGE_SPECIFIC) | 0x3f9 |
| `+0x1e0` | mChallengeGeneric (CHALLENGE_GENERIC) | 0x3f8 |
| `+0x1e1` | mObjectiveComplete (OBJECTIVE_COMPLETE) | 0x3f5 |
| `+0x1e2` | mTOTD (tip of the day) | 0x40c |
| `+0x1e3` | mMonths | 0x3e8 |

Font tables loaded per language (5 language sets, each 12–14 font entries with IDs `0x40d`–`0x42f`).

Text resource helpers:
| Address | Name |
|---------|------|
| `00893910` | `TextRes_Open` |
| `00893990` | `TextRes_SetLanguage` |
| `00893bc0` | `TextRes_LoadMBtoUnicode` |
| `00893c10` | `TextRes_LoadUnicodeToMB` |
| `00893c70` | `Language_BindTable` (type 3 → 00896320; otherwise outputs −1 and 0, RET 12) |
| `00893cd0` | `TextRes_LoadFontTable` |
| `00893fe0` | `TextRes_Finalize` |

The text resource object is very large: string table handles start at `+0x700` (field `+0x1c0 * 4`), font handles lower.

---

## Resolution_Detect — `0x004973a0`

Sets `DAT_00a2c918` (screen width) and `DAT_00a2c8c8` (screen height).
Sets `DAT_00a2c9f4 |= 8` (bit3 = resolution ready).

Supported resolutions:

| Width | Height | Bits set |
|-------|--------|---------|
| 320 | 240 | dialog + bit `0x40000000` |
| 400 | 300 | dialog + bit `0x80000000` |
| 512 | 384 | lang 1, dialog bit `0x8`, or enum 0 |
| 640 | 480 | lang 2, dialog bit `0x10`=0, default |
| 800 | 600 | lang 3, dialog bit `0x20`, or enum 2 |
| 1024 | 768 | lang 4, dialog bit `0x40`, or enum 3 |
| 1280 | 1024 | lang 5, dialog bit `0x80`, or enum 4 |
| 1600 | 1200 | lang 6, dialog bit `0x100` |
| 2048 | 1536 | lang 7 |

Width/height are also scaled by float `_DAT_0093aa78` into:
- `DAT_00a2ba6c` (float width)
- `DAT_00a2c594` (float height)

---

## UI_SetSizeTier — `0x004486b0`

`__thiscall`. Maps screen width (`param_2`) → detail tier stored at `(this+4)`:

| Width range | Tier |
|-------------|------|
| < 513 | 0 |
| 513–640 | 1 |
| 641–800 | 2 |
| 801–1024 | 3 |
| ≥ 1025 | 4 |

---

## Window_Create — `0x004a0510`

Creates the Win32 application window and initializes Direct3D.

- `RegisterClassA` with class/title `"Theme Park Inc"` — **confirmed game window name**
- `CreateWindowExA(0, "Theme Park Inc", "Theme Park Inc", style, CW_USEDEFAULT, CW_USEDEFAULT, w, h, ...)`
  - Fullscreen: style `0x90000000` when `DAT_00a2ca84 & 1`
  - Windowed: style `0xcf0000` with `AdjustWindowRect`
- Window handle stored at `DAT_00a2c1e4`
- `ShowWindow(hwnd, SW_SHOW)` + `UpdateWindow(hwnd)`
- Initializes 4×4 identity matrix at `DAT_00b910d0`
- `thunk_FUN_006e0980(DAT_0093af14, 1000.0f, 90.0f)` — clip/FOV setup
- Detail quality set from `DAT_00a03a84` → `(DAT_00beb118 + 0x3120)` and `(DAT_00beb118 + 0x30f4)`
- Sound enabled from `DAT_00be2344`

---

## Game_PostInit — `0x006a1400`

One-shot. Runs once when phase 1 completes. Sets `DAT_00b8c028 = 1` (init done flag).

- **Build date: `Jan 5 2001 10:18:14`** (confirmed via format string)
- `GetTickCount()` → MSVC CRT `_srand` (`00870d2b`); this seeds the process-global `_rand` stream used by staff agency selection
- `00651c00` initializes the sound wrapper; `00652240`, `00652270`, `006522a0` stage mixer settings. See subsystem-sound.md.
- `FUN_00448b60("data_init", 500)` → `SplashScreen_Update(obj, "data_init", 500)` — splash screen state machine init
- Starting screen: `DAT_00b8b91c = 9` (normal) or `4` (dialog mode)
- Screen dispatch pointer: `DAT_00b8ac34 = DAT_00b8bc54` (or `bc40` for dialog)

---

## GameLoop_Tick — `0x006a1e10`

Called every frame from WinMain (phase 2). Returns flags OR'd into `DAT_00a2c9f4`.

```c
frameDelta = GetTickCount() - lastTick;
lastTick = GetTickCount();
if (initialized) {
    flags = (*currentScreenFn)();  // DAT_00b8ac34
    return flags;
}
return 0;
```

Key globals:
| Address | Role |
|---------|------|
| `DAT_00b86d68` | Frame delta (ms) |
| `DAT_00b86d6c` | Last tick timestamp |
| `DAT_00b8c028` | Init done flag (set in Game_PostInit) |
| `DAT_00b8ac34` | Current screen update function pointer |
| `DAT_00b8b91c` | Current screen index |
| `_DAT_00b8bf84` | Current FPS (float) |
| `_DAT_00a1022c` | Target FPS threshold |

---

## SplashScreen_Update — `0x006f89b0`

`__thiscall`. State machine for the `Data\Init\` splash/welcome screen sequence.

- `param_2` = language dir (defaults to `"english"`)
- `param_3` = init script dir (defaults to `"Data Init"`)
- `param_4` = step count (defaults to 500)
- Supports resolutions: 400, 512, 640, 800, 1024, 1280
- States 0–3: `DAT_00beac88`
  - 0: clear flags, call `FUN_006f84e0(0,0)` × 2, → state 1
  - 1: allocate 0x10, load `Data Init\splash` path
  - 2: allocate 0x10, load base path, compute float positions, → state 3, record `timeGetTime`
  - 3: allocate 0x10, load `Data Init\welcome` path
- Minimum 3-second display hold (`timeGetTime` delta ≥ 3000ms before cleanup)
- Screen paths follow pattern: `<DataInit>\<res>\splash_<lang><ext>`, `welcome_<lang><ext>`
