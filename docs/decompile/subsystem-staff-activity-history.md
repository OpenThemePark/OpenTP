---
title: Staff Activity Histories
summary: Six serialized 30-sample staff activity-history ring buffers embedded in each staff record.
kind: reference
status: active
audience: both
last_verified: 2026-09-23
source_paths:
  - OGData/Game.exe
related:
  - subsystem-research.md
  - subsystem-peep.md
---

# Staff Activity Histories

The six adjacent 0x88-byte areas in each staff record are activity-history ring buffers, not task
records. They retain normalized samples for staff UI/statistics activity categories: working,
patrolling, resting, training, researching, and striking.

## Ring-buffer layout

Each buffer object is 0x88 bytes:

| Object offset | Field | Type | Confirmed role |
|---------------|-------|------|----------------|
| `+0x00` | temporary | float | Temporary sample |
| `+0x04..+0x7b` | data | `float[30]` | Activity history samples |
| `+0x7c` | currentEntry | int | Current ring index |
| `+0x80` | numEntries | int | Capacity, initialized to 30 |
| `+0x84` | wrappedAround | byte | Set on index rollover; `+0x85..87` padding |

`FUN_0062f2b0`, the per-buffer SAM serializer, contains the literal labels `mCurrentEntry`,
`mNumEntries`, `mWrappedAround`, `mTemp`, and repeated `mData_i_`, establishing the above field
roles.

| Activity | Buffer object | `Data[0]` |
|----------|---------------|-----------|
| Working | staff `+0x29c` | `+0x2a0` |
| Patrolling | `+0x324` | `+0x328` |
| Resting | `+0x3ac` | `+0x3b0` |
| Training | `+0x434` | `+0x438` |
| Researching | `+0x4bc` | `+0x4c0` |
| Striking | `+0x544` | `+0x548` |

`FUN_006267c0` serializes all six: its calls at `00627a5d`, `00627a83`, `00627aa9`, `00627acf`,
`00627af5`, and `00627b1b` pass the object bases in the listed order.

## Counter accounting

Both `00628050` and `0062d4e0` call `FUN_00402b7b → 0062b010`, then route the returned code through
identical accounting tables at `00628114` and `0062d558`.

| Produced code | Counter | Serialized field | Notes |
|---:|---|---|---|
| 0 | `+0x28c` | `mIdleTicks` | Contributes to denominator only; no activity-history ring |
| 1 | `+0x284` | `mPatrollingTicks` | Patrolling history |
| 2 | `+0x280` | `mWorkingTicks` | Working history |
| 3 | `+0x288` | `mRestingTicks` | Resting history |
| 4 or 8 | `+0x298` | `mStrikeTicks` | Striking history |
| 5 or 6 | `+0x290` | `mTrainingTicks` | Training history |
| 7 | `+0x294` | `mResearchingTicks` | Researching history |

The producer reads staff state `+0x1b4`; when it is `0x0b` (`FROZEN`), it substitutes
saved/underlying state `+0x1b8` before the `0062b09c` lookup. `00628180` saves the prior state
when entering frozen states `0x0b` or `0x0c` (`FROZEN EDITING PATROL AREA`), except when it was
already `0x0b`, `0x0c`, or training state `0x08`; it then preserves the existing resume state.
The frozen timer handler `006287a0` decrements `+0xe0`, restores `+0x1b8` directly when expired,
and redirects saved `0x0e` to state 0. Thus `+0x1b8` is interruption/resume state, not an activity
flag. Exact ranges are: `00` conditional; `01→1`; `02–03→3`; `04–05→4`; `06→2`;
`07–08→8`; `09→2`; `0a→5`; `0b–0c→6`; `0d–17→2`; `18–19` conditional; `1a–20→2`;
`21–22` conditional; `23–24→2`; `25–26→8`; values above `0x26→2`. “Conditional” returns idle
only for type 8 with `+0x274==0`; otherwise it returns researching (7).

Names from `DAT_009d227c` are not category semantics: for example named state 23 `RESEARCHING`
accounts as working (2), while named state 7 `TRAINING` accounts as strike (8). Normal live staff
ticks for all six staff types reach `00628050` (direct routes include entertainer `005d19f0`,
gardener `005d2827`, guard `005d3bd0`, handyman `005d5008`, mechanic `005da3b0`, researcher
`0061b600`). Duplicate helper `0062d4e0` has no static inbound reference and is not a proven normal
accounting route.

## Update and reset behavior

Before history collection, the day receiver calls `00628ca0 → 00629650`.
The experience gain uses working plus researching ticks divided by all seven
counters. The final cap is one below the configured maximum, even for zero gain
in the tested nonempty histories. See `tools/staff_work_gain_x86.py` (synthetic
rates and counters; stops at history entry).

`FUN_0062d1a0` sums the seven staff tick counters at `staff+0x280..+0x298`, writes the six
non-idle ratios to the matching 30-entry rings, and clears all seven afterward. It is invoked by
common staff receiver `FUN_006265c0` for day message `0x0b` at `00626624..0062662d`: calendar
`006083d0` broadcasts this only after the computed day changes. Calendar evaluation is eligible in
the guarded 8×31 ms (`248 ms`) Person simulation path, but `0x0b` is a day-transition event, not a
248 ms or monthly event.

`FUN_00625f90`, `FUN_00626190`, and `FUN_0064df80` initialize/reset every buffer with
`currentEntry = -1`, `numEntries = 30`, `wrappedAround = 0`, and zero temporary sample.

## Literal staff states

`FUN_0062ea00` indexes literal labels through `PTR_DAT_009d2278[state]`. Confirmed labels are:
`00 IDLE`, `01 PATROLLING`, `02 WALKING TO REST AREA`, `03 RESTING`, `04 WALKING TO STRIKE`,
`05 STRIKING`, `06 WALKING TO OBSTACLE`, `07 WALKING TO TRAINING ROOM`, `08 TRAINING`,
`09 STUNNED`, `0a PICKED UP`, `0b FROZEN`, `0c FROZEN EDITING PATROL AREA`, `0d WALKING TO TASK`,
`0e BEING WHINGED AT`, `0f/10 WALKING TO LITTER/CLEANING UP`, `11/12 WALKING TO CLEAN TOILET/
CLEANING TOILET`, `13/14 WALKING TO CLEAN BIN/CLEANING BIN`, `15/16 WALKING TO BREAKDOWN/
REPAIRING`, `17 ENTERTAINING`, `18 RESEARCHING`, `19 WALKING TO RESEARCH ROOM`, `1a PROSECUTING`,
`1b WALKING TO ENTRANCE`, `1c RETURNING TO PATROL`, `1d FIRST AIDING`, `1e/1f WALKING TO WATER
PLANT/WATERING PLANT`, `20 WALKING TO HELP RESEARCH`, `21 HELPING RSRCH`, `22 WAITING FOR EMPTY
STAFF ROOM`, `23 BE FORCED TO DEST`, `24 TRAINING PAUSED`, `25 WALKING TO TRAINING ROOM PAUSED`.

State 0x0e (`BEING WHINGED AT`) is entered when Person AI state 0x18 scans nearby cells and calls
`Staff_SetState(0x0e)` for staff types 4/5/6/7/8/0x14 (`00616520`). Its timer handler decrements
`staff+0xe0` and reduces/clamps `+0x230` while positive; expiry restores `+0x1b8` (or state 0 for
self-reference). The 0x0e setter does **not** initialize `+0xe0` or save `+0x1b8`; the nearby
`+0xe0=10` write belongs to the 0x0c patrol-freeze path. Its confirmed UI tie is the literal
staff-status label.

### Visitor trigger path (partially recovered)

`0061515b` is jump-table entry 7 in `00614a40`, reached when visitor `+0x1e4==8`; it copies global
`DAT_00a01b0c` to visitor `+0x1e8`, clears `+0x2b0`, calls `Person_SetState(0x18)`, and calls
`004071ee(visitor+0x44,0x12,0)`. Dispatch also requires a threshold check on float `+0x1bc`,
`+0x29c==0`, and either tick mod 100 below `DAT_00a01b08` or `+0x2b1!=0`; the source/writers of
`+0x1e4`, `+0x1e8`, and the configuration values remain unresolved.

State 0x18 reaches `00616520` through `006161c0`, which walks the ParkMap cell occupant chain.
It skips the visitor itself, assigns state 0x0e to each listed staff type, and when visitor
`+0x1e8 % 30 == 0` repeats `004071ee(visitor+0x44,0x12,0)`. Once per entry (`+0x2b0==0`), it also
posts a subtype-8 message through `0040b76c` after lazy initialization of `DAT_00a09728`, clamps
visitor `+0x1bc` to 0 or 100, then sets `+0x2b0=1`. The message's bus code is **14**, not 8:
its payload is vtable `DAT_0093e6b0`, subject entity ID at `+0x08`, and subtype at `+0x0c`. The
bus (`00636dd0`) publishes to a per-code subscriber list; `CAdvisor_ReceiveMessage` (`00719470`)
handles bus code 14 at `007197d1` and dispatches its subtypes 1–8. Thus the message is advisor-facing
when the advisor is subscribed; subtype 7/8 handlers (`0071a1c3`/`0071a2e9`) select type-7,
max-one advisor records. Subtype 7 tests world `+0x3384` and selects response `0x122`/`0x187`
(cue `0x22d`/`0x2d2`); subtype 8 tests `+0x3398` and selects `0x123`/`0x188`
(cue `0x22f`/`0x2d3`). Both records preserve subject ID, derived tile context, variant `-1`,
response ID, computed priority, and a `+0x14=1` marker; their handlers write no cooldown/history
state. These flags are not standalone world fields: they are byte `+0x08` of stride-`0x14` advisor
response-table entries at world `+0x14f0` (entries `0x187`, `0x188`, and the prelude's `0x189`),
all initialized to zero by `0074b490`. `00718545/007185c6` set an entry byte to one when the
advisor scheduler starts its queued response, storing the selected variant and incrementing `+0x10`;
`00718a50` clears it when the active response is cancelled/expired, increments `+0x0c`, and clears
advisor `+0xe8`. Bulk reset paths `007177b5` and `007191bb` clear all 644 entries (the latter logs
`RESET_FOR_EASY_MODE`). Thus `+0x08` is an active-response latch, not an unlock flag. Save/load,
the response-specific writers for `0x187..0x189`, predicate, callbacks and cue text remain unresolved.
A sibling path posts subtype 7.

State `0x26` display entry is null/undefined. `0062ae80` is the frozen-mode dispatcher reached from
`006287a0`: it restores only state 0x0b, subject to `(ParkMap+0x1eab40 & 3)==0`, through
staff-type-specific routines using `+0x1b8`; state 0x0c is a no-op there and remains frozen for
patrol-area editing. Patrol editor close `004d48e0` stages `0x0c → 0x0b` while preserving `+0x1b8`,
then clears the active tool. On a later eligible dispatch, 0x0b resumes the saved state. Both editor
publishers `00557a00`/`00557b30` enqueue message `0x36`; neither directly changes staff state or
rolls back patrol data.
