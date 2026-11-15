---
title: Shipped FlyingRide RSE to real Godot model acceptance
summary: Opt-in shipped RSE to real Godot models, legacy continuation, and separate bounded native-registry binding that exposes real sound-allocation failure without fabricated handles.
kind: reference
status: active
audience: both
last_verified: 2026-11-15
source_paths:
  - scripts/Runtime/VM/FlyingRideScriptModelAcceptance.cs
  - tools/flyingride-script-model-acceptance.gd
  - scripts/Runtime/VM/FlyingRideRseTourAdapter.cs
  - source/OpenTP.Files/Formats/VM/RseMachine.cs
  - source/OpenTP.Simulation/FlyingRides/FlyingRideTourScriptCore.cs
related:
  - flyingride-model-acceptance.md
  - rse-native-clock-random.md
  - subsystem-flyingride.md
---

# Executed scope

**Controlled acceptance, not ordinary-level activation or full native scheduling.**
The sections preceding “Native registry binding v1” describe the retained **legacy
baseline/continuation modes**, including their synthetic tails and SPAWNSOUND
fixture. The separate registry mode removes those two fixtures and reports fewer
completed models when the real sound dependency prevents construction; its PASS
means the bounded expected outcomes were checked, not that all themes flew.
Real Godot headless executes unchanged shipped science, water, and arabian
`TourRide.RSE` startup prefixes through `RseMachine(nativeServices: RseNativeClockRandomCore)`
and `FlyingRideRseTourAdapter`. In the original, unchanged single-flag mode each
machine stops immediately after its first actual shipped `TOUR 1,0`. The optional
second-flag continuation is bounded separately below. Its constructor creates a real Godot node from the
SAM-selected `SupplementalMeshes[0]`, parsed and spawned by the existing VFS,
`ModelFile`, and `LevelLoader.SpawnModel` path. No replacement TOUR-constructor
word fixture is used for this assertion.

Recovery inspected the interrupted `deleg_80efda18/task-0.log`, its RED/GREEN
artifacts, and the actual working tree at HEAD `70d0bc3`. Contrary to the earlier
absence report, the C# harness and GDScript runner had survived; only this document
was missing. The prior Variant/Vector3 ambiguity was already fixed by the explicit
`Godot.Vector3` alias. The recovered sources were exercised again, not rewritten.

Artifacts are outside the repository:
`/home/bazzite/Documents/repos/OpenTPI-rea-script-model-acceptance/`.

## Source-backed cases

| Theme / SAM ID | Case-sensitive archive / selected mesh | RSE bytes | Constructor word | Steps per machine | Parsed meshes / Godot surfaces / vertices |
|---|---|---:|---:|---:|---|
| science / 1170 | `levels/science/rides/tourride.wad` / `plane.md2` | 1139 | 22 | 10 | 7 / 16 / 508 |
| water / 2170 | `levels/water/rides/TourRide.wad` / `Bird.md2` | 1095 | 12 | 6 | 1 / 9 / 322 |
| arabian / 3170 | `levels/arabian/rides/tourride.wad` / `bird.md2` | 1327 | 37 | 11 | 2 / 8 / 194 |

**Water exists with capitalized `TourRide.wad`; a lowercase filesystem probe is
not evidence of absence.** The catalog is populated through the existing loader;
selection is from SAM metadata, not a same-WAD basename inference. For every case,
VFS RSE and selected MD2 bytes are compared with entries opened directly from the
original case-sensitive archive. The original files are never written.

SHA-256 values (RSE / selected mesh):

- science: `a0413f444d8e37c14db5e340618626c632dded517c0b7c5aaaad3f521fb60271` /
  `da208db6390d70a705f1977c180c279c16e5db632d7129eab1dc23a28ac120d7` (23192 mesh bytes).
- water: `5de4b7faf6252cca07c1a8f320b76b46021844d7c5fa9461c336bc98bda66573` /
  `8f6901f0107e8f4e78107cf0e9d43ab078c493fdc329f0deb1cc919dffaf3869` (14664 mesh bytes).
- arabian: `dd3e9c1a709ce397c87e809ec4eacde94072c371a95679e4201ae56d259339c7` /
  `a5f21b318bee214e0e61b0037ce1f095f32cd2ee89804b746ed8255871eb2343` (11192 mesh bytes).

## Assertions and observed totals

The fresh real-Godot run passed **452 assertions**, three themes, two independent
machines per theme, and **six shipped constructors**. Each theme has a fresh map
registry and a fresh explicitly seeded `FlyingRideMapRandomState(0x12345678)`.
The native VM service and TOUR environment hold the **same RNG state object**.

Each machine first executes a clearly separate auxiliary native-service probe
containing RAND, GETTIME, SETTIMER, GETTIMER, and END. The shipped prefixes contain
**zero executed RAND instructions**: no auxiliary draw is attributed to them.
Per theme there are two auxiliary RAND draws and ten real constructor draws
(five per constructor), twelve shared draws total, final unsigned state
`389745938`. Each theme observes six absolute-clock callbacks with the explicit
constant fixture `123456`. Across the run there are six auxiliary probe programs,
six auxiliary RAND draws, and thirty constructor draws.

Two models and two distinct resource-tail fixture handles are acquired per theme.
Model handles are `2097153/2097154`; tail handles are `1048577/1048578`, in disjoint
namespaces. Real root/mesh-child instance IDs differ between clones. Geometry is
shared and immutable; independent animation buffers are not claimed.

There is **no shipped TOUR2 instruction** in these three parsed scripts. Cleanup
therefore uses a separately labelled synthetic teardown VM containing TOUR2 and
END, never a fabricated shipped continuation. All six real Godot roots and their
mesh children are invalid after `Free()`, each model and each tail handle is
released exactly once, and all six image-free callbacks observe their registry
entry still present before the actual core clears it. Destroying the first owner
preserves the second. Final tables are empty. Template IDs, transform, processing,
visibility, materials, mesh RID, vertex/index arrays, and source hashes remain
unchanged. Independently parsed traces have 56 science, 44 water, and 64 arabian
lines, with matching unique create/free sets.

## Explicit fixtures and first missing boundaries

- Numeric services explicitly admit `MaskedExceptionsPrecision53` (masked,
  nearest PC53 domain, CW `027f`), not the earlier PC64 default. This is an
  algorithm-domain admission, **not a host-FPU control-word measurement**.
- Per-instruction stepping admits VM WAIT's 300 ms input, idle animation responses,
  exact loop-animation calls, and science variable10 = 1. It is not the native
  full fixed-step scheduler or original animation timing.
- Already at shipped word2, SPAWNSOUND has no native sound implementation; the
  exact startup call is labelled a declared no-effect fixture. Arabian ADDOBJ
  startup calls are likewise explicitly admitted no-effect fixtures. Execution
  through them is controlled startup acceptance, **not their native parity**.
- Context serials `0x123456/0x123457`, owner slot73, asset9001, marker42,
  position `(10.9,20.5,-30.9)`, angle90, zero allocator image, and map bounds
  are fixture inputs, not reconstructed live ownership or level data.
- Owner73 explicitly selects the verified retained template. Resource creation
  and tail release are distinct bookkeeping fixtures, not the native resource
  engine. Initial raw model configure `(0,0,0)` is unmapped. Category0x80 part
  enumeration returns the declared empty fixture only for ordinal1; this does
  not prove the actual model lacks parts.
- In single-flag baseline mode the unexecuted continuation is `TOUR 12,1` at
  words25 / 15 / 40 (science / water / arabian); that mode tests no continuation,
  flight tick, movement, terrain, part attachment or resource controller. The
  separate continuation below advances to the first explicit domain boundary.
  Neither mode enables normal levels.
  Unadmitted prefix operations and unprovided engine services throw explicitly;
  the controlled stop is not permission to silently default those services.

Underlying reconstructed addresses include TOUR dispatch `006a9464`, constructor
`006b1f40`, allocation `006b2080`, cleanup `006b5000`, destruction `006b57b0`,
RAND `006a8c47..006a8c9c`, SETTIMER `006ab2c8..006ab2e6`, GETTIMER
`006ab2f7..006ab338`, GETTIME `006a75d5..006a7612`, and map RNG `006493e0`.
This run reuses their retained ports/evidence; it is not a fresh executable oracle.

## Reproduction and verification

**Prerequisite: the existing external scaffold and writable output directory must
already exist at `/home/bazzite/Documents/repos/OpenTPI-rea-script-model-acceptance/`.
The seven-file increment does not create `ScriptModelAcceptance.csproj` or that
project's Godot configuration. A fresh checkout alone cannot reproduce this
isolated run without recreating the external scaffold.** The harness writes its
report and event logs into that directory; creating an empty directory alone is
not sufficient. These are explicit local test-scaffold dependencies, not production
level activation or dependencies on the untracked resource/terrain ports.

The isolated project has symlinked `scripts/`, `tools/`, and `shaders/`, project-relative
C# compile items, parser/simulation references, and no main scene. Existing dirty
production project files are not edited. Use the actual Mono binary, not the stale
wrapper:

```bash
cd /home/bazzite/Documents/repos/OpenTPI-rea-script-model-acceptance
dotnet build ScriptModelAcceptance.csproj -t:Rebuild -m:1 -p:ProduceReferenceAssembly=false
/home/bazzite/Documents/Godot/Godot_v4.7.2-stable_mono_linux.x86_64 --headless --path . --script res://tools/flyingride-script-model-acceptance.gd -- --flyingride-script-model-acceptance
```

- Prior real RED: `red-build.log`, `red-headless.log` records the intentionally
  disconnected adapter failing with `SCRIPT_MODEL_ACCEPTANCE_RED`; prior GREEN
  survives in `green-headless.log`. This is acceptance-scaffold RED/GREEN,
  not a claim that every existing production method was newly developed by TDD.
- Fresh `recovery-build.log`: normal build hit existing stale reference-assembly
  CS0006. Bounded second attempt, `recovery-build-2.log`, used the command above:
  success, zero errors, three pre-existing nullable warnings.
- Fresh `recovery-headless.log`: Godot 4.7.2 Mono, exit0,
  `SCRIPT_MODEL_ACCEPTANCE_PASS`; `script-model-report.json` and three event logs
  contain actual observations. Missing named textures use existing loader fallbacks;
  texture/visual fidelity is not claimed.
- Fresh `recovery-no-opt-in.log`: no explicit user flag refuses with exit2.
- Fresh full suites: `recovery-files-tests.log` **271/271** and
  `recovery-simulation-tests.log` **623/623**; TRX records under `test-results/`.
  Tests used `-p:ProduceReferenceAssembly=false -p:CopyLocalLockFileAssemblies=true`
  to avoid prior generated-output/reference and xunit dependency issues.
- Global `tools/validate_docs.py` reports six unrelated existing invalid documents
  (see `recovery-docs-validation.log`); no unrelated documentation was edited.
- Every file in the prior child's 107-entry dirty-file SHA baseline still matches.
  No existing source, original RSE/data, index, or commit was changed by recovery;
  the live FileTools process PID123607 was not interrupted.

## Bounded shipped continuation at HEAD `6ebf08b`

Add **both** flags to the same external-project headless command:

```bash
/home/bazzite/Documents/Godot/Godot_v4.7.2-stable_mono_linux.x86_64 --headless --path . --script res://tools/flyingride-script-model-acceptance.gd -- --flyingride-script-model-acceptance --flyingride-script-model-continuation
```

The old single flag still stops immediately after construction and passes its
original **452 checks**. The optional continuation passes **554 checks: the same
452 baseline checks plus 102 continuation checks**. It retains the same three
shipped RSE/selected-mesh hashes above, six actual constructors, six actual model
root/mesh destructions, six separate synthetic TOUR2 teardown calls, twelve
shared RNG draws per theme, and empty final registries. No extra RNG draw or
engine fixture is admitted by the continuation.

The parser's actual SHA-bound instructions, not a replacement program, supply
this identical sequence in all three themes:

| Instruction and complete raw words | science word | water word | arabian word |
|---|---:|---:|---:|
| `TOUR 12,1`: `80000035 0000000c 00000001` | 25 | 15 | 40 |
| `TOUR 9,1`: `80000035 00000009 00000001` | 28 | 18 | 43 |
| `TOUR 14,0`: `80000035 0000000e 00000000` | 31 | 21 | 46 |
| `ENDSLICE`: `80000006` | 34 | 24 | 49 |
| Next, **not executed**, `TEST var6`: `80000026 40000006` | 35 | 25 | 50 |

Each of the two original machines executes four more instructions (three TOUR
commands and a real yield). Full-image checks prove that only island `+44=1`
and `+38=0` change; mode1 was already established by construction, so TOUR9,1
returns without engine calls. The other owner's full image is preserved. The
VM remains parked at the next shipped TEST, with `SliceBlocked=true`. No var6
fixture, test-result spoof, or arithmetic/native command implementation is added.
`STATIC-SOURCE-NOT-EXECUTION` trace rows show the next 25 parsed instructions for
auditing only; they are not executed-step claims. The old `Steps` report field
remains constructor-prefix steps; additional execution is under `Continuation`.

### Exact first missing movement service

At that real yield the harness makes **one explicitly controlled domain
opportunity per theme** through existing `FlyingRideDomainCore.TickAll`. This
is not a native fixed-step schedule or a completed tick. The first owner in
native registry order reaches state1's unconditional selector lookup:

```text
MISSING-NATIVE-BINDING:ResolveResource:type=1193046:selector=10:00409db3->006b0cd0
```

Here `1193046` is the existing context serial fixture `0x123456`, copied to island
`+54`; it is not SAM ID1170/2170/3170. The missing binding is the live native
selector registry behind `006b0cd0(serial,10)` and its relationship to the
constructor's synthetic tail handle. **No default/zero selector or synthetic
success is returned.** This service is required even if a handle were zero.
The existing foreign untracked ResourceCore/TerrainSource work is neither
modified nor wired into this host. It would not, by its presence alone, prove
that the accepted fake tail and serial belong to a live native resource registry.

The exact `NotSupportedException` is asserted; an unexpected exception fails the
run. Full images verify the real pre-service stores (six current components
copied to previous, component5 halved) without pretending that throwing rolls
back the core. OwnerB is not visited, neither VM resumes, RNG/handles stay put,
completion stays1, state stays1, and actual Godot fingerprints stay unchanged.
Successful explicit teardown still executes after this expected refusal.

Evidence reused rather than broad native rediscovery:

- `flyingride-rea-script-bridge.md`: raw selector dispatch `006a9464`, command12
  `006a96e0..006a9707 -> 006b6430`, mode `006b5ff0`, active `006b5f30`.
- Complete retained REA movement parent
  `OpenTPI-rea-movement-worker/retained-movement.json`,
  `ev_b9859fc63d94c73c3f8a4535abd5f1fef67346967ddb749c5411a9a227402395`;
  its `movement.c` lines29..43 show previous-component copies, the state1
  halve, then `thunk_FUN_006b0cd0(piVar2[0x15],10)`. The existing 132 original-
  instruction cases and managed movement core remain the underlying evidence,
  not a fresh Windows observation or new native oracle in this increment.

**No flight or rendered model movement is claimed.** A native-domain→Godot
axis/scale mapping is not established by these retained artifacts. The already
unmapped initial configure remains unmapped; no guessed transform is assigned.
Numeric, terrain, model animation/parts, downstream AdjustResource/MoveResource,
normal launch activation and complete scheduler consumers remain outside this
acceptance. Startup SPAWNSOUND/arabian ADDOBJ remain the labelled no-effect
fixtures documented above, not native parity.

### Fail-closed managed completion gate

The runner no longer treats the continuation flag as evidence of completion.
`IsContinuationCompleted()` exposes an in-process managed result, reset to false
at the very start of every `RunAcceptance()` call (including refused calls).
It becomes true only after all three themes return, their explicit teardown and
cleanup finish, exactly 452 baseline plus 102 continuation assertions succeed,
and report publication succeeds. Single-flag runs leave the result false.
Before **either** PASS marker, a continuation request requires the method to
exist and return a Boolean true. A missing method (old baseline DLL) or false
result produces an explicit diagnostic and exit1, with neither PASS marker.
No report existence, timestamp or content participates in this decision.

The focused regression is retained externally as
`completion-gate-regression.py`; run it with `python3` from the external acceptance
directory. Its negative project `completion-gate-old-baseline/` contains a copy
of the runtime scaffold and the actual constructor-only C# harness from
`git show 6ebf08b:scripts/Runtime/VM/FlyingRideScriptModelAcceptance.cs`, not a
mock or a repository revert. Old-source SHA-256:
`43806c725cd88b5f9dce46d6aa530eee55f9eca36154db4c989af325db110032`.
It uses the same real Godot 4.7.2 Mono binary above.

Fresh blocking-regression proof, also in that external directory:

- `completion-gate-red-falsepass.log`: the compiled old harness with the unfixed
  runner executes 452 assertions, exits0 and falsely prints both PASS markers;
  the regression expectation fails. This reproduces the actual blocking bug.
- `completion-gate-old-dll-new-runner.log` and
  `completion-gate-old-dll-final.log`: that compiled old harness with the fixed
  runner still executes 452 assertions but exits1, explicitly reports the missing
  completion method, and prints neither PASS marker. No GDScript crash occurs.
- `completion-gate-false-result.log`: a separately compiled external old-harness
  variant with a present method returning false also exits1 without PASS markers.
  The external old source and DLL are restored to the original baseline afterward.
- `completion-gate-fixed-build.log`: current harness rebuild succeeds.
  `completion-gate-fixed-continuation.log` exits0 with both markers and 554 checks;
  `completion-gate-fixed-baseline.log` exits0 with only the baseline marker and
  452 checks. `completion-gate-old-dll-baseline.log` also preserves old-DLL
  single-flag compatibility (452 checks, exit0).
- `completion-gate-fixed-no-base.log` and `completion-gate-fixed-no-flags.log`
  both refuse with exit2 and no PASS markers.
- `completion-gate-runs.json` retains exit codes, stdout-derived assertion counts,
  marker checks, and SHA-256 hashes of the proof logs and compiled DLLs. Reports
  are not used as success evidence: the regression parses each process's stdout.
  `completion-gate-final-verification.json` separately binds the final owned-file
  hashes and preservation check after this documentation update.

### Fresh verification artifacts

All paths below are inside the existing external acceptance directory:

- Real RED/GREEN vertical slices: `continuation-red-headless.log` rejects the
  old constructor-only admission at TOUR12; `continuation-green12-headless.log`
  passes that slice. `continuation-red-yield-headless.log` fails the actual
  yield/active assertion; `continuation-green-yield-headless.log` passes it.
  `continuation-red-domain-headless.log` fails because the domain lookup was not
  reached; the final implementation actually reaches and refuses that lookup.
- `continuation-final-build.log`: real Mono scaffold rebuild, zero errors,
  three existing nullable warnings. `continuation-final-headless.log`: exit0,
  `SCRIPT_MODEL_ACCEPTANCE_PASS` and `SCRIPT_MODEL_CONTINUATION_PASS`, 554 checks.
- `continuation-script-model-report.json` and
  `continuation-{science,water,arabian}-events.log`: separate from baseline
  artifacts, with source/mesh hashes, observed image hashes and lifecycle IDs.
- `continuation-regression-baseline.log`: old single flag, exit0, 452 checks.
  `continuation-no-base-opt-in.log`: continuation flag alone refuses with exit2.
- `continuation-files-tests.log`: **271/271**;
  `continuation-simulation-tests.log`: **623/623**, both zero skipped/failed;
  fresh corresponding TRX files are in `test-results/`.
- `continuation-verification.json`: independent parsed lifecycle-ID equality,
  eight continuation steps and one missing binding per theme, matching original
  source/mesh hashes, and SHA-256 hashes of the final report/headless/event logs.
  Event-line counts are 90 science, 78 water, 98 arabian; static-source rows are
  counted separately from executed steps.
- `continuation-preservation-check.json`: all 111 initially hashed dirty files
  still match, including the foreign ResourceCore/TerrainSource files; HEAD is
  unchanged and the index is empty. Initially untracked directories are listed
  separately, not falsely claimed to have a recursive pre-task hash baseline.
- `continuation-docs-validation.log`: the same six unrelated existing document
  failures; none names this page. `git diff --check` passes.

Only the three owned acceptance files change; no new production services or
ordinary-level activation are introduced. The next concrete prerequisite is
binding the owner/serial resource selector and real resource lifecycle, before
claiming even one completed movement tick. Proving the model transform mapping
is a separate obligation before any scalar-domain progress can be called flight.

## Native registry binding v1 (HEAD `620339d` integration)

Use the new flag **instead of** the legacy continuation flag:

```sh
cd /home/bazzite/Documents/repos/OpenTPI-rea-script-model-acceptance
dotnet build ScriptModelAcceptance.csproj -t:Rebuild -m:1 -p:ProduceReferenceAssembly=false
/home/bazzite/Documents/Godot/Godot_v4.7.2-stable_mono_linux.x86_64 --headless --path . --script res://tools/flyingride-script-model-acceptance.gd -- --flyingride-script-model-acceptance --flyingride-script-model-registry-binding
```

The same external scaffold/data/output prerequisites above apply. Combining both
optional modes fails explicitly; the new flag alone still refuses without the
base opt-in. Nothing is registered in normal level startup.

### Actual data path and declared opportunity

`RegistryImage` supplies bounded, caller-owned **passive** mapped storage to the
committed `RseNativeContextRegistry`. Gate1, counter`0x123456`, count0 and head0
are explicit admissions. Each allocation is poisoned before native loader
initialization, individually mapped, smaller than64 KiB, and drawn from a
128-KiB arena. Unmapped accesses and exhausted allocation throw; there is no
sparse-memory read-as-zero fallback.

The open callback returns only the selected WAD's original `TourRide.RSE` and
`EventMap.rse` bytes, with the exact expected directory prefix. It never opens a
host path. Absolute/drive/UNC paths, slash paths, empty/dot/dot-dot components,
foreign directories and nonallowlisted entries are rejected before matching.
Six in-process path negatives execute for each theme. The lower-level registry's
ASCII/path-length validation is not treated as a sandbox.

For each theme the actual sequence is main1193046 → spawned child1193047 →
main1193048 → spawned child1193049. Each main is returned by `Load`; its serial is
passed into the separate TOUR context`+8`, and the actual constructor stores the
same value in owner`+54` (including when construction stops partway through).
At the unchanged VM's original word2, the controlled adapter calls the proven
`SpawnSound` handler with native PC2. Raw operand`10000012` resolves pool byte18,
not parsed string index18. The nested loader selects the actual companion and
publishes its serial in main`+14`; no registry nodes or sound tables are invented.
The shared VM itself is not extended into a native scheduler by this adapter.

**Opportunity admission v1:** immediately after each actual SPAWNSOUND and before
TOUR, explicitly run `InitializeCompanionFirstSlice`. Lookups0/10 are checked
while the loader-zero table is still untouched, then checked again after the
real original COPY/ENDSLICE slice. Science executes one ENDSLICE and retains
0/0; water/arabian execute eleven COPYs plus ENDSLICE and yield157/31. This is
not an observation of original-session child scheduling or placement. Delaying
initialization to obtain convenient zero sound IDs for water/arabian is not done.

All six original main/companion SHA checks use the hashes retained in
`rse-native-context-registry.md`; the selected MD2 hashes remain the three listed
above. No foreign untracked ResourceCore or TerrainSource is referenced or reused.
No claim maps sound-ID157 to an audio sample or to a backend handle; selector31
is a parameter/channel input, not an allocated handle.

### Observed bounded outcomes, not six-model native sound success

| Theme | Main constructor attempts/completed | Companion instructions total | Controls executed | Domain calls/completed | Real vehicle models created/freed | First missing binding |
|---|---:|---:|---:|---:|---:|---|
| science | 2/2 | 2 | 8 | 1/1 | 2/2 | None on this stationary state1 opportunity |
| water | 2/0 | 24 | 0 | 0/0 | 0/0 | `CreateResource(serial, sound157)` at `00657950` |
| arabian | 2/0 | 24 | 0 | 0/0 | 0/0 | same, before any model allocation |

The zero-sound guard described in the retained live-resource binding report is
admitted narrowly: a **real registry result0** skips sound construction and
allocates no handle. It is not a default for a missing service. Science therefore
creates two real vehicle models with slot`+e0=0`, executes the unchanged shipped
TOUR12/9/14 and ENDSLICE, and attempts `FlyingRideDomainCore.TickAll` once. That
call reaches both actual `Resolve(mainSerial,10)` lookups; zero handles skip
Adjust/Move, existing proven numerical services suffice, and the controlled
state1 core tick returns. Completion/state remain1, RNG and Godot model
fingerprints are unchanged. No takeoff, rendering-axis/scale mapping, model
transform assignment, or complete original engine tick is claimed. Separate
synthetic TOUR2 VMs free those two models and owner images; there are no fake
tails to release. Native RSE registry destruction remains unimplemented; its
caller-owned passive image is discarded, not counted as native teardown.

For each water/arabian main, the exact ordered terminal calls are:

```text
registry-resolve:serial=1193046:selector=0:value=157
resource-create-request:serial=1193046:sound=157:position=<actual constructor argument>
MISSING-NATIVE-BINDING:CreateResource:serial=1193046:sound=157:00657950
```

The second attempt uses main1193048, not child1193047. Sound allocation throws
before the fifth constructor RNG draw, model creation, returned TOUR owner,
control continuation or any domain opportunity. Each theme retains two partial
owner images with the genuine constructor stores; no invented rollback or
successful cleanup is reported. They are abandoned with the managed test case.
Skipping this earlier boundary to report a later Adjust call would be false.
`AdjustResource` is also explicitly throwing and remains unreachable here.
**All-three-theme control→domain execution and six vehicle lifecycle pairs in
the new mode are blocked by real sound allocation.** The old modes separately
retain and freshly verify their original six-model lifecycle fixture coverage.

### Fresh real executions and completion negatives

Artifacts for this increment are under
`/home/bazzite/Documents/repos/OpenTPI-rea-registry-model-binding-next/`;
managed reports/events retain their existing external output root and use
`registry-` filenames. External `verify.py` and `regressions.py` are reproducible
local test drivers, not repository/runtime dependencies.

- Real RED (`red-headless.log`): the previous DLL ignored the new flag, ran452
  legacy checks, exited0 and printed only the old PASS. The new acceptance
  expectation rejected that result; no registry completion was assumed.
- Real GREEN (`registry.log`): **294 actual checks**, version1, all three bounded
  outcomes above; `RunRegistryBinding` requires exactly294 before publishing its
  in-process result. Counts are not padded with the452 legacy checks or skipped
  water/arabian continuation/teardown assertions.
- `baseline.log`: **452**, exit0, six vehicle create/free pairs and empty owner
  tables. `continuation.log`: **554**, exit0, six vehicle create/free pairs,
  legacy domain refusal. Each report is parsed from its own process stdout.
- `no-flags.log`, `registry-only.log`, `continuation-only.log`: exit2, no PASS.
  `incompatible-modes.log`: exit1, no PASS.
- `stale-old-dll.log` and `stale-restored-dll.log`: actual historical452-check
  C# baseline DLL, exit1, explicit missing registry-completion method, no PASS.
  `false-result.log`: compiled external historical-source variant with a
  present `IsRegistryBindingCompleted()=>false`, exit1, no PASS. The original
  external source is restored and rebuilt in `finally`. No repository source is
  reverted. The new result resets on every managed entry and becomes true only
  after all expected outcomes, available teardown, final checks and publication.
- `regressions.json`: stdout-derived exits/counts, DLL/source/log SHA-256 values;
  the driver also compares actual vehicle root/mesh IDs to their free events and
  verifies exact ordered terminal resource calls for both main serials. Report
  existence or freshness never authorizes a PASS.
- `files-tests.log`: **1156/1156**, `simulation-tests.log`: **623/623**, zero failed
  or skipped. These are complete current-working-tree suites, not new test counts
  or approval of foreign untracked ports. Serial builds succeed with the same
  three existing nullable warnings in the external Godot scaffold.

The next real dependency is the positioned sound creation path behind00657950
for sound-ID157, including its original bank/device/handle ownership. This slice
provides no implementation of it. Only after that and its lifecycle/adjustment
are proven can water/arabian honestly reach their control and domain opportunity.
A model transform mapping and original live scheduling remain separate unknowns.
