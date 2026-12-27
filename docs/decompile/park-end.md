---
title: Park end (game over and winning)
summary: Native bankruptcy, dismissal and win flow, the end.wad celebration and the OpenTPI port.
kind: reference
status: active
audience: both
last_verified: 2026-12-23
source_paths:
  - OGData/Data/levels/jungle/features/end.wad
  - scripts/Runtime/Loading/LevelLoader.GameEnd.cs
  - scripts/Runtime/UI/GameEndScreen.cs
  - source/OpenTP.Files/Formats/VM/RseMachine.cs
  - tools/test_park_end.gd
related:
  - subsystem-economy-advisor.md
  - subsystem-gamescreen.md
  - subsystem-rse.md
---

# Park end

A park ends in one of three ways: bankrupt, dismissed ("sacked") or won.
Only the win uses `end.wad`; a lost park uses its own entrance gates and rides.

## Native triggers

| Address | Behaviour | Confidence |
|---|---|---|
| `005c0b10` | on closing a period: balance (`+0x14`) below zero for more than 5 months of 30 days since timestamp `+0x128` broadcasts message `0x13`, subtype 2 | confirmed |
| `005c08e0` | that message, with park mode (`+0x1eab78`) not 4 and no end object (`DAT_00aa10c4`), opens popup type 8 | confirmed |
| `005c47d0` | opens popup type 7 (win) and advisor message `0x1a3` when the world objective counter `*DAT_00bfc484` reaches 0 (callers `005c7a2f`, `005c8851`, `005c8911`) | confirmed |
| `00526960`, `00527420` | popup dismissal by message type: `0x5d` win (`0064a0b0`), `0x5e` bankrupt (`00649e60(0)`), `0x5f` dismissed (`00649e60(1)`) | confirmed |

What sends `0x5f` (the dismissal) was not traced.

## Lost park (`00649e60`)

| Step | Behaviour | Confidence |
|---|---|---|
| 1 | park mode becomes 4 | confirmed |
| 2 | end screen `0050afc0` with UITEXT 921 (bankrupt) or 922 (sacked) | confirmed |
| 3 | every ride (entity type 3, flag 4): `005e4c00` sets script variable 4 (`VAR_BREAKSTAT`) to 1 | confirmed |
| 4 | the pending "thing" list is emptied | confirmed |
| 5 | two looping sounds are silenced (`00657050(0)`, `00657130(0,0)`, the second playing event `0x5b`); which systems own them was not traced | partial |
| 6 | `0064f640(0,1)` sets the entrance gate script variable 0 (`VAR_COMMAND`) to 2 (0 close, 1 open) | confirmed |

## Won park (`0064a0b0`)

The catalog object named like `DAT_00aa16d0` ("End") is instantiated (`005db1b0`),
its handle is kept in `DAT_00aa10c4`, then `0050b330` shows UITEXT 923.

The screens dismiss on a left click after 2000 ms (when `DAT_00a1021d` is set) or
on Escape (`0050ace0` game over, `0050ae00` win). The win callback also removes
the end object (`0064a1f0`).

## Shipped data

Each park has `features/end.wad`: `End.MD2` with clips `Endm1`–`Endm3`,
`End.RSE` and `AnimCtrl.RSE`. `End.RSE` spawns `AnimCtrl.RSE` (`SPAWNCHILD 9`),
runs a 10 s timer, dips the music, adds its objects and sets `VAR_STATUS` to 1.
`AnimCtrl.RSE` runs three rounds of particles 93–95 and sound 209 in step with
`WAITANIM 5 n`. `END.SAM` sets `Info.Id` 1605, `DontApplyOffset` and
`ConstrainCamera` 1. The models rest below ground and rise with their clips.

Command 2 of `Gates.RSE` (jungle) dips the music, plays the closing clip twice
(the second time turbo), then `TRIGANIMSPEED`, a wait and an event. Without
`TRIGANIMSPEED` the gates stay open. Its handler `006a832a` takes the animation
id, the section and a duration destination; the fourth operand appears to scale
the speed in thousandths (partial). Only the four parks' gate scripts use it.

## OpenTPI port

`LevelLoader.EndPark(Bankrupt | Dismissed | Won)` follows the two tables above:
breakdowns and the gate command, or the `end.wad` install and its screen.
Bankruptcy comes from the account's month close
([economy](subsystem-economy-advisor.md#bankruptcy-condition)). Dismissal and winning are
only reachable from the debug menu (Level tab, "End of park"): their rules are not ported.

Choices that are not native:

- This ending has no bound `SPAWNCHILD` companion, so `AnimCtrl.RSE` runs as a second
  script on the same object;
- `TRIGANIMSPEED` triggers the clip at normal speed;
- the camera views and the text placement are OpenTPI's (the native constrained
  viewpoint was not traced); the text is UITEXT in the chosen language, lettered
  in the pause menu's font.

`tools/test_park_end.gd` covers a win and a bankruptcy on jungle and science.
