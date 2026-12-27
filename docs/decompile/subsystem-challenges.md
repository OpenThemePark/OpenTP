---
title: Challenges
summary: How Game.exe triggers, offers, runs and decides a challenge.
kind: decompile
status: active
audience: both
last_verified: 2026-12-27
source_paths:
  - source/OpenTP.Simulation/Missions/ChallengeCore.cs
related:
  - subsystem-parkmap.md
---

# Challenges

Traced in `Game.exe`; implemented in `ChallengeCore.cs`. Field names come from the save serialiser (`005c2320`).

| Address | Role |
|---|---|
| `005c7630` / `005c21e0` | load `Challenges.sam` into ten 0x90-byte slots; `GTPrize` is at least 1 |
| `005c36d0` | trigger: type condition and day > `MinDaysTilTrigger`, or day > `MaxDaysTilTrigger`; offer after `DaysDelay` |
| `005c8140` | offer one challenge when none is preparing or running; next one after `DaysBetweenOffers` |
| `005c55a0` | accept: `GracePeriodLimit` days of preparation |
| `005c5860`, `005c5680` | start: `TargetTime` days |
| `005c7930` | per-turn update against calendar deadlines. Fail early, win early unless `CheckAtEndOnly`, decide at the end |
| `005c4dd0` | current figures per type |
| `005c3db0` | early failure per type |
| `005c3f60` | win test per type |
| `005c4250` / `005c47d0` | won: cash, tickets, share effect / lost: back to offered, loss counted |

## Evaluation timing

In Inc, the entity loop at `006495c1` dispatches type 19 through
`006375e0` and table entry `00637898`. The branch at `00637767` reaches
`005c7930` on each simulation turn. With the manager enabled, the scan
at `005c797e` selects the active branch for preparing and running slots.
The idle branch at `005c7b40` checks waiting triggers and calls `005c8140`.
`tools/native_challenge_tick.py` traces all ten slot positions in each of
the five states. The test stops as the original code reaches measurement
or the idle scan. It supplies the mode and assumes an enabled manager.

A timer based on screen updates changed the turn of a win after loading.
In the Arabian balloon replay the thirtieth sale occurred at turn 22089.
The original continuous run had two tickets at 22090 and the reloaded
run had zero. The turn callback restores the two tickets at that observation.
The counter on an unaccepted safety letter does not measure condition.
Check the rides directly before accepting.

## Counts from sales

`005e5de0` (money taken at an attraction) adds to the running challenges through `005c8940`, by
`UsageInfo.ShopType` and, for food (2) and drink (4) shops, `SpecialIngredient`:

| Shop | Challenge type counted |
|---|---|
| food or drink, ingredient 1 (hot dog) | 2 |
| food or drink, ingredient 2 (salt) | 1 |
| food or drink, ingredient 3 (ice) | 3, and the money to 45 |
| food or drink, ingredient 4 (sugar) | 4, and the money to 45 |
| gift (1) / type 3 / costume (5) / balloon (6) | 5 / 8 / 7 / 6, one per sale |

Ride users leaving are counted for types 17, 52, 57 and 58 (`0061a540`).

## Arabian food scare (10, type 42)

The trigger at `005c38bd` calls `005b9380` and looks for an object of type 3
whose descriptor has ingredient 1 at +218. It does not check the first sale.
The starting transition at `005c57bb` closes the corresponding counters through
`00650800`. The user cannot reopen them during state 3 (`005c8b70`).
The automatic expiry path at `005c73d0` reaches the open-state write despite
the diagnostic at `005e1ec0`. Early loss leaves the kiosk closed but unlocks it.

`005c50a0` calls `005b0a30(1)`. The visitor survey at `005b0830` checks the
current tile through `0060be00` and reads the last thought at +c4, independent
of the visible bubble. Drop bucket zero and start with slots 0, 1 and 2.
Scan ids 3 through 30. Replace the first weakest slot only on a strict increase.
An empty slot returns 31. Four equal counts for 4, 3, 2 and 1 return 3, 1 and 2.

`005c54e0` and `005c7aa6` test the signed quotient of remaining FILETIME ticks
by one day. With one complete day left, thought 1 causes early failure.
One tick later the expiry path wins even with thought 1. The type 42 save
keeps the second within the deadline day. Other types still use day deadlines.

Reproduce with `tools/native_challenge_10.py` and `tools/native_inc_hotdog.py`.
These probes isolate the transitions and the Science sales counter. They do
not replay the entire campaign. The second-loss share-price effect, other
unconnected challenge types and deferred notifications need separate checks.
