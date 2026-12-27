---
title: Visitor Arrival and Walking
summary: Arrival, spawn, gate admission, walking and leaving of visitors in Game.exe, the native map they walk on, and how the runtime runs them.
kind: reference
status: active
audience: both
last_verified: 2026-12-25
source_paths:
  - OGData/Game.exe
  - source/OpenTP.Simulation/World
  - source/OpenTP.Simulation/Visitors
  - scripts/Runtime/Visitors/ParkVisitors.cs
  - scripts/Runtime/Visitors/ParkVisitors.Presentation.cs
  - scripts/Runtime/UI/Inc/Windows/IncVisitorDialog.cs
related:
  - index.md
  - subsystem-peep.md
  - subsystem-economy-advisor.md
---

# Visitor Arrival and Walking

Decompiled with Ghidra 12.1.4 headless on a read-only copy of the project
(`Game.exe` SHA-256 `6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7`).

## Ported

| Original | Port | Check |
|----------|------|-------|
| `005d7b60` tile edge test | `World.NativeTileEdges` | instruction oracle |
| `00640c50`..`00640320` path search | `World.NativePathSearch` | instruction oracle |
| `0063dd20` mover and steering | `World.NativeWalker` | instruction oracle |
| `0067f970` tile from `base.map` byte | `World.NativeParkMap.InitialTile` | instruction oracle |
| `006157d0` fee judgement | `Visitors.NativeVisitors.Judge` | instruction oracle |
| `005b05d0` park score | `Visitors.NativeParkScore` | unit tests from the decompile |
| `005bcb10`, `005bcd60` arrival | `Visitors.NativeArrival` | unit tests from the decompile |
| `00619ff0` states 2-8, `0x16`, `0x1e` | `Visitors.NativeVisitors` | unit tests from the decompile |
| `00619ff0` states `0xd`-`0x11`, `0x13`, `0x14` | `Visitors.NativeVisitors` (`.Rides.cs`) | synthetic ride test |
| `005e5670` ride call, `005e3cc0` evict, `00619980` release | same | synthetic ride test |
| `005e0cb0` queue places | `Visitors.NativeRideQueue` | unit tests from the decompile |

The oracles are `tools/native_path_search_x86_oracle.py`, `native_walker_x86_oracle.py`,
`native_tile_init_x86_oracle.py` and `native_admission_x86_oracle.py`. The state machine and
the full arrival sequence have no instruction oracle. The selection branch alone is
reproducible with `python3 -B tools/native_transport_choice_x86_oracle.py OGData/Game.exe`
using Unicorn. See `TransportUsesTheSavedMapSeedOnlyForAnUnspecifiedVehicle`.

## Removal during a ride

On Game.exe `6cfe1937…`, cleanup at `005de780` constructs a removal event at
`005de7dd` and sends it at `005de829`. The event type is 0x0a and the removed ID
is the word at +8. The consumer `0060d120` compares that ID with the visitor's
current target at +0x204.

- State 0x14 reappears at the stored position with zero velocity and voice 0x80.
  There is no ride sale. The visitor does not move to the exit path.
- For a waiting visitor, `0061ac40` unwraps state 8 and tests states 0x0e through
  0x11. `00619700(0)` dismisses locally, applying the medium happiness penalty and
  voice 0x80 for IDs divisible by eight.
- Every targeted visitor loses the small happiness increment (byte at
  `00a01a78`), clears +0x204 and enters state 6. The four history slots at
  +0x20a are checked even on other visitors. A match clears the same slot in
  both the ridden and refused arrays, as seen at `0060d1f4..0060d215`.
- The separate word at +0x206 is also cleared on a match. Its use is unknown
  and it is not represented in the port.

See `NativeVisitors.RemoveRide`, the five demolition cases in `NativeVisitorsTests`,
and `tools/test_remove_occupied.gd`. These are scoped observations. Neither
`0060d120` nor `0064fb90` has a retained r12 witness for a reviewed function card.

## Coordinates and map

- `base.map` tile attributes start at file offset `0x48`. Native tile `(x, y)` is the byte
  at `0x48 + x * 128 + y`. The runtime `TileGrid` reads from `0x44`, so native `(x, y)` is
  grid tile `(y + 4, x)`.
- World X is `(x - minRow) * 10`, world Z is `-(y + 4 - minColumn) * 10`.
- Fixed items (`FixedItemInfo.*`, `TicketBooth[i].*`) are read as native `(PosX, PosY)`.
  `005d83e0` also subtracts `MapInfo.FixedItemOrigin`; it is zero in science, water and
  arabian. In jungle-type levels it would clip the entrance, so the port uses file
  coordinates in every level. This difference is **not explained yet**.
- A player path is tile type 1 with flag `+0x0e & 0x20`, joined to path neighbours by the
  connection bits `0x01` (`y-1`), `0x04` (`x+1`), `0x10` (`y+1`), `0x40` (`x-1`).

## Tile edges (`005d7b60`)

`from` is the tile left, `to` the neighbour, types are the `+0x08` dword of the 0x48 byte
tile record. In this order:

1. The map border is closed.
2. Onto a path (1) from anything but a queue (3, 9): open.
3. Type 4 to type 4 is open; onto type 4 otherwise closed.
4. Onto type `0x1e` with `+0x24 == 0`: open, except in mode 2.
5. Mode 3 opens types `0x1e` and `0x20`; mode 2 opens `+0x0f & 4` tiles with `+0x24 == 0`.
6. Closed: `to+0x0e & 0x40`, types 2, 5, 7, 8.
7. Onto a queue from a path or queue, or from a queue onto a path: open only when the
   connection bits `+0x0c` of `to` hold the bit pointing back.
8. An object of type `0x0b`, `0x0d`, `0x10`, `0x12` or `0x19` on the tile closes it unless
   its `+0x0e` low half is set (`0067f890`, `006855e0`).
9. From anything but a path or queue: open. In mode 1, from a path onto other ground: open.
10. What remains is closed, except from type 9 or 10 onto type 0 in the `+0x0d` direction.

## Arrival (`005bcb10`, `005bcd60`)

The arrival object holds the turn of the last departure (`+0x00`), the visitors aboard
(`+0x0c`) and an offloading flag (`+0x10`). One park turn (248 ms):

1. While not offloading, when `(turn >> 2) - (last >> 2) > Arrival.TimeBetweenArrivals`,
   draw the load and set the flag.
2. While offloading, on the transport phase (`00650130`): `-1` or `6` calls a transport
   (`0064fb90`, vehicle 1 below 36 people, 2 up to 60, 3 above). Phase 2 drops one visitor
   per turn (`005bcf90`); at zero it records the turn and sends the transport away.
3. When nobody waits to go home (`006503f0`: head of the drop-off 0 tile in state `0x1e`),
   phase 4 sends it away. When somebody waits, phases `-1`, `0`, and 2 with nobody aboard,
   call it.

`0064fb90` sets variable 0 of the running vehicle's script; variable 1 is the phase. Only one
vehicle runs. With none running it builds one, after removing the last: 1 `bus`, 2 `heli`,
3 `mono` (strings at `009d53ec`, `009d53f8`, `009d5404`), a missing one replaced by 3, 2, 1 in
that order, and 0 (the homeward calls, step 3) drawn at random from the three. At phase 6
`00650130` forgets the vehicle and returns `-1`. `006508f0` gives its drop-off stop: A, B, C.

World's `tp.exe` lists `bus`, `seaplane`, `Ferry` side by side; the runtime gives them the same
three places and the same load sizes, which is inferred and not traced.

The runtime keeps the three scripts loaded, hidden and stopped until called, and restarts the
called one (`ParkVisitors`, `tools/test_transport_calls.gd`). Hiding at phase 6 is OpenTPI's:
the original keeps the object until the next call. When called with zero and no active
vehicle, `0064fcb1..0064fcf6` advances the park seed at `+0x1eab3c` once (multiply,
add, rotate right by 13), stores the rotated bits, then uses the unsigned magnitude
modulo 3 as the zero-based vehicle. A specified vehicle bypasses the draw. From seed 1,
the first eight unspecified vehicle IDs are 2, 1, 3, 1, 1, 3, 1, 2 and the stored seed
ends at `82428a80` (Game.exe SHA-256 `6cfe1937…`, x86 capture). The runtime now uses
the saved park stream in `NativeVisitors.ChooseTransport` for this call.

```
n = trunc((score + Arrival.NewParkBonus) * (weather% * 0.01f) / max(1, Arrival.PointsPerVisitor))
n = max(n, Arrival.MinPeople)
```

`weather%` is 100, or `Arrival.{Rain,Storm,Snow,Heatwave}PercentageModifier`. `0.01f` is
slightly below 0.01, so an exact quotient truncates one lower. People in the park plus the
load are capped at 1500. The score `005b05d0` is zero in a park without rides.

## Park score (`005b05d0`)

Over the ride list, for attractions whose config `+0x600` is 0 or 2 and that `005dfc90`
accepts (not closed or condemned, opened, queue start present and queue shorter than four
times the capacity), with `N` placed attractions of the type:

```
score += (AttractionValue + Attraction[period].NewBonus) / N      period = age / NewAttractionDecayTime, bonus only for 0..2
```

`age` is in park days since the first instance of the type was built. A track ride
(`+0x14c`, `Bumper.WhichTrackType`, not 0) uses its own age and `N = 1`. The defaults come
from the category file (`rides/Rides.sam`: decay 60; `features/Features.sam`: 30); no shipped
object file sets the decay time. That `+0x600` is `Info.WhichUIType` (0 ride, 2 sideshow) and
`+0x80`/`+0x84` are `AttractionValue`/`NewAttractionDecayTime` is **inferred** from the
values and the setting schema at `009a3390`, not traced to the parser write.

The runtime checks room in the queue, including the single path tile for a sideshow
without a built queue. In `005e0550`, `005e05c5` counts the first tile even with no
further link. At four waiting customers a one-tile queue fails `005dfc90`. This does not establish
parity for track readiness or an attraction between placement and its first sync.

## Spawn (`005bcf90`, `0060c3f0`)

Drop-off tile of the transport in use (stop A, B or C). Draws from the park RNG, in order:

1. `rand % 5`: animation pace.
2. Exit level `ExitLevel + rand % (2 * ExitLevelVar) - ExitLevelVar`.
3. `index = rand % 8`, then `p = rand % 100`: generation 0 below `PercentageOfKids`, 1 and 2
   for parents and grandparents, else `index`. Type is `8 * generation + index`.
4. Cash `StartingCash * (100 + rand % (2V + 1) - V) / 100`, `V = StartingCashVarPc`.
5. Three starting needs, one discarded draw, the prankster roll.
6. Sprite `(rand >> 2) % sheets`.
7. Two draws (crossing side, unused), then a route to booth `id % booths`, toggling the low
   bit on failure. State 2. Happiness starts at 50.

## States (`00619ff0`, state at `+0x2c0`)

| State | Handler | Action |
|-------|---------|--------|
| 2 | `00615a80` | Walk to the booth; runs when `id & 3 == 0` or the bus is coming. Arrived: 3 if the park is closed, else 4. |
| 3 | `00615b40` | Park open and gates open: unpaid goes back to 2; the head of its tile routes to entrance `rand & 1`, state 5. Otherwise leaves after `150 + rand % 200` turns. |
| 4 | `00615e90` | Judge the fee, then pay (state 3), wait or leave. |
| 5 | `00616790` | Cross the gate, then state 6. |
| 6 | `00614a40` | Emote above happiness 80 (at most every 100 turns); leave at happiness 0, exit level 0 or closed park; on `rand & 3`: 0 and 2 choose a ride, 1 walks to a random destination. |
| 7 | walk | Random destination; on arrival may chain another. |
| 8 | - | Emote for 10 turns, then the previous state. |
| `0x16` | `00618620` | Walk to drop-off 0, then `0x1e`; back to 6 if still willing and on a path. |
| `0x1e` | `00618790` | Phase 4 removes the person; phases 1-3 step back onto the drop-off tiles. |

The park closed flag is `park+0x1eab44` (`0064fa30`): 1 when the park is created
(`006474c0`), written by `0064f640` when the player closes or opens the park. `0064fa50`
reads the gate script's status variable.

`006157d0`: `GP = score / (rand % ((D >> 1) + 1) + D) + M`
(`D = ExcitementToCostDivisor`, `M = MinimumEntryFee`), `AF` the fee. When `GP <= M` and
`AF <= M`: pay. Else if `GP * Average <= AF`: expensive when `AF < GP * Expensive` (wait
`50 + rand % 50`, happiness -15, leave at 0), otherwise leave at once. Else if
`AF <= GP * Cheap`: pay, happiness +15. Else pay. With the shipped `AF` 25 and no ride,
every visitor finds the park expensive and in the end leaves.

## Attractions

The person holds the attraction id at `+0x204`. `00610080` takes the best scoring ride
(at least 10, ties on odd turns) that is open, has room and can be walked to the back of its
queue (`005dfc90`). `006101e0` scores it: distance, queue length when nearer than 3 tiles,
excitement against the person's preference; times `DecisionVariable2` while the ride is at
most `DecisionVariable1` days old; times the generation percentage; 0 for the same kind as
the last ride; divided for recently ridden (`+0x20a`) and refused (`+0x212`) rides.

| State | Handler | Action |
|-------|---------|--------|
| `0xd` | `00616ac0` | Walk to the queue's back. There: refuse when excitement differs by more than 44 or the queue is longer than the person tolerates, else join and go to the place. |
| `0xf` | walk | To the place `005e0cb0` gives: four people a tile. |
| `0xe` | `006176c0` | Move up; leave when too long, too unhappy, or 100 turns at one place. Called at the head: `0x10`. |
| `0x10` | `00617f80` | Walk to the stand point of the entrance tile, then write the id into `VAR_LETMEON` (`005e4420`). |
| `0x11` | - | Wait until the script clears `VAR_LETMEON`, then leave the queue, state `0x14`. |
| `0x14` | - | Riding, until the script names the person in `VAR_LETMEOFF`; then `00619980` puts them on the exit tile. |
| `0x13` | `00618380` | Walk to the path beside the exit tile, then 6. |

The stand point is ride tile `+0x46` at `UsageInfo.EntryCellStandPos`; the appear point is
tile `+0x48` at `UsageInfo.ExitCellAppearPos` (`005e1440`). Each fraction is kept as
`int(f * 255)` 256ths of a tile. The settings describe a ride entered from `-y`; at 90
degrees `(x, y)` becomes `(y, 1-x)`, at 180 `(1-x, 1-y)`, at 270 `(1-y, x)`. The port reads
the turn from the side of the entrance tile the queue is on (`NativeRide.Spot`).

Ride tick (`005e4cb0`, `005e5670`): an open ride calls the head of its queue when
`VAR_LETMEON` is 0, `VAR_ONRIDE < VAR_CAPACITY`, nobody is already called, and
`VAR_RUNNING` is 0 or `Info.RunsContinuously` (type `+0x6c`). Tolerance (`005dfe00`) is
`max(4, QueueWaitTimeConstant * capacity * speed factor / duration)`. A ride that shuts
dismisses its queue one person a turn. On the way out (`006118d0`, `00612740`, `00611da0`)
happiness gains `PerfectRide`, `GoodRide` or `OKRide` by how close the excitement is, plus
`UsageInfo.HappinessEffect`.

## Bouncing riders (`006adbd0`)

Each filled bounce slot draws its person at the model node with mask `0x800` and number
`context+0x70` (1, or `BOUNCESETNODE`) plus the slot. The height is
`max(node, root + base + (12 + id % 7) * sin(x))` with `base` from `BOUNCESETBASE` (+0x6e),
`x = (int(ms * (speed * 0.005 + 0.8)) % 1000) * 0.003125` and `speed` the context word
`+0xc0` (50 until the game writes the ride speed). The sprite is the person's own sheet,
`.ESP` animation 12 (table `009cda94`, id 14), one frame each 500 ms. A broken ride draws
them standing at the node; that part is not ported. `Visitors.NativeBounce` carries the
rule.

Model nodes are placed from a footprint corner; the runtime moves them with the meshes
(`ModelTransformComposer.FootprintRecentering`). Walk segments (`WALKON` `006aa7b7`,
`WALKOFF` `006ad120`, `WALKGET` `006ad060`) last 100 ms for each whole model unit between
their two nodes; `ADDHEAD` only draws the rider.

## Ride settings (`005dfb10`, `005dfa00`, `005e3df0`)

Capacity is script variable 2, held inside `UsageInfo.MinCapacity..MaxCapacity`; duration is
variable 3, held inside `MinDuration..MaxDuration`. The excitement of a ride without a track
is `int(clamp(duration / InitDuration, 0.75, 1.25) * clamp(speed / InitSpeed, 0.75, 1.25) *
UsageInfo.ExcitementLevel)`. No speed control is ported, so the speed part stays 1. A placed
ride opens its settings from its context menu (`RideDialog`, a stand-in for the original
screen) and can be closed and reopened there or from that menu.

## Wear and breakdown (`005e4790`, `005e25b0`, `005e21a0`)

Condition (`+0x54`) and life (`+0x58`) start at 100. An open ride is looked at every 8 turns.

- Every 64 turns, while `VAR_RUNNING > 0` or `Info.RunsContinuously`, condition loses
  `(load + speed) * WearRate * 0.5` if anyone is on (`VAR_ONRIDE`), and life loses 2% of that
  (not for `Info.IsSpecial`). `speed = v / MaxSpeed * 0.9`, then `(speed + 1.1) / 2` from
  `RedLineSpeed` up and `speed + 0.1` below. `load = riders / MaxCapacity`, then
  `load * 0.9 + 0.1` (the second branch, `RedLineCapacity <= riders * 0.1`, is never met
  with the shipped settings).
- Under `RideBreakDown.WarnPlayer` (5) the game sets `VAR_WORN`.
- Condition or life below 1 with `VAR_BREAKSTAT` 0: life loses 5 more and `VAR_BREAKSTAT`
  becomes 1. The script answers with `VAR_BROKEN`; `005e5960` then shuts the ride
  (`005e5160` state 1), or condemns it (state 4) when its life is used up.
- A repair (`005e2910`) puts condition back to 100 and clears `VAR_WORN` and
  `VAR_BREAKSTAT`; life stays.

Ported in `NativeRide.Age` and `NativeRide.Repair`. `005e276e–005e27e7` reloads the
stored condition, truncates to a byte and sends response 64 only when this value is
below `RideBreakDown.Imminent` (config +0x3c8, 10.0) and the same byte plus this
turn's wear reaches the threshold. The x87 addition can miss a crossing that a
comparison against the previous condition would catch.

With `VAR_BROKEN` and nonzero life, `005e59db` calls `005e5160(1)`. The sole
call to `00435690` at `005e549d` creates message 7 with the ride ID at +8.
Condemnation sends 8 instead. `005daeb0` walks mechanics from park +0x1eab80,
link +0x5d0, target +0x5d8. No mechanic queues 65. All busy queues 66. A targetless
mechanic is available unless `0062b010` returns 3 or 4 (native rest and strike
states 2–5, currently absent from the park simulation). A mechanic already
heading there can produce 67 at `005db06f`, as can assignment at `005da4d4`.
Its actual callback at `009df808` points through `00408ec7` to `0071c3d0`
which returns zero. The SAM score 110 read by `0071eab0` is unused here.

Sideshow and feature wear, automatic dispatch from the imminent threshold and
the follow-up UI for the ride subject remain outside this advisor connection.

## Random destination (`00609f70`)

From a connected tile: `rand % 5 + 1` steps along the connections, never into a queue from a
path nor into an exit, not straight back when another way exists, then a random point of the
final tile (fractions clamped to 5..123). Off the paths: eight rays of up to four tiles for a
path tile, then five random tiles within 5.

## Movement

- `0060b7f0`/`0060b8e0` store the target and call `0063ee80` -> `0063e3a0` on the mover.
- The path search is a greedy walk toward the target that follows walls on both sides
  (budget 60000), shortened and completed with diagonal corners. The mover keeps a window of
  five waypoints, 16.16 fixed point, one step per park turn, top speed `0x3333`.
- The mode is 0 inside the park, 1 outside.
- `0060b3f0` (table `009cfb20`) only selects the walk or run animation. `0060b460` gives
  the sprite a new frame time, not a frame count: see [walk pace](#walk-pace).

## Runtime

`ParkVisitors` runs one turn on each park turn and interpolates between turns. It mirrors
player paths (not queues) into `NativeParkMap`, drives the park's `bus` script in place of
the animation test loop, takes the closed flag and gate status from the entrance gate script,
and collects the fee into the park account. The ticket price is set from the gate's "Edit
entrance" menu (a stand-in screen, not the original one).

## Walk pace

`0060b460` computes `speed = distance * 3.829657e-05` (distance of the turn, 65536 to a tile),
doubled when walking. `005d10f0` turns it into `62.0 / speed` milliseconds per frame
(`0093e11c` = 62.0), truncated and held at 250 at most. `005d1080` hands it to the sprite
(`004e42b0`, sprite +0x80), which advances on its own clock. At top speed (0x3333 a turn) a
walker changes frame every 61 ms, a runner every 123 ms. Walk and run have 8 frames.

OpenTPI advanced by `speed` frames once a turn, four times too slowly, which made visitors
slide. Ported in `Visitors.NativeAnimation`; `ParkVisitors` advances the frame every drawn
frame.

## Thoughts (`00638960`, `006388f0`, `0060fc60`)

The thoughts object of a person keeps the last thought (+0x80), the bubble sprite (+0x84) and
the turn it went up (+0x8c). A thought is also its line in `THOUGHTS.str`.

- Nothing happens when the same thought is up; a mischief (21) holds 120 turns against any.
- The type is stored first. The bubble goes up only if `gap` turns passed since the last one:
  20 for 1-4, 7 and 14; 60 for 8-11 and 22; 40 for 23; none for the others.
- No bubble in the first person view (`DAT_00a1465c & 0x16`).
- The bubble goes after 12 turns (120 for a mischief).
- Its picture is one animation of sprite set 13: `Spr_tb` (16) then `Spr_tc` (14). The switch
  maps thoughts 1-30 to 8, 9, 10, 14, 11, 12, 15, 0, 1, 2, 3, 5, 4, 6, 7, 13, 16, 17, 18, 19,
  20, 24, 25, 21, 23, 27, 26, 22, 29, 28. The sprites' draw offset puts it above the head.

`00619b50` (every fourth turn of a person, not on a ride) calls `0060fc60` one time in ten.
Thresholds are `PeepInfo.ThoughtBubble*` in the settings (`ThoughtSettings`). In order: hunger
and thirst both over 90 (3); toilet over `NeedTheLoo` (4); hunger (1); thirst (2); nausea over
`Sick` (14); littered share around over `Mess` (7); happiness over `Happy` (9) or under
`Unhappy` (11).

Events ported: fee too dear (6); ride not exciting enough (12), too exciting (15), queue too
long (16); too long at one place (12); toilet need reaching 95 (4); nowhere to stroll (17);
thrown out of a shut ride, one in three (13); side show lost (6); after a use, a happiness
change over 14 gives 5 and under 5 gives 6 (`00612740`, `HappyDiffFor*` 24, 14, 5, 1); shops
and toilets are left out, their change weighing factors not ported.

The denominator of the litter share (path tiles of the square of four tiles around) is
**inferred**. Not ported: thoughts of pranks, rumours, weather and staff; the gate on
`DAT_00c65b80`.

## Voices and crowd (`0060be90`, bank `cat_kids`)

`0060be90` plays a `cat_kids` sound at the person's place.

| Sound | When | Who |
|-------|------|-----|
| `0x4d` | a cheer (acts 5-9 of `0060fb30`) | `id % 3 == 0` |
| `0x7e` | an upset gesture (act 4) | `id % 3 == 0` |
| `0xd5` | a very poor visit (act 10) | `id % 3 == 0` |
| `0x85` | the toilet thought of `0060fc60` | `id & 0xf == 0` |
| `0x80` | giving up a queue (`00619700`) | `id & 7 == 0` |
| `0xcc` | being sick | all |
| `0xd0` | paying (`006126d0`) | all |

Not ported: `0x84` (in `00612740`, food portion or quality), `0xcf` (a prank), `0x80` on
removal by staff. The gestures themselves are not animated: the visitor stands.

`006a4fd0` counts the persons within four tiles of the tile watched (`005b19c0`, capped at
100) and `00657080` sets control 7 of sound `0x5b`, a looping sequence whose groups are chosen
by that value: the murmur of the crowd. `ParkVisitors.MurmurCrowd` does the same each turn
with the middle of the view, or the camcorder's position.

## Visitor card and list

`00599400` builds the card and `00599b80` fills it: number (+0x200); rides (+0x1ec), side shows
(+0x1f4), prizes (+0x1f8) and purchases (+0x1f0) tried or won; happiness bar (`happygrad.tga`,
+0x1bc); preferred excitement bar (`ridestatbar.tga`, +0x2a8); status as `KIDSTATES` of the
state (the attraction's name while riding); thought picture and text. The card shows **no**
cash nor time in the park. `0051e4a0` and `0051ece0` build the list: number, kind,
satisfaction, thought.

`IncVisitorDialog` shows the same figures with OpenTPI's window skin; layout, plain bars in
place of the two textures and the follow button are OpenTPI's. A click on a visitor with the
selection tool opens the card. **Not traced:** which click opens it in the original, and the
previous and next buttons. Female forms of the status and thought lines are not chosen.

Sprites come from `esprites.wad/Generic/{Kids,Parents,Grandparents}`: animation 0 stands,
1 walks, 2 runs (kids only); direction 0 is the back view, 2 the profile facing screen
right, 4 the front; 1 to 3 are mirrored for leftward movement. The park camera shows the
`.TPC` frames and the camcorder the `.FPC` ones.

A ride is offered when it is in `rides`, has a queue that reaches a path, and its script
takes passengers by opcodes the machine carries out: `BOUNCE`, `WALKON` or script variables
with `ADDHEAD`. Bouncing riders are drawn; the others are out of sight while on the ride.
Only the bellows has been checked in game.

`tools/test_visitor_life.gd` checks walk pace, bubbles, voices, the crowd and the card,
`tools/test_visitors.gd` the loop on screen and `tools/test_ride_visitors.gd` a whole
ride.

## Needs, shops and litter

Read with Ghidra 12.1.4; unit tests only, no instruction oracle.

- Spawn (`0060c3f0`): thirst and hunger `rand % 50`, toilet `rand % 30`, nausea 0.
- `00619b50`, when `(id & 3) == (turn & 3)`: litter on the tile costs happiness; when
  `(turn & 15) == 0` toilet +1, hunger +2, thirst +2; nausea, hunger or thirst at 100 and
  toilet above 80 cost 1 happiness each, toilet at 100 one more.
- Choice (`006101e0`): thirst, hunger, toilet and nausea enter the seven factor score.
- Queue start (`005e03c0`, `005e0a50`): the tile in front of the entrance counts as the queue
  even without queue pieces, so a shop has a queue of one tile.
- Settlement (`006118d0`, `00612740`, `006126d0`): the price kept at boarding (+0x1b4) leaves
  the cash; happiness, nausea; a shop lowers thirst and hunger, adds toilet need and litter.
- Side show (`005e7a00`): won when `rand % 100 <= threshold`; a winner gains
  `log2(prize / price) * 15` happiness.
- Ride nausea (`00611da0`): `(100 - hunger) / 20 * (excitement / RideVomitDivisor)`.
- Toilet (`005e78e0`, `005e3990`): cleanliness loses `need * 0.05`, dirty below 25. Nausea
  above 90 costs 50; a dirty toilet 20; otherwise happiness gains half the need.
- Litter (`00614a40`, `00616f10`): at nausea 100 one turn in three is vomit; with more than 89
  litter in hand one turn in four goes to a bin within three tiles, else to the floor.
- Employees (`005d52a0`, `005da3d0`, `005d1a30`, `005d3c10`): handymen take dirty toilets and
  litter, mechanics worn or broken rides, the nearest nobody else has; all wander otherwise.

Inferred or OpenTPI choices: win chance is `100 - InitChanceOfLoosing` and the prize is
`InitCostOfGoods`; a lost side show costs `SmallHappinessChange`; a person without the price
turns away; cleaning takes 20 turns and a repair 80; a handyman sees litter 16 tiles away; an
entertainer within 3 tiles gives 1 happiness a need tick. `RideVomitDivisor` is left at 10.

Not ported: the food ingredient, weather on needs, items in hand, pranks,
staff tiredness, rest rooms, patrol areas, training, strikes, crime, plants and research.

## Differences from the original, not ported

- Track rides are not chosen.
- Rides whose script uses `COAST`, `BUMP`, `TOUR` or `LIMBO` keep nobody yet, so they are
  not offered.
- Weather and items in hand do not change the choice; no detour to a side show while walking; speed and duration keep their built values.
- The steps onto the ride and out of it are straight (`0060b8e0` and `0060b7f0` route them
  across one tile).
- Riders that walk on (`WALKON`) or sit (`ADDHEAD`) are not drawn.
- Pranks, the advisor price messages.
- Weather does not change the load (always 100%).
- The order of the sprite sheets within a generation (`006902f0`) is unverified.
- Booth facing (`0061a540`, state 4) is not applied.

### Open obstacle decks in Inc

The comma in an opened bridge is walkable ground. The descriptor at
`009a3e90` selects shape variant 1. `00419f49..00419f86` and
`0041aeb6..0041aef8` use the table at `0098df88`. Its record at
`0098dfe8` is comma, type `0x1e`, direction 0. At `005d7c55..005d7c6f`,
`0067f6f0` checks the type and the zero word at +0x24 for the mode 0
visitor step. The deck preserves existing flags and Word24. Writes to that
word during opening remain unverified. In Arabian the two rows cross columns
31 through 34. Godot already reads the cleared shape to mark the first-person
deck. The visitor map now receives those cells once per opening and rebuilds
them after loading, independently of the charged path list. See
`NativeParkMapTests.ArabianBridgeJoinsBanksOnlyAfterOpeningWithoutLayingAPath`.
