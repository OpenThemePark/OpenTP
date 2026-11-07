---
title: Connected TOUR domain reconstruction
summary: Lifecycle, TOUR commands, movement states and cleanup composed into an executable domain scenario with explicit engine fixtures.
kind: reference
status: active
audience: both
last_verified: 2026-11-07
source_paths:
  - source/OpenTP.Simulation/FlyingRides/FlyingRideDomainCore.cs
  - source/OpenTP.Simulation.Tests/FlyingRideDomainCoreTests.cs
  - OGData/Game.exe
related:
  - flyingride-identity.md
  - flyingride-rea-lifecycle.md
  - flyingride-rea-movement.md
  - flyingride-rea-tour-controls.md
---

# Connected domain, not just isolated helpers

`FlyingRideDomainEnvironment` connects the independently reconstructed native
callees instead of leaving population, animation and destruction as disconnected
callbacks:

- Movement population calls the actual `FlyingRideLifecycleCore.AllocateSlot`
  port of `006b2080`.
- Movement animation and TOUR mode transitions call `ConfigureSlotModel`,
  the port of `006b2470`.
- Movement removal calls `CleanupSlot`, the port of `006b5000`.
- TOUR attachment lookup/detach share the lifecycle's actual boundary contract.
- `FlyingRideDomainCore.TickAll` implements the outer `006b25f0` table order:
  1..99, skipping null entries, then invokes the proven per-owner movement core.

The abstract host class deliberately does **not** provide default numeric,
resource, model, terrain or sound results. Mandatory operations remain abstract
or inherit explicit throwing lifecycle boundaries. No instance is registered
with Godot and no timer or game scheduling is silently enabled.

## Exercised acceptance scenario

`ConnectedCreateBoardLaunchApproachLandUnboardAndDestroyRunsWithDeclaredEngineFixtures`
executes, without manually writing state transitions into the image:

1. Create a table entry and its first vehicle through the real constructor and allocator ports.
2. Push two raw association payloads through the real TOUR queue core.
3. Acknowledge constructor completion through `006b63c0`'s gated completion query.
4. Apply decoded TOUR speed through its actual wrapping scale/division port.
5. Tick the registry repeatedly, observing states **2,3,4,8,6,7,1**.
6. Confirm landing negated the queue phase, then pop the two payloads LIFO.
7. Destroy the entry using the real lifecycle core; check model/tail release and
   free-before-table-clear.

This is a **composition/integration test with scripted engine boundaries**.
Its sine, distance, terrain and angular responses are intentionally synthetic
and confined to the test fixture. It proves that the reconstructed operations
can run together and that lifecycle callbacks execute; it does not prove that
those artificial numbers describe a real flight, real physics, or real terrain.
The separate original-instruction differential tests provide conditional
numerical/dataflow evidence for their individual native branches.

A second scenario creates owners 1 and 99, removes intervening entries, and
checks that the registry visits the surviving owners in native order.
Two additional connected tests now exercise population through the actual allocator
and surplus-vehicle retirement through state 9 and the actual lifecycle cleanup.
The population test explicitly supplies a requested-population field of two; it
fabricates no movement-state transition. The retirement test uses only constructor,
allocator and tick operations to reach state 9, release the model/tail and reduce
the live count while retaining the owner. All four domain tests pass with the
same declared synthetic engine boundaries; they do not establish live-game parity.

## Current validation scope

- Original navigation: 384 x86 executions.
- Original speed / post-decoder scale: 512 x86 executions.
- Original queue, activation and modes: 1320 x86 executions, including callback
  mutations, replacement images and native divide-overflow faults.
- Original per-owner movement: 132 x86 executions, with exact numeric inputs,
  full-image hashes and ordered boundary calls.
- Lifecycle construction/allocation/configuration/cleanup/destruction: 24
  focused tests, with a bounded original-instruction RNG4 mutation probe for
  both sampled axes; not a complete native lifecycle oracle.
- Complete repository simulation suite after the numeric/RNG/script consolidation: **437 tests pass**; **50 Files/VM tests pass**.

Tests for states, commands and lifecycle are not interchangeable with an
original Windows runtime/save trace. Unknown states and cross-owner active
images remain unsupported by the per-owner API and fail closed. If an engine
callback throws, changes already performed are not rolled back.

## Reproduce

```bash
dotnet test source/OpenTP.Simulation.Tests/OpenTP.Simulation.Tests.csproj --no-restore

/home/bazzite/tools/opentpi-oracle-venv/bin/python \
  tools/flyingride_movement_x86_oracle.py --check

/home/bazzite/tools/opentpi-oracle-venv/bin/python \
  tools/flyingride_x86_oracle.py --family tour \
  --output source/OpenTP.Simulation.Tests/Fixtures/FlyingRideTourOracle.json --check
```

The movement verifier is now a checked-in, repository-relative tool: it no longer
requires the worker's external Ghidra dossier or absolute workspace paths to
locate its inputs. It verifies the embedded movement fixtures and never rewrites
them. All oracle tools admit only the documented original executable SHA-256 and
require the pinned Unicorn/pefile versions.

Remaining for real gameplay: exact FPATAN, terrain and resource/model registries,
visitor associations, timing, rendered Godot activation, save/load object restoration
and original-runtime replay. Sine/sqrt/ftol and shared RNG adapters now exist, as do
the decoded RSE bridge and an optional shared/Godot VM hook; see
`flyingride-rea-services-adapter.md` and `flyingride-rea-vm-integration.md`.
This is a substantial connected simulation reconstruction, **not yet a playable tour attraction**.
