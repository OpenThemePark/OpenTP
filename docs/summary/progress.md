---
title: Progress by topic
summary: One row per gameplay topic - what works, what is missing, and how it is checked.
kind: summary
status: active
audience: both
last_verified: 2026-12-25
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
| Building and paths | Partial | objects, paths, queues, demolition, costs | land purchase cost | `tools/test_ride_queue.gd`, `test_park_finance.gd` |
| Visitors: arrival and walking | Done | all transports called on demand, gates, fee judgement, strolling | weather effect on arrivals, island vehicle sizes inferred | `tools/test_visitors.gd`, `test_transport_calls.gd`, unit tests |
| Visitors: needs | Partial | hunger, thirst, toilet, nausea, litter | pranks, items in hand | unit tests |
| Visitors: thoughts, voices, card | Partial | walk pace, thought bubbles, voices and crowd murmur, visitor card and list ([traced](../decompile/subsystem-visitor-arrival.md#thoughts-00638960-006388f0-0060fc60)) | gestures not animated; prank, weather and rumour thoughts; original window art | `tools/test_visitor_life.gd`, unit tests |
| Shops and side shows | Partial | chosen, paid, effects, prices | food ingredient, price opinion | unit tests, `test_park_life.gd` (shop sale) |
| Rides | Partial | queue, ride, wear, breakdown, price | track rides, riders on some rides, upgrades | `tools/test_ride_visitors.gd` |
| Track rides and coasters | Partial | visitors ride a closed track; it is built pylon by pylon from the station's own, on the yellow cells, or bought as a prebuilt design (`.cos`); the builder has the original tool panel with prefabricated loops (no swap or incline); drawn with its pylon, track and car models (pylon ground reserved and design cost paid; heights, yaw and rail section from the game's data, the game's reach, angles, price, curve and train speed rules; saved in OpenTP saves, no refund, riders not drawn); [port order](../decompile/subsystem-coaster.md#port-status-and-order); Placement preview of the original: two large side arrows for the track, a small in and out arrow pair for the queue and exit; ride loop | `tools/test_coaster_buy.gd`, `test_coaster_build.gd`, `test_coaster_ride.gd` |
| Cinematics | Partial | arrival flight on a new park, gate to a new park (open afterwards, board lettered), obstacle cameras | gate framing is OpenTPI's; board wording not checked against the original | `tools/test_cinematics.gd` |
| Obstacles | Partial | works site when the mission starts, clearing animation when it is met, one model per replaced obstacle; qualified staff named, clearing started by the player | employees seen walking to the obstacle | `tools/test_obstacle_work.gd` |
| Hiring and staff list | Done | pool, hire, fire, patrol areas | rename, move | `tools/test_park_staff.gd`, `test_park_windows.gd` |
| Employee work | Partial | clean, repair, wander | tiredness, rest room, strikes, crime, plants, animation | unit test (repair) |
| Training | Partial | room, window like the original, ability by job, progress, cancel, experience gain | cost, saving; job of each ability is inferred; the original offered an engineer only Ride Upgrading in one park, so abilities may unlock by level | unit test |
| Research | Partial | lab, scientists, two projects, work rate, cost, locked catalogue | ride upgrades, research saved, per-category shares | unit test, `tools/test_research.gd` |
| Missions | Partial | briefing, bank and visitor goals, research, staff, obstacle opening (stand-in), golden tickets, company shares, game end, park land opened by completed missions, promotions from challenges 14, 20, 28 and 21 | awards other than training, progress per player | `tools/test_missions.gd`, `test_land_expansion.gd` |
| Challenges | Partial | listed, read aloud; offered, accepted, prepared, run, won or lost with cash and golden tickets for the sales, takings, visitor, happiness and ride-customer types (18 of 30) ([traced](../decompile/subsystem-challenges.md)) | figures of the other types; a challenge under way is not saved | unit tests, `tools/test_challenges.gd`, `test_challenge_sales.gd` |
| Money | Partial | account, costs, wages, running costs, loans, bankruptcy | park value, income history, shares | `tools/test_park_charges.gd`, `test_park_bankruptcy.gd` |
| Management windows | Partial | all bottom bar entries open | figures the game does not record read n/a; message centre | `tools/test_park_windows.gd` |
| Save and load | Partial | original saves, OpenTP saves of paths, objects, staff, account | visitors, research, training, prices, patrols | `tools/test_save_load.gd` |
| Weather and park end | Partial | from the debug menu | game rules that trigger them | `tools/test_weather.gd`, `test_park_end.gd` |
| Park music | Done | tracks by number of visitors on foot, joined without a fade ([rule](../decompile/subsystem-music.md)) | attract screen values; damaged arabian and water tracks in the checked installs | `tools/test_music.gd`, unit tests |
| World lobby and keys | Partial | four islands, flights | keys earned | `tools/test_lobby.gd` |
| Android | Partial | debug APK, touch and pad, dual screen on AYN Thor | release build, frame rate on large parks | by hand |
