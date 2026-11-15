---
title: Shipped FlyingRide RSE to real Godot model acceptance
summary: Three-theme opt-in execution of immutable shipped startup prefixes through the native-service VM and TOUR constructor into actual supplemental MD2 models, with explicit engine fixtures.
kind: reference
status: active
audience: both
last_verified: 2026-11-14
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
Real Godot headless executes unchanged shipped science, water, and arabian
`TourRide.RSE` startup prefixes through `RseMachine(nativeServices: RseNativeClockRandomCore)`
and `FlyingRideRseTourAdapter`. Each machine stops immediately after its first
actual shipped `TOUR 1,0`. Its constructor creates a real Godot node from the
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
- The immediate unexecuted continuation is `TOUR 12,1` at words25 / 15 / 40
  (science / water / arabian). No continuation, flight tick, movement, terrain,
  part attachment, resource controller, or normal level activation is tested.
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
