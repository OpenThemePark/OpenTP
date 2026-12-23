---
title: Person replay controller connected native acceptance
summary: SHA-bound writer, startup, controller, class-8 dispatch, EOF completion and clear with explicit engine boundaries.
kind: reference
status: active
audience: both
last_verified: 2026-12-15
source_paths:
  - OGData/Game.exe
  - tools/person_replay_controller_x86_probe.py
related:
  - person-replay-start-night-followup.md
  - person-replay-stream-night-followup.md
  - person-replay-write-night-followup.md
---

# Replay controller — bounded connected acceptance

## Outcome

Original instructions now execute together through:

`0040704a → 0041c580 → 007f8ea0 → 007f9050` (write/block construction),
then `0041d800 → 0040832d → 0041d8c0` (startup/controller),
then `004049cb → 0041ddd0 → stream read → dispatch/EOF`, followed by
controller completion and separately invoked `007f90e0` block reclamation.

This is **controlled native acceptance**, not a managed port, ordinary game
activation, recording-session parity or a visual change. No runtime, animation,
Godot session or port 9090 was touched. Fresh REA controller and producer dossiers
were retained by the parent investigation using the existing project read-only.
The current listTools preflight advertised analyze_function and read_bytes;
native-batch validated every step before opening the binary. Exported bundles
were read back and parsed, and all three new byte ranges matched the original PE.

| Complete REA record | Evidence ID |
|---|---|
| Controller 0041d8c0 | `ev_8c1d4e4a0e61a7212a60cd1a76b7b15cd5d465f6f725631a511ef040a7ad2604` |
| Handler thunk 00409aa7 → 0048d490 | `ev_44d22ce5496287ef49d9ea68fd0116163e3522b0cee269a9bdfd392f14613e4c` |
| Producer 0041cd50 | `ev_d2001424b2e10379b9be549d6abee987d14da58e4a10877937216317148ee2f5` |

Bundles: `tools/rea/person-replay-controller-20261215-evidence/` and
`tools/rea/person-replay-producer-20261215-evidence/`.

The producer's original instructions resolve a useful next boundary:
`0041cd50..0041cd5a` reject active replay (`owner+24 != 0`) or disabled recording
(`owner+0 == 0`). Otherwise `0041cd5c..0041cd69` passes the address of its incoming
DWORD argument to embedded main stream slot+0c, with byte count **one**. Thus it
records the low byte, not the complete DWORD. `0041cd6c..0041cd80` logs the full
argument and returns with RET4; it does not branch on the writer's returned count.
The default controller probe still supplies bytes directly to the writer. The
[new producer acceptance](../../tools/rea/person-replay-producer-probe-20261215/REPORT.md)
executes this producer into the same stream before startup/controller/clear, with
18 connected and eight scalar-only cases; it retains the table-cell admission. The handler dossier calls this producer with
0x37 before other effects; those effects remain outside the injected boundary.

PE SHA-256:
`6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7`.
Required packages: Unicorn `2.1.4`, pefile `2024.8.26`.

## Exact admissions

- Reuse the retained startup, writer and stream probe helpers unchanged as
  prerequisites: 16 startup cases, six writer cases and one cross-block reader
  case per invocation. This is a selected prerequisite set, not a claim that the
  complete previous CLI suites were rerun.
- Admit the constructor-derived wrapper vtable `0093a0f0`, backend vtable
  `00941a10`, empty backend fields and capacity eight. Constructors themselves
  do not execute here; eight is a boundary fixture, not the shipped capacity.
- Admit owner fields `+4`, `+8`, `+24`, `+28`, `+30` explicitly, with `+30=0`.
  Owner, entity, wrappers, backend records, allocation region and source buffer
  occupy a poison-filled `0x6000`-byte arena at `02000000`.
- Admit **only token 55 → class 8** at `owner+34+55*4`. This table cell is a
  controlled input, not a claim that the complete table initializer executed.
  The actual original jump tables select `0041de1e`, then `0041de49`, which
  calls the explicitly injected `00409aa7` engine handler.
- Supply zero, one or nine bytes of value 55 to the actual original writer.
  The resulting blocks, links and stream payload are native-produced and reused
  by startup/controller without replacing their backend. The bytes are test
  input, **not output of a recovered recording-event producer**.
- Inject CRT allocation/free (`0086fed9`/`0086fece`); allocation returns bounded
  poison-filled blocks, and free checks exactly-once identity and poisons them.
- Inject diagnostic `00403e45`, entity getter `0040ae2a`, controller boundary
  `00407a9a(0)`, eight completion calls to `0040bc5d`, final completion call
  `00401073`, and token-55 handler `00409aa7`. Getter returns the admitted entity;
  the other engine callbacks return zero and do not mutate fixture state.
  These names describe probe roles, not recovered gameplay semantics.

## Verified behavior

The Cartesian matrix is modes **0, 1, 2** × companion flag **0, 1** × record
counts **0, 1, 9**: **18 connected cases**. Nine records cross the eight-byte
allocation boundary. Empty streams prove the genuine reader EOF branch; nonempty
streams prove first and repeated class-8 dispatch before the same EOF completion.

Startup executes real seek methods rather than the earlier synthetic slot-10
callbacks. With companion flag zero, modes 1/2 rewind companion wrappers before
main; mode 0 rewinds main only. Completion seeks main to end, then both companions
when the flag is zero. Companion backends are empty but real.

At EOF, all admitted modes publish `owner+24=0`, `owner+8=1`, and
`entity+11c=1`. For initial `owner+30=0`:

| Mode | Final owner+30 | Native explanation |
|---|---:|---|
| 0 | `00000000` | Separate all-records loop/completion branch does not decrement. |
| 1 | `00000002` | EOF path decrements zero to `ffffffff`, then unsigned comparison clamps it to two. |
| 2 | `ffffffff` | EOF path decrements zero; mode-one clamp is not taken. |

These are raw controller observations, not guessed clock or gameplay meanings.
A second direct `0041d8c0` call after completion is checked as an inactive no-op:
no callbacks and no arena changes. Block clear is a **separate explicit harness
operation**, not a claim that EOF completion itself releases the stream.

Every case compares the complete arena against a narrowly patched pre-controller
image and checks the complete two-megabyte admitted manager image is unchanged.
The complete ordered controller trace is asserted, including diagnostic IDs,
format pointers and selected arguments, seek receiver/arguments, reader counts,
record engine dispatch and completion calls. All invocations have instruction
budgets, exact return-address checks and callee stack-cleanup checks. Clear checks
complete arena bytes and ordered, exactly-once free identity.

Per successful invocation, excluding prerequisites and negative control:

| Observation | Count |
|---|---:|
| Native stream-writer entries | 18 |
| Startup entries | 18 |
| Controller entries, including inactive re-entry | 36 |
| Dispatcher/reader entries | 78 |
| Successful token-55 handler boundaries | 60 |
| EOF reader outcomes | 18 |
| Native seek entries | 66 |
| Allocated/freed blocks | 18 / 18 |
| Explicit clear entries (three backends per case) | 54 |

These are function-entry/event counts, not counts of individual x86 instructions.

## Negative control and retained output

The negative control NOPs only `89 6e 24` at `0041dc29`, suppressing the mode-zero
completion write to `owner+24`. The nonempty connected case must fail specifically
with `complete controller arena`. Explicit exceptions enforce checks under both
normal Python and `-O`; no validation relies on `assert`.

Both modes completed successfully and produced byte-identical JSON:

`36c07083586e4fff3b305ffccc0de921c63ca1087640cc80508b044fb4cf53c1`

Retained under `tools/rea/person-replay-controller-probe-20261215/`:

- `normal.json` — complete ordered traces, entry counts, full post-controller
  arena hex, post-clear hashes and raw final owner fields.
- `optimized.json` — independently executed optimized-Python output.
- `controller-disassembly.txt` — original PE range `0041d800..0041e5a0`.

Reproduce from repository root:

```sh
PY=/home/bazzite/tools/opentpi-oracle-venv/bin/python
OUT=tools/rea/person-replay-controller-probe-20261215
$PY -B tools/person_replay_controller_x86_probe.py > "$OUT/normal.json"
$PY -B -O tools/person_replay_controller_x86_probe.py > "$OUT/optimized.json"
cmp "$OUT/normal.json" "$OUT/optimized.json"
sha256sum "$OUT/normal.json" "$OUT/optimized.json"
```

Repository documentation validation was also run. This page was not reported,
but the global validator remains blocked by unrelated existing frontmatter or
required-section failures in `flyingride-rea-terrain-angle-integration.md`,
`subsystem-camera.md`, `filetools-audio-playback.md`,
`filetools-sam-references.md`, and `tpw-hoardings-and-land-buying.md`.
Parent verification reran both Python modes and compared their output with the
retained JSON; all matched. OpenTP.Files.Tests: 1,827 passed, zero failed/skipped.
FileTools built with EnableProjectDataOnBuild=false: zero warnings/errors.
Independent read-only review found no blocking mismatch. The producer follow-up
closed the disclosed getter ECX check gap: the helper now requires the admitted
manager receiver, and an original-instruction mutation verifies detection.
The default controller JSON remains byte-identical. This does not establish
complete engine callback parity. No production code, staging or commits were performed.

## Boundary remaining

This closes startup → real stream seek/read → one admitted dispatch class → EOF
completion, not the complete controller subsystem. Remaining: original table
initialization, other recording-event producers, countdown/resume records,
nonzero initial countdown, other record classes and malformed/truncated records,
callback mutation, nonempty companion consumers, true engine effects and
scheduler/runtime integration. Global/stack/register state outside the declared
arena and manager is not compared as a complete machine snapshot. Return EAX is
checked for the writer but not assigned a semantic contract for the void-like
startup/controller routines.

The producer follow-up replaces direct writer test bytes with native `0041cd50`
output and checks its guards and truncation. The subsequent
[table-prefix acceptance](../../tools/rea/person-replay-table-probe-20261215/REPORT.md)
executes `004097aa → 0041c2a0` through all 31 sparse classification stores and
reuses that table in 18 connected cases. `0041c345` produces token55/class8;
suppressing the store fails the complete-image comparison. This newer probe
removes the table-cell admission, but the original probes above remain unchanged.
It stops before `0041c419 → 007ce7a0`, re-admitting backend pointers and companion
flag, not table cells.

The [complete-constructor acceptance](../../tools/rea/person-replay-constructor-probe-20261215/REPORT.md)
now executes the successful constructor return, all three capacity512 stream
bindings and token231 plus its 128-byte zero header without re-admitting backend
pointers or payload. It appends native producer token55, reads back all 130 bytes
and executes native block clear with exactly one free. Two poison-initialized
cases and three mutation negatives pass; fresh parent normal/optimized reruns
match retained observations. CRT allocation/free, CreateSemaphoreA,
InterlockedIncrement and diagnostics remain injected boundaries. This separate
probe verifies header bytes separately. The subsequent
[connected header acceptance](../../tools/rea/person-replay-header-probe-20261215/REPORT.md)
executes constructor → producer → mode0 startup/controller → token231/class11
(`0041e4f2`, actual 128-byte read at `0041e500`) → token55/class8 → EOF →
block clear, retaining native-created storage throughout. Two poison cases and
five mutation controls pass; parent normal/optimized reruns match retained JSON
exactly. Each case checks the full arena and 87 ordered events. Mode0 preserves
owner+30, unlike the zero explicitly admitted by the earlier controller fixture.
Engine callbacks remain injected; backend/semaphore destruction and ordinary
session activation remain unproven. Next bounded dependency: native backend and
semaphore teardown, without equating block clear with object destruction.
Keep handler effects injected until independently proven.
