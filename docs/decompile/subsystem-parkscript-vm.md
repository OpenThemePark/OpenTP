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
100-pointer slot array. `004e3930` is a flawed/partial shutdown: it clears initialized flag before
its conditional record-free loop, rendering that loop unreachable; it frees only the slot array and
clears array/count globals. Normal record frees use per-slot kill `004e3e90`, scheduler state-4
retirement, or CSPS loader `004e4410` (which does free old live records before rebuild). Game
initialization reaches `004e38c0` via `00407f54` at `004b0631`; park teardown reaches `004e3930`
via `0040439f` at `006a4932`.

## Scheduler and executor

`004e3a70` is the scheduler tick (the older `AnimScheduler_Tick` name is too narrow). Both fixed
simulation loop variants call it every even 31 ms tick: `006a50b3` and `006a5be8` invoke thunk
`004031e3 → 004e3a70`.

For each non-null slot 1 through count−1, it compares current game time strictly against
`record+0x7c`. A record is eligible only when `now > nextEligibleTime`. If its state is 4, the
scheduler frees it; otherwise it calls executor `004e3580`.

The executor publishes the active record in `DAT_00a486ac`, publishes record `+0x14` and `+0x84`
as stream/operand globals, then treats `record+0x14` as a 32-bit threaded-code stream and
`record+0x08` as a DWORD program-counter index. It fetches `stream[PC]`, copies PC to `+0x10`,
increments PC, and indirect-calls the fetched handler. It executes no more than 50 handlers per
dispatch. Terminal recognition is pointer identity: when the fetched threaded pointer is wrapper
`0040c49b`, executor marks state 4 and clears `+0x114`.

The fixed image stream is `[009afb08, 009b1258)`: 1492 DWORDs. There is no executor-side PC or
operand bounds check. Threaded handler pointers are interleaved with handler-specific DWORD
operands, so stream values must not be classified by pointer-like appearance alone.

## Record layout (0x118 bytes)

| Offset | Confirmed role |
|--------|----------------|
| `+0x04` | Owning VM slot index, assigned on insertion |
| `+0x08` | Next program-counter / dispatch-table index |
| `+0x0c` | Last/current program counter |
| `+0x10` | Previous PC copied by executor |
| `+0x14` | Dispatch-table base pointer; initialized/rebound to `009afb08` |
| `+0x18` | Lifecycle state |
| `+0x1c` | LIFO return-stack pointer: 20 = empty; underflow returns zero and overflow drops push |
| `+0x20..+0x6c` | `DWORD[20]` LIFO return-address entries; not cleared, but logically empty while `+0x1c==20` |
| `+0x70` | IF/ENDIF nesting counter |
| `+0x74` | CALL/RETURN nesting counter (checked against 10) |
| `+0x78` | Separate conditional-handler nesting/counter |
| `+0x7c` | Next scheduler eligibility timestamp |
| `+0x80` | Interval added to `+0x7c` after normal dispatch |
| `+0x84` | Operand/variable-area base published during execution; slot *n* is `+0x84+4*n` |
| `+0xa8` | Slot 9 float; initialized to 1.0 and incremented by `0.01f` handler |
| `+0xb4` | Slot 12 raw immediate storage in the static programs |
| `+0xb8` | Slot 13 result/loop value; yield handlers use it to set/clear `+0x114` |
| `+0x88..+0xb0` | Remaining constructor/copy context metadata; semantics unresolved |
| `+0xbc` | Slot 14 / asset-resource-derived constructor handle |
| `+0xc0`, `+0xc4` | Context/flags; clone path modifies `+0xc4` |
| `+0xc8`, `+0xcc` | Additional constructor context |
| `+0xd0..+0x113` | Auxiliary raw region: constructors leave it uninitialized (except `+0xf8=0`); no threaded handler consumes its contents; it is nevertheless serialized raw |
| `+0x114` | Auxiliary active/terminal latch; terminal opcode clears it |

## Constructors and spawners

`004e3bf0` is the generic allocation/initialization/insertion spawner. With the VM initialized, it
allocates 0x118 bytes, calls `004e3460`, finds a free slot starting at 1, stores the record pointer,
and writes its slot index to `record+0x04`. On exhaustion it grows the pointer array by 50 entries,
zeroes/copies it, frees the old array, and retries (`004e3c01..004e3cbd`).

`004e3460` converts its supplied script-stream address to `(entry - 009afb08)/4`, writes it to
`+0x08/+0x0c`, sets `+0x14=009afb08`, state 1, `+0x1c=20`, `+0x70/+0x74/+0x78=0`,
`+0xa0=-1`, `+0xa4/+0xa8=1.0f`, and `+0xc0/+0xc4/+0xf8/+0x114=0`. It sets `+0x80=0x3e` and
`+0x7c=currentGameTime+0x3e` (`004e3475..004e352d`). It does not visibly clear all 0x118 bytes.

`004e4810` is a four-template resource/context spawner. Selectors 0..3 choose stream entries
`009b10d8`, `009b1170`, `009b11a0`, or `009b11d0`, resolve context through `DAT_009d7004` and
`DAT_00b88aec`, then call extended initializer `004e46a0` and insert with the same growth policy.
`004e46a0` shares the basic initialization and additionally writes context fields and derives
`+0xbc` through `004045de → 0068e850` (`004e4792..004e47a7`).

`004e4b80` clones an existing record by copying all 0x118 bytes, then overwrites `+0x88/+0x8c/+0x90`
and `+0xa4` from the new context and changes `+0xc4` to `(old & ~0x200) | 0x50000`
(`004e4bc9..004e4c00`). It preserves PC, timing, stream base, and all other non-overridden bytes;
therefore this is a state clone, not script restart.

## Confirmed threaded handlers

| Threaded wrapper → implementation | Grammar / behavior |
|------------------------------------|--------------------|
| `0040748c → 004e5a20` | `SET dstWord valueWord`; writes operand area `record+0x84+dst*4`. Slots 1..6 convert signed value to float; other slots receive raw 32 bits. No destination bounds check. |
| `00409291 → 004e4fe0` | `JMP absoluteStreamAddressWord`; sets `PC=(target-streamBase)>>2` with arithmetic shift. No target validation. |
| `00408797 → 004e5020` | `IF lhsSlot compareKind rhsWord`; kinds 1..8 compare slot/slot or slot/immediate values (signed integers, or x87 floats for slots 1..6). Success continues; failure scans past controlled body through `004e3700`. |
| `00404f43 → 004e62b0` | `EXIT resultWord`; writes result to operand `+0x34`, normally latches `+0x114=1` through `00401a0a → 0068e570`, and sets state 2. Result −1 clears `+0x114`. |
| `00401091 → 004e61f0` | `SET12 valueWord`; stores raw `valueWord` in slot 12 (`+0xb4`). |
| `004011a4 → 004e6340` | Immediate yield/result: stores raw immediate in slot 13 (`+0xb8`), calls `00401a0a → 0068e570` to set `+0x114`, then sets state 2. Unlike EXIT it has no −1 clear branch. |
| `00401eb5 → 004e6220` | `YIELD srcSlot`; copies slot to slot 13 then sets state 2. Non−1 value latches `+0x114` through `00401a0a`; −1 clears it. Static templates always supply slot 13. |
| `0040397c → 004e6390` | Clears `+0xf8` and `+0x114`; no operand or PC adjustment. |
| `0040557e → 004e59d0` | Bare yield: sets state 2 only. |
| `00408611 → 004e6490` | Adds float `0.01f` (`DAT_0093ab2c`) to slot 9 (`+0xa8`); no operand. |
| `004096fb → 004e5b80` | `SUB dstWord immediateWord`; slots 1..6 use x87 float `slot−(float)immediate`, all other slots use wrapping signed 32-bit arithmetic. |
| `0040c496 → 004e5ac0` | `ADD dstWord immediateWord`; slots 1..6 use x87 float addition, all others wrapping signed 32-bit arithmetic. |
| `0040c54f → 004e60b0` | `COPY dstSlot srcSlot`; raw 32-bit copy without float conversion. |
| `0040c3bf → 004e5400` | `GOSUB absoluteStreamAddress`; pushes post-operand PC, rewrites PC, then increments `+0x74`. Count >10 only reports; it does not stop the jump. |
| `0040298c → 004e5480` | `RETURN`; decrements `+0x74`, then pops PC. Underflow reports and leaves PC unchanged. |
| `004011f9 → 004e54d0` | `REPEAT`; pushes body PC and increments `+0x78`. |
| `00401703 → 004e5500` | `UNTIL lhsSlot testCode rhs`; consumes three operands. Nonzero comparison repeats by restoring the REPEAT PC; zero discards it and decrements `+0x78`. Invalid code also consumes one shared stack entry. |
| `0040b64a → 004e5390` | `ENDIF`; decrements nesting counter `+0x70`, erroring below zero. |
| `00407c7f → 004e53d0` | `ELSE`; requires nesting then scans its alternate body through `004e3670`. |
| `0040c49b → 004e59b0` | `END`; implementation is bare return, while executor recognizes the wrapper pointer as terminal. |

The false-IF and ELSE scanners recursively handle nested IFs and use only upper bound `009b1258`;
they do not verify a lower bound based on stream base. Their nesting counter `+0x70` is distinct
from `+0x1c`. None of the observed arithmetic/copy/yield handlers validates a slot index or exposes
an explicit error status; a malformed index can read/write outside the record operand area.

## States and timing

- **1: runnable.** Constructors `004e3460` and `004e46a0` set it; executor resets a state-2 record to 1 before dispatch.
- **2: one-dispatch yield/continuation.** `EXIT` and related yield handlers set it after advancing
  PC. Executor then stops for that dispatch. On a later strictly eligible scheduler pass, it resets
  to state 1 and resumes from the advanced PC; scheduler advances `+0x7c` after each pass.
- **3: suspended.** `004e3ee0` suspends the current record; `004e3f30` resumes it to state 1.
  Executor returns immediately for an already-suspended record.
- **4: completed/dead.** Terminal wrapper `0040c49b` sets it and clears `+0x114`. Scheduler only
  frees it on the following strictly eligible pass, after terminal dispatch has first advanced
  `+0x7c`; completion is therefore not synchronously freed.

Constructors initialize `+0x80` to `0x3e` and `+0x7c` to `currentGameTime + 0x3e`. The unit of
this interval is not proven beyond its addition to the scheduler clock.

## Template programs

The four selector templates at `009b125c` map `0..3` to `009b10d8`, `009b1170`, `009b11a0`, and
`009b11d0`. `004e4810` range-checks its fourth argument against 0..3, resolves context through
`DAT_009d7004 → DAT_00b88aec`, then calls `004e46a0`. Selector 0 is explicit at all 18 static
call sites; selector 1 is explicit only at `00540da9`; selectors 2/3 have no static invocation in
this executable. Their template handlers mutate only VM record state; no cross-subsystem event has
been demonstrated.

All begin with `SET slot16,0x1200` (`record+0xc4`) and `SET slot13,0` (`record+0xb8`). Templates
0/1 loop by yielding/updating slot13 and comparing it to slot14 (`record+0xbc`, resource-derived
at construction). Templates 2/3 instead repeatedly execute `EXIT 2; JMP self`. None reaches the
terminal `END` wrapper from its root, so it persists by yielding until externally torn down.

## Destruction and active lookup

Records are released by full VM teardown `004e3930` (park teardown caller `006a4932`), CSPS load
replacement `004e4410`, scheduler cleanup after state 4 becomes strictly eligible, or immediate
per-slot destroy API `004e3e90`. The latter clears a valid initialized slot and frees its record;
resource/state owners use it to replace or destroy their stored VM slot IDs. No executable-backed
caller supplies selectors 0..3 to `004e4810`, so their relationship to that destruction API is not
proven.

`004e4e10` is not a destroy path: called through `0067a0d9`, it finds a live record only when
`+0x114 != 0` and `record+0xd0` matches the supplied pointer. `+0x114` is an active association
latch (set by normal EXIT, cleared by END/EXIT−1), not a lifetime owner.

## Save/load

Writer `004e4300` writes `TPCS` (`0x53435054`), record stride `0x118`, dynamic slot-array length,
the pointer/occupancy array, and one raw 0x118-byte image for every occupied record. `CSPS`
terminates the outer TPWS chunk.

Reader `004e4410` validates `TPCS` and stride, reads the length and occupancy values, allocates
only occupied records, restores each raw image, then forcibly rebinds every restored `+0x14` to
`009afb08`. It clears slot 0 after load, so live scripts use slots 1 onward. Opcode encodings,
most context fields, and the semantic relation of scripts to park assets remain unresolved.
