# Flying-ride opt-in terrain/angle integration

## Scope and API

`FlyingRideTerrainAngleEnvironment` is a new **abstract, opt-in** subclass of
`FlyingRideProvenServicesEnvironment`. It connects the already ported script,
lifecycle, navigation and movement cores to the actual angle and terrain providers.
It does not install a Godot adapter, game-loop hook, default world, resource manager,
or implicit native-library loader.

Protected constructor:

```csharp
FlyingRideTerrainAngleEnvironment(
    FlyingRideIslandTable table,
    FlyingRideMapRandomState randomState,
    FlyingRideNumericAdmission numericalAdmission,
    FlyingRideAngleCore angle,
    IFlyingRideTerrainMemory terrainMemory,
    IFlyingRideTerrainServices terrainServices)
```

All reference dependencies are mandatory. Only the existing PC53/PC64 admission
values are accepted. The environment **borrows all dependencies**. In particular,
it does not implement `IDisposable`, does not own the native angle provider, and
does not dispose that provider when an island is destroyed. The caller loads it
explicitly with `FlyingRideAngleCore.Load(absoluteNativeLibraryPath)`, keeps it
alive through every environment call, then disposes it after the borrowers finish.
Provider disposal remains observable as `ObjectDisposedException`; there is no
managed angle fallback.

Sealed bindings:

```csharp
int AtanScaledTruncated(int z, int x, uint scaleAddress)
    // angle.AtanScaledTruncated(z, x, scaleAddress, explicitlyChosenControlWord)
int GetDistanceCost(int x, int z)
    // FlyingRideTerrainCore.GetDistanceCost(x, z, memory, services, admission)
int ReadTerrainHeightTruncated(int cellX, int cellZ)
    // FlyingRideTerrainCore.ReadTerrainHeightTruncated(cellX, cellZ, memory, services, admission)
```

PC53 selects `0x027f`; PC64 selects `0x037f`. Both explicitly choose masked
exceptions and round-to-nearest-even. Neither is claimed to be the recovered game
startup control word. The precision-dependent original angle vector
`(-2147473823, -915871136, 0x0093f280)` returns `-1287` and `-1286` respectively
through this environment, proving the admission is forwarded rather than silently
using the provider's optional default.

Shared map RNG, original sine table, sqrt and construction-coordinate `__ftol`
remain the existing sealed base implementations. The injected RNG is a shared
`FlyingRideMapRandomState`, not an environment-owned RNG stream. Resources,
assets, models, sound, construction metadata, map globals and scheduling remain
host responsibilities; abstract engine methods remain abstract, and inherited
unimplemented lifecycle services retain their throwing behavior. A real host must
keep `Map` consistent with the injected terrain globals, and serialize shared RNG,
registry, mutable memory and reentrant service consumers in original call order.

## Executable evidence

This adapter does not introduce or approximate any gameplay math. Relevant existing
ports and their evidence:

- `006a9464`: decoded TOUR command bridge, construction and control commands.
- `006b1f40`, `006b2080`: island creation and original five-call slot allocation.
- `006b25f0`: movement dispatcher/integration, including angle calls at
  `006b2864..006b287a`; angle scales at `0093f270` / `0093f280`.
- `006b4310`: state-3 waypoint planner; `006b41f0`: orbit waypoint selection.
- `006b4df0..006b4f80`: distance cost, including bounded map and proximity branches.
- `004a8760..004a89d4`: terrain owner/grid evaluation.
- `0086fab0`: original truncating signed-QWORD conversion, returning low EAX.
- `006b57b0`, `006b5000`: destruction and slot cleanup.

Original PE SHA-256:
`6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7`.
See also `flyingride-rea-angle.md`, `flyingride-rea-terrain.md`, and
`flyingride-rea-services-adapter.md` for provider-level evidence and restrictions.

## Executed connected flight

The integration test does not start from a manufactured airborne slot or patch
state cells. It creates the island with TOUR 1, reads the constructor-created idle
slot, executes TOUR 8 with decoded value `300`, consumes constructor completion
with TOUR 11, and enables TOUR 14. Thereafter only `FlyingRideDomainCore.TickAll`
changes the flight state, position, target, RNG and timers. The decoded speed gives
the original `300000 / 64 = 4687` timing value; the bounded test permits 8192 ticks
and stops at the first return to state 1.

Inputs were fixed without a seed/angle search:

- Shared map RNG seed `1`, the existing documented original RNG corpus seed.
- Synthetic asset construction position `(500f, 0f, 500f)`, producing native fixed
  coordinates `(150000, 0, 150000)` through the actual construction conversion.
- Ordinary asset angle `90` degrees; original constructor conversion gives heading
  `0`. No angle result is injected or replaced.
- One island and one constructor-created slot; no passengers or peer avoidance.

Both explicit precision admissions execute this identical observed transition
trace:

| Tick | State | Phase |
| ---: | ---: | --- |
| 0 | 1 | Constructor-created idle slot |
| 1 | 2 | Takeoff |
| 33 | 3 | Loiter, with original terrain-backed waypoint planning |
| 4688 | 4 | Countdown expiry / return routing |
| 4754 | 8 | Orbit / approach selection |
| 4755 | 6 | Approach |
| 5073 | 7 | Landing |
| 5099 | 1 | Landed / completion |

At first landing:

- Position `(150174, 0, 150061)`; target `(150000, 0, 150000)`. The horizontal
  difference is preserved, not snapped by the fixture.
- Highest Y `14790`; constructor/takeoff target Y `14000` is genuinely crossed.
- RNG cell `1961267004`; 322 direct grid pixel reads and 5099 resource moves.
- Actual sine, sqrt, x87 FPATAN, terrain arithmetic and shared RNG implementations
  execute throughout. There are no fixture sine/sqrt/atan/RNG methods to override.
- TOUR 10 observes completion, TOUR 11 consumes it once and returns zero on the
  next consume. TOUR 2 destroys the island, clears its table entry and executes
  model `80`, tail/resource `90`, then image-free cleanup in order. The native
  angle provider remains callable after destruction.

These are managed connected-core regression observations, **not a full native
flight golden trace**. The individual providers and existing helper ports have
separate original-instruction parity tests. No claim is made that all engine
behavior has been reconstructed by this integration.

## Explicit synthetic boundaries

`FlatGridMemory` supplies a bounded raw, flat 100x100-cell terrain image with
world bounds `[0,300000)` in X/Z and native 128-wide map encoding. The original
PE supplies the raw binary32 constants at `0093a238` (`10`), `0093afc8`
(negative tenth), `0093aa74` (positive tenth), and `0093afc4` (height scale).

Each supported cell's forty-byte map entry has owner ID 1 and ordinary type 0.
The owner `+cc` points to a grid, owner `+8` to a wrapper, wrapper `+4` to a
descriptor, and descriptor `+78` to a transform record. Transform translation is
zero and rotation is zero. Grid `+8` is a 128-byte stride and `+10` points to a
bounded 128x128-byte pixel image. Because the native Z multiplier is negative,
`column - row*stride` moves forward from the first pixel as cell Z increases.

The flight uses raw sample bytes zero, so terrain height and in-bounds cost are
zero **after the real terrain implementation executes**. A separate binding test
uses raw sample bytes 255 and observes height 100 / cost 30000, ruling out a
constant-zero adapter shortcut. The extended-bound test returns 100000 at
`(320000,150000)`. Unmapped reads throw; no general zero-filled unknown address
space is provided by the C# fixture.

The terrain image deliberately has an empty 99-entry proximity-obstacle table.
It is a named synthetic clearance fixture, not a reconstruction of a full live
native registry synchronized to the managed island table. This allows direct-grid
terrain/cost integration to be isolated without a scripted cost response.
`DirectGridOnly` throws for every object lookup, origin override, definition query,
fallback height and missing-track callback. Zero callbacks during the scenario
is asserted. Object/track/fallback terrain branches are not admitted here.

Engine/resource/asset fixtures return declared opaque handles, record model
configuration and resource movement, and implement cleanup; none is a native
engine implementation. The fixture has no model attachment parts. No UI, renderer,
VM token decoder, live RSE asset resolver, passenger attachment behavior, global
scheduler, save/load orchestration, multi-owner synchronization or fallback-height
provider is added. Those remain boundaries rather than implicit success defaults.

## TDD, verification and retained artifacts

All logs/artifacts are external to the repository:
`/home/bazzite/Documents/repos/OpenTPI-rea-terrain-angle-integration/`.

- `red.log`: first test run fails compilation with CS0246 for the missing new
  environment API, before the production environment file exists. Both the binding
  and connected scenario tests were already present.
- `green.log`: first implementation run exposes an incorrectly based synthetic
  grid pixel buffer (unmapped read), not a numeric/provider fallback. The fixture
  base was corrected from observed original negative-row indexing.
- `green-flat-grid.log`: execution reaches states 1/2/3 through 2048 ticks and
  exposes the unimplemented tail-cleanup fixture. The explicit tail fixture was
  then added; no existing lifecycle implementation was changed.
- `green-2048.log`: all five tests pass with the first bounded connected scenario.
- `landing.log`: extending the bound without changing seed, angle or speed reaches
  the genuine landing trace above in both admissions.
- `red-null-table.log`: actual assertion RED (`Assert.Throws`: no exception) for a
  missing mandatory registry validation; the new environment constructor then
  gains the null-table guard.
- `full-suite.log`: **468/468 simulation tests pass**, including the five new test
  cases, existing angle native capture tests and existing terrain native-x87 tests.
- `static-grid-native-report.json`, `static-grid-native.log`, and
  `verify_static_grid.py`: additional external verification mirrors the test raw
  image and executes **28/28 original-x86 / native-x87 terrain cases** (two
  precisions, zero/255 raw pixels, direct height and in-bounds/extended-bound cost
  at low/middle/high cells). No engine callbacks occur in these cases. This
  corroborates the raw image layout and static cost-zero premise; it is not a
  native connected-flight trace.

Native build used the existing oracle without editing it:

```sh
python3 tools/flyingride_angle_x86_oracle.py --build \
  --output /home/bazzite/Documents/repos/OpenTPI-rea-terrain-angle-integration/native
```

Its retained native directory contains the explicit `.so` and angle capture.
The build exercised 1,548,272 comparisons, eight FPU restore probes and 65,528
rejected control words. The environment never builds that library in production.
The test-only builder can create an external unique scratch directory when no
explicit library path is supplied; tests require the original PE, Linux x86_64,
Python and the native compiler/oracle toolchain.

Reproduce focused integration tests against the retained provider:

```sh
OPENTPI_FLYINGRIDE_ANGLE_LIBRARY=/home/bazzite/Documents/repos/OpenTPI-rea-terrain-angle-integration/native/libopentpi_flyingride_angle.so \
  dotnet test source/OpenTP.Simulation.Tests/OpenTP.Simulation.Tests.csproj \
  --filter FullyQualifiedName~FlyingRideTerrainAngleEnvironmentTests \
  --logger 'console;verbosity=detailed'
```

No existing source, test, project or gameplay files were edited for this
integration, and nothing was staged or committed.
