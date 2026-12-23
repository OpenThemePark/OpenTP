# Constructor header → native controller acceptance

## Outcome

The new standalone `tools/person_replay_header_x86_probe.py` executes the original complete constructor, appends token55 through the original producer, then passes that **same native-created stream** through startup/controller, class11 header consumption, class8/token55 dispatch, EOF completion and native block clear. No backend pointer, classification cell or header byte is injected. This is a research harness, not a gameplay implementation or Windows session.

Canonical `OGData/Game.exe` SHA-256 verified before execution and enforced by the probe:

`6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7`

Two success cases (arena/stack poisons `a5` and `5a`) and five negative controls pass in both normal and optimized Python. Parsed JSONs compare equal and files are byte-identical:

`af5cef7bc8132831de15bf48a9a2a279ae7fc1a5f39270cbca90d19530cc7daa`

Each success case consumes 130 bytes, observes native dispatch classes **[11, 8]**, and validates 87 ordered call/return/boundary events across construction, append, controller and clear.

## Connected original instructions

1. `004097aa → 0041c2a0`: complete constructor, including all three native stream opens/bindings, capacity512 backend initialization, sparse classification table, and original header writer. Constructor produces `e7` followed by 128 zero bytes. Allocation order is three 44-byte backends and one 532-byte block.
2. `0041cd50(owner, 0x12345637)` appends byte37 through original stream writer. Complete arena verified before playback. No manual rewind/readback or replacement stream is used.
3. `0041d800(owner, 0) → 0040832d → 0041d8c0`: native startup rewinds the main stream and enters the controller. Companion flag is the native constructor's zero value, not overridden.
4. `004049cb → 0041ddd0`: original one-byte read returns token231. At `0041de0e`, EAX is 11 after the original table load. The original jump table routes to `0041e4f2`.
5. `0041e4f8` pushes 128; `0041e500` invokes the original stream reader into stack storage. At `0041e503`, returned count is exactly 128 and all 128 destination bytes are zero. The hook observes and checks; it does not supply read data or a return value. Native comparison, diagnostic, token231 comparison and success return execute unchanged.
6. Next native token read returns 55, classification is 8, and original dispatch reaches `00409aa7`. That engine handler remains an explicit injected no-op, as in the retained controller probe.
7. Next native read returns zero (EOF). Native controller seeks all three streams to end, clears owner+24, sets owner+8 and entity+11c to one, and runs its injected completion boundaries. Inactive re-entry is checked as a complete arena/call no-op.
8. Separately invoke original `007f90e0` on all three backends. Main block is freed once; all backend stream fields are cleared. Backend objects/semaphores themselves are not destroyed.

Class11 in this observed path reads/discards the 128-byte payload and logs token231; no new engine callback is needed. This does not assign broader gameplay semantics to the header.

## Important fixture assumption removed

The initial connected experiment failed the full-arena check only at owner+30: native mode0 startup/controller preserves its incoming value. The older controller fixture explicitly initialized that field to zero; the complete constructor does **not**. Focused disassembly of `0041d800..0041dc82` confirmed this. The new probe preserves poison at +30 and checks the corresponding diagnostic argument, rather than injecting zero or changing original instructions. Both independent poison cases pass. This is a harness expectation correction, not a production fix.

## Verification contracts

- Complete 0x6000-byte arena compared after constructor, append, controller and clear; untouched bytes retain poison. Constructor and controller arena hex images are retained in each case. Final clear SHA is retained after full byte comparison.
- Original constructor ordered calls and entry sequence retained unchanged from the prior constructor harness. Exact controller sequence checks reads of 1, 128, 1, 1 bytes; results 1, 128, 1, 0; header diagnostic; token55 handler; EOF seeks; completion boundaries.
- Manager's complete 0x200000-byte image remains unchanged.
- Native writes restricted to arena, mapped stack or four-byte FS exception scratch cell. Host boundary writes are not represented as native writes.
- Every top-level invocation checks bounded return, exact ESP cleanup and restored SEH chain. Checks use explicit exceptions, not optimization-removable assertions.
- Dependency versions enforced: Unicorn 2.1.4 and pefile 2024.8.26. Existing imported helpers are reused unchanged; their full separate CLI suites were not rerun.

### Negative controls

Only the emulated image is mutated, never Game.exe:

| Mutation | Address | Required rejection |
|---|---|---|
| Suppress backend capacity store | `007f8d19` | allocation order and size |
| Suppress header stack zeroing | `0041c44c` | complete constructor arena |
| Change produced token231 to230 | `0041c46a` | complete constructor arena |
| Change class11 requested count128 to127 | `0041e4f9` | class11 exact header count |
| Suppress controller active reset | `0041dc29` | complete controller arena |

The short-read control tests rejection of a mutated consumer request, not a truncated-input success case or native malformed-file behavior.

## Explicit injectable boundaries

- `0086fed9` allocator and `0086fece` free: fixed poison-initialized arena allocations; freed block poisoned with dd.
- `0081532b` indirect call / IAT `00c68f0c`: CreateSemaphoreA `(NULL,1,1,NULL)`, synthetic handles. Call bytes and PE import identity checked.
- `007f8be4` indirect call / IAT `00c68ea4`: admitted single-threaded InterlockedIncrement effect; initial reference counts and targets checked.
- `00403e45`: diagnostics return zero without state effects; ordered literal arguments checked for this path.
- `0040ae2a`: manager getter returns relocated synthetic entity; receiver checked.
- `00407a9a`: controller engine boundary returns zero; pushed argument zero checked.
- `00409aa7`: token55 engine handler returns zero without gameplay effects.
- `0040bc5d` (eight calls) and `00401073`: completion engine boundaries return zero without effects.
- Relocated owner/entity/stack, manager pointer at `00aa1484`, FS=0 scratch and exception sentinel are admitted environment fixtures.

No class11 read, classification, seek, dispatch, EOF decision or controller state write is hooked away.

## Evidence and reproduction

Read `AGENTS.md`, retained probes/reports/docs, sibling REA skill and native guide before the connected experiment. No fresh REA session or reanalysis was necessary. `retained-projections.json` preserves source paths, original identities and selected original facets, not newly issued REA evidence:

- Constructor: `ev_979a4026e79e50b49cec465a06cb89f834ea763bd93d4fb8b0cc42954460b09b`.
- Controller: `ev_8c1d4e4a0e61a7212a60cd1a76b7b15cd5d465f6f725631a511ef040a7ad2604`.
- Token55 handler thunk: `ev_44d22ce5496287ef49d9ea68fd0116163e3522b0cee269a9bdfd392f14613e4c`.

Other constructor/open/bind/backend evidence identities are checked by the new executable probe as in its predecessor. `dispatch-disassembly.txt` and `controller-disassembly.txt` are focused original-PE objdump corroboration, not Ghidra dossiers. Class11 specifics are grounded in that original disassembly and actual Unicorn execution.

```sh
cd /home/bazzite/Documents/repos/OpenTPI
PY=/home/bazzite/tools/opentpi-oracle-venv/bin/python
OUT=tools/rea/person-replay-header-probe-20261215
sha256sum OGData/Game.exe
$PY -B tools/person_replay_header_x86_probe.py > "$OUT/normal.json"
$PY -B -O tools/person_replay_header_x86_probe.py > "$OUT/optimized.json"
cmp "$OUT/normal.json" "$OUT/optimized.json"
sha256sum "$OUT/normal.json" "$OUT/optimized.json"
objdump -d -Mintel --start-address=0x41ddd0 --stop-address=0x41e580 OGData/Game.exe > "$OUT/dispatch-disassembly.txt"
objdump -d -Mintel --start-address=0x41d800 --stop-address=0x41dc83 OGData/Game.exe > "$OUT/controller-disassembly.txt"
```

## Limitations and issues

Mode0 only, native constructor defaults, one header and one token55. No countdown/resume, malformed input, allocation/semaphore failure, concurrent refcounts, backend destruction, ordinary recording-session activation, engine effects, managed port or full PE/stack/register parity. Full arena comparison is not full-machine equivalence.

Capstone was absent from the existing oracle venv; used installed objdump without installing anything. `read_file` long-line previews truncated JSON strings; retained projections were instead parsed from complete files with Python, preserving original IDs. Editor dependency warnings refer to the editor environment; actual normal/-O executions resolve the pinned oracle environment. An intermediate command quoting error made no changes.

All task writes are new files: `tools/person_replay_header_x86_probe.py`, and this directory's `REPORT.md`, `INVESTIGATION.md`, `normal.json`, `optimized.json`, `retained-projections.json`, `dispatch-disassembly.txt`, `controller-disassembly.txt`. Existing dirty files and prior probes were not edited. No shared documentation, production code, runtime/9090, Claude, staging or commits were touched.

## Reusable bounded workflow

When connecting an original-instruction harness, retain constructor-produced storage across the consumer boundary; transplant only explicit external services. Build expected whole-arena changes from disassembly rather than a previous fixture's initialized values. Observe actual read destinations/counts and next-token dispatch together; final EOF alone cannot prove header alignment. Use two poisons and a consumer-count mutation to distinguish native initialization/consumption from emulator defaults. Preserve complete output and compare normal/-O executions before claiming acceptance.
