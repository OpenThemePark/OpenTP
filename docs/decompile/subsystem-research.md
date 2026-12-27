---
title: Research System
summary: Research subsystem struct, tick state machine, progress/fatigue model, and named functions.
kind: reference
status: active
audience: both
last_verified: 2026-04-24
source_paths:
  - OGData/Game.exe
related:
  - index.md
  - subsystem-peep.md
  - subsystem-parkmap.md
---

# Research System

## Overview

Block 5 in `ParkMap_LoadSAM`. Despite the "Research" label, this block manages **all six staff
types** (Mechanic, Handyman, Entertainer, Guard, Researcher, Gardener). `Research_Init` (`0061bb30`)
creates the system struct. `Research_Tick` (`0061b620`) drives a per-staff-slot state machine.
`Staff_DispatchWork` (`0062d810`) is the shared entry point that routes to the correct per-type
work-finding tick.

The struct holds two 20-WORD item arrays (researched / available), a 7-slot category pool, and
per-staff state for salary, progress, fatigue, and navigation.

---

## Globals

| Global | Role |
|--------|------|
| `DAT_00a022cc` | Fatigue completion threshold (half = rest trigger) |
| `DAT_00a02254` | `AllStaffConstants.RestLevel` |
| `DAT_00a02258` | `AllStaffConstants.HappyHitCosNoRestArea` |
| `DAT_00a0225c` | `AllStaffConstants.HappyHitCosRoomInaccessible` |
| `DAT_00a02260` | `AllStaffConstants.MaxExperience` |
| `DAT_00a02270` | `AllStaffConstants.MinRecuperationRate` |
| `DAT_00a02274` | `AllStaffConstants.MaxRecuperationRate` |
| `DAT_00a02278` | `AllStaffConstants.MinHappinessRecuperationRate` |
| `DAT_00a0227c` | `AllStaffConstants.MaxHappinessRecuperationRate` |
| `DAT_00a0229c` | `AllStaffConstants.StaffRoomCapacity` |
| `DAT_00a02600/04` | Strike destination world coords (X/Z base) |
| `DAT_00a02608/0c` | Strike destination range (X/Z modulus for random offset) |
| `DAT_00a02418` | Tier bonus table A (stride 0x24; index = `+0x244 * 0x24`) |
| `DAT_00a0241c` | Tier bonus table B (same stride) |
| `DAT_0093ad1c` | Research decrement rate per tick (state 1) |
| `DAT_0093afc8` | Progress rate multiplier (no-staff path) |
| `DAT_0093e3b0` | Morale rate multiplier (no-staff path) |
| `DAT_0093b858` | Float constant 1.0 |
| `DAT_0093ac24` | Float constant 100.0 (progress/morale cap) |
| `DAT_0093a038` | Float constant 0.0 (floor) |
| `DAT_0093ad04` | Tier multiplier scale |
| `DAT_0093a238` | Progress rate constant |
| `DAT_00ae0128` | Event dispatch target (event 0xa9 = idle, 0xa8 = active) |

---

## Research System Struct Layout

Anchored at the block returned by `Research_Init`.

| Byte offset | Type | Role |
|-------------|------|------|
| +0x00 | DWORD | Type / block ID |
| +0x24 | WORD[20] | Researched item IDs (completed) |
| +0x4c | WORD[20] | Available item IDs (to research) |
| +0x1a0 | DWORD | Strike flag (0=normal, 1=on strike — "I'm fed up, I'm going on strike") |
| +0x1b4 | DWORD | **State machine** (see table below) |
| +0x210 | DWORD | Staff experience (see subsystem-peep.md) |
| +0x214 | DWORD | Monthly wage (`006265de..00626617`) |
| +0x230 | float | Research progress [0.0–100.0] (decremented each tick in state 1; advanced in state 3) |
| +0x234 | float | Secondary progress accumulator |
| +0x238 | float | Morale / experience float [0.0–100.0] |
| +0x23c | DWORD | State-dependent tick base (1 → 0: map tick; 0 → 0: zero); read by `Staff_CheckIdleWork` |
| +0x244 | DWORD | Researcher tier/specialty index (indexes into tier bonus tables) |
| +0x248 | SHORT | Rest area entity slot |
| +0x27c | SHORT | Research room entity slot |
| +0x27e | BYTE | Navigation flag |
| +0x24c | DWORD | Patrol zone min col |
| +0x250 | DWORD | Patrol zone min row (0062c490, first corner) |
| +0x254 | DWORD | Patrol zone max col (0062c490, second corner) |
| +0x258 | DWORD | Patrol zone max row |
| +0x2480 | — | 7-slot research category pool (stride 16 bytes) |
| +0x5d2 | SHORT | Guard: target entity slot |
| +0x5d4 | DWORD | Pay/timer value (Mechanic=ride-type pay; Handyman=game-tick timer) |
| +0x5d8 | SHORT | Primary navigation target (Mechanic=broken ride slot; Handyman=loo/bin slot; Guard=patrol dest; Gardener=plant slot) |
| +0x5dc | SHORT | Secondary navigation target (Handyman=bin slot; Guard=alternate patrol dest) |

---

## State Machine (`+0x1b4`)

| State | Meaning |
|-------|---------|
| 0 | Idle — fires event 0xa9; calls `Staff_CheckIdleWork` |
| 1 | Active research — fires event 0xa8; calls `Research_UpdateFatigue`; decrements `+0x230` by `DAT_0093ad1c` |
| 2 | Walking to rest area — calls `Research_TryRest` |
| 3 | Active with progress bonus — calls `Research_AdvanceProgress` |
| 4 | On strike — researcher walks to random position |
| 0x19 | Walking to research room |
| 0x1e | Blocked path to rest penalty state |
| 0x23 | Post-rest resume |

---

## Named Functions

| Address | Name | Confidence | Role |
|---------|------|------------|------|
| `0061bb30` | `Research_Init` | confirmed | Block 5 init: allocate struct; build 2×20-WORD item arrays at +0x24/+0x4c; 7-slot pool at +0x2480 |
| `0061b620` | `Research_Tick` | confirmed | Per-tick state machine; drives all states; calls sub-functions below |
| `0062ca10` | `Staff_CheckIdleWork` | shared idle gate | Dispatch work only when unsigned map tick exceeds adjusted +0x23c (see [probe](ride-speed-recorder.md)) |
| `0062bba0` | `Research_UpdateFatigue` | confirmed | Shared fatigue check for all staff types; if strike threshold exceeded → set `+0x1a0=1`, random walk; else → rest area (state 2) or research room (state 0x19) |
| `0062b3e0` | `Research_ProgressNoStaff` | likely | Update `+0x230` (progress) and `+0x238` (morale) using `(1 - experience/max)` factor when no staff assigned |
| `0062a1c0` | `Research_AdvanceProgress` | confirmed | State 3: advance `+0x230`, `+0x234`, `+0x238` with experience+tier terms; at 100.0 calls `Staff_DispatchWork` |
| `0062d810` | `Staff_DispatchWork` | confirmed | Route to per-type work tick by byte at `param+0x02` (4=Mechanic, 5=Handyman, 6=Entertainer, 7=Guard, 8=Researcher, 0x14=Gardener); then rest-area check |
| `005da3d0` | `Mechanic_FindWork` | confirmed | Find broken ride (`+0x5d8`=target slot); Advisor msg 0x43; navigate; state via `FUN_005da150` |
| `005d52a0` | `Handyman_FindWork` | confirmed | Find dirty loo (`+0x5da`) or burning bin (`+0x5dc`); state via `FUN_005d5630` |
| `005d1a30` | `Entertainer_FindWork` | confirmed | Find attraction; "Too tired to entertain"; park mode 1/2 branch; state via `FUN_005d1d30` |
| `005d3c10` | `Guard_FindWork` | confirmed | Minimal: check park mode flag; state via `FUN_005d3e70` |
| `0061b820` | `Researcher_FindWork` | confirmed | Find research room; "Too tired to research"; decrement `+0x230`; state 0x19 = walk to room |
| `005d28c0` | `Gardener_FindWork` | confirmed | Find dry plant (`+0x5d8`); "Gardener found dry plant"; direct store of 0x1f at +0x1b4 (`005d2967`); `005d0f90` writes 15 at +0x20 instead (see [watering](ride-speed-recorder.md)) |
| `00629ef0` | `Research_TryRest` | confirmed | State 2: navigate to rest area slot at `+0x248`; join if capacity < `DAT_00a0229c` (state 3); else penalise progress |
| `0062e0e0` | `Research_FindRoom` | likely | Walk entity list from ParkMap `+0x1eab88`; find first entity with flag 0x200 (research room); write slot to output |
| `00628180` | `Staff_SetState` | partial | Shared state transitions at `+0x1b4`; see [reviewed contracts](../projects/function-status.md) |
| `0062c110` | `Research_FindNearestRoom` | likely | Find nearest research room to researcher's current position |
| `0062ba20` | `Research_FindNearestRest` | likely | Find nearest rest area entity slot |
| `0062eb10` | `Research_PathTo` | likely | Set navigation target (entity slot + tile coords) |
| `0062eac0` | `Research_SetWalkTarget` | likely | Set walk destination (variant of above) |
| `0062c230` | `Research_NotifyComplete` | likely | Called after category completion; fires event or UI notification |
| `0060b460` | `Staff_HasArrived` | likely | Check if staff has reached their navigation target |
| `0062af70` | `Research_GetCurrentStaff` | likely | Return current active staff slot |
| `0062b010` | `Research_GetPathState` | likely | Return path/navigation state (2=resting, 7=arrived) |

| `00575570` | `ResearchScreen_Open` | confirmed | Opens the Research Lab UI window; loads layout blob at `DAT_009c2c24`; sets title and category buttons via `UIText_GetString` |
| `005725a0` | `ResearchScreen_EventHandler` | confirmed | Window event handler: routes 0x100/0xdbc05 → re-open screen, 0xdbc06 → staff-count check then open or show dialog |
| `00503630` | `Entity_OnClick` | confirmed | Entity click dispatcher: routes Research Lab entity (`flags&0x200`) → `ResearchScreen_Open` |
| `00500f60` | `UIText_GetString` | confirmed | Fetch UITEXT string by integer index; see Language section below |
| `005cfcf0` | `RideUnlock_FindByType` | confirmed | Cached linear search of ride unlock table (stride 36 B, count at +0xa8c); returns entry ptr or null |
| `0061e980` | `ResearchLab_Tick` | confirmed | Entity type 0xe tick (every 6 frames): aggregate researcher productivity per zone → ResearchProject_ApplyProgress |
| `0061ff80` | `ResearchProject_ApplyProgress` | confirmed | Accumulate productivity into project progress; on completion unlock ride + notify advisor + clear zone |
| `0061f590` | `ResearchLab_ClearZoneSlots` | confirmed | Clear zone researcher slots (entity+0x24 or +0x4c) and reset each researcher's +0x274 lab-assignment flag |

---

## Research Lab Entity (type `0xe`)

The Research Lab **building entity** is distinct from the researcher staff entities. It is the
in-park object that researchers walk to, sit inside, and contribute productivity toward ride
unlocking.

### Research Lab entity struct

| Offset | Type | Role |
|--------|------|------|
| `+0x14` | DWORD | Zone 0 project index (-1 = no project assigned) |
| `+0x18` | DWORD | Zone 1 project index |
| `+0x1c` | short | Zone 0 active flag |
| `+0x1e` | short | Zone 1 active flag |
| `+0x24` | ushort[20] | Zone 0 researcher slot array (entity table indices; 0 = empty) |
| `+0x4c` | ushort[20] | Zone 1 researcher slot array |
| `+0x78 + idx×0x24` | — | Research project slot array (indexed by zone project index, stride 0x24) |
| `+0x24ec` | DWORD | Research rate multiplier (multiplied by efficiency each tick) |

### Research Project sub-struct

Each occupied project slot in the `+0x78` array holds a project object with:

| Offset | Type | Role |
|--------|------|------|
| `+0x08` | DWORD | Advisor handle (passed to advisor notification on completion) |
| `+0x10` | ushort | Ride type ID being researched (indexed into ride unlock table) |
| `+0x13` | byte | Ride tier/grade (written to unlock entry on completion) |
| `+0x14` | float | Research goal (target progress value) |
| `+0x1c` | float | Current progress (0.0 → goal; clamped at goal on tick) |

### Ride Unlock Table (`DAT_00a09728`)

Singleton, 900 bytes, 25 entries × 36 bytes. Allocated on first research completion.

| Entry offset | Type | Role |
|--------------|------|------|
| `+0x00` | short | Ride type ID (search key) |
| `+0x10` | byte | Unlock flag (0=locked, 1=unlocked; set by `ResearchProject_ApplyProgress`) |
| `+0x14` | byte | Ride tier (written from project+0x13) |

Count at `table+0xa8c`; LRU cache at `table+0xa8e` (last searched type) / `table+0xa90` (last result ptr).

### Researcher link

Researcher entities (type 8) write `+0x274 = 1` (lab-assignment flag) when assigned to a lab zone.
`ResearchLab_ClearZoneSlots` sets this to 0 when research completes and slots are freed.
Researcher state `+0x1b4 == 0x18` = "working in lab" — the only state that contributes productivity
to the zone tick.

### Tick flow

```
ResearchLab_Tick (every 6 frames):
  for zone in [0, 1]:
    if zone project index >= 0 AND zone active:
      productivity = 0
      for slot in zone researcher slots[0..19]:
        if slot != 0 AND researcher[+0x1b4] == 0x18:
          productivity += Staff_GetEfficiency() × entity[+0x24ec] × DAT_00a02594
      ResearchProject_ApplyProgress(productivity, zone)
        → progress += productivity (clamped to goal)
        → if complete: RideUnlock_FindByType → unlock ride
                       advisor notification
                       ResearchLab_ClearZoneSlots(zone)
```

---

## Progress Model

The ratio `r = staff[+0x210] / DAT_00a02260` uses the experience field, not monthly wage:

- **With staff (state 3):** base rate = `DAT_00a02270 + r`; tier bonus from `DAT_00a02418[tier×0x24]`; updates `+0x230`, `+0x234`, `+0x238`.
- **No staff:** rate = `(1 - r) × DAT_0093afc8`; updates `+0x230` and `+0x238` using different multipliers.
- **State 1 idle decay:** `+0x230` decremented by `DAT_0093ad1c` each tick.

Progress and morale are both clamped to `[0.0, 100.0]`.

---

## Runtime port (2026-12-24)

- `0061e980`, `0061ff80`: `Research.ResearchLab`, two teams; every sixth turn a project gains
  work factor x work rate x `Research.SpeedScaleDown` (0.005) and that gain is paid (the
  port carries the fraction over; the original truncates each step).
  The goal is `Upgrades[0].CostOfResearch`.
- `0062e4c0`: a scientist's factor runs from `Researcher.MinResearchAbility` (2) to
  `MaxResearchAbility` (6) with experience; wage under 10 gives 1.
- `0062aa50`: training adds `SkillIncrement` a turn up to `ProgessUpperLimit`, then grants the
  ability and `TrainingExtraExperience` plus the agency percentage.

Inferred or OpenTPI choices: the work rate is the multiplier at lab `+0x24ec`, starting at
`StartingWorkLoad`; scientists are shared between teams; an object with a research cost is
locked until researched; the training window asks for 10000 experience (`00639b20`); abilities 1-6 belong to
engineers, 7-8 to cleaners, 9 to guards, 10-14 to gardeners (read off the mission files).
Not ported: upgrades of placed rides, tiredness, cancelling a training.

## Staff Work Dispatch

`Staff_DispatchWork` dispatches on byte at `param_1 + 0x02` (staff action type):

| Case | Function | Staff type |
|------|----------|------------|
| 4 | `Mechanic_FindWork` | Mechanic — find broken ride |
| 5 | `Handyman_FindWork` | Handyman — find dirty loo/bin |
| 6 | `Entertainer_FindWork` | Entertainer — find attraction |
| 7 | `Guard_FindWork` | Guard — patrol |
| 8 | `Researcher_FindWork` | Researcher — find research room |
| 0x14 | `Gardener_FindWork` | Gardener — find dry plant |

Note: the byte at `+0x02` is a staff action type distinct from the `Staff_InitSlot` type enum
(0=Handyman, 1=Mechanic, 2=Entertainer, 3=Guard, 4=Researcher, 5=Gardener). The mapping is
confirmed by string literals in each target function.

---

## Research Lab UI Screen

### Overview

The Research Lab screen opens when the player clicks a Research Lab entity in-world.
The click path is: `Entity_OnClick` (`00503630`) → checks `entity.flags & 0x200` → calls
`ResearchScreen_Open` (`00575570`). It can also reopen from its own window event handler
`ResearchScreen_EventHandler` (`005725a0`).

### String Index Usage — UITEXT table

All visible text in the Research Lab screen is looked up from the UITEXT string table by integer
index via `UIText_GetString` (`00500f60`). Index 285 (0x11D) is the window title.

| UITEXT index (hex) | UITEXT index (dec) | Widget ID | Role |
|--------------------|--------------------|-----------|------|
| `0x11D` | 285 | `0x4658` | Window title ("Research Lab") |
| `0x11E` | 286 | button 1 | Category button label |
| `0x11F` | 287 | button 2 | Category button label |
| `0x120` | 288 | button 3 | Category button label |
| `0x121` | 289 | button 4 | Category button label |
| `0x122` | 290 | button 0 | First category button label |
| `0x126` | 294 | `0x4660` | Optional button (only added if widget exists) |
| `0x14D` | 333 | dialog | "Too few staff" dialog message (event 0xdbc06 path) |
| `0x14E` | 334 | dialog | Secondary dialog text (unicode variant) |

### How `UIText_GetString` works

```
UIText_GetString(uint index, char unicode_flag):
  ECX = DAT_00a0d5fc          // global UITEXT ccStringTable* (loaded at startup)
  entry = StringTable_GetEntry(ECX, index)
  // StringTable_GetEntry:
  //   if index >= this+0x8 (count) → return NULL
  //   ptr = *(*(this+0xC) + index*4)   // array of entry pointers
  //   if ptr[0] != 0x01 → return NULL  // validity marker
  //   return &ptr[1]                    // points to length byte + string data
  if entry == NULL: return NULL
  if unicode_flag == 0:
    buf = DAT_00a4e56c, maxlen = 0x3FFF   // primary static wchar buffer
  else:
    buf = DAT_00a4e048, maxlen = 0x200    // secondary wchar buffer
  if DAT_00a0d5e8 != 0:  // Unicode converter object live?
    ECX = DAT_00a0d5e4   // global MB->Unicode converter object
    StringTable_ConvertMBtoUnicode(ECX, buf, entry, maxlen)
  return buf    // pointer to static wchar_t[] buffer
```

The string data in the .str files is multibyte (MBCS). The function always converts to Unicode
before returning — callers receive a `wchar_t*` pointing into a process-wide static buffer.
The buffer is overwritten on the next call so callers must use the string immediately.

### Language initialisation — table ID for UITEXT

`Language_LoadAllTables` (`004468e0`) calls `Language_BindTable` (`00893c70`) with:
- `param_1 + 0x1C5*4` — slot in the `ccLanguageInfo` object for the UITEXT table handle
- table ID `0x3EF` (1007) — the resource table ID for `UITEXT.str`

The loaded handle is stored at that slot. `UIText_GetString` reads the live handle from
`DAT_00a0d5fc` (the UITEXT slot) directly at call time.

### Complete string table inventory (from `Language_LoadAllTables`)

| Slot offset (×4) | Table ID (hex) | Internal name | .str file |
|------------------|----------------|---------------|-----------|
| `+0x1C5` | `0x3EF` | `mUIText` | UITEXT.str |
| `+0x1C6` | `0x3FB` | `mUIHelpText` | UIHELPTEXT.str |
| `+0x1C7` | `0x3EC` | `mUIThoughts` | THOUGHTS.str |
| `+0x1C8` | `0x3ED` | `mUIKidStates` | KIDSTATES.str |
| `+0x1C9` | `0x3EE` | `mUIStaffStates` | STAFFSTATES.str |
| `+0x1CA` | `0x401` | `mHandymanNames` | HANDYMAN_NAMES.str |
| `+0x1CB` | `0x402` | `mGardenerNames` | GARDENER_NAMES.str |
| `+0x1CC` | `0x403` | `mMechanicNames` | MECHANIC_NAMES.str |
| `+0x1CD` | `0x404` | `mEntertainerNames` | ENTERTAINER_NAMES.str |
| `+0x1CE` | `0x405` | `mGuardNames` | GUARD_NAMES.str |
| `+0x1CF` | `0x406` | `mResearcherNames` | RESEARCHER_NAMES.str |
| `+0x1D0` | `0x407` | `mFemaleNames` | FEMALE_NAMES.str |
| `+0x1D1` | `0x40A` | `mStaffTypes` | STAFF_TYPES.str |
| `+0x1D2` | `0x409` | `mLenderNames` | LOANNAMES.str |
| `+0x1D3` | `0x3FC` | `mChatCommands` | CHAT_COMMANDS.str |
| `+0x1D4` | `0x3FE` | `mObjectNames` | OBJECT_NAMES.str |
| `+0x1D5` | `0x3FF` | `mObjectDescriptions` | OBJECT_DESC.str |
| `+0x1D6` | `0x408` | `mObjectTypeNames` | ITEMTYPES.str |
| `+0x1D7` | `0x3FD` | `mThemeNames` | THEMENAMES.str |
| `+0x1D8` | `0x3F1` | `mAbilities` | ABILITIES.str |
| `+0x1D9` | `0x3F2` | `mObjectiveDesc` | MISSION_DESC.str |
| `+0x1DA` | `0x3F3` | `mGotPromoObjectiveDesc` | MISSION_DESC_GOTPROMO.str |
| `+0x1DB` | `0x3F4` | `mOperation` | OPERATION.str |
| `+0x1DC` | `0x3F0` | `mPromotions` | PROMOTIONLEVELS.str |
| `+0x1DD` | `0x3F7` | `mChallengeTitles` | CHALLENGE_TITLES.str |
| `+0x1DE` | `0x3FA` | `mStatTitles` | STAT_TITLES.str |
| `+0x1DF` | `0x3F9` | `mChallengeSpecific` | CHALLENGE_SPECIFIC.str |
| `+0x1E0` | `0x3F8` | `mChallengeGeneric` | CHALLENGE_GENERIC.str |
| `+0x1E1` | `0x3F5` | `mObjectiveComplete` | OBJECTIVE_COMPLETE.str |
| `+0x1E2` | `0x40C` | `mTOTD` | TOTD.str |
| `+0x1E3` | `0x3E8` | `mMonths` | MONTHS.str |

Font tables are loaded separately via `TextRes_LoadFontTable` (`00893cd0`) — they are not
string tables but glyph-mapping tables (different call path, different table ID range 0x40d+).

### Purchase after research in Inc

The catalogue at `0057cb7b..0057cb87` reads the availability byte of the
type entry. `005cfeb0` initialises it from the initial research cost
(config +0x270). `0061ff80` finds the entry via `005cfcf0` and sets +0x10
at `00620042`. Research.Group alone must never exclude an already
researched item from that catalogue. World keeps its own lobby filter.

Which projects may begin is a separate question. See `0061f2ea`,
`0061f43c` and the category progression at `0061d750`. The current list
of researchable projects can be wider than the original. This fix does
not implement linked unlocks (`006200ef..00620114`).
