---
title: Person replay stream writing and block reclamation
summary: Original-instruction write, block construction, read-back and clear with explicit CRT heap boundaries.
kind: reference
status: active
audience: both
last_verified: 2026-12-15
source_paths:
  - OGData/Game.exe
  - tools/person_replay_write_x86_probe.py
related:
  - subsystem-simulation.md
  - person-replay-stream-night-followup.md
---

# Night tranche — 2026-12-15 03:30 CET

## Connected result and limits

Continues the stream boundary of `00649450 → 0040832d → 0041d8c0`, not
an unrelated subsystem sweep. Blocks are now constructed and linked by original
`007f9050` instructions rather than handwritten fixture headers. Original write,
seek, read and block-clear execute together. This is a controlled native probe,
not a managed gameplay implementation or a complete recording/replay session.

Fresh original PE SHA-256:
`6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7`.
The wrapper/backend initial fields are admitted from prior constructor evidence;
the constructor is not executed here. CRT allocation at `0086fed9` returns
controlled poison-filled addresses or null; free at `0086fece` records the
address and poisons its allocation. These are explicit external boundaries,
not proof of the Windows heap, allocation exceptions or reference-count teardown.
Capacity eight is a boundary-testing fixture, not the controller's shipped 0x200.

## Native path

1. Wrapper slot+0c is `0040704a JMP 0041c580`. Null wrapper+4 returns ffffffff;
   otherwise `0041c599` calls backend slot+8, `007f8ea0`, forwarding source and
   byte count. Both concrete writer and wrapper use RET 8.
2. `007f8ea0..007f8fa5`: zero count returns zero without allocation. Null current
   block at backend+14 calls `007f9050` with a stack status-result address.
   Negative status stops writing and returns the bytes already copied; it does
   not roll back earlier blocks or return the status word itself.
3. `007f9050..007f90d0` requests `backend+24 + 0x14` bytes from `0086fed9`.
   Null allocation writes ffffffff through the status pointer and returns that
   pointer in EAX. Success zeroes five header DWORDs, sets buffer=node+14,
   links the previous tail bidirectionally and sets the new absolute start to
   the previous tail's end (zero for first block). End=start+capacity. Status
   becomes zero and EAX again points to that status word. Pseudocode's `void`
   label must not hide this observed EAX path.
4. Node layout: +0 previous, +4 next, +8 payload pointer, +0c absolute start,
   +10 exclusive capacity end; inline payload starts +14. Backend+0c/+10 are
   head/tail. Backend+14/+18 are current node/data cursor; +1c is absolute cursor;
   +20 logical length; +24 capacity. Offset arithmetic is 32-bit.
5. Writer copies DWORDs and remaining bytes. At `007f8f03`, unsigned JA selects
   the partial-block branch only when available > requested; equality takes
   the full-block branch, moves to next node and clears data cursor if absent.
   `007f8f85..007f8f92` extends length only when unsigned cursor > length.
   In-range overwrite preserves length and can reuse existing next blocks.
6. Read-back uses the previous tranche's real wrapper/vtable read and seek.
   No read output is supplied by the test host.
7. Backend slot+24 is **007f8dc0**, a JMP to **007f90e0**, not a direct slot
   containing 007f90e0. Clear caches node+4 before passing each allocation base
   to `0086fece`, then zeroes backend+0c through +20, retaining capacity +24.
   It frees node allocations, not their inline payload pointers separately.
   Prior release evidence establishes slot+24 is called on nonpositive reference
   decrement, but this probe invokes that virtual target directly; it does not
   execute the full release chain or delete the backend object.

## Evidence and provenance

`tools/rea/person-replay-write-20261215-evidence-r2/` retains inventory resolutions,
original analyzed bytes and its exported bundle. The writer is `not_in_procedure`
in this existing Ghidra project; this is incomplete function discovery, not a
language-version problem. Writer control flow is focused PE disassembly plus
execution, not Ghidra pseudocode. Allocation and wrapper functions are defined.

`tools/rea/person-replay-write-callees-20261215-evidence/` retains complete Ghidra
parents, bytes, exported bundle and the two probe results:

| Parent | Evidence ID |
|---|---|
| Write wrapper | `ev_440c71f42795a862c44f06b42424adba2f67bc0451a3f47f85208eb2bf8aa974` |
| Block construction | `ev_699320f280c4a596ddcabaf555cbe8d287c0898787f781915e3d889bd3a7b706` |
| Block reclamation | `ev_f6138c199cbe4c4789c1cb17fa86933759d3a0fff3f63c41c289cca94b3b7dfc` |
| Writer bytes | `ev_5ff87d8303f2586bfb939af941fbf16c52f224d42abec6e741b67f17a0d1b8bb` |

Preflight used actual `listTools`; native-batch also validated every step name.
The first open lacked GHIDRA_INSTALL_DIR; setting the previously documented
`/home/bazzite/tools/ghidra_12.1.4_PUBLIC` resolved it without installation or
canonical project changes. REA used private-copy existing-project access.
Six required byte records are checked for exact address, length, completeness,
artifact SHA and equality to PE bytes; missing records now fail closed.
No inventory-wide percentage is claimed by this bounded follow-up.

## Executable acceptance

```sh
/home/bazzite/tools/opentpi-oracle-venv/bin/python tools/person_replay_write_x86_probe.py
/home/bazzite/tools/opentpi-oracle-venv/bin/python -O tools/person_replay_write_x86_probe.py
```

Ten scenarios: lengths 0,1,8,9,16,20; null allocation on attempts 1,2,3 for a
20-byte request; and a five-byte overwrite starting at offset6 across a block
boundary. Failure cases return 0,8,16 respectively, with prior bytes readable.
Checks compare complete 0x2000-byte images after initial write and clear,
ordered allocation snapshots, exact frees, return counts, stack cleanup,
read-back bytes/guard, cursor/length, and the complete image after repeated clear.
Overwrite/read-back checks are payload/state checks, not a full-image comparison
after every intermediate operation. Malformed counts/capacities are not admitted.

Both Python modes produced identical retained JSON. In-memory removal of the
writer's logical-end publication (`007f8f8f: 89 43 20`) is detected by the complete
write-image check. The original executable is never patched. Prior 13-case
read/seek probe also passes unchanged. Initial harness execution rejected an
incorrect assumption that the clear vtable stored the terminal target directly;
inspection established the real thunk, and the harness now follows it.

Independent read-only review found no native-semantics mismatch, but identified
a fail-open evidence glob and incomplete second-clear verification; both checks
were tightened and the two oracle modes rerun. No production code was changed.

Additional checks: OpenTP.Files.Tests 1,827 passed, zero failed/skipped. FileTools
build with EnableProjectDataOnBuild=false: zero warnings/errors.

## Unknown ledger / next step

- Proven here: native block initialization/linking, partial-write failure return,
  overwrite, read-back, ordered block reclamation, retained capacity after clear.
- External: admitted initial wrapper/backend fields and CRT heap responses.
- Unknown: record-producing caller/record encoding, concrete opcode handlers,
  complete controller→reader→handler execution, retry after allocation failure,
  write-after-clear reuse, true CRT failure/exception behavior, full reference
  decrement/backend destruction and whole-session recording equivalence.
- Next bounded gameplay step: join `0041d800 → 0041d8c0` to these native-produced
  streams and trace the first record-producing caller/reader dispatch. Keep
  handler effects explicitly unknown rather than guessing record contents.

No user runtime/window/port9090 touched; no visual acceptance attempted. `info`
remains user-confirmed; `staffrm` remains visually unverified. Animation and
particle scope was not widened. No staging, commit, reset or cleanup.
