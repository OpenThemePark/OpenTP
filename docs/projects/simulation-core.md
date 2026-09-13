---
title: Simulation Core
summary: Reusable ports of verified Theme Park Inc simulation functions, shared by the Godot runtime and parity tests.
kind: project
status: active
audience: both
last_verified: 2026-09-12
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

- `source/OpenTP.Simulation/Finance/BankAccountCore.cs`
- `source/OpenTP.Simulation/Advisor/AdvisorQueueCore.cs`
- `source/OpenTP.Simulation/Advisor/AdvisorQueueFilterCore.cs`
- `source/OpenTP.Simulation/Advisor/AdvisorCueVariantCore.cs`
- `source/OpenTP.Simulation/Advisor/AdvisorResponseDescriptorCatalog.cs`
- `source/OpenTP.Simulation/Advisor/AdvisorResponseModeFilterCore.cs`
- `source/OpenTP.Simulation/Visitors/PersonCosScore.cs`
- `source/OpenTP.Simulation/Staff/StaffCandidateGenerator.cs`
- `source/OpenTP.Simulation/Timing/GameLoopFixedStepCore.cs`

## Dependencies

- .NET 8 only for the core library.
- Original SAM tuning and Ghidra evidence are inputs to defaults, not runtime library dependencies.
- Godot consumes the library through the root `OpenTP.csproj` project reference.

## Current State

The invented generic ledger, 30-day accounting cycle, automatic advisor prose, fitted visitor curves, placeholder staff movement, and guessed purchase hooks have been removed or disconnected. Exact isolated ports now cover the fixed-step scheduler and timing save transformation, finance object's local 32-bit transitions, visitor score core, staff candidate arithmetic, both RNG recurrences used by candidate initialization, and advisor queue/filter control flow.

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

## Godot Integration

Gameplay ports remain disconnected from Godot until each original caller and event order is known. In particular, construction/path/land purchases, staff hiring, payroll, finance UI, and automatic advisor display are not driven by substitute OpenTPI rules.

## Fidelity Boundary

| Behavior | Status | Evidence |
|---|---|---|
| Fixed-step catch-up, gate, cadence, and frame budget | confirmed and ported as isolated core | assembly `006a501c`–`006a50fb`, reset `006a574e` |
| Timing initialization and completed save/load transform | confirmed and ported as isolated core | `006a2160`, `006a2390`, `006a37cf`–`006a3804`, `006a43f3`–`006a442d` |
| Timing stream partial-failure mutations | not active | serializer calls return after each failed record; exact host I/O adapter is not yet ported |
| Integer money and initial cash 50,000 | confirmed/configured | `BankAccountInfo.InitialCash` |
| Finance object state and direct income/withdrawal transitions | confirmed as isolated ports | Ghidra `005bfd50`, `005c0760`, `005c07b0` |
| Loan take, installment, payoff, and query arithmetic | confirmed as isolated ports | Ghidra `005c0b10`, `005c0fc0`, `005c10f0`, `005c1230`–`005c1300` |
| Object/path/queue/land purchase callers | not active | authored prices are known, consuming functions and event order still pending |
| Advisor queue insertion/replacement core | confirmed and ported | Ghidra `00718820`, `00718e90` |
| Advisor response filter control flow | confirmed and ported as isolated core | Ghidra `00718b40`, `0071b9c0`, `0071bac0`–`0071bd20` |
| Advisor descriptor static construction/lookup | confirmed and ported | Ghidra `00729530`, `0071b770`; 37,240-byte SHA-256 golden test |
| Advisor mode availability | confirmed and ported as isolated core | Ghidra `0071bdc0`; external-call order tested |
| Advisor cue variant/history arithmetic | confirmed and ported as isolated core | assembly `007183b1`–`00718559`, helpers `0071a9f0`/`0071ad10` |
| Advisor scoring/dispatch | not active | 664 score callbacks, post-SAM `+0x34`, timing/history producers, scheduler state, and presentation still pending |
| Staff candidate arithmetic and RNG recurrences | confirmed as isolated ports | Ghidra `006302c0`, `0062cd30`, `006493e0`, `006902f0`; Standard.sam |
| Full staff-pool RNG call sequence and hiring | not active | unique-name retry loop `006300f0` and runtime sprite counts still pending |
| Visitor seven-factor arithmetic and tables | confirmed and ported | Ghidra `006101e0`, data `0093e5e8`/`0093e664` |
| Full visitor eligibility and post-modifiers | not active | helper calls and `__ftol` expressions still being typed |
| Accounting-period trigger/payroll | not active | `005c0b10` body is ported, original dispatch trigger and staff wage caller still pending |

The fidelity rule is now binary: a behavior is either supported by executable/SAM evidence and covered by a parity test, or it is not connected to gameplay.

## Build / Test

```bash
dotnet test source/OpenTP.Simulation.Tests/OpenTP.Simulation.Tests.csproj
dotnet build OpenTP.csproj
```

## Next Gameplay Slice

1. Map the callers and save ownership of every state field needed by the fixed-step callbacks, then build a headless per-tick trace surface. Do not connect the scheduler to Godot before those callback bodies share one authoritative state.
2. Locate the original dispatcher of `Finance_CloseAccountingPeriod` before enabling loan installments, payroll, or recurring costs.
3. Finish typing all `Person_COS_Score` helper returns and x87 price modifiers, then port the guards and post-modifier sequence.
4. Recover the x87 loan-payment initialization formula and connect admission collection only after all external statistics side effects are typed.
5. Rebuild the original staff pool lifecycle around the isolated arithmetic, including shared RNG ownership, sprite-count loading, unique-name retries, expiry, refresh, and hiring transitions.
6. Port advisor score callbacks by their proven domain dependencies, map post-SAM resolver `0073d480`, then connect timing/history and speech dispatch. Keep the distinct entity/WAD table at `DAT_00a13ab4` out of this model.
