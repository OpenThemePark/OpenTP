---
title: Staff Activity Histories
summary: Six serialized 30-sample staff activity-history ring buffers embedded in each staff record.
kind: reference
status: active
audience: both
last_verified: 2026-09-23
source_paths:
  - OGData/Game.exe
related:
  - subsystem-research.md
  - subsystem-peep.md
---

# Staff Activity Histories

The six adjacent 0x88-byte areas in each staff record are activity-history ring buffers, not task
records. They retain normalized samples for staff UI/statistics activity categories: working,
patrolling, resting, training, researching, and striking.

## Ring-buffer layout

Each buffer object is 0x88 bytes:

| Object offset | Field | Type | Confirmed role |
|---------------|-------|------|----------------|
| `+0x00` | temporary | float | Temporary sample |
| `+0x04..+0x7b` | data | `float[30]` | Activity history samples |
| `+0x7c` | currentEntry | int | Current ring index |
| `+0x80` | numEntries | int | Capacity, initialized to 30 |
| `+0x84` | wrappedAround | byte | Set on index rollover; `+0x85..87` padding |

`FUN_0062f2b0`, the per-buffer SAM serializer, contains the literal labels `mCurrentEntry`,
`mNumEntries`, `mWrappedAround`, `mTemp`, and repeated `mData_i_`, establishing the above field
roles.

| Activity | Buffer object | `Data[0]` |
|----------|---------------|-----------|
| Working | staff `+0x29c` | `+0x2a0` |
| Patrolling | `+0x324` | `+0x328` |
| Resting | `+0x3ac` | `+0x3b0` |
| Training | `+0x434` | `+0x438` |
| Researching | `+0x4bc` | `+0x4c0` |
| Striking | `+0x544` | `+0x548` |

`FUN_006267c0` serializes all six: its calls at `00627a5d`, `00627a83`, `00627aa9`, `00627acf`,
`00627af5`, and `00627b1b` pass the object bases in the listed order.

## Update and reset behavior

`FUN_0062d1a0` sums the seven staff tick counters at `staff+0x280..+0x298`, divides each tracked
counter by that total, advances the matching 30-entry ring, writes the resulting float at
`Data[currentEntry]`, and then clears all seven counters. It is invoked by common staff receiver
`FUN_006265c0` for message `0x0b` at `0062662d`. The receiver also handles monthly salary on
message `0x0c`, but the cadence of `0x0b` itself is not yet proven and must not be assumed monthly.

`FUN_00625f90`, `FUN_00626190`, and `FUN_0064df80` initialize/reset every buffer with
`currentEntry = -1`, `numEntries = 30`, `wrappedAround = 0`, and zero temporary sample.
