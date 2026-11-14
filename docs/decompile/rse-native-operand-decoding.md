---
title: Explicit native RSE operand arities
summary: Opt-in fixed raw-word decoding for GETTIME, RAND, SETTIMER and GETTIMER while preserving legacy delimiter decoding.
kind: reference
status: active
audience: both
last_verified: 2026-11-14
source_paths:
  - source/OpenTP.Files/Formats/VM/RseProgram.cs
  - source/OpenTP.Files.Tests/RseNativeOperandDecodingTests.cs
  - OGData/Game.exe
related:
  - rse-native-clock-random.md
  - rse-native-dispatch-integration.md
  - subsystem-rse.md
---

# Decoder contract

`RseProgram` retains the original one-argument API and adds an explicit overload:

```csharp
public static RseProgram Decode(RseFile file); // legacy, identical to nativeMode: false
public static RseProgram Decode(RseFile file, bool nativeMode);
```

Only `nativeMode: true` applies the proven arities below. It consumes exactly that
many **raw source words**, even `80000000` (which resembles NOP) or `ffffffff`
(which resembles an unknown opcode). Operands retain their existing `RseOperand`
projection; native execution must continue using the source `Words` for exact tag
and signed16 semantics, not reinterpret that projection as native scalar values.

| Opcode | Native operand words | Original handler |
| --- | --- | --- |
| GETTIME 7 | 1 raw destination | `006a75d5..006a7612` |
| RAND 28 | 2: raw destination, raw bound | `006a8c47..006a8c9c` |
| SETTIMER 95 | 1 raw duration | `006ab2c8..006ab2e6` |
| GETTIMER 96 | 1 raw destination | `006ab2f7..006ab338` |

Before reading a fixed-arity instruction's operands, the decoder checks the
remaining word count. Insufficient words throw `InvalidDataException` containing
the opcode, original word offset, required count and available count. It never
manufactures an operand or silently drops to legacy execution. Since any raw
operand value is legal at the fetch boundary, an opcode-looking word in a required
operand position is **not** evidence of truncation; only the actual word count is.

All other instructions, including unknown opcodes and TOUR, keep the existing
bit31-delimiter heuristic. No additional generic arities or TOUR selector rules
are inferred here. There was no TOUR arity table in the entry `RseProgram`; the
existing TOUR dispatch/adapter behavior is untouched. Nonopcode words outside
fixed operand windows continue to be skipped, as before. Word offsets are never
renumbered, and the existing offset-to-instruction and branch fallback APIs are
unchanged. No RSE source arrays, file bytes or corpus assets are rewritten.

# Compatibility and integration requirement

The default decoder preserves the committed `565bd76` legacy heuristic, including
its two-operand legacy timer dictionary shape. At entry the working tree already
contained a global SETTIMER one-word fetch patch. Its native negative-duration
fix is retained in the explicit native path, **not** applied globally: the old
patch could consume an immediately following END as a timer operand even for a
legacy caller. `Default_decode_preserves_legacy_opcode_delimiters` reproduces that
compatibility regression and verifies the corrected boundary.

The parent consolidation implements mode selection in the file constructor
initializer:

```csharp
: this(RseProgram.Decode(file, nativeMode: nativeServices is not null),
       host, tourHost, nativeServices)
```

For the existing program constructor, the caller must supply a native-decoded
program when supplying native services:

```csharp
var program = RseProgram.Decode(file, nativeMode: true);
var machine = new RseMachine(program, nativeServices: services);
```

The parent-owned constructor hook is now implemented and independently reviewed:
`RseMachine(RseFile, ...)` selects native decoding when native services are supplied.
The fresh full Files Debug suite passes **271/271**; the two implementation-stage
integration failures recorded below are resolved. For the predecoded-program
constructor, the caller must still explicitly decode in native mode as shown above.
Native mode is not a claim of full VM parity: unknown opcodes, scheduler,
WAIT/budget, Godot activation and complete ordered map-RNG consumer admission
remain outside this change.

# Evidence and original behavior

Canonical `OGData/Game.exe` SHA-256:
`6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7`.

Retained original-dispatcher evidence:

- Sibling `OpenTPI-rea-scheduler-next/REPORT.md`, sections 4 and 6, plus
  `native-opcode-probes.json`, `rand-handler.asm`, `timers.asm`, `result-store.asm`,
  and operand-helper projections `new-0x6ad380.txt` / `new-0x6adb90.txt`.
- Dispatcher parent
  `ev_01ebb2dfa6cfcac33462047cd7a8deb3205d46d0131f05a83fd138803c405cf4`,
  retained in `OpenTPI-rea-identity-20261107/rea2/evidence.json`; full projection
  `retained-006a73a0.json`. Ghidra's incomplete indirect dispatch body is not by
  itself handler proof; the narrow PE ranges and original-instruction probes
  establish the fetch counts.
- `OpenTPI-rea-native-vm-dispatch/REPORT.md`, decoder follow-up, and its real decoder
  probe `10-decoder-probe.log`: full raw RAND bounds and high-bit GETTIME/GETTIMER
  destinations were split into fake opcodes by the old decoder.
- Existing 62+6 original-instruction observations and native core/dispatch tests
  remain distinct from the new synthetic binary-payload decoder tests. No new
  native emulation or original game runtime trace is claimed here.

RAND low word `ffff` creates divisor zero at `006a8c93` **after** the map RNG draw,
without publishing a result or writing the destination. The new `ffffffff` binary
payload test uses the actual `FlyingRideMapRandomState`, verifies state
`1 → 3412190274`, observes `DivideByZeroException`, and confirms no fake-opcode halt.
Exact high-byte `40` destinations write variables; tag `80` still publishes the
result without writing any variable. GETTIME destination tags, GETTIMER's positive
result, SETTIMER's signed16 `-1`, and subsequent result-based branches are covered.

# Verification

External retained artifacts:
`/home/bazzite/Documents/repos/OpenTPI-rea-native-operand-decoding/`.
Entry `RseProgram.initial.cs` SHA-256:
`c85ed7faaf9f8c500ff11fa267c35395b98876391cc4d6a01480922152733d43`.

Strict behavioral TDD logs/TRX:

- `01-raw-red`: 6 expected raw-word decoder failures, 2 existing SETTIMER passes;
  actual RSSEQ bytes were parsed before decoding, with both full-bit31 patterns
  across all four opcodes.
- `02-mode-red`: 7 failures / 5 passes, additionally reproducing the default
  SETTIMER consuming END compatibility regression. The temporary RED reflection
  adapter exercised the old decoder when the new overload was absent, rather
  than using a compiler error as RED; final tests call the typed API directly.
- `03-mode-green`: 12 passes after explicit native arities/default separation.
- `04-truncated-red`: 5 missing-exception failures / 12 passes.
- `05-truncated-green`: 17 passes after the available-word-count guard.
- Final new test class: **35 passes** in both Debug and checked Release. Additional
  cases verify exact arity (not greedy trailing operands), unknown/TOUR fallback,
  legacy timer execution, untouched following END/branch targets, raw destination
  tags, unchanged payloads, and the extracted corpus.
- Corpus: **296 extracted RSE files** compared through both modes, including full
  instruction/operand equality and unchanged branch/label offsets and file bytes.
  `corpus-sha256.json` records the observed file denominator and hashes.
- Full Files Debug (`06-full-debug.trx`): **269 passed, 2 failed, 0 skipped**.
- Full Files normal Release after explicit nonincremental unchecked rebuild
  (`10-normal-release-rebuild.log`, `11-full-normal-release.trx`): **269 passed,
  2 failed, 0 skipped**. Both failures require the parent constructor wiring above.
- Full Files checked Release (`07-full-checked-release.trx`): **268 passed,
  3 failed, 0 skipped**. In addition to those two integration failures, the existing
  `RseFileTests.Decode_preserves_operand_kinds_and_branch_targets` hits the committed
  `RseTestData.Literal` line 59 `(uint)value` cast with a negative input, throwing
  `OverflowException` under checked compilation. That unrelated helper was not
  edited. All 35 new decoder tests pass in this run and the focused checked run
  `09-focused-checked-release.trx`.

An initial incremental normal-Release attempt (`08-full-release`) reused checked
outputs, so it is not the normal-Release result; the explicit rebuild and run 11
supersede it. Switching checked flags requires rebuilding to avoid stale outputs.

Reproduction commands:

```sh
dotnet test source/OpenTP.Files.Tests/OpenTP.Files.Tests.csproj
# Full checked run; force compilation when switching modes.
dotnet build source/OpenTP.Files.Tests/OpenTP.Files.Tests.csproj -c Release --no-incremental -p:CheckForOverflowUnderflow=true
dotnet test source/OpenTP.Files.Tests/OpenTP.Files.Tests.csproj -c Release --no-build
# Normal Release:
dotnet build source/OpenTP.Files.Tests/OpenTP.Files.Tests.csproj -c Release --no-incremental -p:CheckForOverflowUnderflow=false
dotnet test source/OpenTP.Files.Tests/OpenTP.Files.Tests.csproj -c Release --no-build
```

No staging, commits, deletion, corpus mutation, RseMachine edits, or other
repository source changes were performed by this task. During verification another
actor advanced HEAD from `565bd76` to `b988fd1` in an unrelated seven-file terrain/
model-lifecycle commit; none of this task's three paths were included. Comparing
tracked diffs against the initial snapshot found no unowned diff changes; the
index remained empty.

`python3 tools/validate_docs.py` reports only four existing document failures:
`flyingride-rea-terrain-angle-integration.md`, `subsystem-camera.md`,
`subsystem-rse.md`, and `docs/reverse-engineering/tpw-hoardings-and-land-buying.md`.
The new document has no reported validation failure.
