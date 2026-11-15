---
title: Native RSE single-instruction tick seam
summary: Opt-in actual-VM WAIT, control and arithmetic bridge with original-instruction context, fault and ordered-call goldens.
kind: reference
status: active
audience: both
last_verified: 2026-11-15
source_paths:
  - source/OpenTP.Files/Formats/VM/RseMachine.cs
  - source/OpenTP.Files/Formats/VM/RseMachine.NativeInstruction.cs
  - source/OpenTP.Files/Formats/VM/RseNativeInstructionContext.cs
  - source/OpenTP.Files/Formats/VM/RseProgram.cs
  - source/OpenTP.Files.Tests/RseNativeInstructionTests.cs
  - tools/rse_native_instruction_x86_oracle.py
related:
  - flyingride-script-tick.md
  - subsystem-rse.md
---

# Scope and activation

`RseMachine.ExecuteNativeInstruction(context)` executes **one** admitted instruction
against the same native-addressed image as `FlyingRideScriptTickCore.Tick`. It is
not `Advance(delta, 1)`: no elapsed-time increment, countdown, animation unblock,
slice reset, budget decrement, hidden step ceiling, nested scheduler or RNG draw.
Normal levels/Godot activation are unchanged. This is controlled VM/tick parity,
not a complete script runtime, shipped first-loop acceptance or whole-game parity.

Exactly these ten opcodes are admitted:

| ID | Handler | Effects besides word-PC advancement |
|---|---|---|
| 1 LOCK | `006a7426` | global `00b8c5b4=1` |
| 2 UNLOCK | `006a743b` | global=0, remaining `+98=0` |
| 5 SUB | `006a751c..006a75d4` | three operands; wrapping subtraction, result `+48`, optional destination |
| 6 ENDSLICE | `006a7441` | remaining=0; preserve global |
| 44 WAIT | `006a8ac2..006a8b7d` | scaled deadline `+a0`, unconditional first yield |
| 45 WAITABS | `006a8b7e..006a8bff` | **relative**, unscaled deadline; otherwise WAIT polling |
| 47 ADD | `006a907f..006a9107` | two operands; in-place wrapping add, destination reload to `+48` |
| 49 DIV | `006a91a7..006a926e` | three operands; signed quotient, result `+48`, optional destination |
| 50 MOD | `006a926f..006a9312` | three operands; signed remainder, result `+48`, optional destination |
| 52 END | `006a73a0` dispatcher | signed PC `+3c=-10000` |

Every other opcode in 0..105, including NOP, branches, other arithmetic, TOUR, RAND,
GETTIME, SETTIMER and GETTIMER, throws `NotSupportedException` before instruction
effects. Existing TOUR/clock/RNG implementations remain available through their
prior opt-ins, but are **not** silently generalized into this new seam. No RNG is
owned/seeded by the seam; its accepted instructions consume none. A future RAND
admission must use the actual shared map RNG and live result/destination contract.
These arithmetic producers now publish flags; their branch consumers remain unsupported.
This does not establish shipped first-loop execution.
Malformed opcode high bytes, invalid PCs, divergent image words/word counts,
unmapped successors and unqualified numerical domains also fail explicitly.

# Connection and authoritative state

Construct the VM with `RseProgram.Decode(file, nativeMode: true)`. Pass the **same**
raw-tick image accessors and shared absolute `00a03bc0` clock to:

```csharp
var context = new RseNativeInstructionContext(
    contextAddress, memory.Read32, memory.Write32, sharedAbsoluteClock,
    admitStartupPc53: true);
// In the raw tick's boundary callback:
// address == 0x006a73a0 -> machine.ExecuteNativeInstruction(context)
```

The caller must route each context to its own persistent VM and supply the other
raw-tick boundaries explicitly. Nothing installs no-op engine callbacks. Accessors
are serialized, side-effect-free memory operations; externally mutable engine state
changes at explicit callbacks. Callback exceptions propagate; execution is not a
transaction or retryable rollback. A callback that creates an unmapped PC is outside
the admission and fails, not a new branch-mapping policy.

Native `+3c` is a signed code-relative **word offset**. Managed public
`InstructionPointer` remains a **decoded instruction index** at nonnegative
boundaries, with negative native termination preserved verbatim. Entry uses only
`TryGetInstructionIndexForWordOffset`; it never calls the legacy clamping mapper.
A word after the last instruction can be a post-step state, not an admitted next
fetch. Branch tag20 is neither an index nor an address: branches remain unsupported.

There is no second f4-byte snapshot. PC, `+98`, `+a0`, and the shared critical global
are written directly. Variable access through the VM is live after binding: the
`+1c` pointer and `+8c` count reload on access, including after callback replacement.
The callback sees the fetched instruction's advanced PC. WAIT rewinds the **current**
PC after the clock callback, and polling reloads the deadline after it. Callback
writes to result, timer, control, variable storage and unrelated fields survive.
At return, native `+48` refreshes VM condition/branch flags and existing native-service
Result; `+c4` refreshes the native-service deadline. Neither is written back over
fresh image state. After binding, `Advance` throws before touching elapsed time:
legacy slicing and this native execution mode cannot be mixed on one VM.
Unbound legacy machines, constructor signatures and legacy decoder remain unchanged.

The outer tick alone resets `+98` from configured `+94`, clears global at an eligible
opportunity, and post-decrements the **current** remaining budget iff global=0.
A yielded WAIT/UNLOCK/ENDSLICE can therefore finish at -1, not just 0. LOCK suppresses
decrements but does not invent a second step cap. The oracle/acceptance watchdogs
**fail** if exhausted; they never pretend to yield. Negative END PC survives the
cleanup callback and remains `InstructionPointer=-10000` / `IsRunning=false`.

# Exact WAIT admission

On first entry (`+a0==0`), exact high byte40 selects a low24 variable index;
every other operand is a signed low16 immediate. Decode/read it before the clock
callback. WAIT uses startup PC53/nearest with the original binary32 constants:

```
product = double(sign_extend16(context+c0)) * double(float32_bits(0x3c23d70a))
factor  = float(product + double(float32_bits(0x3f000000)))
duration = trunc_int32(double(decodedDuration) / double(factor))
```

These constants are PE `0093ad04` and `0093aa78`. Separate PC53 operations followed
by binary32 factor storage are intentional; an integer percentage or retained-double
factor is not equivalent. Require explicit startup-PC53 admission for a first WAIT;
reject zero/nonfinite factor/results or conversion outside signed int32 before
clock/publication. This bounded conversion domain intentionally excludes wider ftol
low-EAX behavior. WAITABS skips scaling and needs no floating-point admission.

Store wrapping `now+duration` to `+a0`, rewind2 words and set `+98=0` **even for
zero/negative duration**. A zero deadline is a sentinel: the next call initializes
again. On pending entry, fetch/skip the raw operand but do not decode its variable,
call the clock and compare **unsigned** now against the reloaded deadline. Pending
rewinds/yields; equality/greater clears `+a0` and leaves remaining unchanged. Neither
WAIT changes result `+48`, timer `+c4`, or critical global. Native fixed arity applies
only in opt-in decode, so 0xffffffff/0x80000000 are retained as raw operands there.

# Exact native arithmetic admission

Only opt-in single-step execution changes. Legacy `ApplyArithmetic`, literal decoding,
divisor-zero behavior and lack of result publication are preserved and tested separately.
Native decode fixes ADD47 at **two** operands (destination, addend), and SUB5 / DIV49 /
MOD50 at **three** (destination, lhs, rhs), including full-width high-bit words.
Every shorter native instruction is rejected; legacy delimiter decoding is unchanged.

An **exact** high byte40 means low24 variable index. All other scalar words use
signed low16: `0000ffff`, `ffffffff`, and `4100ffff` are -1, not variable selectors;
`80000000` is immediate0. Consumed variables and tagged destinations must be within
the live count and have a nonzero/addressable pointer before any instruction effect.
Code/count/boundary validation remains mandatory. No arithmetic clock or RNG call exists.

- ADD requires a tagged destination. Otherwise it skips scalar decoding entirely
  (even an invalid tag40 source) and preserves `+48`. For a tagged destination it
  reads the addend, adds to the current destination with wrapping int32, writes it,
  then **reloads the variable pointer and destination** to publish `+48` (`006a90f4`).
  The reload does not revalidate a count cell the write itself may have aliased.
- SUB wraps lhs-rhs. DIV truncates signed quotient toward zero; MOD keeps the dividend's
  remainder sign. SUB/DIV/MOD always publish `+48`, even for an untagged destination;
  only exact tag40 requests a variable write. DIV/MOD divisor0 publishes/writes0.
- SUB fetches all operands before scalar reads. DIV/MOD read lhs with word-PC at
  the rhs word, then fetch rhs; the intermediate-PC alias probe retains this order.
- Original signed IDIV overflow (`INT_MIN/-1`) faults at `006a923d` (DIV) or
  `006a9309` (MOD), **not** a fabricated arithmetic result. Managed execution throws
  `OverflowException` naming that address after operand fetch, with advanced PC and
  unchanged result/destination. This is a qualified CPU fault, not unsupported input
  or rollback. VM PC/flags/service state are synchronized before propagating it.

At normal return the native result refreshes `_conditionResult`, zero/sign flags,
and native-service Result. Replay explicitly checks all these cells for positive,
negative, zero, wrap, skipped-destination and fault cases. **No native branch consumer
coverage is claimed**: BRANCH/BRANCH_Z/BRANCH_NV and other branches still reject before
side effects, as do COPY, TEST, animation, TOUR, sound/effect and repair producers.
The callback fixture is WAIT expiry → ADD → SUB → DIV → MOD → ENDSLICE through the real
raw tick, with a clock callback replacing variable storage; arithmetic itself makes
no engine callbacks. Aliased-pointer/count probes are controlled memory fixtures,
not discovered shipped variable allocation layouts.

# Evidence and executable verification

PE SHA256:
`6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7`.
Primary investigation (full report and retained complete REA parents):
`/home/bazzite/Documents/repos/OpenTPI-rea-live-script-bridge-next/REPORT.md`.
Relevant parents: tick `ev_2fc0ab28bed8bb6a400db2f86c6d8743d1b280ab02d364c3f5033be1a767019b`,
dispatch `ev_01ebb2dfa6cfcac33462047cd7a8deb3205d46d0131f05a83fd138803c405cf4`.
The indirect handler details are corroborated/executed from the original PE, not
inferred from missing decompiler switch blocks.

```sh
uv run --with unicorn==2.1.4 --with pefile==2024.8.26 python tools/rse_native_instruction_x86_oracle.py --output /external/native-seam-normal.json
uv run --with unicorn==2.1.4 --with pefile==2024.8.26 python -O tools/rse_native_instruction_x86_oracle.py --output /external/native-seam-optimized.json
dotnet test source/OpenTP.Files.Tests/OpenTP.Files.Tests.csproj
```

The generator executes original dispatcher/tick/ftol bodies. It pins PE and package
versions with explicit exceptions (also under `-O`); it has no handwritten expected
handler. Embedded gzip JSON is generated from this output and compared to a fresh
normal/-O reexecution. The original **47 scenarios / 95 entry calls remain identical**.
The extended corpus has **417 scenarios / 465 entry calls / 466 dispatched instructions**,
including 370 arithmetic scenarios and ten original IDIV-overflow observations.
Entry calls include stagger-skipped tick opportunities and connected multi-instruction
steps; they are not a gameplay metric. Managed
replay compares all f4 context bytes, variable bytes, global, list head/counter and
ordered instruction/clock/cleanup calls. Coverage includes control/global combinations,
LOCK→WAIT→UNLOCK, native post-decrement -1, stagger counter eligibility, sentinel,
unsigned deadlines, high-bit/tagged operands, control-factor extremes, callback
reloads and VM/service result/timer coherence.

The decisive connected WAIT300→END case uses **original tick→original dispatcher**
and separately **raw managed tick→actual VM seam**: 1000 gives PC0/budget-1/deadline1300;
1299 repeats; 1300 expires and executes END in the same opportunity, giving
PC-10000/budget0/deadline0. Three opportunities, four dispatched instructions,
three clock calls and one declared cleanup. Native hooks the `0040bcd0` cleanup
thunk; managed tick exposes its `006af510` target boundary. Clock and cleanup are
explicit fixtures, not original Windows services or production object destruction.

The prior six-opcode implementation also reran retained `wait_probe.py` in both
Python modes (17 families / 25 executions) and `native_tick_wait_acceptance.py`;
those historical logs remain with that report. This arithmetic extension reexecutes
the unchanged 47-scenario oracle families instead of claiming new Windows runs.
The separate external baseline runner compares HEAD's decoder against current
legacy and native decode on **296 immutable extracted RSEs**, including full opcode,
word offset and operand signatures. Full Files tests include those corpus checks;
no resource/project/Godot changes are necessary for this seam. Detailed logs, output
JSON, hashes and the HEAD decoder baseline runner are retained alongside the
prior implementation report under `OpenTPI-rea-live-script-bridge-next/native-seam-implementation/`.
The arithmetic extension's report, RED/GREEN logs, original disassembly, full-parent
projections, freshly executed normal/-O output, fixture verifier, corpus comparison
and SHA256 manifests are under `/home/bazzite/Documents/repos/OpenTPI-rea-native-arithmetic-next/`.
Its full Files suite passes 717 tests (334-test baseline passed before edits), with
separate legacy arithmetic and unchanged 296-file decode comparisons.

# Remaining first-loop boundary

No shipped script is claimed to complete a loop. From the retained immutable science,
water and Arabian instruction listings, these opcodes still need admission to this
single-instruction seam: COPY3, GETTIME7, WAITANIM17, LOOPANIM18, BRANCH31,
BRANCH_Z32, BRANCH_NZ33, BRANCH_NV34, NAME37, TEST38, CMP39, TOUR53,
SPAWNSOUND64 and REPAIREFFECT93; Arabian also requires ADDOBJ8 and KILLOBJ10.
NAME at word0 is already unsupported, and SPAWNSOUND at word2 is the first substantive
startup producer. Existing implementations or separate opt-ins for some of these
are not native single-step admission. Engine resources, animation, external variable
writers, effect ownership/cleanup and ordinary-level activation remain unresolved here.
Arithmetic result publication removes one concrete first-loop blocker; it does not
make the full VM or normal-launch gameplay compatible.
