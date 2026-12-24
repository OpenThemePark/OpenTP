---
title: Progress by topic
summary: One row per gameplay topic - what works, what is missing, and how it is checked.
kind: summary
status: active
audience: both
last_verified: 2026-12-24
source_paths:
  - source/OpenTP.Simulation
  - scripts/Runtime
related:
  - current-state.md
  - ../index.md
---

# Progress by topic

Update the row whenever a topic changes. **Done** means it works in the park, **Partial**
that some rules are missing or stand-ins, **Not started** that nothing runs.

| Topic | State | Works | Missing | Check |
|---|---|---|---|---|
| Game data and setup | Done | Inc and World installs, first-start wizard | | |
| Building and paths | Partial | objects, paths, queues, demolition, costs | obstacles, land purchase cost, coasters | `tools/test_ride_queue.gd`, `test_park_finance.gd` |
| Visitors: arrival and walking | Done | bus, gates, fee judgement, strolling | weather effect on arrivals | `tools/test_visitors.gd`, unit tests |
| Visitors: needs | Partial | hunger, thirst, toilet, nausea, litter | thoughts, pranks, items in hand | unit tests |
| Shops and side shows | Partial | chosen, paid, effects, prices | food ingredient, price opinion | unit tests, `test_park_life.gd` (shop sale) |
| Rides | Partial | queue, ride, wear, breakdown, price | track rides, riders on some rides, upgrades | `tools/test_ride_visitors.gd` |
| Hiring and staff list | Done | pool, hire, fire, patrol areas | rename, move | `tools/test_park_staff.gd`, `test_park_windows.gd` |
| Employee work | Partial | clean, repair, wander | tiredness, rest room, strikes, crime, plants, animation | unit test (repair) |
| Training | Partial | room, ability by job, progress, experience gain | cost, cancelling, saving; job of each ability is inferred | unit test |
| Research | Partial | lab, scientists, two projects, work rate, cost, locked catalogue | ride upgrades, research saved, per-category shares | unit test, `tools/test_research.gd` |
| Missions | Partial | briefing, bank and visitor goals, research, staff, obstacle opening (stand-in) | golden tickets, awards, shares, obstacle work | `tools/test_missions.gd` |
| Challenges | Not started | listed | playing them | |
| Money | Partial | account, costs, wages, running costs, loans, bankruptcy | park value, income history, shares | `tools/test_park_charges.gd`, `test_park_bankruptcy.gd` |
| Management windows | Partial | all bottom bar entries open | figures the game does not record read n/a; message centre | `tools/test_park_windows.gd` |
| Save and load | Partial | original saves, OpenTP saves of paths, objects, staff, account | visitors, research, training, prices, patrols | `tools/test_save_load.gd` |
| Weather and park end | Partial | from the debug menu | game rules that trigger them | `tools/test_weather.gd`, `test_park_end.gd` |
| World lobby and keys | Partial | four islands, flights | keys earned | `tools/test_lobby.gd` |
| Android | Partial | debug APK, touch and pad | release build, frame rate on large parks | by hand |
