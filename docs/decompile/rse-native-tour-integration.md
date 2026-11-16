---
title: Bounded live native RSE TOUR adapter
summary: Live context delegation into the existing TOUR and lifecycle cores, with explicit engine admission and controlled immutable water startup.
kind: reference
status: active
audience: both
last_verified: 2026-11-16
source_paths:
  - scripts/Runtime/VM/FlyingRideRseTourAdapter.cs
  - source/OpenTP.Simulation/FlyingRides/FlyingRideTourScriptCore.cs
  - source/OpenTP.Files/Formats/VM/IRseNativeTourRuntimeHost.cs
  - source/OpenTP.Files.Tests/RseNativeTourIntegrationTests.cs
related:
  - rse-native-instruction-tick.md
  - flyingride-script-tick.md
---

# Scope

The production `FlyingRideRseTourAdapter` now implements
`IRseNativeTourRuntimeHost`. `ExecuteNativeInstruction` can call the existing
`FlyingRideTourScriptCore` and actual `FlyingRideLifecycleCore.CreateIsland` /
`DestroyIsland` without introducing a second interpreter or copying context
snapshots back over scheduler memory. Files still has no Simulation dependency;
the already-linked runtime adapter is exercised by Files.Tests. Normal-level
and Godot activation are unchanged.

The supported selector set is unchanged: `1..5`, `8..12`, `14..18`.
The TOUR core's command semantics have not been edited. The only change in its
source file is context storage: the existing `byte[]` constructor is retained,
with live `Memory<byte>` slice and relative-offset memory-delegate constructors.

# Admission and use

Supply the same map-wide `FlyingRideIslandTable` and matching environment used
by the surrounding simulation. Neither the adapter nor its live view supplies
an RNG seed, resource/model handle, terrain source, animation service, or scheduler.

The original three-argument constructor keeps legacy execution unchanged. Native
commands without external services need no additional declaration. For native
engine-bound commands, opt in explicitly:

```csharp
var adapter = new FlyingRideRseTourAdapter(
    legacyContext, mapTable, matchingEnvironment,
    admittedEngineCommands: new[] { 1, 2 });
var machine = new RseMachine(nativeDecodedProgram, tourHost: adapter);
machine.ExecuteNativeInstruction(liveInstructionContext);
```

The legacy context is used only by `ExecuteTour`; native dispatch always wraps
the supplied `liveInstructionContext`. A separate legacy image is never imported
into, or exported over, the native scheduler image.

The immutable copied command declaration is conservative:

| Command | Declaration and known structural service checks |
|---|---|
| 1 | Construction adapters supplied by the environment; overridden lifecycle RNG, resource/model creation, configuration, part lookup |
| 2 | Part lookup/removal, resource/model/tail release, image free |
| 3 | Part lookup; environment's mandatory attachment implementation |
| 4 | Part lookup/removal |
| 9 | RNG, configuration, resource release, part lookup/removal; mandatory controller/sound implementations |

Admission invokes no environment operation. It rejects unsupported raw selectors,
missing command declarations, known inherited throwing lifecycle placeholders,
and initially invalid consumed variable tags/pointers before VM PC publication.
Variable admission inspects the raw token, not its value. Do not use a tagged
selector as a scalar: the exact raw selector is required.

**Admission is not an engine dry run, transaction, or rollback guarantee.** An
override can still throw, lack a resource, return an unsupported value, or mutate
storage after admission. Abstract environment methods cannot be mechanically
proven implemented correctly by reflection. The declaration is the host's
explicit assertion that all reachable services are supplied for its admitted
domain, not executable proof of their success. Caller memory delegates must be
live, bounded, non-mutating on reads, and valid for the synchronous call. Invalid
storage introduced by callbacks is an operation failure. Partial effects remain:
a tested model-allocation failure leaves the newly registered island and advanced
PC while preserving the old context owner, because its final store was not reached.
The adapter does not undo any such effects.

# Live ordering

Native accesses to owner `+9c`, result `+48`, construction asset `+c8`, type `+ac`,
and template/serial `+8` go directly through the live memory delegates. The
existing core controls exactly when those fields are reloaded or cached:

- Mode is read before construction callbacks.
- Part resolution, position and angle callbacks can change the next `+c8` read.
- Type and template are read after the angle callback but before image allocation.
- The constructor's final owner store overwrites a callback's interim owner only
  after real lifecycle construction returns.
- Query/pop destinations are written before their values are reread into `+48`.
  The VM rereads the variable-table pointer on those accesses.
- Retained selected-image reads versus registry-owner reloads remain those of
  the original, unchanged TOUR/lifecycle cores.

Tests mutate every field above, replace variable storage during a destination
write, and replace the owner registry image in attachment callbacks. Following
actual native BRANCH_Z/NZ instructions see the live query result rather than a
previous opposite condition. There is no end-of-command context copy-back.

# Evidence and controlled acceptance

Canonical executable SHA-256:
`6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7`.
Relevant entry points remain TOUR `006a9464`, scalar decoding `006ad380`, lifecycle
creation `006b1f40`, slot allocation `006b2080`, teardown `006b57b0`, and native
scheduler `006a6cf0` → instruction dispatcher `006a73a0`.

The integration tests reuse **all 312 push and 312 pop cases** from the retained
`FlyingRideTourOracle.json`, including full selected/replacement post-image
hashes, ordered boundary arguments, all-slot mutation probes and native divide
overflow observations. No new hand-written native golden fixture was created.
Existing native instruction and lifecycle tests remain the evidence for their
respective operation boundaries; the adapter's additional assertions are
controlled integration expectations, not newly claimed native observations.

The immutable water startup bytes are reused from the existing original-loader
fixture and pinned to script SHA-256
`5de4b7faf6252cca07c1a8f320b76b46021844d7c5fa9461c336bc98bda66573`.
The actual registry loader, original EventMap companion COPY opportunity, native
VM and scheduler run the established animation prefix. The companion supplies
registry values 157 and 31; these are identifiers/parameters, **not allocated
sound handles**. Explicit model and duration fixtures admit the two animation
requests; the existing complete original-instruction animation corpus is also
reverified, not replaced by this integration test.

A further controlled scheduler opportunity now executes the real TOUR constructor
at **word 12**, stores actual owner **1**, and advances to **word 15**. The same
tick sees that owner at its next actual engine boundary, **006b5e60(owner=1,
speed)**. It fails there explicitly: the managed island table is not silently
substituted for the scheduler's native-addressed owner registry. Word 12 is the
last executed shipped instruction; word 15 is the first unexecuted successor.
This is not the former fake host assigning owner 17.

Construction position/type/model/resource responses and RNG seed 123 are labelled
controlled fixtures. No audio allocation, complete movement tick, native engine,
or Godot acceptance is claimed. A separately attempted real `TickAll` stops at
the missing resource-resolution service; it is not replaced by a no-op service.
Synthetic teardown and query/branch programs are separate tests, not part of the
immutable shipped prefix.

# Reproduction

```sh
dotnet test source/OpenTP.sln
/home/bazzite/tools/opentpi-oracle-venv/bin/python tools/flyingride_x86_oracle.py \
  --family tour --output source/OpenTP.Simulation.Tests/Fixtures/FlyingRideTourOracle.json --check
/home/bazzite/tools/opentpi-oracle-venv/bin/python tools/rse_native_instruction_x86_oracle.py \
  --output /absolute/external-report/native-instructions.json --verify-fixture
```

The corpus-based integration tests require the repository checkout and retained
Simulation.Tests fixture, as do the existing shipped-asset tests. No project,
Godot, harness, animation-source or oracle-fixture edits are required.
