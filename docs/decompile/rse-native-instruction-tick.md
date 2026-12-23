---
title: Native RSE single-instruction tick seam
summary: Opt-in actual-VM TRIGANIM/WAIT, control, arithmetic and shared clock/RNG bridge with original-instruction context, fault and ordered-call goldens.
kind: reference
status: active
audience: both
last_verified: 2026-11-15
source_paths:
  - source/OpenTP.Files/Formats/VM/RseMachine.cs
  - source/OpenTP.Files/Formats/VM/RseMachine.NativeInstruction.cs
  - source/OpenTP.Files/Formats/VM/RseNativeInstructionContext.cs
  - source/OpenTP.Files/Formats/VM/IRseNativeTourRuntimeHost.cs
  - source/OpenTP.Files/Formats/VM/IRseNativeAnimationRuntimeHost.cs
  - source/OpenTP.Files/Formats/VM/RseNativeContextRegistry.cs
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
slice reset, budget decrement, hidden step ceiling or nested scheduler. Only RAND
consumes RNG, exactly once per admitted execution (including zero bound or #DE).
Normal levels/Godot activation are unchanged. This is controlled VM/tick parity,
not a complete script runtime, shipped first-loop acceptance or whole-game parity.

The 27 previously admitted opcodes remain. TRIGANIM16 adds one independently admitted handler (28 total); all three animation opcodes require the explicit animation contract below:

| ID | Handler | Effects besides word-PC advancement |
|---|---|---|
| 1 LOCK | `006a7426` | global `00b8c5b4=1` |
| 2 UNLOCK | `006a743b` | global=0, remaining `+98=0` |
| 3 COPY | `006a7452..006a74ea` | tagged destination, signed-low16/variable source, live destination reload to `+48` |
| 5 SUB | `006a751c..006a75d4` | three operands; wrapping subtraction, result `+48`, optional destination |
| 6 ENDSLICE | `006a7441` | remaining=0; preserve global |
| 7 GETTIME | `006a75d5` | shared absolute clock → result `+48`, optional live destination |
| 16 TRIGANIM | `006a7dbf..006a7ee7` | three operands; resolve model by `+c8` and slot table, request flags0/channel0, publish returned-duration result/optional variable, then clock-based `+a4` deadline and `+a8=ffff`; no yield or frame tick |
| 17 WAITANIM | `006a7eee..006a8044` | two scalars; native animation request then unsigned `+a0` deadline/rewind3/yield; **not WAIT4ANIM46** |
| 18 LOOPANIM | `006a8045..006a810d` | two scalars; cached packed animation/section `+a8`, loop request, clear `+a4`; no yield or frame tick |
| 28 RAND | `006a8c47` | shared map draw, signed-low16 bound, result/destination after reduction |
| 31 BRANCH | `006a8d5a` | exact tag20 low24 word-PC, else native termination |
| 32 BRANCH_Z | `006a8d95` | branch iff signed stored result is zero |
| 33 BRANCH_NZ | `006a8e61` | branch iff stored result is nonzero |
| 34 BRANCH_NV | `006a8dd9` | branch iff stored result is negative |
| 35 BRANCH_PV | `006a8e1d` | branch iff stored result is strictly positive |
| 37 NAME | `006a93f2..006a942c` | exact tag10 low24 **raw pool byte offset** → `+74`; other tags preserve it; no string dereference |
| 38 TEST | `006a9313..006a9357` | tagged variable copied to `+48`; other tags preserve result |
| 39 CMP | `006a9358..006a93d9` | scalar rhs first, tagged variable lhs minus rhs wraps into `+48` |
| 44 WAIT | `006a8ac2..006a8b7d` | scaled deadline `+a0`, unconditional first yield |
| 45 WAITABS | `006a8b7e..006a8bff` | **relative**, unscaled deadline; otherwise WAIT polling |
| 47 ADD | `006a907f..006a9107` | two operands; in-place wrapping add, destination reload to `+48` |
| 49 DIV | `006a91a7..006a926e` | three operands; signed quotient, result `+48`, optional destination |
| 50 MOD | `006a926f..006a9312` | three operands; signed remainder, result `+48`, optional destination |
| 52 END | `006a73a0` dispatcher | signed PC `+3c=-10000` |
| 53 TOUR | `006a9464`, selector table `006ab7c8` | raw selector/lazy operands forwarded only to an explicitly live native host; no legacy snapshot fallback |
| 64 SPAWNSOUND | `006aa141..006aa1ea` | raw pool offset + retained directory → approved registry loader; returned serial → caller `+14` |
| 95 SETTIMER | `006ab2c8` | one duration, shared clock, replace single deadline `+c4`; preserve result |
| 96 GETTIMER | `006ab2f7` | shared clock, reload `+c4`, wrapping signed clamp → result/destination |

Every other opcode in 0..105, including NOP and other arithmetic, throws
`NotSupportedException` before instruction effects. TOUR requires a separate explicit native-host admission.
Clock/RNG handlers now reuse the existing `RseNativeClockRandomCore`, not parallel
primitive implementations. No RNG is owned/seeded by the seam. RAND requires an
explicit `context.NextRandom` delegate to the actual shared map stream; absence
rejects before PC, binding or services, even when legacy native services exist.
Arithmetic/COPY/TEST/CMP producers now feed the native conditional branch consumers.
This does not establish shipped first-loop execution.
Malformed opcode high bytes, invalid PCs, divergent image words/word counts,
unmapped successors and unqualified numerical domains also fail explicitly.

# Connection and authoritative state

Construct the VM with `RseProgram.Decode(file, nativeMode: true)`. Pass the **same**
raw-tick image accessors and shared absolute `00a03bc0` clock to:

```csharp
var context = new RseNativeInstructionContext(
    contextAddress, memory.Read32, memory.Write32, sharedAbsoluteClock,
    admitStartupPc53: true) { NextRandom = sharedMapRandom.Next };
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
fetch. Branch tag20 is a low24 code-relative word offset, neither decoded index nor pointer.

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
negative, zero, wrap, skipped-destination and fault cases. Native branch consumers are
qualified below. At the earlier arithmetic milestone, animation, TOUR, sound/effect
and repair producers still rejected. NAME/SPAWNSOUND/TOUR admissions are documented
below. TRIGANIM16 and WAITANIM17/LOOPANIM18 now have controlled instruction handlers,
but no production animation adapter; WAIT4ANIM46, effects and repair producers remain
unsupported.
The callback fixture is WAIT expiry → ADD → SUB → DIV → MOD → ENDSLICE through the real
raw tick, with a clock callback replacing variable storage; arithmetic itself makes
no engine callbacks. Aliased-pointer/count probes are controlled memory fixtures,
not discovered shipped variable allocation layouts.

# COPY, TEST, CMP and conditional control flow

Native-only fixed arities: COPY/CMP two, TEST and all five branches one. High-bit
words remain operands; legacy decoding/execution is untouched. Complete retained REA
parents prove dispatch and caller ownership; the indirect handler bodies above are
separately proven by SHA-bound PE disassembly and original-instruction execution.

COPY only admits exact tag40 destinations. The original fetches the destination,
checks its tag **before fetching the source**, and returns at PC+2 if untagged.
That PC is inside the fixed-arity decoded operand, so this port rejects that domain
before effects rather than consuming a source the original did not fetch or inventing
a mapped continuation. A tagged COPY reads signed-low16 immediate or tag40 variable,
writes the destination, then reloads pointer/destination to publish `+48`. Count and
pointer aliases are covered against original instructions, including count becoming0.

TEST is **not** an immediate scalar TEST: only tag40 loads a variable into `+48`;
all other words preserve it. CMP fetches both words, decodes its rhs scalar even
when lhs is untagged, then, only for exact tag40 lhs, reads the variable and stores
wrapping int32 lhs-rhs. It does not modify that variable. INT_MIN-1 becomes INT_MAX;
the following branch tests the sign of the **stored wrapped result**, not x86 OF or
a mathematically widened comparison. Opposing int32-limit cases execute CMP then
BRANCH_NV directly in original and managed VMs.

Every branch fetches its operand and advances PC **even when untaken**, before
reading the stored result. Original memory-read hooks require exactly one DWORD
operand fetch for all75 standalone branch probes, including untaken bad tags.
Taken predicates: unconditional / ==0 / !=0 / <0 / >0. Zero is neither NV nor PV.
Only taken branches decode the target tag. Exact tag20 selects low24 **word PC**;
other tags reproduce native PC=-10000. Taken tag20 targets must be actual decoded
instruction boundaries, not operands, program-end, out-of-range offsets or clamped
indices. Bad addresses reject before context/global/service/binding effects.
Untaken targets need not map and can contain malformed tags or out-of-range tag20
payloads; the operand still belongs to the instruction's fixed arity.

Three connected -1/0/+1 fixtures run original tick→original dispatcher and managed
tick→actual VM: WAIT start/pending/expiry → COPY→BRANCH_Z → ADD→SUB→DIV→MOD→BRANCH_NV
→ TEST→each Z/NZ/NV/PV (restoring TEST before each predicate) → CMP→BRANCH_Z → BRANCH
→ ENDSLICE, then END and declared cleanup on the next opportunity. COPY, arithmetic,
TEST and CMP therefore feed actual conditional PC changes, not synthetic flag asserts.
A skipped COPY marker after the unconditional branch proves target word mapping;
all f4 context bytes, both variable images and ordered boundary events are compared.
Clock/cleanup and initial context/storage are controlled fixtures; no ordinary-level
activation, original engine-resource admission or shipped script loop is claimed.

# Shared clock/RNG instruction admission

Native-only fixed arities were already present: GETTIME7/SETTIMER95/GETTIMER96
one operand, RAND28 two; `RseProgram.cs` needs no new change. Legacy decoding,
`Advance`, timer dictionaries and ordinary-level activation remain unchanged.
All four handlers execute the existing primitive core through a live-image adapter.
The adapter's transient core context is not a second authoritative timer/result:
result publication writes `+48` synchronously, SETTIMER writes `+c4` at its original
store, and GETTIMER reloads `+c4` **after** the shared clock callback. Final native
state refreshes VM flags and any existing native-service context, never vice versa.

- GETTIME snapshots its raw destination, calls the same absolute clock as WAIT,
  publishes all32 return bits, then writes an exact tag40 destination through the
  **current** `+1c` pointer. Other destination tags still publish the result.
- SETTIMER reads tag40 variable or signed-low16 duration before the clock, then
  stores wrapping `now+duration` to the single `+c4` deadline. No result publication,
  timer index/dictionary, local elapsed time, or accidental WAIT `+a0` replacement.
- GETTIMER snapshots destination, calls the clock, reloads the live deadline,
  wraps subtraction and clamps signed negative to0. Deadline itself is not rewritten.
- RAND snapshots raw destination and raw bound before one shared map draw. Bound
  is never decoded as a variable: exact tag40 bounds still use signed low16+1.
  Logical SHR1 makes the dividend nonnegative; signed remainder handles negative
  divisors. Bound0 still draws. Low16 `ffff` faults after the draw at `006a8c93`,
  with advanced raw PC and no result/destination store. Callback mutations survive;
  VM state is synchronized before the qualified `DivideByZeroException` propagates.
  A delegate's own exception is not relabelled as a CPU fault or rolled back.

Tagged consumed variables/destinations are admitted against live pointer/count
before execution. After an explicit clock/RNG callback, the native destination
store reloads the pointer without revalidating a callback-mutated count, matching
original instructions. Accessors remain side-effect-free; invalid post-callback
addresses/PCs are outside admission. Full-width `ffffffff`/`80000000` destinations
and bounds survive decode→handler→branch; no marker heuristic suppresses draws.

The caller supplies `NextRandom` explicitly and serializes **all** map consumers;
no implicit seed, stream, OS randomness or fallback to constructor-native services
exists. Files has no Simulation dependency: acceptance supplies the existing actual
`FlyingRideRandomCore.Next` over one shared seeded state cell. Seed/save restoration
and complete original draw interleaving remain external, not inferred from these tests.

Two original tick fixtures execute WAIT start/expiry → SETTIMER → RAND(bound0) →
GETTIME → GETTIMER → taken BRANCH_PV → END/declared cleanup. An additional paired
fixture routes those same original tick/dispatcher instructions through **two**
persistent VMs/contexts sharing clock and RNG. Four explicitly selected single-head
tick opportunities initialize both waits then expire each context. Serial123/124,
separate timer/result/storage/WAIT cells, both peer images and shared RNG state are
compared; selecting the head between opportunities is a declared registry fixture,
not production registration or scheduling. Another original dispatcher chain runs
context0 zero-bound draw → context1 zero-bound draw → context0 faulting draw, proving
the third draw commits without fake publication. The original RNG body is executed,
not stubbed; seed `2b625fe5` additionally reaches original return `INT_MIN` and proves
logical SHR1 through the actual seam.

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
uv run --with unicorn==2.1.4 --with pefile==2024.8.26 python tools/rse_native_instruction_x86_oracle.py --output /external/native-seam-normal.json --verify-fixture
uv run --with unicorn==2.1.4 --with pefile==2024.8.26 python -O tools/rse_native_instruction_x86_oracle.py --output /external/native-seam-optimized.json --verify-fixture
dotnet test source/OpenTP.Files.Tests/OpenTP.Files.Tests.csproj
```

The generator executes original dispatcher/tick/ftol bodies. It pins PE and package
versions with explicit exceptions (also under `-O`); it has no handwritten expected
handler. Embedded gzip JSON is generated from this output and compared to a fresh
normal/-O reexecution. The original **47 scenarios / 95 entry calls remain identical**.
The retained arithmetic corpus has **417 scenarios / 465 entry calls / 466 dispatched instructions**,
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

The branch extension has **613 scenarios / 674 entry calls / 748 dispatched
instructions**, with all417 retained scenarios exactly unchanged. Normal Python,
`-O`, and the embedded managed JSON compare exactly. It adds196 original-instruction
scenarios, including75 branch-fetch observations, producer/scalar/alias probes,
four overflow-CMP→BRANCH_NV probes, and three connected tick programs described
above. Fresh baseline: **717 passed**. Final unfiltered Files suite: **942 passed**,
including the disjoint registry worker tests. A transient registry JSON snapshot
failure during concurrent edits is retained in the report; the bounded full-suite
retry passed after that worker completed its changes.
The separate296-file immutable corpus runner still proves baseline decoder ==
current legacy == opt-in native for shipped extracted files. Logs, original PE
handler disassembly, hashes, reusable verifier, corpus records and complete-parent
projections: `/home/bazzite/Documents/repos/OpenTPI-rea-native-branches-next/REPORT.md`.

The clock/RNG extension has **864 scenarios / 931 entry calls / 1029 dispatched
instructions**, including **57 native arithmetic faults** and **160 shared RNG draws**.
All **613 prior scenario objects** remain exactly unchanged. Both normal Python and
`-O` reexecution verify the full embedded managed fixture and the retained prior
corpus (`--verify-prior .../OpenTPI-rea-native-branches-next/native-normal.json`).
The 251 added scenarios include callback code-word mutation proving operands were
already fetched, live destination pointer/deadline reloads, shared two-context
execution and draw-before-fault ordering. Full fresh serial runs pass **1197 Files**
and **623 Simulation** tests (zero failures/skips); these are observed current-tree
counts, not the earlier 942-test historical baseline or an estimated total.
The immutable296-file corpus signatures and hashes remain identical to the retained
branch batch. Report, source/artifact hashes, original disassembly, original RED/GREEN
logs and fresh recovery verification are retained under
`/home/bazzite/Documents/repos/OpenTPI-rea-native-clock-rng-seam-next/REPORT.md`.
The interrupted worker left an861-case embedded payload while its generator had
reached864 cases; recovery replaced only that stale payload from freshly executed
SHA-bound original instructions, not from the managed port. Independent review of
these final hashes remains a separate gate; no Godot harness change is included.

# Native script-host integration

`RseProgram.Decode(file, nativeMode:true, nativeTourMode:true)` opts into exact
selector-dependent TOUR arities, including high-bit operands. Keep the two-argument
API unchanged for existing optional legacy TOUR hosts: legacy `Advance` previously
accepted selector-only TOUR8 in synthetic programs, and consuming its following
opcode as an operand would break that contract. NAME/SPAWNSOUND are fixed at one
operand in native mode. TOUR consumes the raw selector plus one operand for exact
selectors 1,3,4,5,8,9,10,11,12,14,15,16,17,18; selector2 consumes only itself.
Native 6/7/13 and out-of-range selectors consume only themselves, but execution of
these unsupported commands is rejected before effects. A tagged selector is never
resolved to a command. Truncated native-host instructions reject at decode.

NAME is **not** a no-op: tag10 writes its low24 byte offset to native `+74`, even
when outside the pool (the handler does not dereference it). Other tags do nothing
except the fetched PC advance. Result `+48`, raw pool pointer `+34` and size `+90`
are preserved. Actual shipped NAME0 writes0 over the loader's initial `ffffffff`.

For SPAWNSOUND use `registry.CreateInstructionContext(address, clock, pc53, rng)`.
This factory binds the VM to that registry's exact authoritative memory accessors;
there is no independently assignable registry/image pair. Valid tag10 requires this
binding before effects. The registry validates bounded ASCII/NUL/path storage,
then the VM publishes successor PC before calling the existing loader with null
association/mode0. Original directory+pool[byte offset] is used, not `Strings` item
indices. Nested loader callbacks observe the advanced caller PC, registry insertion
and serial consumption; return (including real file-open failure0) publishes main
`+14` after the callback, without a stale context copy-back. Other operand tags are
native no-ops and require no registry. No sound backend success is fabricated.

Memory delegates, allocation and file-open callbacks are caller-trusted boundaries,
not a sandbox. ASCII/NUL/length checks do not enforce path containment. A future
filesystem-backed opener must enforce its asset-root policy before accepting paths;
this seam itself installs no automatic host-file opener. Callers must provide valid
mapped storage and passive memory accessors as required by the registry admission.

The existing `tourHost` constructor argument is reused, but native dispatch requires
`IRseNativeTourRuntimeHost`. Its side-effect-free `AdmitNativeTour` must reject
unprovided services before PC/binding effects. `ExecuteNativeTour` receives the live
`RseNativeInstructionContext` and existing `RseTourOperands`: raw selector/words,
lazy exact-tag40 variable access, signed-low16 other scalar reads, live Result+48.
Public context field/address access permits immediate constructor owner+9c stores.
The host must retain native evaluation/callback order and never copy a separate
context snapshot back over callback effects. Operand Result publication updates VM
flags immediately; final state is reloaded from the image. Legacy-only hosts throw
before effects rather than silently using their independent cc-byte image.

**No legal production live Simulation adapter is supplied.** The current
`FlyingRideRseTourAdapter` wraps `FlyingRideTourScriptContext(byte[])`, whose image
cannot view an offset into the tick's shared array. Its copied context/result
round-trip cannot safely handle native callbacks. Files has no Simulation/Godot
reference and this task does not edit those existing adapter/context files.
Native-host tests are labelled controlled contract/engine-boundary responses, not
constructor allocation, movement, or normal-level activation proof.

The original oracle now has893 scenarios/960 entry calls, with every retained864
complete scenario object unchanged, plus **three separate shipped connected
scenarios** (six actual tick entries,31 dispatched instructions). The connected
oracle reuses the approved SHA-bound registry corpus extractor and executes the
actual original loader/tick/dispatcher, not its bounded companion helper. Managed
comparison executes actual raw tick→actual VM on the same original main/EventMap
bytes. It compares every allocated byte, globals, ordered dispatch/file opens and
allocator-time head/count/counter. Main budget2/TURBO1 and the later main skip flag /
companion TURBO1 are explicit opportunity admissions, not discovered live scheduling.
Water/Arabian companion COPYs produce Resolve(main,0)=157 and selector10=31;
science's first ENDSLICE preserves real zero tables. Child serial1193047 follows
main1193046. This is registration/data binding, not audio allocation.

TOUR's additional original-instruction probes cover scalar decoding and PC at
injected command2/5 services and command1's part-resolver failure, with callback
pointer/result/owner/timer mutations. They do not claim successful constructor
allocation. The controlled contract test publishes owner17 explicitly and verifies
it is immediately visible, with no stale result/timer/asset/variable overwrite.

Fresh serial suites:1245 Files and623 Simulation tests pass;296 immutable extracted
legacy/native-host decode records match the retained baseline. Normal/-O oracle
outputs and embedded JSON agree. Report/logs/hashes and the seven-failure regression
that motivated preserving the legacy TOUR decode contract:
`/home/bazzite/Documents/repos/OpenTPI-rea-native-script-host-next/REPORT.md`.

# Native animation boundary (16 / 17 / 18)

TRIGANIM16 consumes **three** operand words after the opcode: animation ID,
section index, then a raw optional result destination. The original handler fetches
those words at `006a7dc4`, `006a7dff`, and `006a7e3a`; the third is retained in ESI
and used by `006a7eaa..006a7eb6` only when tagged `0x40`. There is no fourth operand.
A direct Unicorn replay of `[0x80000010,5,0,0x40000000,0x80000034]` against the
SHA-pinned `Game.exe` produced request arguments `(id=5, section=0, flags=0,
speed=0x3f800000, channel=0)` and variable0=`1100`, matching the focused managed
vector. This one-off TRIGANIM vector is separate from the retained embedded corpus,
whose 283 animation scenarios cover WAIT/LOOP. WAITANIM17 and LOOPANIM18 consume
exactly **two** operands: animation ID then section index. Native-only fixed arity
retains full-width bit31 words; legacy and nativeTourMode contracts are unchanged.
For all scalar selectors, exact tag40 reads low24 variable index; all other tags use
signed low16. The first and second scalar reads see word-PC `entry+2` and `entry+3`;
TRIGANIM's third word is retained raw. **WAITANIM still reads both scalars on every
pending poll.** Selectors are not booleans, channels, frame counts, or a busy-query
selector.

Require `context.AnimationHost : IRseNativeAnimationRuntimeHost` and explicit
startup PC53/nearest admission before PC, binding or service effects. Passive
`AdmitNativeAnimation` must reject missing engine services. No production adapter,
legacy animation fallback, successful no-op callback or default renderer exists.
The same live context accessors remain authoritative across callbacks.

The original jump table `006ab5f0` maps16→`006a7dbf`,17→`006a7eee`,18→`006a8045`,46→`006a8c00`.
`004022a7` tail-jumps to `004df610`; that callee indexes the last argument's
56-byte channel state, animation-ID descriptors, and section-index records. Its
six original cdecl arguments are preserved exactly:

```
model = DWORD[00a327a4 + uint32(context+c8)*4]
(animationId, sectionIndex, flags, float32SpeedBits, channel)
flags: TRIGANIM=0, WAITANIM=0, LOOPANIM=1; channel=0
speed = float(PC53(short(context+c0) * float32[0093ad04] + 0.5))
```

The factor is cached at dispatcher entry, before operands/callbacks. A nonzero
asset index calls the boundary even when its table entry resolves to null; resource
validity is the host's responsibility, not silently invented by Files. A zero
asset index skips the request and gives native return0. Before a request, only the
**low16** of context`+e4` is set to1000, preserving its adjacent high16. TRIGANIM
subtracts300 from request EAX with wrapping signed comparison/clamp to300, writes
`+48`, optionally writes the raw tag40 destination, calls the shared clock, then
converts the live `+48` through the native ftol helper and publishes wrapping deadline
`+a4` plus sentinel `+a8=ffff`. It does not rewind or yield. For WAITANIM/LOOPANIM,
native result`+48` and timer`+c4` are otherwise preserved; neither publishes a
manufactured result. The outer tick alone decrements/reset budgets and can separately
issue its existing `0040299b→004e0a70` speed boundary.

**WAITANIM17**: after operand reads, if `+a0==0`, request once, subtract300 from
returned EAX with uint32 wrapping, **zero-extend** that word to FILD QWORD, divide
by the cached factor under PC53, truncate signed64 with original ftol and retain
low EAX. Clamp this **unsigned** word to minimum300, store`+a0`, call shared clock,
then add the returned clock to the **reloaded**`+a0`. Rewind the live PC by3, write
budget`+98=0`, clear`+a4`, store`+a8=ffff`. First invocation always yields, even if
its deadline is already expired/wrapped. All signed-short control factors, including
-50's small nonzero factor, keep this conversion within signed64. This is not
WAIT44's signed-int32 conversion domain or its signed FILD input.

On pending entry, call only the clock; compare unsigned now against live`+a0`.
Busy rewinds3 and sets budget0. Equality/greater clears`+a0` and otherwise preserves
budget/PC/animation fields, allowing the next opcode in the same outer opportunity
when budget remains. A zero computed deadline is a sentinel and causes another
first request on the next invocation. No separate engine busy query or frame
advance is called. Thus “busy→idle” here means deadline-pending→deadline-complete,
not reconstructed rendering completion. WAIT4ANIM46 instead reads`+a4` and rewinds1;
it remains unsupported and is not aliased to17.

**LOOPANIM18**: compute key=`wrap32(animationId + (sectionIndex <<16))`, without
masking either full-width variable. If key equals`+a8`, preserve all animation fields
and make **no** request/clock call. Initial zero cache means LOOPANIM(0,0) skips.
On change, set low16`+e4=1000`, request loop flags1 when asset index is nonzero,
then clear`+a4` and store the retained key to`+a8`, even if callbacks changed it.
No deadline, result, budget change or frame advancement is invented.

The retained original-dispatch suite remains **893 scenarios /960 entries**,
with **283 WAIT/LOOP animation scenarios /304 entries**, three registry connection
scenarios and three animation connection scenarios. Its pinned `--verify-fixture`
replay remains separate from the new TRIGANIM handler vector. `RseNativeInstructionTests`
compares that opcode-16 vector's complete f4 context, variables and ordered
request/clock boundaries against an execution of the SHA-pinned original instructions.
`RseNativeAnimationIntegrationTests` also runs TRIGANIM through the actual VM →
test-only request host → request core → section core on a synthetic raw model. That
connected test is controlled integration, not an original combined VM/request golden
or shipped Arabian resource binding. Normal full verification: build 0 warnings/0
errors; Files 1,769 and Simulation 914 pass; no production host, actual renderer or
visible animation is claimed.

# Remaining first-loop boundary

No shipped script is claimed to complete a loop. All three immutable prefixes now
advance past word4 through actual loader→tick→VM, with declared animation request
return1000, clock values, asset index7/table pointer12345678 and opportunity budgets.
No code bytes are modified and no external variables are written to force progress.
Water/Arabian last execute LOOPANIM at **word9**, next word**12**: water TOUR1
requires the still-unprovided native TOUR host; Arabian ADDOBJ8 is unsupported.
Science executes LOOPANIM4→TEST7→BRANCH_Z9 back to7 because real var10 remains0.
Its last executed word is**9**, next word**7**, a supported TEST, **not** an unsupported
opcode. Reaching its next service (TOUR at22) needs the external var10 writer;
this acceptance deliberately does not fabricate it. This is the precise remaining
startup boundary, not permission to skip TEST/branch or claim science reaches TOUR.
REPAIREFFECT93, Arabian ADDOBJ8/KILLOBJ10, production native TOUR/animation adapters,
real engine resource timing, external variable writers, effect ownership/cleanup
and ordinary-level activation remain unresolved here.
Arithmetic result publication and bounded conditional control flow remove concrete first-loop blockers; they do not
make the full VM or normal-launch gameplay compatible. TRIGANIM16 still has only a controlled
single-instruction native handler and original-image parity vector; no production
`IRseNativeAnimationRuntimeHost`/`NativeAnimationRequestCore` adapter or native queue is
installed. Separately, a narrow **legacy Godot** bridge for Arabian Arcade request tuples
`(5,0,operand3=0)` / `(5,1,operand3=0)` now starts the corresponding compact MD2 clips
and has been exercised in a disposable clone via the direct API. That route does not
execute the native handler or supply its duration/timebase. WAIT4ANIM46 and rendered
sequence parity remain outside the native seam; the legacy dispatcher still maps it to
a generic busy query. Do not conflate the controlled legacy route with native parity or
ordinary-level activation.
