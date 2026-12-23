# Replay constructor — executed binding and header acceptance

## Outcome

Executed the **complete original constructor success path**, entering `004097aa → 0041c2a0` and returning from `0041c4b1` with EAX equal to the relocated owner. The prior stop before `0041c419` is removed. All three stream bindings and the token231/128-byte header execute through original instructions. No backend pointer, backend vtable, capacity, classification cell or header byte is injected into the arena.

This is bounded Unicorn acceptance with explicit CRT/Windows API boundary responses, not a Windows session, gameplay implementation or complete replay-controller acceptance.

Canonical PE SHA-256: `6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7`.

## Evidence and root cause of the prior admission

Read retained complete REA dossiers before constructing the new probe. `retained-projections.json` preserves source paths, original Evidence IDs, subject identity, pseudocode, assembly and limitations. These projections are not fresh REA results:

- Constructor: `ev_979a4026e79e50b49cec465a06cb89f834ea763bd93d4fb8b0cc42954460b09b`.
- Stream open `007ce7a0`: `ev_0b017069ebc244caba58fc2b453e295c81dd87e3eb6944613120cc4fef88ea55`.
- Binding `007ce720`: `ev_82f7cd8070b1ea357b49c4413001a43d6735771dcd10b27c1c8a006c545454e2`.
- Backend constructor `007f8ce0`: `ev_320ca76e441c6cc77020d18adeba7e3dc09628ccf5d5f4bb035f3c3678caf136`.

`original-pe-corroboration.txt` records focused original-PE disassembly; it is corroboration, not a new Ghidra claim. No fresh native-batch session was required.

The preceding helper admitted capacity-eight backends and handled only 28-byte block allocations. Continuing the actual constructor instead requires three **44-byte backend allocations**, their reference ownership and semaphore initialization, then a **532-byte block allocation** for capacity512. Reusing the old allocator unchanged would reject this path. This probe imports the existing `FIELDS`, constants and explicit `require` helper unchanged, but supplies the newly evidenced boundary contract in a separate arena.

## Actual executed path

1. Original constructor prologue, three `007ce610` initializers, diagnostic, and sparse classification stores.
2. Calls at `0041c419`, `0041c42a`, `0041c43c` enter `007ce7a0` with capacity `0x200` and receivers owner+0c/+14/+1c.
3. Each open allocates 0x2c bytes, runs `007f8ce0 → 007f8b90` and `00815320`, then `007ce720 → 007f8be0`. Native stores establish backend vtable `00941a10`, capacity512, empty stream fields and wrapper ownership. The admitted InterlockedIncrement boundary raises each native-zeroed backend+8 reference cell to one.
4. Original `REP STOSD` at `0041c44c` zeros 32 DWORDs in stack storage. Original virtual writes at `0041c46b` and `0041c47d` traverse `0040704a → 0041c580 → 007f8ea0`, with block creation `007f9050` on the first write.
5. Actual emitted bytes are **e7 followed by 128 zero bytes**. Writer returns are exactly 1 and 128. Owner+8 is cleared and the original SEH chain restored before constructor return.
6. Without replacing bindings or clearing the header, original producer `0041cd50(0x12345637)` appends byte37. Native rewind/read returns all 130 bytes into guarded destination storage. Native block-clear runs on all three backends, freeing the main block exactly once. Backend objects/semaphores remain allocated; destructor acceptance is not claimed.

Assembly resolves a decompiler-local ambiguity: the 128-byte writer source is the zeroed stack array at constructor-frame ESP+1c, not the stream-open status pointer at ESP+14. Expected bytes are independent validation checks; they never initialize source stack/header memory.

## Verification

Two independent initial poisons, `a5` and `5a`, cover the complete 0x6000-byte arena and scratch stack. This establishes that the zero header is actually produced rather than inherited from emulator-zeroed stack memory. Per case:

- Complete constructor arena compared byte-for-byte, including untouched poison, all wrapper/backend fields, block header and payload.
- Exactly **30 observed entry visits**, **22 ordered constructor call/return events**, and **134 native arena stores** retained. Store events are observations; exact entry/call sequences and complete final arena are the checked contracts. InterlockedIncrement's injected host write is not mislabelled as a native store.
- Complete arena checked after append, native readback and native clear; read destination guard bytes stay poison.
- All native writes constrained to the arena, admitted stack or four-byte FS exception-chain cell.
- Exact return, ESP cleanup, SEH restoration, allocation sizes/order, Windows import identity, intercepted CALL bytes, boundary arguments, payload and writer returns checked with explicit exceptions, never `assert`.

Three negative controls execute against in-memory mutations only:

| Mutation | Original address | Required rejection |
|---|---|---|
| Suppress backend capacity store | `007f8d19` | `allocation order and size` |
| Suppress stack header zeroing | `0041c44c` | `complete constructor arena` |
| Change token e7 to e6 | `0041c46a` | `complete constructor arena` |

Normal and optimized Python both passed all two success cases and three negative controls. JSON parsed successfully and compared equal. Files are byte-identical with SHA-256:

`35b37d377fc39b1ef435c10d5081c31c4f606dd664f744a93c065f07e784e00c`

```sh
PY=/home/bazzite/tools/opentpi-oracle-venv/bin/python
OUT=tools/rea/person-replay-constructor-probe-20261215
$PY -B tools/person_replay_constructor_x86_probe.py > "$OUT/normal.json"
$PY -B -O tools/person_replay_constructor_x86_probe.py > "$OUT/optimized.json"
cmp "$OUT/normal.json" "$OUT/optimized.json"
sha256sum "$OUT/normal.json" "$OUT/optimized.json"
```

Enforced dependencies: Unicorn 2.1.4, pefile 2024.8.26. Existing helper files were not edited. New probe imports the existing table/controller/producer helpers but does not invoke their mains or claim their complete suites were rerun.

## Explicit boundaries and remaining limitations

- CRT allocator/free are injected at `0086fed9`/`0086fece`; successful allocation addresses come from a bounded poison-initialized arena, not Windows heap behavior.
- The indirect call at `0081532b`, IAT `00c68f0c`, is **CreateSemaphoreA**, confirmed from the original PE import table. Arguments are `(NULL,1,1,NULL)`; three synthetic handles are returned. The original code stores them. The initial mistaken CreateEventA label was rejected by the import-identity check before execution and corrected; no event-semantics claim survives.
- The indirect call at `007f8be4`, IAT `00c68ea4`, is InterlockedIncrement. Its single-threaded increment and return are injected; atomic concurrency is not tested.
- Diagnostics at `00403e45` return zero without state effects. No other engine callback is needed for this constructor/byte-roundtrip scope.
- Relocated owner, mapped stack, FS base zero and exception-chain sentinel are explicit harness admissions. Full PE/global/stack/register parity is not claimed.
- Success path only: no allocation failure, semaphore failure, replacement binding, teardown/reference decrement or exception-unwind acceptance.
- **The next connected acceptance boundary is dispatch of token231/class11 through the replay controller.** This probe preserves and reads the native header but does not feed it into the prior token55-only controller harness. Thus it removes constructor pointer/header admission, not header-consumer or ordinary-session admission.
- No production edits, runtime/9090 access, staging or commits. All task writes are the new probe and this new evidence directory.

## Files and tooling issues

New files: `tools/person_replay_constructor_x86_probe.py`; this directory's `REPORT.md`, `normal.json`, `optimized.json`, `retained-projections.json`, `original-pe-corroboration.txt`.

The editor could not resolve dependencies installed only in the oracle venv; actual normal and optimized runs resolved them. Large JSON previews truncated long arena-hex lines, so redirected native stdout was retained and parsed directly with Python; preview text was not accepted as evidence. `git diff --check` reported no tracked whitespace changes in the scoped probe path (the file is new/untracked).
