---
title: Economy and Advisor Subsystems
summary: Ghidra-confirmed bank/admission/loan behavior, authored economy constants, and the advisor message layout and eight-slot priority queue.
kind: reference
status: active
audience: both
last_verified: 2026-09-13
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

The 2026-09-12 headless pass used `FindStringRefs.java`, `DumpDecompiledFunction.java`, and `RenameFunctions.java` against the repo-backed `OpenTP` project. The following names are now stored in the Ghidra database:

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
| `00718820` | `Advisor_QueueMessage` | inserts into or replaces an entry in the eight-slot advisor queue |
| `00718b40` | `Advisor_PassesQueueFilter` | applies response-type, repeat-time, history, slap, duplicate-count, and descriptor gates |
| `0071a930` | `Advisor_BuildMessage` | constructs the 0x18-byte queue record |
| `00719470` | `CAdvisor_ReceiveMessage` | dispatches game messages into advisor responses |
| `0071b9c0`/`0071bc20` | `Advisor_GetResponseValue28`/`Advisor_GetResponseValue2C` | expose the final filter's two descriptor fields without assigning unproved semantics |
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
`OpenTP.Simulation.Finance.BankAccountCore`; the event that calls this function and
the later bankruptcy notification remain disconnected.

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
then MSVC `__ftol` at `0086fab0` forces truncation toward zero. A managed substitute
is not yet connected because parity of the CRT pow implementation and its x87
intermediates still needs golden verification. The exact event producer for accounting
closure also remains to be identified.

## Advisor Message and Queue

`Advisor_BuildMessage` writes a fixed 0x18-byte record. Confirmed construction fields are a 16-bit entity/subject ID at `+0x00`, context values at `+0x04/+0x08`, response ID at `+0x0c`, resolved or explicit comparison priority at `+0x10`, active byte at `+0x14`, filter flag at `+0x15`, and explicit-priority flag at `+0x16`.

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
5. While presentation is inactive, reject when descriptor `+0x2c` is zero and history `+0x04` equals descriptor `+0x28 - 1`.

`AdvisorQueueCore` ports the confirmed insertion/replacement behavior, including the exact success result, type-8 protection, and special-message copy. `AdvisorQueueFilterCore` ports the exact filter branch/comparison order and the 0x14-byte response-history fields it reads. Descriptor loading plus the external timing, history, campaign-mode, and presentation-state producers remain mandatory inputs; automatic advice generation/display stays disabled until those producers and the scheduler are reproduced. OpenTPI does not synthesize replacement prose.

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
- Identify the exact event producer and cadence that invokes `Finance_CloseAccountingPeriod` through finance event case `0xc`.
- Reproduce construction/loading of the advisor response-descriptor table at `DAT_009de020` (stride `0x38`, count `DAT_009e7198`) into stable response IDs. Confirmed fields include response ID `+0x04`, type `+0x08`, mode gate `+0x0c`, priority callback `+0x10`, maximum queued count `+0x20`, and filter values `+0x28/+0x2c`.
- Identify the exact producers and units behind the two timing helpers used by `Advisor_PassesQueueFilter`; the authored four-way threshold selection itself is ported.
- Type the seven `Person_COS_Score` weight globals and finish its x87 price modifiers. Its two lookup tables are now exported and ported.
