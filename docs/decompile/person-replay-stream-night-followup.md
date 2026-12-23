---
title: Person replay stream binding and cursor operations
summary: Constructor-bound replay stream vtables, native read and seek execution, and separate reference-counted teardown.
kind: reference
status: active
audience: both
last_verified: 2026-12-15
source_paths:
  - OGData/Game.exe
  - tools/person_replay_stream_x86_probe.py
related:
  - subsystem-simulation.md
  - person-replay-start-night-followup.md
---

# Night tranche — 2026-12-15 03:00 CET

## Result and admission

The prior unresolved slot+10 is **seek, not release**, for the backend allocated
by the controller constructor. Startup `(0,0)` selects the beginning; completion
`(0,2)` selects the logical end. Slot+8 reads bytes from linked memory blocks.
This resolves the constructor-bound route, not every possible later replacement
of the backend, nor replay handler semantics.

Original PE SHA-256 freshly checked:
`6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7`.
No production code, runtime, visible window, level or port 9090 was touched.
No staging or commits. The synthetic block fixture is not a shipped replay file.

## Constructor → vtable → backend

- Ghidra `0041c2a0`, at `0041c2c5..0041c305`, initializes embedded objects
  at controller+0c/+14/+1c with `007ce610`, then assigns **0093a0f0** to each.
  Base initializer writes vtable 00941260 and null backend at wrapper+4.
- The constructor calls `007ce7a0` for each embedded wrapper with size 0x200.
  This allocates 0x2c bytes and invokes `007f8ce0`. That constructor installs
  backend vtable **00941a10**, zeroes +0c through +20, and stores the supplied
  value at +24. It initializes its +28 member through `00815320` (not expanded).
- `007ce720` binds a nonnull backend after `007f8be0`. Its optional old-backend
  path invokes the **new** backend's slot+28 with the previous backend; this
  must not be simplified to an unconditional free. Reference increment and
  old-backend chaining internals remain outside this tranche.
- Wrapper vtable+8 = `004026c1 → 0041c550`: load wrapper+4, return ffffffff if
  null, otherwise forward both arguments and EAX through backend vtable+4.
- Wrapper vtable+10 = `007ce6d0`: same null behavior, forward to backend
  vtable+0c. Concrete slots are **007f8dd0 (read)** and **007f8fb0 (seek)**.

Ghidra evidence directories (all under `tools/rea/`):

| Directory | Complete parent records |
|---|---|
| `person-replay-stream-binding-20261215-evidence` | constructor, base initialization, wrapper vtable, constructor/destructor thunks |
| `person-replay-stream-operations-20261215-evidence-r2` | wrappers, controller destruction, backend allocation |
| `person-replay-stream-backend-20261215-evidence` | backend constructor, release, wrapper destruction/binding |
| `person-replay-stream-byte-boundary-20261215-evidence` | backend vtable, concrete byte ranges, inventory limitations, probe results and disassembly |

Key parent IDs:
constructor `ev_979a4026e79e50b49cec465a06cb89f834ea763bd93d4fb8b0cc42954460b09b`;
backend constructor `ev_320ca76e441c6cc77020d18adeba7e3dc09628ccf5d5f4bb035f3c3678caf136`;
backend vtable `ev_58618c091c73eea6f07abc73f8014ecff64d49b025a79370c71952f9f05fa18f`.

## Read and seek: exact instruction boundary

The pinned Ghidra project does **not** contain function definitions at 007f8dd0
or 007f8fb0. REA `resolve_containing_procedure` returned `not_in_procedure` for
both, not a language-version error. No fresh analysis or project mutation was
performed. Their bodies below use focused original-PE disassembly and execution,
not claimed Ghidra pseudocode. REA nevertheless retained their complete analyzed
bytes; both ranges and the backend vtable match the original PE byte-for-byte.

`007f8fb0..007f902b`:

1. Origin 0 uses raw offset; 1 adds current +1c; 2 adds logical end +20.
   Other origins return current +1c without modifying the cursor.
2. The additions wrap to 32 bits. Signed comparisons clamp to +20 and then zero
   (`007f8fdf..007f8fec`). Do not replace with unbounded arithmetic.
3. Publish +1c, clear active block +14 and data cursor +18, then walk head +0c
   via block+4. First block with unsigned `block+10 > position` is selected.
   Data cursor is `block+8 - block+0c + position`.
4. Return the resulting position in EAX, RET 8.

`007f8dd0..007f8e91`:

- Zero requested length or null active block returns zero.
- Remaining bytes use block+10, except for tail block (backend+10), which uses
  backend logical end +20; subtract absolute cursor +1c.
- Copy DWORDs then remaining bytes (`REP MOVSD/MOVSB`). Exhausting a block moves
  to block+4 and its +8 buffer; partial reads advance current buffer and +1c.
- Return bytes copied, RET 8. This tranche admits valid nonnegative lengths and
  coherent block ranges only; malformed buffers/negative counts are unqualified.

## Teardown is a different operation

Ghidra `0041c600` calls wrapper slot+4 (007ce6b0) on +0c/+14/+1c when
controller+4 is zero, otherwise initially only on +0c. **Both branches then call
007ce670 for all three wrappers in reverse order** (+1c, +14, +0c). That routine
restores base vtable 00941260 and tail-jumps to 007ce6b0, so companion backends
are not established as preserved merely by the earlier branch.

`007ce6b0` calls `007f8c00` for a nonnull backend, then clears wrapper+4.
`007f8c00` decrements backend+8 through InterlockedDecrement; a positive result
returns the current count. Nonpositive results call backend slot+24, recursively
release nonnull backend+4, clear it, and call deleting slot+0 with argument 1.
Concrete block reclamation is now traced and executed in the
[write/block follow-up](person-replay-write-night-followup.md): slot+24 reaches
`007f8dc0 → 007f90e0`, freeing each block base and clearing backend+0c..+20.
The [connected teardown probe](../../tools/rea/person-replay-teardown-probe-20261215/REPORT.md)
now executes the complete controller destructor, single-reference release,
backend deleting destructor and CloseHandle callsite on constructor-created
objects. Two poisons and two mutation controls pass in normal/optimized Python;
complete arena and pre-free images plus 42 teardown events are checked.
CRT/Windows services remain injected; positive refcounts, recursive chaining
and owner+4 nonzero remain untested. Seek never takes this release path.

## Executable acceptance

```sh
/home/bazzite/tools/opentpi-oracle-venv/bin/python tools/person_replay_stream_x86_probe.py
/home/bazzite/tools/opentpi-oracle-venv/bin/python -O tools/person_replay_stream_x86_probe.py
```

Thirteen scenarios execute original base initialization, then actual wrapper →
actual vtable → concrete seek/read instructions on a declared two-block fixture.
They cover beginning/current/end origins, unknown origin, signed overflow,
negative/oversized offsets, partial reads, exact block boundary, cross-block
reads, logical EOF, zero length and absent backend. Each compares the complete
0x500-byte fixture including wrapper/backend/blocks/buffers/destination, EAX and
stack cleanup. Normal and optimized output are identical. A deliberate in-memory
removal of seek's +1c publication fails with `complete seek image`; executable
on disk is unchanged. No handwritten managed implementation or parity claim.

Additional verification: 8 ModelTransformComposer tests passed (including the
Arabian info/staffrm WAD footprint checks); full OpenTP.Files.Tests passed 1,827
with no failures/skips. FileTools build with EnableProjectDataOnBuild=false:
zero warnings/errors. Global documentation validation retains five pre-existing
failures (terrain-angle integration, camera, FileTools audio, FileTools SAM,
TPW hoardings). No visual acceptance: user-confirmed info remains separate from
still-unverified staffrm. Animations/particles were not broadened.

## Unknown ledger and next bounded step

- Confirmed: constructor binding, wrapper dispatch, concrete read/seek behavior
  in the admitted fixture, static reference-counted release path.
- Follow-up now confirms native writer/block construction, null-allocation partial
  returns and block reclamation; see [write/block acceptance](person-replay-write-night-followup.md).
- Later probes connect constructor-produced header, token55 producer, controller
  consumption, EOF and full single-reference backend teardown; see the linked
  teardown report. This does not execute actual Windows/CRT services.
- Unknown: real CRT heap behavior, general reference chains, later backend
  replacements, replay handler effects and whole-session equivalence.
- Token55 now has a separate [handler acceptance](../../tools/rea/token55-slice-20261215-0701-report.md):
  original `00409aa7 → 0048d490` effects and replay-active producer guard execute
  in 37 cases with three mutation controls. Parent normal/optimized reruns agree.
  This is not yet connected into the full constructor/teardown probe.
- A separate [connected downstream probe](../../tools/rea/token55-downstream-20261215-0742-report.md)
  now executes `004748c0` and actual CRT `0086fab0` after token55: 68 controlled
  cases, three rejected mutations, fresh parent normal/optimized outputs identical.
  Full PE/object effects and ordered stores are checked; hardware x87 equivalence
  and actual owner/node/configuration binding remain unknown.
- Next: integrate this continuation into constructor/controller/teardown acceptance
  without replacing its explicit fixture admissions with claims of real-session activation.

REA preflight advertised every used tool and native-batch validated step names.
Initial attempts on unlisted startup stubs and read entry failed with
`procedure_not_found`; retained resolution records and focused PE evidence
identify this as incomplete function discovery, not unavailable Ghidra.
Plans/partial output directories are retained rather than overwriting evidence.
The canonical project remained read-only through REA's private-copy mode.
