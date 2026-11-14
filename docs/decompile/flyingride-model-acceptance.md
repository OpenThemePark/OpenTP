---
title: FlyingRide real Godot model and lifecycle acceptance
summary: Opt-in science SAM supplemental selection and real MD2 nodes across reconstructed construction, allocation, and destruction, with explicit engine fixtures.
kind: reference
status: active
audience: both
last_verified: 2026-11-14
source_paths:
  - scripts/Runtime/VM/FlyingRideModelAcceptance.cs
  - tools/flyingride-model-acceptance.gd
  - source/OpenTP.Simulation/FlyingRides/FlyingRideLifecycleCore.cs
  - source/OpenTP.Simulation/FlyingRides/FlyingRideTourScriptCore.cs
related:
  - flyingride-rea-services-adapter.md
  - subsystem-flyingride.md
---

# Executed scope

This is a **mixed constructor/model/lifecycle acceptance fixture**, not native
engine fidelity or playable flight. It ran with real Godot headless, not an
image/visual stub. Repository HEAD was `565bd76`, with the pre-existing dirty
working tree retained. No existing loader, runtime, project, scene, user asset,
or prior acceptance files were edited. No staging, commit, deletion, Claude,
GUI operation, or automatic level activation occurred.

The only new repository files are the C# harness, standalone GDScript runner,
and this document. Existing untracked `tools/tour_model_acceptance/` and the
older external acceptance files were inspected but not modified. Fresh build,
execution, report, and trace artifacts are isolated under:

`/home/bazzite/Documents/repos/OpenTPI-rea-model-acceptance-next/packaged/`

## Asset and real model pipeline

The harness initializes current `TpiLoader` VFS, calls existing
`LevelLoader.PopulateCatalog("science")`, finds the existing `TpiGameObject`
whose SAM metadata ID is 1170, and reads `Metadata.SupplementalMeshes[0]`.
This selects `plane.md2` (case-insensitive `plane.MD2`), not a manually added
catalogue entry or a same-WAD filename coincidence.

Observed selection:

- Existing catalog key: `rides/tourride`.
- VFS path: `levels/science/rides/tourride/plane.md2`.
- Logical supplemental identity: **1171**, from the retained SAM/native
  identity chain described by runtime reconnaissance; it is **not** a native
  dynamic-template number, instance handle, simulation owner index, or context+08.
- Bytes: **23192**.
- SHA-256: `da208db6390d70a705f1977c180c279c16e5db632d7129eab1dc23a28ac120d7`.
- Existing `OpenTP.ModelFile` parser: **7 meshes**.
- Existing `LevelLoader.SpawnModel`: real `MeshInstance3D`/`ArrayMesh`,
  **16 surfaces, 508 vertices**.

The VFS currently mounts a mod texture override root. The harness additionally
opens the shipped science `tourride.wad` through `WadArchive` and requires its
selected MD2 entry to match the VFS bytes exactly. Thus the selected **mesh** is
verified shipped data despite the mounted override. This is not a texture
fidelity test: the existing loader logs missing named textures and uses its
existing fallback materials. No screenshot is produced or claimed.

The loader helpers are private. Acceptance-only reflection accesses `_fs`,
`PopulateCatalog`, `LoadAllTexturesFromWad`, and `SpawnModel`; missing methods
fail explicitly. No visibility or production API was changed. A future clean
seam would expose an explicit selected-model factory plus immutable template
metadata, separate from automatic level/VM activation. This harness deliberately
uses direct spawning after source-backed selection, avoiding supplemental
hide/anchor policy and not claiming `LoadWadMeshes` sidecar binding coverage.

## Actual reconstructed operations and assertions

The runner invokes decoded `FlyingRideTourScriptCore.Execute(1/2)` directly;
it does **not** execute shipped RSE bytecode or use a fake replacement constructor.
These call actual `CreateIsland`/`DestroyIsland` reconstructions
(native `006b1f40` / `006b57b0`). Additional population calls actual
`AllocateSlot` (`006b2080`), and cleanup is actual `CleanupSlot` (`006b5000`).

Executed assertions:

1. Two separate per-script contexts create owners 1 and 2, each with one slot.
   Real numeric truncation converts fixture coordinates to `(3000,6000,-9000)`.
2. The first constructor consumes five actual shared-map RNG draws. Both owners
   and every additional slot use the same `FlyingRideMapRandomState` object.
3. Nineteen real allocations per owner fill twenty slots each. First-slot state
   1 and other-slot state 4 come from reconstructed operations, not state writes.
   Full allocation returns false without more nodes or RNG changes.
4. Each model acquisition duplicates the real loader-built template into a new
   Godot root and mesh child. Node identities are distinct; geometry is shared
   and immutable. Independent animation state/buffer cloning is **not** claimed.
5. Every slot image stores separate model (`+c0`) and resource-tail (`+e0`)
   handles in disjoint host namespaces. Fixture handles are not logical1171.
6. Destroying owner 1 leaves owner 2's twenty actual Godot models valid.
   Repeated destruction through the cleared registry makes no extra releases;
   this does not claim that direct native slot cleanup is idempotent.
7. Destroy owner 2, recreate an owner at freed index1, then destroy it. In total
   **41 real model roots and their mesh children are created and freed once**.
   `Free()` is checked by invalid root/child instance IDs. All **41 fixture tail
   handles** are separately released once. `+c4` remains zero: its resource
   release path is deliberately **not covered**.
8. Three image-free boundaries observe their registry entry still present,
   owner count zero, and model/tail fields cleared; the actual core then clears
   the registry. The final registry is empty.
9. The two contexts retain separate identities, the surviving owner is intact,
   and retained template IDs, transform/processing/visibility, materials, mesh
   RID, actual vertex/index arrays, and source MD2 hash are unchanged.
10. Final shared RNG matches 205 actual generator calls from explicit seed
    `0x12345678`; final unsigned state is **3987312298**. This is an integration
    consistency assertion, not a fresh original-instruction RNG oracle.

The 252-line event trace was parsed independently: all 41 allocations preserve
resource → model → configure → part-probe order, all releases preserve model →
tail order, and created/released model IDs match uniquely.

## Explicit admissions, not native implementations

| Boundary | Harness admission / limit |
|---|---|
| Context +08 | Serial fixtures `0x123456`, `0x123457`, `0x123458`; never SAM1170 or supplemental1171. |
| Context +ac / +c8 | Owner slot73 and construction asset9001; no native table reconstruction. |
| Construction lookup | Exact `(asset9001, category0x800, ordinal0x63)` returns fixture part42, position `(10.9,20.5,-30.9)`, angle90. No MD2 name/category correspondence is inferred. |
| Initial image | Explicit zero-filled malloc-image fixture; not native allocator contents. |
| Bounds | Native-unit fixture `[-30000,30000]` on both axes, map20x20; not actual level bounds. |
| RNG seed | Explicit shared-map seed; startup/save seed provenance and other-consumer interleaving unproved. |
| Numeric domain | `FlyingRideProvenServicesEnvironment`, PC64/masked-exception admission. Real sine, sqrt, ftol services; constructor uses real ftol. |
| FPATAN | Loads retained native x87 library and probes `(1,1,0x0093f280)` →512 with CW037f. Constructor/allocation do not themselves need FPATAN. Library SHA-256 `f1ae9955466aa99a5a7921c9b83fce21e68b904bacdb2fca278c62cac0d90a7f`; this run is not a fresh cross-CPU qualification. |
| `00657950` resource creation / `00652cb0` release | Explicit distinct bookkeeping fixture handles; no native resource core, controllers, or external allocations claimed. |
| Owner/type → model registry | Owner73 explicitly selects the already verified source-derived template. Native owner/type tables, dynamic-template index, and `004c3710` instance registry are not reconstructed. |
| `004df610` configuration | Logs and asserts only raw initial `(0,0,0)` as **unmapped fixture**. No HMP open/close/held mapping, animation application, or native equivalent is claimed. |
| Category0x80 part enumeration | Explicit **empty fixture**, returning -1 only for ordinal1. It does not claim the actual plane lacks parts. Native part/passenger mapping remains unresolved. |
| Image release | Host observes ordering and drops registry references through the actual core; not native malloc/free fidelity. |

All other terrain, resource adjustment/movement, part attachment/removal,
controller, and sound boundaries throw if reached. Flight ticks, scheduler,
animation sidecars/HMP, RSE timing/RAND, UI interaction, actual level
reload/removal, and production disposal integration remain disconnected.
Recreation here is harness registry reuse, **not** `LevelLoader.Reload` coverage.

## Reproduction and retained execution output

The installed `godot4` wrapper is stale (points to absent4.6.1). The tested real
binary is `/home/bazzite/Documents/Godot/Godot_v4.7.2-stable_mono_linux.x86_64`.
The external minimal project uses symlinks to existing `scripts/`, `tools/`,
and `shaders/`, compiles current runtime C# plus existing parser/simulation
project references, and has no main level/scene startup. The C# `Compile` item
must be relative `scripts/**/*.cs` within the isolated project: absolute
outside-project paths build but prevent Godot's script path/class binding.

```bash
cd /home/bazzite/Documents/repos/OpenTPI-rea-model-acceptance-next/packaged
dotnet build ModelAcceptance.csproj -m:1
/home/bazzite/Documents/Godot/Godot_v4.7.2-stable_mono_linux.x86_64 \
  --headless --path . --script tools/flyingride-model-acceptance.gd \
  -- --flyingride-model-acceptance
```

`TOUR_ANGLE_LIBRARY` can explicitly select another qualified library;
`FLYINGRIDE_ACCEPTANCE_OUTPUT` can select the output directory. Defaults are
absolute local experiment paths, not portable game configuration.
Neither script creates production integration, and C# has no `_Ready` or
`_Process` hook. Without the opt-in flag the GDScript runner exits2 before
loading the harness; the C# entry also checks the flag independently.

Retained results from actual execution:

- `red-headless.log`: missing adapter produces `MODEL_ACCEPTANCE_FAIL` before
  C# implementation (test-first RED).
- `green-build.log`: build passes, zero errors; three pre-existing nullable
  warnings in `MusicPlayer.cs` and `LevelLoader.MeshSpawning.cs`, none in the
  new harness. Initial build hit missing stale project reference assemblies;
  `-t:Rebuild -m:1` repaired generated outputs without source edits.
- `green-headless.log`: Godot4.7.2 real headless process exits0 with
  `MODEL_ACCEPTANCE_PASS` and selected mesh/hash plus JSON report.
- `no-opt-in.log`: explicit refusal, actual process exit2 verified.
- `model-lifecycle-events.log`, `model-lifecycle-report.json`, and
  `event-verification.json`: real event/summary artifacts, not fabricated data.
- `tested-source-sha256.json`: hashes of the exact tested new C#/GDScript.
- `simulation-tests.log` and `test-results/simulation.trx`: **533 passed**.
- `files-tests.log` and `test-results/files.trx`: **51 passed**.
- `docs-validation.log`: global documentation validation is blocked by existing
  frontmatter errors in `flyingride-rea-terrain-angle-integration.md`,
  `subsystem-camera.md`, `subsystem-rse.md`, and
  `docs/reverse-engineering/tpw-hoardings-and-land-buying.md`. The new document
  is not reported as invalid. `git diff --check` passes.

These suites run against the current dirty working tree, including existing
untracked resource/terrain work. They are regression checks, not a clean-HEAD
or untouched-production-loader activation test. No screenshots were requested,
generated, or used as a substitute for executed acceptance.
