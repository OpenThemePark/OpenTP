---
title: TOUR integration with the shared RSE VM
summary: Opt-in bytecode-to-simulation bridge, native scalar decoding and result-register synchronization, with original shipped-script startup checks.
kind: reference
status: active
audience: both
last_verified: 2026-11-07
source_paths:
  - source/OpenTP.Files/Formats/VM/RseMachine.cs
  - source/OpenTP.Files/Formats/VM/IRseTourRuntimeHost.cs
  - scripts/Runtime/VM/FlyingRideRseTourAdapter.cs
  - scripts/Runtime/VM/GodotRideVM.cs
  - source/OpenTP.Files.Tests/FlyingRideRseTourAdapterTests.cs
  - source/OpenTP.Files.Tests/RseTourDispatchTests.cs
  - OGData/Game.exe
related:
  - flyingride-rea-script-bridge.md
  - flyingride-rea-numeric.md
  - flyingride-rea-random.md
  - flyingride-rea-domain.md
---

# Actual bytecode reaches the reconstructed operations

`RseMachine` now accepts an optional `IRseTourRuntimeHost` separately from its
animation/event host. It also recognizes an existing runtime host that implements
the extension. For each TOUR instruction it supplies raw operand words and lazy
variable access through `RseTourOperands`. Existing hosts without either extension
retain the previous unsupported-opcode behavior; no simulation is auto-enabled.

`FlyingRideRseTourAdapter` lives in the Godot source tree but uses no Godot APIs.
The Files test project compiles that exact source through a link and references
the simulation library. Thus tests exercise the production adapter, not a duplicate.
`GodotRideVM.TourHost` is an explicit optional injection point; the current level
loader does not instantiate it or provide native resource/terrain registries.

The adapter accepts a context supplied per script, a map-wide registry and a
mandatory engine environment. It neither chooses an initial seed nor creates a
scheduler. A context must not be shared between unrelated script machines.

## Native token and result contracts

- The selector uses its **raw full dword**, not a variable-resolved or low-word value.
- Only high byte `0x40` identifies a scalar variable; all other tags yield a
  **sign-extended low 16-bit immediate** (`006ad380`).
- Bridge operand index zero is after the selector. Destination tag checks do not
  read their value eagerly; write-then-reload stays visible in the executing VM.
- The adapter synchronizes the VM condition/result register with context `+48`
  at supported TOUR call boundaries, then publishes the resulting value into
  VM branch flags. Unknown selectors fail before synchronization or core effects.
- Original `BRANCH_Z` reads `+48` at `006a8dac`; `BRANCH_NZ` does so at `006a8e78`.
  The integration regressions deliberately make prior TEST flags disagree with
  the query result, proving the following branch consumes the new result.
- COPY also reloads its destination into `+48` (`006a74bd–006a74dd`), after native
  low-word immediate decoding. The shared COPY handler now preserves that result
  so a subsequent non-result TOUR command does not lose it. SETLV was not assumed
  to be the same operation and was left separate.

This is not a complete revalidation of the older shared VM. Other opcode families,
variable-memory corruption, save restoration, timing and all non-TOUR engine
services retain their separate proof obligations. The supplied context is a bridge
image synchronized at TOUR boundaries, not a live mirror of every shared-VM write.
The hosted path admits valid compiler-generated variable indices; the older VM's
out-of-range variable policy is not original native memory-corruption behavior.

## Exercised paths

1. A packed-bytecode program runs through RSE parsing, the shared VM, the production
   adapter and the actual constructor/queue/control/destructor ports. It boards a
   full-width variable payload, crosses instruction slices, applies a native
   signed-low-word scalar and frees the registry entry. Construction/model/resource
   services are explicit test fixtures; RNG and numeric helpers use reconstructed
   implementations. No flight tick is simulated by this VM-only scenario.
2. A query writes the executing machine's variable, the next COPY observes it,
   and result-register branch tests cover both zero and nonzero query returns.
3. The **unmodified science, water and arabian TourRide.RSE files** each reach their
   real TOUR constructor through the shared VM. Tests pin each script SHA-256,
   supply startup variable 10 explicitly and stop immediately after creation.
   These tests use fixture construction metadata and do not claim each theme's
   actual resource registry, complete script execution or original VM timing.
4. Raw tagged selectors are not silently dispatched as their low-word commands;
   non-variable scalar tags and lazy write/read behavior are explicitly tested.

The shared-VM hook first failed with `Expected: 1; Actual: 0` before dispatch was
implemented. The result-register tests produced three behavioral REDs before
synchronization, and COPY-to-TOUR produced a separate `Expected: -123; Actual: 0`
RED before its native result store was ported.

## Original instruction corroboration

Original PE SHA-256:
`6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7`.

The script core's REA and 31 opcode executions are retained in
`/home/bazzite/Documents/repos/OpenTPI-rea-script-worker-new/`.
The computed switch blocks omitted from its retained decompilation were checked
using bounded original-PE instructions, not guessed from the shared C# runtime.

`/home/bazzite/Documents/repos/OpenTPI-rea-script-vm-integration/branch_probe.py`
replays original full VM steps for TEST → TOUR 10 → BRANCH_Z → optional COPY.
It uses the SHA/version-gated loader, guarded memory, bounded instructions and a
whitelist of native targets; no Windows process or external game services run.
The zero completion case jumps from word 5 to word 10 and preserves marker zero.
The nonzero case falls through to word 7 and copies marker 99. The trace also
confirms COPY updates native `+48`; subsequent bridge synchronization has its own
managed regression. This does not establish whole-VM parity.

```sh
dotnet test source/OpenTP.Files.Tests/OpenTP.Files.Tests.csproj --no-restore

dotnet test source/OpenTP.Simulation.Tests/OpenTP.Simulation.Tests.csproj --no-restore

dotnet build OpenTP.csproj --no-restore
```

The Godot project compiled successfully with three warnings in unrelated
MusicPlayer/LevelLoader.MeshSpawning code. No game launch or rendered flight is
claimed by that build.
