---
title: Economy and Advisor Subsystems
summary: Ghidra-confirmed bank/admission/loan behavior, authored economy constants, and the advisor message layout and eight-slot priority queue.
kind: reference
status: active
audience: both
last_verified: 2026-12-23
source_paths:
  - OGData/Game.exe
  - OGData/Data/levels/Standard.sam
  - OGData/Data/Advisor/Advisor.sam
  - OpenTP.gpr
related:
  - index.md
  - subsystem-peep.md
  - subsystem-parkmap.md
  - ../projects/simulation-core.md
---

# Economy and Advisor Subsystems

## Verified Ghidra Pass

The 2026-09-13 headless pass used the repo scripts against the repo-backed `OpenTP` project. The following names are now stored in the Ghidra database:

| Address | Name | Evidence |
|---|---|---|
| `005bfb70` | `AdmissionFee_Init` | initializes the finance/admission block and logs the configured fee |
| `005c0dd0` | `AdmissionFee_Set` | writes the new admission fee at object `+0x120` |
| `005c10f0` | `Loan_PayOff` | checks cash, debits the bank balance, updates expenditure/debt, clears the loan slot |
| `005c0760` | `Finance_AddIncome` | adds a signed 32-bit amount to balance, income statistics, and `mProfitThisYear` |
| `005c07b0` | `Finance_Withdraw` | subtracts only when withdrawals are enabled; records the first transition below zero |
| `005c0b10` | `Finance_CloseAccountingPeriod` | flushes batch income and processes active loan installments |
| `005c0fc0` | `Loan_Take` | credits the loan principal without treating it as yearly profit |
| `005c1230`–`005c1300` | loan query helpers | remaining payoff, smallest non-zero payoff, and total payoff |
| `006083d0` | `GameTime_UpdateCalendar` | converts funny time, detects day/month/year transitions, and broadcasts messages `0x0b`/`0x0c`/`0x0d` in that order |
| `00435900` | `Message_MonthChanged_Construct` | constructs the message whose virtual code getter returns `0x0c` |
| `00436dd0` | `MessageBus_Broadcast` | walks the subscriber list selected by the message code and dispatches to each receiver |
| `00436ac0` | `MessageBus_Subscribe` | inserts a receiver identity into the event-code-specific ordered set |
| `006265c0` | `Staff_ReceiveBaseMessage` | common staff receiver; case `0x0c` debits one employee's wage and applies salary effects |
| `005ded90` | `Ride_ReceiveMessage` | ride/stall receiver; case `0x0c` computes and debits its monthly operating cost |
| `005e9dc0` | `RideStatistics_Construct` | initializes 13 short histories and 6 monthly 144-entry histories |
| `005eb090` | `UnsignedStatHistory144_TryGetRelative` | obtains the prior `+0x938` entry used by the ride/stall monthly debit |
| `005aec00` | `ParkStatistics_ReceiveMessage` | routes message `0x0c` to the global statistics rollover |
| `005af220` | `ParkStatistics_RollMonthly` | snapshots global accumulators and derived metrics in executable order |
| `005bc4a0` | `IntegerStatHistory_SumRecent` | sums a bounded number of recent signed DWORD history entries through x87 |
| `005b0210` | `ParkStatistics_CountType1Matching0060be00` | cached ordered count of type-1 entities accepted by `0060be00` |
| `005b02e0` | `ParkStatistics_CountType3Config0600Zero` | cached ordered count of type-3 entities whose config `+0x600` is zero |
| `005af940` | `ParkStatistics_ComputeType1Value01bcAverage` | x87 average of masked `+0x1bc` values for eligible type-1 entities |
| `005affb0` | `ParkStatistics_ComputeMapAndRideValue` | cached weighted 128x128 map scan plus ride-config aggregation |
| `005b81f0` | `ParkStatistics_ComputeCompositeScore` | eleven-component monthly score with capped entity scans and helper metrics |
| `00622490` | `ScalarInt_GetValue` | returns the DWORD at `+0x00`; monthly rollover calls it on global `00aa012c` |
| `005b5590` | `ParkStatistics_CountRidesByConfig0600` | ordered type-3/config count used five times by the composite score |
| `006242f0` | `RideIdExclusion_IsAbsent` | rejects IDs present in the global stride-`0xf4` exclusion table |
| `005b2db0` | `ParkStatistics_CountActiveSupportedEntityType` | counts active entities for supported type codes 4–8 and `0x14` |
| `00718820` | `Advisor_QueueMessage` | inserts into or replaces an entry in the eight-slot advisor queue |
| `00718b40` | `Advisor_PassesQueueFilter` | applies response-type, repeat-time, history, slap, duplicate-count, and descriptor gates |
| `0071a930` | `Advisor_BuildMessage` | constructs the 0x18-byte queue record |
| `00719470` | `CAdvisor_ReceiveMessage` | dispatches game messages into advisor responses |
| `00718190` | `Advisor_UpdateScheduler` | selects automatic advice, chooses a cue variant, updates history, and starts presentation |
| `0071a9f0`/`0071ad10` | response-start helpers | start dynamic-score or explicit-priority queue records |
| `0071b940` | `Advisor_GetBaseCueId` | returns descriptor `+0x24` used as the base advisor music/speech cue |
| `0071b9c0`/`0071bc20` | variant getters | return variant count `+0x28` and selection mode `+0x2c` |
| `0071bac0` | `Advisor_GetMessageGroupRepeatThreshold` | selects one of the four timing values using history `+0x10` |
| `0071bb90` | `Advisor_MessageGroupSayOnlyOnce` | reads the authored group field at group `+0x10` |
| `0071bd20` | `Advisor_MessageGroupDiscardAfterSlaps` | tests the non-zero authored limit at group `+0x14` against history `+0x0c` |
| `0071bdc0` | `Advisor_IsResponseModeAvailable` | gates a descriptor through the current game/scenario mode |

`Person`'s too-expensive admission path was also rechecked at `00617f80`: `006120c0` performs the affordability/price test; on rejection the person logs the event, leaves the queue, releases ride state, and transitions back to walking state 6.

## Finance Object

Confirmed fields from `AdmissionFee_Init`, `AdmissionFee_Set`, and `Loan_PayOff`:

| Offset | Role | Confidence |
|---|---|---|
| `+0x14` | current bank balance | confirmed |
| `+0x18` | `mBatchBalance` | confirmed |
| `+0x11c` | `mWithdrawalsEnabled` | confirmed |
| `+0x120` | current park admission fee | confirmed |
| `+0x124` | `mLastBalance`, used for entering-the-red edge detection | confirmed |
| `+0x128` | `mTurnEnteredRed` | confirmed |
| `+0x12c` | `mProfitThisYear` | confirmed |

Each of the eight loan slots has stride `0x20`: `loan_available` at `+0x1c`,
`amount_available` at `+0x20`, APR at `+0x24`, repayment period at `+0x28`, monthly
repayment at `+0x2c`, `loan_bought` at `+0x30`, months repaid at `+0x34`, and lender
name index at `+0x38`.

`Loan_PayOff(index)` refuses a missing loan, calculates `(repayment_period - months_repaid) * monthly_repayment`, and compares balance and payoff as unsigned 32-bit values. It then performs the normal withdrawal-side updates, clears `loan_bought` and `months_repaid`, and adjusts `mProfitThisYear` using an unsigned division that removes rounded total interest.

`Finance_CloseAccountingPeriod` first posts `mBatchBalance` as income and clears it.
For each bought loan, in slot order, it withdraws the monthly repayment, increments
months repaid, adds back the principal portion to `mProfitThisYear`, and clears a loan
whose repaid count equals its period. The object-local portion is ported in
`OpenTP.Simulation.Finance.BankAccountCore`. `Finance_ReceiveMessage` obtains the
virtual event code at `005c0900`–`005c0909`: case `0x0c` calls the accounting close at
`005c0a53`–`005c0a55`, while case `0x0d` clears `mProfitThisYear` at `005c0a36`.

The exact event producer is `GameTime_UpdateCalendar` (`006083d0`), reached through
`Person_SimulationTick` (`00649450`) and its tail helper `005d65e0` on the guarded
eight-tick scheduler branch. It forms a FILETIME relative to 1 January 2000, converts
it to `SYSTEMTIME`, makes the month zero-based, and compares day, month, and absolute
year with object fields `+0x14`, `+0x10`, and `+0x18`. On a transition it constructs
and broadcasts day `0x0b`, month `0x0c`, then year `0x0d`. Consequently, at New Year,
the monthly finance close executes before the annual-profit reset. The comparison,
external-call, month-argument, and final state-write order is ported in
`GameTimeCalendarEventCore`; FILETIME conversion failure behavior remains disconnected
because the original annual conversion can consume an uninitialized stack result.

`Person_SimulationTick` increments ParkMap turn `+0x1eab40` before the calendar tail.
At `006083f1`–`00608433`, the executable zero-extends the turn and scale, performs a
64-bit multiply, signed division by four, then multiplies by 10,000,000 FILETIME ticks
per second before adding the 1 January 2000 origin. The default scale at object `+0x1c`
is 15,000, so one park turn advances exactly 3,750 funny seconds. With the eight-step
31 ms scheduler cadence, an unthrottled turn opportunity occurs every 248 ms; the first
February boundary is observed at turn 715 (1 February 2000 00:47:30). This integer
operation order is ported in `GameTimeFunnyClockCore`; Win32 calendar-conversion
failure semantics are deliberately still outside it.

`GameTime_Construct` (`00607e90`) writes the FILETIME for 1 January 2000 to
`mFunnyTimeStart` at `+0x00`. It separately calls `GetLocalTime()` and writes that
converted value to `mSessionStart` at `+0x08`; these serialized names and offsets are
confirmed by `GameTime_SaveLoad` (`00607f70`). `ParkMap_Init` constructs this 0x20-byte
object at `ParkMap+0x428` (`006474e7`–`006474f1`). The ParkMap archive wrapper
`FUN_005d6500` calls `GameTime_SaveLoad` with `ECX=ParkMap+0x428` at `005d6537`–
`005d653d`; both the map save-side `FUN_0064a230` and load-side `FUN_0064bc00`
route through that wrapper with write/load modes. The system-local timestamp is
therefore not the funny-time origin. The constructor initializes
`mFunnySecsPerRealSec` at `+0x1c` to 15,000. TPWS `save.Clock.RawValue` has not been
mapped to this native object or its fields.

### Message-bus ordering and monthly subscribers

`MessageBus_EnsureCreated` (`00440830`) creates 45 containers of stride `0x14`, one
per message code `0..0x2c`. `MessageBus_Subscribe` (`00436ac0`) inserts the receiver's
16-bit entity identity into the selected red-black-tree set; comparator `00436600`
uses unsigned `ushort` ascending order. `MessageBus_Broadcast` (`00436dd0`) begins at
the first node and advances through the in-order successor helper `00437ef0`, calling
`Entity_DispatchMessage` (`00637970`) for each identity. A faithful runtime must
therefore retain entity-ID ordering; construction or registration order is not a
substitute.

Static registration sites prove six monthly subscriber families in this executable:

| Registration site | Receiver family | Confirmed `0x0c` role |
|---|---|---|
| `005af757`–`005af761` | global park-statistics object | snapshots accumulators and derived metrics |
| `005bfc8f`–`005bfc99` | finance object | close batch balance and loan period |
| `005db2fb`–`005db2fe` | each ride/stall object | operating-cost/statistics rollover |
| `006264a3`–`006264b4` | each active staff object | wage debit and salary/morale effects |
| `006322c8`–`006322d4` | staff-event manager | process six staff strike categories |
| `00641447`–`0064145c` | weather system (entity type `0x0f`) | apply/generate scheduled weather and queue weather advice |

### Per-employee payroll

`Staff_ConstructFromCandidate` (`00626190`) stores constructor parameter 3 at staff
`+0x214` and parameter 4 at `+0x210`; call-chain evidence identifies these as the
candidate's monthly wage and experience respectively. `Staff_InitSharedState`
(`00626390`) subscribes every staff object to message `0x0c`. All six staff-type
receivers route their common handling through `Staff_ReceiveBaseMessage`.

The `0x0c` branch at `006265d8`–`00626615` reads wage `+0x214`, calls `0064ebe0`
with that wage, calls `Finance_Withdraw`, adds the wage with wrapping signed 32-bit
arithmetic to the ParkMap statistic at `+0x1fa58`, then calls
`Staff_ApplyMonthlySalaryEffects` (`0062cda0`). The latter changes staff
morale/satisfaction using wage, experience, agency tier, and role-specific dispatch;
its body is not yet ported. `StaffMonthlyPayrollCore` ports the proven per-employee
orchestration only. Notably, if finance withdrawals are disabled, `Finance_Withdraw`
does nothing but the wage statistic and salary effects still execute.

### Per-ride/stall monthly accounting

The exact `0x0c` branch is `005defff`–`005df19c`. It chooses zero running cost for
operational state `+0xa0 == 1` or `4`, otherwise entity `m_runningCost` at `+0x84`.
If the optional statistics object at entity `+0x130` exists, it then calls
`UnsignedStatHistory144_TryGetRelative(statistics + 0x938, 0)`. A successful lookup
adds that prior history entry to the debit with wrapping 32-bit arithmetic. This is
not replaceable by the current accumulator at `+0x938`.

The receiver sets entity byte `+0x40` (`mBeenAroundAtLeastAMonth`) before statistics
rollover. In the 0x14c8-byte statistics object it sets current `+0xdd8` to the selected
running cost, computes current `+0xb88 = +0xdd8 + +0x938`, then current
`+0x1028 = +0x6e8 - +0xb88`. It appends and clears the six current values in this
exact order: `+0x6e8`, `+0x938`, `+0xdd8`, `+0x1278`, `+0xb88`, `+0x1028`.
Only then does it call `0064ebe0(amount)`, `Finance_Withdraw(amount)`, and wrapping-add
the amount to the ParkMap statistic at `+0x20f28`.

`RideStatistics_Construct` (`005e9dc0`) proves that these last six histories each
contain 144 integer entries, start at current index `-1`, and use a one-byte wrap
flag. Their lookup/append instructions are reproduced in `StatHistory144Core`,
and the receiver branch in `RideMonthlyAccountingCore`.

The receiver ignores every calendar message while entity byte `+0x12d` is zero.
`ParkObject_ConstructType3` (`005db1b0`) clears it, then sets it at once for objects
whose config `+0x600` is not 0 (for 1 and 2 only when the park is open). A ride gets it
the first time it opens (`005e1dc0`). `+0x84` is config `+0x2b4`
(`Upgrades[0].RunningCost`); no jungle object sets that key.

### Connected monthly charges

The runtime delivers the calendar messages to the finance object, the placed
attractions and each employee. On `0x0c` the account closes the period (`005c0b10`,
loan instalments only: none can be taken yet), every opened attraction that is neither
shut nor condemned pays its running cost, and every employee pays its wage. `0x0d`
clears the yearly profit. The order between debits has no visible effect, since
`Finance_Withdraw` tests nothing. The runtime takes `Info.HasQueue` for the
ride category: such an object pays only once its queue has been connected. Not
connected: the `+0x938` history (nothing accrues it), the salary effects of
`0062cda0`, the strike manager and the park statistics rollover.

### Global park-statistics rollover

`ParkStatistics_ReceiveMessage` (`005aec00`) handles message `0x0c` by calling
`ParkStatistics_RollMonthly` (`005af220`–`005af634`). The rollover first appends the
results of `00622490` and `Finance_GetBalance` to histories at `+0x1f5b8` and
`+0x1f118`. It then appends and clears twelve current DWORD accumulators in this exact
order: `+0x1f808`, `+0x1fa58`, `+0x1fca8`, `+0x1fef8`, `+0x20148`, `+0x20398`,
`+0x205e8`, `+0x20838`, `+0x20a88`, `+0x20cd8`, `+0x20f28`, `+0x21868`.

Next it appends the results of `005b0210(0)`, the direct counter `+0x22834`,
`005b02e0(0)`, the float result of `005af940(0)`, and `005affb0(0)` to histories at
`+0x21178`, `+0x213c8`, `+0x21618`, `+0x21ab8`, and `+0x1f368`. Only after those
reads does it clear counters `+0x22824`, `+0x22828`, and `+0x22834`.

Finally `IntegerStatHistory_SumRecent` (`005bc4a0`–`005bc523`) sums up to 50 recent
signed entries from the 50-entry history at `+0x221a8`. If its returned count is
positive, the caller performs `sum / count` on x87 and calls MSVC `__ftol`; otherwise
it uses zero. That value and the result of `005b81f0` are appended at `+0x21d08` and
`+0x21f58`. `ParkStatisticsMonthlyCore` ports the proven orchestration and history
state. The remaining unported producer bodies and precision-sensitive x87 division/
conversion remain explicit environment calls, so no inferred metric is wired into
gameplay.

The two integer producers at `005b0210`–`005b02aa` and `005b02e0`–`005b0399`
use independent nine-byte timer/value/valid cache records at `+0x1f0d0` and
`+0x1f0dc`. When valid, each reads elapsed time through `00448ea0` and reuses its
cached count when the unsigned caller threshold is greater than or equal to that
value. A refresh walks the global entity iterator in its original order. The first
producer calls `0060be00` only for type-1 entities; the second resolves field `+0x16`
through `0043c700` only for type-3 entities and counts config field `+0x600 == 0`.
Both store count, set valid byte `1`, then reset their timer through `00448da0`.
`ParkStatisticsEntityCounterCore` preserves the short-circuit, call order, unsigned
comparison, and wrapping increment; iterator and predicate implementations remain
explicit dependencies.

`ParkStatistics_ComputeType1Value01bcAverage` (`005af940`–`005afa13`) first calls
`0064fa30`; a non-zero result returns float zero before iteration. Otherwise it walks
the same entity order and, for every type-1 entity accepted by `0060be00`, converts
float field `+0x1bc` through MSVC `__ftol`, masks the result with `0xff`, adds it to
the integer accumulator through x87 and `__ftol`, and increments the count. A
positive count returns the x87 quotient `sum / count`; zero eligible entities return
float zero. The exact orchestration is ported by `Call005af940`; all three
precision-sensitive x87/CRT operations remain explicit environment boundaries.

`ParkStatistics_ComputeMapAndRideValue` (`005affb0`–`005b0181`) uses the same
unsigned timed-cache guard at `+0x1f100`. On refresh it scans all 128×128 tiles with
both indices descending from 127. Tiles rejected by `0067eca0(tile, 0x40)` receive no
score; the eight remaining predicates run in fixed order with weights
`1, 3, 5, 1, 1, 10, 2, 50`.

It then follows the ride list from ParkMap `+0x1eab88`. Rides accepted by the skip
predicate `005e3970` contribute zero. Every other ride sums config DWORDs at
`+0x2ac + index*0x48` for indices `0..ride[+0x64]` inclusive, converts float
`ride[+0x54]` through `__ftol`, masks it with `0xff`, performs a wrapping signed
32-bit multiply, then signed truncating division by 100. The result is wrapping-added
to the tile score before cache write/validation and timer reset.
`ParkStatisticsMapRideValueCore` ports that exact control and arithmetic; individual
tile predicates, config lookup, linked-list resolution, timer and CRT conversion stay
explicit dependencies.

`ParkStatistics_ComputeCompositeScore` (`005b81f0`–`005b8599`) builds eleven signed
integer components. Eligible type-1 entities contribute `count*20/1000`, capped at
1000. Five calls to `005b5590` use parameter pairs `(0,0)`, `(1,0)`, `(2,0)`,
`(3,0)`, `(0,2)` and caps `20,10,10,10,10`, with multipliers `3/2,2,2,1,1`.
When a tested value is below its cap the executable calls `005b5590` again instead
of reusing it.

Eligible entity types 5 and 4 are counted through `005b8690` then `004f93e0`, with
field `+0x03 == 0`. Type 5 is capped at four; type 4 uses four when its count reaches
four, otherwise it calls `005b2db0(4)`. Three more components call `005b2db0` with
6, 7, and 8 and cap at four. Both the type-1 and type-5 scans are repeated when the
first count is below their cap. `ParkStatisticsCompositeScoreCore` preserves those
rescans, repeated helper calls, signed scaling, and the executable's final wrapping
addition order. Entity resolution remains explicit.

`ParkStatistics_CountRidesByConfig0600` (`005b5590`–`005b5642`) walks entities in
global iterator order. It considers only type 3, requires config field `+0x600` to
equal argument 1, then requires `RideIdExclusion_IsAbsent` (`006242f0`). When
argument 1 is zero it additionally requires signed `argument2 <= ride[+0x64]`; for
non-zero argument 1 that byte is not part of the condition. The count increments
with wrapping 32-bit arithmetic.

`RideIdExclusion_IsAbsent` scans `DAT_00aa071c` signed-count entries beginning at
`DAT_00aa0420`, stride `0xf4`, comparing 16-bit IDs. A match returns false
immediately; an empty or non-positive count returns true. Both functions are ported
in `ParkStatisticsRideCounterCore` with their short-circuit and call order intact.

`ParkStatistics_CountActiveSupportedEntityType` (`005b2db0`–`005b2e32`) performs a
fresh ordered entity scan for every call. Only entity types `4,5,6,7,8,0x14` can
match; the zero-extended type byte must equal the full unsigned requested value and
entity byte `+0x03` must be zero. `ParkStatisticsEntityTypeCounterCore` ports the
filter and wrapping count. The composite score now calls this port directly,
including its deliberate repeated scans below the cap of four.

The remaining `00622490` producer is exactly two instructions: load DWORD `[ECX]`
into `EAX`, then return. The monthly caller supplies the object pointer stored at
`00aa012c`. `IParkStatisticsMonthlyEnvironment.ReadScalarValueAtAa012c` now states
that proven read directly; the object's gameplay meaning and lifecycle remain
unassigned until its surrounding class is identified.

### Monthly staff-strike cadence

The previously named security-level update at `00632c20` is instead
`StaffStrike_ProcessMonthly`, called by `StaffEventManager_ReceiveMessage` for `0x0c`.
It visits six categories in the fixed order Mechanic, Handyman, Guard, Entertainer,
Researcher, Gardener. Their signed 16-bit population counts come from ParkMap offsets
`+0x1eab7c`, `+0x1eab80`, `+0x1eab82`, `+0x1eab86`, `+0x1eab84`, and `+0x1eab7e`.

For each non-zero population it compares the category record's `+0x08` turn against
ParkMap turn `+0x1eab40`. A new turn is stored before either calling the full strike
state machine `StaffStrike_ConsiderAdvance` (`006330b0`) when record `+0x04` is zero,
or clearing `+0x04` and broadcasting the subtype-5 strike-ended message through
`StaffStrike_End` (`006342b0`). `StaffStrikeMonthlyCore` ports this ordering and the
proven end branch; the time/morale/RNG-dependent `006330b0` body remains external.

## Account setup, spending and resale

Read from `Game.exe` on 2026-12-23 and connected to the runtime.

### Settings and account creation

`ParkMap_LoadSAM` (`00648070`) reads `data\levels\Standard.sam`, then the park's
`Standard.sam`, and only when the game mode at `00c65b80` is 2 the park's
`Easy_Standard.sam` (prefix string object `00aa1068`). The observed callers of
`SetExclusiveFlags_A2CA84` (`006a5ff0`) pass 0, 1 and 3, never 2, so the `Easy_` file is
not loaded here. `AdmissionFee_Init` (`005bfb70`) then copies `00a020bc`
(`InitialCash`) to `+0x14`, `00a020c0` (`InitialAdmissionFee`) to `+0x120`, sets
withdrawals enabled, and fills the eight loans. A slot starts available only when
`(uint)amount < 0x2711`.

### Withdrawals and affordability

`Finance_Withdraw` (`005c07b0`) never tests affordability; each caller does.

| Spending | Native path | Rule |
|---|---|---|
| Attraction, shop, sideshow, feature | `ParkObject_ConstructType3` (`005db1b0`) | nothing when config `+0x5c` (`IsSpecial`) is 1 or `+0x4c` (`IsObstacle`) is 1, else `Upgrades[0].CostOfUpgrade` (`+0x2ac`), or the fifth argument when non-zero |
| Path, queue tile | `Tile_SetType` (`0067cb70`) | `PathCell` or `QueueCell` per new tile; same type only adds occupancy; refused when `balance - cost < 0` |
| Tiles placed with an object | `ParkMap_DispatchToolAction` (`00660d80`) | every footprint call runs with `00b13736` = 1: entrance queue tile and exit path are free |
| Monthly wage, running cost, loan instalment | `00628c30`, `005ded90`, `005c0b10` | see below |
| Upgrade | `Object_CompleteStaffRepair` (`005e2910`) | charged when the mechanic finishes; not connected |

Other callers of `005c07b0` are research (`0061ff80`), coaster cars and track nodes
(`00474b60`, `0048b780`), object removal (`00666da0`), `Tile_SetTypeAndMarkSector`
(`00682ee0`, kart and water track cells) and `00629040` (not read). No withdrawal for
hiring was found among them. The Inc land charge remains untraced. World uses
`Costs.MapCell` in tp.exe at 00532303 and charges at 00525d6d. See
[subsystem-parkmap](subsystem-parkmap.md#theme-park-world-land-buying-tpexe).

The catalogue (`0057fb10`, `00595130`) hands an object out only when its price (cache
record `+4`, built by `005cfeb0` from `+0x2ac`) is not above the balance; otherwise it
plays `cat_ui` sound `0x1d` (`blnl_error1`). The placement preview (`0065e170`,
`0067e320`) accumulates the cost of the whole stroke in `00b1a2e4` and marks it invalid
when `balance < cost`; a click on an invalid preview builds nothing. Spending the whole
balance is allowed.

### Demolition

`ParkObject_CleanupOnRemoval` (`005de780`) credits `Ride_ComputeBaseCostRefund`
(`005e7890`): `(uint)(rate * Upgrades[0].CostOfUpgrade) / 100`. The rate comes from
`Ride_ComputeCalendarIndexedValue` (`005e75f0`):

- an object with `UsageInfo.RequiresWatering` (object flag `0x1000` at `+0x42`) takes
  it from its script context (not connected: such objects give nothing back);
- object state `+0xa0` = 4 (condemned, set by `005e5160`) gives 0;
- under one year (`0x11ed178c6c000` ticks): 100 when also under 30 days
  (`0x1792f8648000`), with no recent use and level 0 `ScrapValueYear1` above 0,
  otherwise `ScrapValueYear1`;
- then `ScrapValueYear2`, `ScrapValueYear3`, and `ScrapValueYear4` of the current level.

Removed path tiles refund nothing. A removed queue tile of a ride refunds
`QueueCell * rate / 100` (`Tile_OccupancyDecrement`, `0067fde0`);
`ParkMap_RemoveObjectAtCell` (`00666da0`) then withdraws that amount once for the free
entrance tile when a whole queued ride is removed.

### Money label

`UI_RefreshBalanceLabel` (`0054af60`) prints `$ %d` (`009bbbb4`) or `-$ %d`
(`009bbbc0`) with the absolute value. The colour index is `(balance + 999) / 1000`
clamped to 0..5 in the table at `009bb558`: `ff0000`, `fa5a00`, `ffaf00`, `ffc800`,
`ffff96`, `ffffff`; the shadow is black with alpha `0xbe`. Widget key `0x5e` beside it
shows the accumulated placement cost in tool views 3, 4 and 8; its format is not read,
so it is not drawn. The runtime draws the label with `Language/<language>/CASHBIG.bf4`;
how the original picks among `CASHBIG`, `CASHMED` and `CASHSMALL` is not proven.

### Bankruptcy condition

After the instalments, `Finance_CloseAccountingPeriod` (`005c0b10`) broadcasts message
`0x13` subtype 2 when the balance is negative and more than five whole 30-day periods
have passed since `+0x128`, the turn of the last withdrawal that took the balance below
zero. The elapsed time is `GameTime_ElapsedSinceTurn` (`00608d50`): turns times funny
seconds per second, divided by four. It is zero when the last-balance field `+0x124` is
not negative. Case `0x13` of the finance receiver ends the park unless ParkMap
`+0x1eab78` is 4 or `0064a1d0` returns true.

Connected: `BankruptcyCore` runs after the month close and calls `EndPark(Bankrupt)`
once ([park end](park-end.md)). The native message popup (type 8) before the end screen is
not reproduced. `tools/test_park_bankruptcy.gd` covers it.

### Loan offers and the loans screen (not connected)

- `Loan_RefreshAndCopyOffer` (`005c0ee0`) recomputes each offer's availability when it is
  read: the amount must not exceed the park value minus the remaining repayments of the
  active loans. The initial `amount < 10001` flag lasts only until then.
- The park value (`005affb0`, cached 20 quarter-turns) adds a weight per map tile not
  flagged `0x40` (types 0, 1, 2, 3, 9, 10: 2, 3, 1, 5, 6, 1; a path node adds 50) and, for
  each object not condemned, its `CostOfUpgrade` levels scaled by its condition percent.
- The screen (`00549900`, rows `00549750`) has two lists, available (UITEXT 403) and
  outstanding (404). Taking asks for confirmation (421); repaying asks only when the
  balance is strictly above the remaining amount, else shows 418/419.

The runtime cannot yet tell the park value: how the map's status bytes (`005d83e0` writes
them to tile `+0x2a`) become tile types and `0x40` flags after `005c9250` and the grid
reset (`00672eb0`) is not established. No loan can be taken in OpenTPI.

## Park clock and date

`GameLoop_Update` (`006a4fd0`) catches up in steps of 31 ms of game-clock time (at most
2000 ms) and, on every eighth step, calls `Person_SimulationTick` (`00649450`) at most three
times a frame. Each call adds one to the ParkMap turn `+0x1eab40`, updates the entities and
ends in `005d65e0`, which runs visitor arrival, the staff pool (`00631b40`) and
`GameTime_UpdateCalendar` (`006083d0`), in that order. One turn is `15000 / 4 = 3750`
calendar seconds, so a day is about 5.7 s of game-clock time.

`GameTime_UpdateCalendar` broadcasts day `0x0b`, month `0x0c` and year `0x0d`. A new park
starts with last day `-1`, month `0`, year `0`: the first turn reports a new day and year but
no new month, so the first month end is 1 February 2000 (turn 715). `MessageBus_Broadcast`
(`00436dd0`) delivers in ascending entity identity.

The HUD date is written by `0054b410` into widget key `0x78` with `UITEXT` 956, whose
argument segments read `{day}.{month}.{year}` in all five languages: the day number, the
`MONTHS.str` name and `(year) % 100` as `%02d`. Colour `e6e6ff`, shadow displacement (1, 1).

`Game_BeginPause` (`0042a170`) freezes both clocks. The speed slider (`DAT_00a10210`, 10 to
400) sets the clock rate to `value * 0.0125`. Its default comes from `data/Config.sam`,
which this installation does not contain.

In the runtime, `ParkCalendarClock` owns the step, turn and calendar, and `ParkMessageBus`
the delivery order. The existing "Game speed" option scales `Engine.TimeScale`; its 100 % is
taken as the native rate 1.0 (slider 80), a choice, since the native default is unknown. The
pause menu stops the clock. Which other native screens pause (callers of `0042a170`) is not
identified, so no other panel pauses. Restored saves start on the opening date. Mail, the
loan panel refresh and the shares game on calendar changes are not implemented. The `DATE`
font size and shadow colour of the label are choices.

## Authored Economy Constants

`Data/levels/Standard.sam` provides the default economy rather than requiring guessed values:

| Key | Value |
|---|---:|
| `BankAccountInfo.InitialCash` | 50,000 |
| `BankAccountInfo.InitialAdmissionFee` | 25 |
| `StaffPoolInfo.BaseCostPerStaff` | 2,000 |
| `StaffPoolInfo.CostPerQualityLevel` | 100 |
| `Costs.QueueCell` | 25 |
| `Costs.PathCell` | 10 |
| `Costs.KartTrackCell` | 40 |
| `Costs.WaterTrackCell` | 50 |
| `Costs.MapCell` | 75 |

Eight authored loans range from 10,000 to 100,000, with APRs from 18% to 23% and durations from 24 to 48 months. Installment and payoff transitions are now mapped. `AdmissionFee_Init` computes each monthly repayment with this exact x87 operation order:

```text
truncate_toward_zero(
    amount * _CIpow(1.0 + APR * 0.01, repayment_period * (1.0 / 12.0) * 0.5)
    / repayment_period)
```

The constants are doubles at `0093ddf8` (`0.01`), `0093b858` (`1.0`),
`0093dde8` (`1/12`), and `0093abd0` (`0.5`). `_CIpow` is called at `00871c00`,
then MSVC `__ftol` at `0086fab0` forces truncation toward zero.
`ParkEconomyTuning.MonthlyRepayment` uses double precision: the eight shipped results
are at least 1e-6 away from a truncation boundary (tested), so the x87 intermediates
cannot change them. Other authored values are not covered by that argument.

## Advisor Message and Queue

`Advisor_BuildMessage` writes a fixed 0x18-byte record. Confirmed construction fields are a 16-bit entity/subject ID at `+0x00`, context values at `+0x04/+0x08`, response ID at `+0x0c`, resolved or explicit comparison priority at `+0x10`, active byte at `+0x14`, filter flag at `+0x15`, and explicit-priority flag at `+0x16`.

### Response descriptor table

`Advisor_InitResponseDescriptors` (`00729530`–`007392b0`) is a straight-line static
initializer containing 9,977 `mov`, 668 `xor`, four register saves/restores, and one
`ret`; it has no branch or call. `ExportAdvisorDescriptorTable.java` reconstructs its
9,306 table writes and combines them with the four DWORDs preinitialized in the PE.
The result is exactly 665 records × `0x38` bytes at `DAT_009de020`, with raw
little-endian SHA-256
`2f3e6f76ecf6537130f7789b2a66a620f67fc85ec0a62a0fc92e2e682504c594`.

`Advisor_FindResponseDescriptor` (`0071b770`) exposes 664 records: 290 have state 0
and participate in automatic selection, 374 have state 1 and are reached only through
explicit game events, and the final state-2 record is the search sentinel. ID `0x285`
is rejected before scanning.

| Offset | Confirmed role |
|---|---|
| `+0x00` | initialization/selection state: 0 automatic, 1 explicit, 2 sentinel |
| `+0x04` | response ID |
| `+0x08` | message-group/type index |
| `+0x0c` | game/scenario-mode gate used by `0071bdc0` |
| `+0x10` | score callback address |
| `+0x20` | maximum queued count byte; every record contains 1 or 255 |
| `+0x24` | base advisor cue ID |
| `+0x28` | cue variant count |
| `+0x2c` | variant-selection mode; all 665 records contain 2 in this executable |
| `+0x30` | unresolved role; usually invalid ID `0x285` |
| `+0x34` | index resolved after SAM load by `0073d480` |

The extracted words are compiled into `AdvisorResponseDescriptorCatalog`; its lookup
preserves the sentinel and invalid-ID order. A parity test reconstructs all 37,240
bytes and checks the SHA-256. Callback addresses are evidence only and are never
invoked by managed code.

`Advisor_UpdateScheduler` selects a cue variant only when message `+0x08` is negative;
a non-negative explicit variant bypasses normalization. Modes 0–3 respectively use a
conditional increment with response-ID fallback, a saturating increment, an increment
then range normalization, or `ParkMap_NextRandom() % variant_count`. Values outside
`[0, variant_count)` become zero. The response-start helpers then use
`base_cue_id + variant` only when `variant < variant_count`; after a successful start,
history `+0x04` receives the variant, byte `+0x08` becomes 1, and counter `+0x10` is
incremented. `AdvisorCueVariantCore` preserves this exact signed/unsigned control flow,
including the unusual response-ID fallback in mode 0.

`Advisor_QueueMessage` stores eight records at advisor object `+0x1c`, stride `0x18`:

1. Fill the first inactive slot.
2. If all eight are active, ask `00718e90` for the lowest-priority candidate.
3. A slot is replaceable only when its response descriptor exists and its type is not 8.
4. Replace it only when the incoming message has a strictly higher priority.
5. If a replaceable slot exists, return success even when no replacement occurs because the incoming priority is equal or lower.
6. When presentation state at object `+0x10c` is already active, update the current-response global to the incoming response ID.

Before insertion, `Advisor_PassesQueueFilter` (`00718b40`) applies these branches in order:

1. Reject response type 1 while global `DAT_00a10219` is zero.
2. When the external timing gate is active, select one of the four `MessageGroups[].MinTimeSameMessage*` values using response-history `+0x10`, then reject while the external unsigned timing value is strictly lower.
3. When the incoming filter flag is zero and presentation is inactive, enforce `SayOnlyOnce` against history byte `+0x08`, then enforce a non-zero `DiscardAfterSlaps` against history `+0x0c`.
4. Count active queue entries with the same response ID and reject when that count is greater than or equal to descriptor byte `+0x20`. A missing descriptor returns maximum zero and is therefore rejected.
5. While presentation is inactive, reject when variant-selection mode `+0x2c` is zero and history variant index `+0x04` equals variant count `+0x28 - 1`. This branch is unreachable with the extracted table because every descriptor has selection mode 2, but its executable control flow remains preserved.

`IncParkAdvisor` connects `AdvisorQueueCore`, `AdvisorQueueFilterCore` and `AdvisorCueVariantCore` to ordinary Inc parks. The supported descriptors have mode 2 in `0071bdc0`. The tutorial, special modes and World use other paths.

### Autonomous park advice

The type-11 turn (`00637704` → `00718170` → `00718190`) asks `0071c0b0(1)` for one automatic descriptor. State 1 skips the budget increment at `0071c242`, state 2 wraps the cursor. All 290 automatic entries therefore consume their original slots even though only four score callbacks are connected. None of these IDs belongs to the six exclusion lists initialized by `0073d290` and resolved by `0073d480`.

| Response | Producer | Global SP samples |
|---|---|---|
| 1 | `0071c410` requires a closed park and a ride or sideshow (`005b5590`). `005b2120` counts waiting visitors in state 3, worth 20 each. | 1–3 |
| 2 | `0071c4d0` scores 99 for an open park with neither category. | 4–6 |
| 3, 4 | `0071c590` and `0071c600` call `005b2390` and `005b22d0`. Each visitor passing `0060be00` with truncated thirst or hunger strictly above 80 adds 1. | 7–9, 10–12 |
| 119, 120 | `0064f759` and `0064f8ad` send message 19 (`00435af0`, `00435b20`), argument 3 or 4. `007197a4` dispatches to `00719155` or `00719180`, score 20. | 342–343, 344–345 |
| 64, 65, 66 | [Wear crossing and breakdown](subsystem-visitor-arrival.md#wear-and-breakdown-005e4790-005e25b0-005e21a0), scores 100, 105, 107. | 191–193, 196–198, 199–201 |

The initial score must exceed 10 (`007182e2`, `007183a5`). `00718f80` keeps the first highest general priority. `0071aa18` deactivates the slot and the second score check at `0071aa92` accepts equality. The variant starts at −1 (`007177b0`) and cycles. The global SP number comes from cue record +4 (`00708bf0`, `0070b69f–0070b7b7`, `0070c5e3–0070c655`). The enable check reads `00a10218` at `007162b7`. In Godot, briefings, directors, open windows and unfinished voices take precedence over a new automatic presentation.

`00448da0` stamps the park turn on success. `00448e50` enables the repeat test when `stamp >> 2` is nonzero. `00448ea0` returns the unsigned difference `(turn >> 2) - (stamp >> 2)`. The first repeat checks the second time field because the presentation count already advanced. For generated gestures, M14 has zero budget (`00715985`), M15 is included at `00715b44`, and `007167cf` adds M15 and 1000 ms again. The scheduler adds a further 1000 ms at `00718584`.

Scope limits include selection and tutorial modes, unconnected descriptors, the exclusion table in `006242f0` and the existing on-foot tile projection. The gate baseline is read after restoring a save. Direct challenges retain their own sender and do not enter this queue. Tests are `IncParkAdvisorTests`, `IncBreakdownAdvisorTests` and `tools/test_park_advisor.gd` on a fresh Science campaign.

### Inc advisor history across saves

The original executable serializes two distinct objects.

| Native owner | Evidence |
|---|---|
| Global save returned by `0042a3b0` (`00bfc484`) | `0071832e–0071833b` addresses the table at `+0x14f0`. The two stream paths at `0074e155–0074e1b9` and `0074eba0–0074ebff` transfer `mHistory[i]` (`009e94ec`) 644 times, checking a full 20 bytes each time. The table ends at `+0x4740`. Each record holds the turn stamp, variant, presented byte, slap count and presentation count. |
| Advisor instance, serializer `007177f0` | `007178b4–007178eb` and `00717cb5–00717ce6` visit all eight queue records at `+0x1c`, stride `0x18`, through `0071af30`. Both paths also transfer `mNextAvailableQueuePos` at `+0xe0`, `mLastActionStarted` at `+0xe4` and `mLastActionDuration` at `+0xe8` (`007178eb–007179ba`, `00717ce8–00717dba`). The scheduler tests the unsigned sum of start and duration at `0071830e–00718328`. |

The automatic scan cursor is a separate word at `00c65220`, initialized at `0071b6ef` and passed to `0071c0b0` by `00718271–00718278`. Its serialization remains unconfirmed. The reset at `0064ba77` calls `007177b0` on a path that also resets park time. This loop resets the variant, presented byte and both counters, leaving the stamp word untouched. The serializer alone does not establish how history migrates between parks.

OpenTP v2 stores an optional `VisitorState.Advisor` per Inc park after its first successful automatic presentation. It preserves those response records, the automatic scan position and the remaining scheduler delay in milliseconds. Loading starts with an empty queue, observes the restored gate and lets future turns re-evaluate conditions. No interrupted voice, pending event or director is started by the checkpoint. Earlier saves without this field retain their original initial state. Native TPWS history import and global inter-park propagation remain outside this implementation.

`IncAdvisorHistoryTests` covers the shifted turn thresholds, variant changes, interrupted playback, scan phase and malformed state. For the UI regression, run `tools/test_advisor_history.gd` with `queue Astra` and an empty capture directory, then `tools/test_advisor_history_resume.gd` with a second capture directory and the same profile. The closed Science entrance produces SP_0001. Four scans of 290 turns each fall below the 300-unit shifted threshold. The fifth eligible scan should produce SP_0002 at the first stamp plus 1,450 turns.

## Advisor SAM Thresholds Identified (Not Yet Dispatched)

| Rule | Authored value |
|---|---:|
| minimum score considered | 10 |
| wealth-high cash | 200,000 |
| wealth-high score | 40 |
| bankrupt score | 100,000 |
| take-loan score | 70 |
| wages/income multiplier | 2× |
| wage averaging window | 3 months |
| high-wage score | 90 |
| visitors before generic hire advice | 40 |
| generic hire score | 120 |
| ideal rides per mechanic | 4 |
| extra-ride score | 10 |

## Remaining Ghidra Work

- Golden-test the recovered x87/`_CIpow` loan monthly-repayment formula and type every external statistics accumulator.
- Reproduce the valid and failed FILETIME conversion paths preceding `00608490`, then connect the proven calendar-event core to the shared simulation state.
- Type the post-close bankruptcy/time-notification tail in `Finance_CloseAccountingPeriod`.
- Port `Staff_ApplyMonthlySalaryEffects`, `StaffStrike_ConsiderAdvance`, and the remaining monthly receiver families before connecting the monthly bus.
- Type and port the score callbacks referenced by descriptor `+0x10`; do not call their extracted x86 addresses from managed code.
- Map the six lookup lists consumed by post-load resolver `0073d480` before assigning semantics to descriptor `+0x34`.
- Trace the automatic scan cursor, queued speech after loading and the history reset paths during inter-park travel.
- Type the seven `Person_COS_Score` weight globals and finish its x87 price modifiers. Its two lookup tables are now exported and ported.
