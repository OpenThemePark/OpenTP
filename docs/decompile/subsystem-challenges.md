---
title: Challenges
summary: How Game.exe triggers, offers, runs and decides a challenge.
kind: decompile
status: active
audience: both
last_verified: 2026-12-24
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
| `005c7930` | daily update: fail early, win early unless `CheckAtEndOnly`, decide at the end |
| `005c4dd0` | current figures per type |
| `005c3db0` | early failure per type |
| `005c3f60` | win test per type |
| `005c4250` / `005c47d0` | won: cash, tickets, share effect / lost: back to offered, loss counted |

Not traced: what each park figure read by `005c4dd0` counts, the extra stop condition at `005b1d30`,
and the effects of repeated losses.
