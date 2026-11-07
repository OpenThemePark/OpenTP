---
title: FlyingRide proven-services script/domain adapter
summary: Explicit shared-map RNG and admitted numerical services, with unresolved engine boundaries retained.
kind: reference
status: active
audience: both
last_verified: 2026-11-07
source_paths:
  - source/OpenTP.Simulation/FlyingRides/FlyingRideProvenServicesEnvironment.cs
  - source/OpenTP.Simulation.Tests/FlyingRideProvenServicesEnvironmentTests.cs
related:
  - flyingride-rea-numeric.md
  - flyingride-rea-random.md
  - flyingride-rea-script-bridge.md
---

# Proven services, not an engine implementation

`FlyingRideProvenServicesEnvironment` derives directly from the mandatory
`FlyingRideTourScriptEnvironment(table)`. Its protected constructor requires:

```csharp
FlyingRideProvenServicesEnvironment(
    FlyingRideIslandTable table,
    FlyingRideMapRandomState randomState,
    FlyingRideNumericAdmission numericalAdmission)
```

A real host must subclass it and supply the remaining proven engine boundaries.
There is no parameterless constructor, implicit seed, per-owner RNG creation,
Godot registration, scheduler installation, or synthetic native resource service.

## Shared map cell

`new FlyingRideMapRandomState(uint seed)` copies explicitly supplied raw bits.
`State` reads the current unsigned cell; `Seed(uint)` explicitly replaces/restores
it without consuming a draw; `Next()` delegates to `FlyingRideRandomCore.Next`.
Every environment for one map, and any other simulation consumer of that map,
must receive/use this **same object**. Allocate a separate object only for a
separate original map cell, not for another owner or slot. This API makes sharing
possible and mandatory at construction; it cannot detect a caller incorrectly
creating a second object for the same map.

`NextRandom()` is a sealed override delegating through that object. It preserves
`0040a92f -> 006493e0`, map pointer `[00aa1484]`, and cell `ParkMap+1eab3c`.
There is no range reduction or extra absolute value here. The final state is the
rotated raw bits; signed return `INT_MIN` remains `INT_MIN`. Seed provenance
(clock/save/engine map selection) is external, not inferred. Consumers must be
serialized in original order; neither locking nor parallel/reordered draws are
introduced. Transient native intermediate writes and memory aliasing are not
modeled by this value-service adapter.

## Numerical admission and bindings

The caller must explicitly pass either
`FlyingRideNumericAdmission.MaskedExceptionsPrecision53` or
`MaskedExceptionsPrecision64`. Other values (including zero and PC24) throw
`ArgumentOutOfRangeException`; a null shared cell throws
`ArgumentNullException`. Admission is an assertion of the modeled original
returned-value domain, **not** inspection/configuration of the host FPU or proof
of the original game's live startup control word.

The admitted original control words are masked-exception, round-to-nearest x87
`027f`/`037f`. PC24, unmasked exceptions, flags, stack faults, control/status
register side effects, and arbitrary 80-bit values are not covered.

Sealed overrides bind only:

| Environment service | Proven implementation / original boundary |
| --- | --- |
| `ReadSineTable(index)` | `FlyingRideNumericCore.ReadSineTable`, original `006b1ea0` initialization, captured 4096 DWORDs; callers retain native masking |
| `SqrtTruncated(squared)` | `FlyingRideNumericCore.SqrtTruncated`, signed DWORD `FILD; FSQRT; 0086fab0` at `006b2780`; wrapped negatives return low EAX zero under masked invalid |
| `TruncateConstructionCoordinate(float)` | `FlyingRideNumericCore.FtolLowEax((double)value)`, construction bridge `006a9464` onward to `0086fab0`; conversion is signed QWORD followed by low DWORD, not a direct int cast |

Finite binary32 construction coordinates promote exactly to binary64: this
binding does not introduce an intermediate rounding loss. Nonfinite inputs
retain the helper's modeled low-EAX result, without modeling exception flags.
This does **not** justify narrowing an arbitrary FPATAN intermediate to double.

## Boundaries deliberately left open

`AtanScaledTruncated` remains abstract; there is no `Math.Atan2` fallback.
Map/terrain/distance, construction asset lookup/position/angle, allocation,
resource/model/controller services and audio remain inherited abstract methods
or inherited explicitly throwing lifecycle methods. Engine tick scheduling and
save/load integration are not supplied. In particular, the adapter must not be
presented as a complete engine host or as whole-game numerical parity.

The underlying evidence and native output corpus are retained in
`flyingride-rea-numeric.md` and `flyingride-rea-random.md`, bound to original
`OGData/Game.exe` SHA-256
`6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7`.
This adapter reuses those cores rather than generating new numerical evidence.

## Tests and verification

The new test file contains seven executed cases:

- Explicit seed construction, raw state exposure, reseeding without a draw, and
  absence of a parameterless state constructor.
- Two owner environments interleaving one cell against pinned original seed-1
  outputs and state bits.
- Both admitted precisions binding all 4096 actual table cells, signed sqrt,
  float promotion and helper edge cases (two theory cases).
- Rejection of a missing cell and unsupported admission values.
- Actual script selector-1 creation (`006b1f40`) for two owners, then domain
  `Populate` (`006b2080`), pinning native seed-1 stream positions 5, 10 and 15,
  slot random fields and step 16. Each allocation consumes the actual five draws;
  no test loop substitutes for constructor/population execution.
- Retained abstract/unimplemented FPATAN, terrain and resource boundaries.

The remaining host in these tests is explicitly a **fixture**: supplied map
bounds, construction coordinates/angle, a zeroed image and sentinel handles
90/80, with no model attachments. It only permits exercising the real lifecycle
path; these values are not evidence for native resources, allocator contents,
terrain, or FPATAN. Unused fixture services throw. RNG and all implemented
numerical services are real production bindings, not fixture callbacks.

TDD observed an actual xUnit failure for the missing seeded cell before its
artifact existed, then a green cell test. Adapter tests subsequently observed
five runtime failures for unimplemented services/missing admission checks before
binding the production cores. Final focused run: **7 passed, 0 failed**. Full
`OpenTP.Simulation.Tests` run: **437 passed, 0 failed, 0 skipped** (430 baseline
plus these seven). Commands:

```sh
dotnet test source/OpenTP.Simulation.Tests/OpenTP.Simulation.Tests.csproj --filter FullyQualifiedName~FlyingRideProvenServicesEnvironmentTests --no-restore --verbosity minimal
dotnet test source/OpenTP.Simulation.Tests/OpenTP.Simulation.Tests.csproj --no-restore --verbosity minimal
```

Only the new adapter, its new test file and this document are owned by this
change. Existing VM/script runtime integration and Files tests are separate work.
