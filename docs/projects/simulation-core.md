---
title: Simulation Core
summary: Reusable ports of verified Theme Park Inc simulation functions, shared by the Godot runtime and parity tests.
kind: project
status: active
audience: both
last_verified: 2026-12-23
source_paths:
  - source/OpenTP.Simulation
  - source/OpenTP.Simulation.Tests
related:
  - ../decompile/subsystem-economy-advisor.md
  - ../decompile/subsystem-peep.md
  - godot-runtime.md
  - runtime-roadmap.md
---

# Simulation Core

## Purpose

`OpenTP.Simulation` is the gameplay-domain layer. It has no Godot or asset-parser dependency, so the same deterministic rules can run in the game, unit tests, replay tools, a headless server, or future mod tooling.

## Responsibilities

- Own deterministic gameplay state and rules independently from rendering.
- Keep every financial mutation auditable and reproducible.
- Preserve executable integer arithmetic, lookup tables, data layout, and random-call order.
- Keep unverified behavior inactive instead of filling gaps with OpenTPI gameplay rules.

## Entry Points

- `source/OpenTP.Simulation/Audio/SoundPlayAtPositionCore.cs`
- `source/OpenTP.Simulation/Finance/BankAccountCore.cs`
- `source/OpenTP.Simulation/Finance/BankruptcyCore.cs`
- `source/OpenTP.Simulation/Finance/ParkEconomyTuning.cs`
- `source/OpenTP.Simulation/Finance/ConstructionCostCore.cs`
- `source/OpenTP.Simulation/Finance/MoneyDisplayCore.cs`
- `source/OpenTP.Simulation/Advisor/AdvisorQueueCore.cs`
- `source/OpenTP.Simulation/Advisor/AdvisorQueueFilterCore.cs`
- `source/OpenTP.Simulation/Advisor/AdvisorCueVariantCore.cs`
- `source/OpenTP.Simulation/Advisor/AdvisorResponseDescriptorCatalog.cs`
- `source/OpenTP.Simulation/Advisor/AdvisorResponseModeFilterCore.cs`
- `source/OpenTP.Simulation/Visitors/PersonCosScore.cs`
- `source/OpenTP.Simulation/Staff/StaffCandidateGenerator.cs`
- `source/OpenTP.Simulation/Staff/StaffCandidatePool.cs`
- `source/OpenTP.Simulation/Staff/StaffMonthlyPayrollCore.cs`
- `source/OpenTP.Simulation/Staff/StaffStrikeMonthlyCore.cs`
- `source/OpenTP.Simulation/Rides/RideMonthlyAccountingCore.cs`
- `source/OpenTP.Simulation/Statistics/IntegerStatHistoryCore.cs`
- `source/OpenTP.Simulation/Statistics/ParkStatisticsMonthlyCore.cs`
- `source/OpenTP.Simulation/Statistics/ParkStatisticsEntityCounterCore.cs`
- `source/OpenTP.Simulation/Statistics/ParkStatisticsMapRideValueCore.cs`
- `source/OpenTP.Simulation/Statistics/ParkStatisticsCompositeScoreCore.cs`
- `source/OpenTP.Simulation/Statistics/ParkStatisticsRideCounterCore.cs`
- `source/OpenTP.Simulation/Weather/WeatherMonthlyCore.cs`
- `source/OpenTP.Simulation/Weather/LightningRenderQueueCore.cs`
- `source/OpenTP.Simulation/Weather/LightningRenderQueueConsumerCore.cs`
- `source/OpenTP.Simulation/Weather/WeatherScheduleGeneratorCore.cs`
- `source/OpenTP.Simulation/Weather/WeatherApplyCore.cs`
- `source/OpenTP.Simulation/Weather/WeatherEffectModeCore.cs`
- `source/OpenTP.Simulation/Weather/WeatherAngleCore.cs`
- `source/OpenTP.Simulation/Weather/WeatherIntensityTickCore.cs`
- `source/OpenTP.Simulation/Weather/WeatherLightningGeometryCore.cs`
- `source/OpenTP.Simulation/Weather/WeatherLightningTickCore.cs`
- `source/OpenTP.Simulation/Weather/WeatherResetTickCore.cs`
- `source/OpenTP.Simulation/Weather/WeatherTickCore.cs`
- `source/OpenTP.Simulation/Weather/WeatherThunderSoundCore.cs`
- `source/OpenTP.Simulation/Timing/GameLoopFixedStepCore.cs`
- `source/OpenTP.Simulation/Timing/GameTimeFunnyClockCore.cs`
- `source/OpenTP.Simulation/Timing/GameTimeCalendarEventCore.cs`
- `source/OpenTP.Simulation/Timing/ParkCalendarClock.cs`
- `source/OpenTP.Simulation/Timing/ParkMessageBus.cs`

## Dependencies

- .NET 8 only for the core library.
- Original SAM tuning and Ghidra evidence are inputs to defaults, not runtime library dependencies.
- Godot consumes the library through the root `OpenTP.csproj` project reference.

## Current State

The invented generic ledger, 30-day accounting cycle, automatic advisor prose, fitted visitor curves, placeholder staff movement, and guessed purchase hooks have been removed or disconnected. Exact isolated ports now cover the fixed-step scheduler and timing save transformation, ordered calendar transition dispatch, finance object's local 32-bit transitions, visitor score core, staff candidate arithmetic, both RNG recurrences used by candidate initialization, and advisor queue/filter control flow.

## Implemented

- Exact local fields and 32-bit transitions of the finance object from its save/load schema and functions `005c0760`, `005c07b0`, `005c0b10`, `005c0fc0`, `005c10f0`, and `005c1230`–`005c1300`.
- Eight fixed 0x20-byte loan records, unsigned payoff comparisons, monthly principal/interest adjustment order, red-balance transition tracking, and `mProfitThisYear` behavior.
- Exact seven-component arithmetic block from `Person_COS_Score` (`006101e0`), including the 121-byte and 21-byte tables extracted from the executable.
- Exact `Staff_InitSlot` (`006302c0`) experience/wage/agency/sprite/timeout arithmetic and `Staff_ComputeMonthlyWage` (`0062cd30`) fixed-point rounding, driven by explicit call-site random values.
- Microsoft CRT `rand()` and `ParkMap_NextRandom` (`006493e0`) recurrences as separate stateful generators.
- Exact confirmed eight-slot insertion/replacement core from `Advisor_QueueMessage` (`00718820`) and `Advisor_FindReplacementSlot` (`00718e90`), including strict priority comparison and protected response types.
- Exact branch/comparison order of `Advisor_PassesQueueFilter` (`00718b40`): type-1 gate, unsigned repeat threshold, history flags, slap limit, response quota, and descriptor `+0x28/+0x2c` guard.
- Exact 665-record advisor response table reconstructed from static initializer `00729530`, including stable lookup order and a full-table SHA-256 parity test.
- Exact game/scenario-mode branch and external-call order from `Advisor_IsResponseModeAvailable` (`0071bdc0`).
- Exact cue-variant selection, cue-ID arithmetic, and response-history writes from `Advisor_UpdateScheduler` (`007183b1`–`00718559`).
- Stable reset behavior: a level reload clears scenario state without invalidating UI event subscriptions.
- Exact `GameLoop_Update` fixed-step scheduling from `006a501c`–`006a50fb`: signed 2000 ms catch-up clamp, wrapping 31 ms/tick increments, pause/mode gate, callback order, 2/8-tick timestamps, and unsigned three-batch frame budget.
- Exact three-read time-base initialization from `006a37cf`–`006a3804` / `006a43f3`–`006a442d`.
- Exact nine-DWORD timing save record order from `006a2160` and successful-load timestamp rebasing from `006a2390`; partial serializer failure behavior remains outside the port.
- Exact post-conversion day/month/year comparison and call order from `GameTime_UpdateCalendar` (`00608490`–`00608707`), including event codes `0x0b`/`0x0c`/`0x0d`, zero-to-one-based month arguments, delayed state writes, and finance close-before-year-reset behavior.
- Exact zero-extension, 64-bit multiply, signed divide-by-four, FILETIME multiply/add operation order from `006083f1`–`00608433`; the default 15,000 scale yields 3,750 funny seconds per ParkMap turn.
- Exact per-employee monthly payroll call/state order from `Staff_ReceiveBaseMessage` (`006265d8`–`00626615`), including wage at active-staff `+0x214`, wrapping ParkMap wage statistics, and continued post-withdraw effects when withdrawals are disabled.
- Exact ride/stall monthly accounting order from `Ride_ReceiveMessage` (`005defff`–`005df19c`), including operational-state running-cost suppression, prior-history lookup, six 144-entry rollovers, finance debit, and wrapping ParkMap statistics.
- Exact global park-statistics monthly rollover from `ParkStatistics_RollMonthly` (`005af220`–`005af634`): two initial snapshots, twelve ordered append-and-clear operations, five derived snapshots, delayed counter clears, bounded 50-entry sum, and final metric snapshots. Unported producers and the x87 division/`__ftol` boundary remain explicit callbacks.
- Exact independent cache guards and ordered entity-count loops from `005b0210` and `005b02e0`, including unsigned refresh comparisons, type-specific predicate/config calls, state-write order, and timer reset.
- Exact gate, entity filtering, low-byte mask, accumulation order, and final division from the x87 average producer at `005af940`–`005afa13`; CRT/x87 conversions remain explicit boundaries.
- Exact timed cache, descending 128×128 tile scan, eight predicate weights, ride-list traversal, inclusive config loop, wrapping product and signed `/100` from `005affb0`–`005b0181`.
- Exact eleven-component composite score from `005b81f0`–`005b8599`, including duplicated below-cap scans/calls, signed scaling, caps, predicate order, and final wrapping addition order.
- Exact type-3/config counter and stride-`0xf4` ride-ID exclusion scan from `005b5590`–`005b5642` and `006242f0`, including the config-zero-only byte threshold.
- Exact fresh-scan active entity-type counter from `005b2db0`–`005b2e32`, including its restricted type set and full unsigned requested-type comparison.
- Exact weather message-`0x0c` apply/broadcast/end-month/generate/advisor orchestration from `00641f60`–`00642167`.
- Exact scheduled-weather generation from `00642770`–`00642962`, including boundary gating, cumulative probability reads, the December `00a024e0`–`00a024ec` indexing, exclusive quality ranges, descriptor writes, and CRT `rand()` call order.
- Exact scheduled-weather application state, signed intensity arithmetic, type branches, lightning flag and external-call order from `00642a80`–`00642da4`.
- Exact weather-angle ParkMap RNG, unsigned `% 90`, absolute-value and x87 `FPREM 360.0` sequence from `00642cd2`–`00642d3b`.
- Exact effect-mode state and ambient sound-handle lifecycle from `00642ed0`–`00642f70`, including mode-specific call order and the mode-2 intensity reset.
- Exact weather tick intensity/render prefix from `0064223b`–`006422fe`, including wrapping absolute difference, signed step direction, presentation clamp, unclamped wind percentage and negative-target gate.
- Exact lightning/thunder tick block from `006422fe`–`00642437`, including unconditional thunder-delay decrement, two conditional ParkMap RNG calls, saved strike position and counter/write order.
- Exact four-RNG lightning geometry from `00642550`–`006426f6`, including unsigned map extents, `0x3fffffff` masks, x87 operation order, delayed ground-point clamps, and the unread third argument.
- Exact 16-entry lightning renderer-queue producer from `006edc50`–`006edd7e`, including capacity behavior, field-write order, optional odd `RDTSC` seed, direction normalization and late count increment.
- Exact queue-consumer management prefix from `006ec4c0`–`006ec64d`: descending lifetime update, 12-DWORD expiry compaction, temporary visual-state writes, signed modulo branch, and early-failure mutations. x87 brightness conversion and final graphics rendering remain explicit boundaries.
- Exact thunder position conversion/call at `006423fb`–`00642425`, including Z/Y/X `__ftol` order, low-DWORD coordinates, ambient category and sound ID `0x20`.
- Exact guarded positioned category-sound wrapper from `00652860`–`006528e7`, including the 0x1c-byte request layout and device return propagation.
- Exact weather reset suffix from `00642437`–`006424a5`, including the temporary normal descriptor, global-flag clear between apply calls and late target restoration.
- Exact full weather-tick composition from `0064223b`–`006424a5`, with the three verified kernels sharing state and environment in executable order.
- Exact six-category monthly staff-strike cadence from `StaffStrike_ProcessMonthly` (`00632c20`), including signed population guards, duplicate-turn suppression, turn-write order, and the active-strike end branch.

## Godot Integration

Gameplay ports are connected only once their original caller and event order are known. Connected: the park account, construction, path and queue spending and resale; the fixed-step calendar; the hiring pool and candidate placement; the monthly wages, running costs, account close and bankruptcy. Land purchases, the finance screens, revenue and automatic advisor display remain disconnected rather than driven by substitute OpenTPI rules.

## Fidelity Boundary

| Behavior | Status | Evidence |
|---|---|---|
| Fixed-step catch-up, gate, cadence, and frame budget | confirmed and ported as isolated core | assembly `006a501c`–`006a50fb`, reset `006a574e` |
| Timing initialization and completed save/load transform | confirmed and ported as isolated core | `006a2160`, `006a2390`, `006a37cf`–`006a3804`, `006a43f3`–`006a442d` |
| Timing stream partial-failure mutations | not active | serializer calls return after each failed record; exact host I/O adapter is not yet ported |
| Calendar day/month/year transition dispatch | confirmed and ported as isolated core | `006083d0`; constructors `00435890`, `00435900`, `00435970`; broadcast `00436dd0` |
| Funny-time to FILETIME conversion failure behavior | not active | arithmetic/conversion path `006083f1`–`0060848a`; failed annual conversion can expose an uninitialized local |
| Integer money and initial cash 50,000 | confirmed/configured | `BankAccountInfo.InitialCash` |
| Finance object state and direct income/withdrawal transitions | confirmed as isolated ports | Ghidra `005bfd50`, `005c0760`, `005c07b0` |
| Loan take, installment, payoff, and query arithmetic | confirmed as isolated ports | Ghidra `005c0b10`, `005c0fc0`, `005c10f0`, `005c1230`–`005c1300` |
| Per-employee payroll orchestration | confirmed and connected (salary effects not ported) | `00626390`, `006265c0`; wage `+0x214`, statistics `+0x1fa58` |
| Global park-statistics monthly rollover | confirmed and ported as isolated core | `005aec00`, `005af220`–`005af634`, recent-sum helper `005bc4a0` |
| Two cached global entity-count producers | confirmed and ported as isolated cores | `005b0210`–`005b02aa`, `005b02e0`–`005b0399` |
| Global type-1 `+0x1bc` average producer | confirmed and ported as isolated core | `005af940`–`005afa13`; x87/`__ftol` operations explicit |
| Global weighted map/ride value producer | confirmed and ported as isolated core | `005affb0`–`005b0181`; tile/config/CRT dependencies explicit |
| Global composite monthly score | confirmed and ported as isolated core | `005b81f0`–`005b8599`; entity resolution dependencies explicit |
| Composite-score ride counter and exclusion predicate | confirmed and ported as isolated cores | `005b5590`–`005b5642`, `006242f0` |
| Composite-score active entity-type counter | confirmed and ported as isolated core | `005b2db0`–`005b2e32` |
| Monthly weather scheduling receiver | confirmed and ported as isolated core | `00641f60`–`00642167` |
| Scheduled-weather generator | confirmed and ported as isolated core | `00642770`–`00642962`; raw config-address reads and CRT RNG remain explicit dependencies |
| Scheduled-weather application | confirmed and ported as isolated core | `00642a80`–`00642da4`; audio/effect/render service bodies remain explicit dependencies |
| Weather angle transform | confirmed and ported as isolated core | `00642cd2`–`00642d3b`; consumes one serialized ParkMap RNG value |
| Weather effect-mode transition | confirmed and ported as isolated core | `00642ed0`–`00642f70`; presentation/audio service bodies remain explicit dependencies |
| Weather tick intensity/render prefix | confirmed and ported as isolated core | `0064223b`–`006422fe`; composed into `WeatherTickCore` |
| Weather lightning geometry | confirmed and ported as isolated core | `00642550`–`006426f6`; four serialized ParkMap RNG calls and x87-to-float stores preserved |
| Lightning renderer queue producer | confirmed and ported as isolated presentation core | `006edc50`–`006edd7e`; renderer state and `RDTSC` remain disconnected from Godot |
| Thunder position/audio request | confirmed and ported as isolated presentation cores | `006423fb`–`00642425`, `00652860`–`006528e7`; final device dispatch remains explicit |
| Weather lightning/thunder tick block | confirmed and ported as isolated core | `006422fe`–`00642437`; geometry core integrated, render/audio bodies explicit |
| Weather tick reset suffix | confirmed and ported as isolated core | `00642437`–`006424a5`; delegates both applications to exact `00642a80` port |
| Complete weather tick | confirmed and composed, not runtime-connected | `0064223b`–`006424a5`; intensity, lightning/thunder and reset kernel order tested |
| Global scalar snapshot getter | confirmed through explicit environment read | `00622490` reads `[ECX+0x00]`; caller object is global `00aa012c` |
| Monthly x87 quotient conversion | not active | precision-sensitive MSVC `__ftol` remains an explicit dependency |
| Staff monthly salary/morale effects | not active | role-dispatched body `0062cda0` remains to be ported |
| Staff strike monthly cadence | confirmed and ported as isolated core | `00632c20`; full decision/state machine `006330b0` remains external |
| Object, path and queue purchase callers, resale | confirmed and connected | `005db1b0`, `0067cb70`, `005e7890`, `005e75f0` |
| Land purchase caller | not active | price known, native path not traced |
| Advisor queue insertion/replacement core | confirmed and ported | Ghidra `00718820`, `00718e90` |
| Advisor response filter control flow | confirmed and ported as isolated core | Ghidra `00718b40`, `0071b9c0`, `0071bac0`–`0071bd20` |
| Advisor descriptor static construction/lookup | confirmed and ported | Ghidra `00729530`, `0071b770`; 37,240-byte SHA-256 golden test |
| Advisor mode availability | confirmed and ported as isolated core | Ghidra `0071bdc0`; external-call order tested |
| Advisor cue variant/history arithmetic | confirmed and ported as isolated core | assembly `007183b1`–`00718559`, helpers `0071a9f0`/`0071ad10` |
| Advisor scoring/dispatch | not active | 664 score callbacks, post-SAM `+0x34`, timing/history producers, scheduler state, and presentation still pending |
| Staff candidate arithmetic and RNG recurrences | confirmed as isolated ports | Ghidra `006302c0`, `0062cd30`, `006493e0`, `006902f0`; Standard.sam |
| Staff hiring pool and candidate placement | confirmed and connected; buildings as targets not active | `00631f30`, `00631b40`, `00630d10`, `006319e0`, `004d4eb0` |
| Visitor seven-factor arithmetic and tables | confirmed and ported | Ghidra `006101e0`, data `0093e5e8`/`0093e664` |
| Full visitor eligibility and post-modifiers | not active | helper calls and `__ftol` expressions still being typed |
| Accounting-period trigger | confirmed as isolated event chain | `006083d0` month event `0x0c` → `00436dd0` → finance receiver `005c08e0` → `005c0b10` |
| Ride/stall monthly accounting | confirmed and connected (running cost) | `005defff`–`005df19c`; statistics offsets `+0x6e8..+0x14c7` |
| Post-close bankruptcy notification | confirmed and connected | `005c0b10` tail, `00608d50`, `005c08e0` |

The fidelity rule is now binary: a behavior is either supported by executable/SAM evidence and covered by a parity test, or it is not connected to gameplay.

## Build / Test

```bash
dotnet test source/OpenTP.Simulation.Tests/OpenTP.Simulation.Tests.csproj
dotnet build OpenTP.csproj
```

## Next Gameplay Slice

1. Map the callers and save ownership of every state field needed by the fixed-step callbacks, then build a headless per-tick trace surface. Do not connect the scheduler to Godot before those callback bodies share one authoritative state.
2. Reproduce funny-time/FILETIME conversion and the shared message-bus receiver registration, then connect the now-proven `0x0c` finance path without bypassing other monthly receivers.
3. Finish typing all `Person_COS_Score` helper returns and x87 price modifiers, then port the guards and post-modifier sequence.
4. Recover the x87 loan-payment initialization formula and connect admission collection only after all external statistics side effects are typed.
5. Give employees their native movement, work states and animation, then the strike state machine `006330b0` and the salary effects `0062cda0`.
6. Port advisor score callbacks by their proven domain dependencies, map post-SAM resolver `0073d480`, then connect timing/history and speech dispatch. Keep the distinct entity/WAD table at `DAT_00a13ab4` out of this model.
