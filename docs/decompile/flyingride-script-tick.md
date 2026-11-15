---
title: FlyingRide linked-list script tick
summary: Bounded raw-image port of 006a6cf0 with SHA-bound native differential fixtures and a controlled fixed-step TOUR lifecycle acceptance.
kind: reference
status: active
audience: both
last_verified: 2026-11-14
source_paths:
  - source/OpenTP.Simulation/FlyingRides/FlyingRideScriptTickCore.cs
  - source/OpenTP.Simulation.Tests/FlyingRideScriptTickCoreTests.cs
  - tools/flyingride_script_tick_x86_oracle.py
  - source/OpenTP.Simulation/Timing/GameLoopFixedStepCore.cs
related:
  - subsystem-flyingride.md
  - subsystem-rse.md
  - flyingride-model-acceptance.md
---

# Scope and activation

`FlyingRideScriptTickCore.Tick` reconstructs the admitted branches of
`Game.exe:006a6cf0..006a70fe`. This is an **explicit raw-memory-image core with
ordered external callback boundaries**, not an automatic Godot adapter or a
complete instruction interpreter. It does not load files, allocate native
contexts, install a timer, or supply missing engine callbacks. Normal levels
are unchanged by these files.

The memory image is indexed by native virtual address and is supplied by the
caller. Null/out-of-image reads fail explicitly. Pointer identity, little-endian
field widths, signed comparisons, wrapping arithmetic and callback-visible
mutations remain visible; this is not a normalized object model. Callers must
supply valid, terminating lists and ensure an instruction callback eventually
exhausts its budget, yields, or terminates. No invented instruction limit changes
the original loop.

## Evidence and recovery

Original PE SHA-256:
`6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7`.

The recovery reused the complete retained REA parents rather than opening a
fresh whole-binary investigation:

- `ev_2fc0ab28bed8bb6a400db2f86c6d8743d1b280ab02d364c3f5033be1a767019b`:
  tick assembly, pseudocode and native value-flow dossier.
- `ev_48a82be4b327d06c5a5ccd2c28d4fd21784fa8ee7fe6794c209dd25267f0449f`:
  `006b5ee0`, including signed index guards and owner+50 division.
- Both complete JSON records are retained externally in
  `/home/bazzite/Documents/repos/OpenTPI-rea-script-tick-port/`.
- `/home/bazzite/Documents/repos/OpenTPI-rea-scheduler-next/REPORT.md`, section 2,
  and `new-0x6a6cf0.txt` preserve the connected caller/gate analysis. Section 1
  identifies scheduler parent
  `ev_421b250fe8f9c38cd66c80940db46ca2fd1fa4aa670228ba36477166343328e5`.
- Original PE instructions at `006b5e60..006b5eb7` corroborate the speed setter;
  both setter bodies execute in the differential oracle.

The interrupted work already contained the core, tests and oracle. The embedded
managed payload lagged the oracle by 15 cases: initial replay failed under both
normal Python and `-O`. Recovery regenerated the payload **from the actual
original instructions**, not from the managed port. All original 70 rows were
unchanged; the final payload has 85 native executions.

Retained TDD evidence includes `red-disabled.log` (missing core),
`red-oracle.log` (69 real assertion failures / 2 passes against the incomplete
core), `green-oracle.log` (71 passes), `red-pc53.log`, and
`connected-first.log`. Recovery preserved that evidence and reran the final
implementation; it did not manufacture a new RED by breaking recovered code.

## Ordered state transitions

1. `00b8c5b8==0`: return `00b8c5cc` without incrementing the counter. Otherwise
   retain head `00b8c5c8`, increment `00b8c5bc` with uint32 wrapping, and follow
   context.next in linked-list order (not TOUR owner-table order).
2. `context+ec!=0` skips normal processing, but **not** negative-PC cleanup.
3. Script and following controls require byte `+b8!=0` (TURBO) or
   `((context+08 XOR counter)&7)==0`. TURBO does not override the effect stagger.
4. With nonzero bytecode `+18`, clear `00b8c5b4`, copy `+94` to `+98`, and call
   instruction boundary `006a73a0(context)` while signed `+98>0` and `+3c>=0`.
   Reload `00b8c5b4` after every instruction and decrement the **current** `+98`
   only when it is zero. Reload remaining budget and PC; do not retest bytecode,
   TURBO or `+ec` inside this loop.
5. A nonzero asset `+c8` calls `004e0a70` with resource table
   `00a327a4[asset]` and the original FILD/FMUL/FADD/FIMUL/FMUL/FSTP float result.
   This branch requires explicit `admitStartupPc53: true`: startup PC53,
   round-to-nearest numerical conditions, with the original constant words in
   the admitted image. Intermediate arithmetic is double, not single precision
   or fused multiply-add. This admission is not a runtime CW observation.
6. If owner index `+9c` was nonzero, signed variable count `+8c>3` calls
   `006b5e60(owner, wrap32(variables[3]*1000))`. Then reload index `+9c` and
   signed short `+c0` for `006b5ee0`, even if the speed callback cleared the
   index. Valid signed indices 1..99 require a nonnull `00b8ec24[index]`.
   The first setter writes owner+10 = signed speed/64, then clamps each of
   20 slot cells at owner+e0+i*e4 down to that value. The second writes
   **owner+50 = signed input/10**, truncating toward zero; it is not a visitor
   association routine.
7. Follow with optional `0047c690(service+e0, signedShort(+c0))`, then optional
   `00694370(entity+30, signedShort(+c0))` after ushort slot+ac and
   `00aa18b0[slot*5]` / entity+30 nonnull gates. Each later field is reloaded
   after preceding callbacks.
8. With nonzero linked-context ID `+0c`, search the current enabled context list
   for context+08 equality and copy only the short +c0. Missing references fail
   closed: native `006a6eaa` would write through null, not skip the operation.
9. Walk effects at `+b0` **outside** the TURBO/script stagger gate. Negative
   effect+10 skips the node. Native unknown types are genuine no-ops; admitted
   types 3..10 call `00652c40(handle,x,y,z)` only on XOR&7 stagger. Resolve the
   asset/model/part chain, use its float triple (or native zero/default triple
   for a null part), and truncate finite signed-int32 coordinates toward zero.
   Active types **1/2 throw NotSupportedException**, never silently disappear:
   `00659270`, `006a7230`, `00659110` and their numerical/stack-output contracts
   have not been implemented here. Out-of-domain float conversions also throw.
   Reload effect.next after callbacks (`006a70ba`).
10. Signed PC+3c<0 retains context.next **before** calling
    `006af510(context+08,0)`; continue using that retained pointer even if the
    destroy callback mutates the old context. Otherwise reload next normally.
    Finally reload and return `00b8c5cc`.

For `006b5e60` and `006b5ee0`, the callback is an ordered **entry notification /
mutation boundary** before the core performs the proven setter body. It must
not implement that body a second time. For all other reached addresses it is
the actual external service/instruction/cleanup boundary. Callback arguments
are native uint32 bit patterns, including sign-extended short values. Missing
services must throw; production no-op adapters are not admitted.

## Original-instruction differential verification

`tools/flyingride_script_tick_x86_oracle.py` pins Unicorn 2.1.4 and
pefile 2024.8.26, checks the original PE SHA and float constant words, maps the
original PE, and executes the actual tick, both setter bodies and original CRT
`__ftol` instructions. Unadmitted instruction addresses and instruction-limit
exhaustion throw. Callees other than the two setters are explicit fixtures,
with ordered calls and callback mutations recorded; the instruction fixture
increments PC and can overwrite fields at declared call ordinals. It is not a
second handwritten scheduler golden or a Windows game run.

Each managed case compares EAX return, the complete ordered callback list and
every byte of the five admitted 64-KiB data images based at `00200000`,
`00930000`, `00a30000`, `00aa0000`, `00b80000`. These include contexts, owner and
slot images, model/part data, registry and globals, plus untouched sentinel
bytes. Stack scratch, executable bytes and CPU registers other than returned
EAX are outside this state-comparison contract.

Final corpus: **85 native executions / 162 ordered calls**:

| Boundary | Calls | Body executed by oracle |
|---|---:|---|
| `006a73a0` instruction | 100 | Fixture only |
| `004e0a70` asset control | 18 | Fixture only |
| `006b5e60` owner speed | 13 | Original instructions |
| `006b5ee0` owner control | 15 | Original instructions |
| `0047c690` service | 1 | Fixture only |
| `00694370` entity controller | 1 | Fixture only |
| `00652c40` effect position | 9 | Fixture only |
| `006af510` context cleanup | 5 | Fixture only |

The corpus covers enable/empty/counter wrap, all eight stagger residues,
TURBO/effect distinction, signed budgets, no-bytecode behavior, PC termination,
global decrement suppression, list mutations, retained-next destruction,
signed/overflow control values and setter guards, callback field reloads,
linked short copying, all effect types 3..10, negative/unknown effect skips,
null part and PC53 short-factor extremes.

Reproduction from the repository root:

```sh
uv run --with unicorn==2.1.4 --with pefile==2024.8.26 python tools/flyingride_script_tick_x86_oracle.py --check
uv run --with unicorn==2.1.4 --with pefile==2024.8.26 python -O tools/flyingride_script_tick_x86_oracle.py --check
dotnet test source/OpenTP.Simulation.Tests/OpenTP.Simulation.Tests.csproj --filter FullyQualifiedName~FlyingRideScriptTickCoreTests --nologo
dotnet test source/OpenTP.Simulation.Tests/OpenTP.Simulation.Tests.csproj --nologo
```

Both oracle modes reexecute and compare against the embedded payload, using
active exception paths rather than Python assert. Final focused run:
**90 passed** (85 differential rows, disabled-return test, PC53 admission test,
2 fail-closed effect rows, connected lifecycle test). Full Simulation suite:
**623 passed**, zero failed/skipped. Repository-wide documentation validation
has unrelated pre-existing failures; this page is independently validated.

## Connected scheduler acceptance and remaining boundaries

`FixedStepRunsTourCreationBeforeSameTickMovementAndLaterObservesLandingCompletion`
uses the existing **31-ms `GameLoopFixedStepCore`**, whose RSE call precedes
movement on guarded even ticks. Its instruction boundary calls the real
`FlyingRideTourScriptCore` for commands `1,3,11,8,10,11,4,2`, with context bytes
copied at that boundary, and movement calls `FlyingRideDomainCore.TickAll`.
The test verifies real lifecycle owner/slot population, constructor-before-
same-tick-movement ordering, takeoff/landing progress, completion observed only
by a later script opportunity, payload 123 pushed/popped, completion consumed,
model creation/release, owner destruction and negative-PC context cleanup.
There is **no Files project dependency** and no second timer.

This is controlled managed acceptance, not native validation of the entire
lifecycle or RSE dispatcher. Commands are a declared host sequence, with an
explicit yielding instruction fixture. Engine model/resource/terrain/math/RNG
responses and unrelated fixed-step consumers are declared test fixtures.
Native instruction decoding, WAIT/yield/VM-wide state, actual allocation/free,
complete effect types 1/2, real engine handles, live resource/visitor ownership,
all ordered map RNG consumers, absolute-clock/pause/scale restoration and
Godot activation remain outside this port. The core may be connected only
through a host that admits those dependencies; no new production activation
is claimed.
