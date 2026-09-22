---
title: Park Script VM
summary: Secondary park scripting VM scheduler, 0x118-byte record lifecycle, and TPWS persistence.
kind: reference
status: active
audience: both
last_verified: 2026-09-23
source_paths:
  - OGData/Game.exe
related:
  - index.md
  - subsystem-simulation.md
---

# Park Script VM

## Scope

The secondary park scripting VM owns a dynamically grown array of pointers to 0x118-byte script
records. `004e4300` persists it inside the TPWS `CSPS` chunk, with an inner `TPCS` magic. The
initial 100-entry allocation is capacity, not a fixed script limit: `004e3bf0` grows capacity by
50 entries when needed.

## Globals and lifecycle

| Global | Confirmed role |
|--------|----------------|
| `DAT_00a48684` | Pointer to dynamic slot array |
| `DAT_00a48688` | Current slot-array capacity/count used for iteration and persistence |
| `DAT_00a486a4` | Maximum executor handler dispatches per scheduling pass (50) |
| `DAT_00a486a8` | VM initialized flag |
| `DAT_00a486ac` | Current executing record |

`004e38c0` initializes the subsystem: flag 1, capacity 100, dispatch limit 50, and a zeroed
100-pointer slot array. `004e3930` frees live slots 1 through count−1, releases the array, and
clears the active/count globals. Game initialization reaches `004e38c0` via `00407f54` at
`004b0631`; park teardown reaches `004e3930` via `0040439f` at `006a4932`.

## Scheduler and executor

`004e3a70` is the scheduler tick (the older `AnimScheduler_Tick` name is too narrow). Both fixed
simulation loop variants call it every even 31 ms tick: `006a50b3` and `006a5be8` invoke thunk
`004031e3 → 004e3a70`.

For each non-null slot 1 through count−1, it compares current game time strictly against
`record+0x7c`. A record is eligible only when `now > nextEligibleTime`. If its state is 4, the
scheduler frees it; otherwise it calls executor `004e3580`.

The executor publishes the active record in `DAT_00a486ac`, publishes record `+0x14` and `+0x84`
as dispatch/operand globals, then invokes a function pointer indexed by `record+0x08` from the
dispatch table at `record+0x14`. Before a handler, it copies `+0x08` to `+0x10`, increments `+0x08`,
and executes no more than 50 handlers per dispatch. Terminal handler `0040c49b` sets state 4 and
clears `+0x114`.

## Record layout (0x118 bytes)

| Offset | Confirmed role |
|--------|----------------|
| `+0x04` | Owning VM slot index, assigned on insertion |
| `+0x08` | Next program-counter / dispatch-table index |
| `+0x0c` | Last/current program counter |
| `+0x10` | Previous PC copied by executor |
| `+0x14` | Dispatch-table base pointer; initialized/rebound to `009afb08` |
| `+0x18` | Lifecycle state |
| `+0x1c` | Depth/count for inline 20-DWORD stack |
| `+0x20..+0x70` | Inline stack/call-return entries |
| `+0x74` | Counter incremented by call/PC-rewrite helper |
| `+0x7c` | Next scheduler eligibility timestamp |
| `+0x80` | Interval added to `+0x7c` after normal dispatch |
| `+0x84` | Operand/variable-area base published during execution |
| `+0x88..+0xb4` | Constructor/copy context metadata; semantics unresolved |
| `+0xbc` | Asset/resource-derived constructor handle |
| `+0xc0`, `+0xc4` | Context/flags; clone path modifies `+0xc4` |
| `+0xc8`, `+0xcc` | Additional constructor context |
| `+0xd0..+0x113` | Auxiliary subregion |
| `+0x114` | Auxiliary active/terminal gate; terminal opcode clears it |

## States and timing

- **1: runnable.** Constructors `004e3460` and `004e46a0` set it; executor resets a non-paused
  record to it before dispatch.
- **3: suspended.** `004e3ee0` suspends the current record; `004e3f30` resumes it to state 1.
  Executor returns immediately for an already-suspended record.
- **4: completed/dead.** Terminal execution sets it; scheduler releases it only once due.

Constructors initialize `+0x80` to `0x3e` and `+0x7c` to `currentGameTime + 0x3e`. The unit of
this interval is not proven beyond its addition to the scheduler clock.

## Save/load

Writer `004e4300` writes `TPCS` (`0x53435054`), record stride `0x118`, dynamic slot-array length,
the pointer/occupancy array, and one raw 0x118-byte image for every occupied record. `CSPS`
terminates the outer TPWS chunk.

Reader `004e4410` validates `TPCS` and stride, reads the length and occupancy values, allocates
only occupied records, restores each raw image, then forcibly rebinds every restored `+0x14` to
`009afb08`. It clears slot 0 after load, so live scripts use slots 1 onward. Opcode encodings,
most context fields, and the semantic relation of scripts to park assets remain unresolved.
