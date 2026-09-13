---
title: Runtime Roadmap
summary: Runtime roadmap covering visual parity and the new reusable gameplay simulation foundation.
kind: project
status: active
audience: both
last_verified: 2026-09-13
source_paths:
  - scripts/Runtime
  - source/OpenTP.Files
  - source/OpenTP.FileTools
  - source/OpenTP.Simulation
  - source/OpenTP.Files/Formats/VM/RseFile.cs
  - source/OpenTP.Files/Formats/VM/RseProgram.cs
  - source/OpenTP.Files/Formats/VM/RseMachine.cs
  - scripts/Runtime/VM/GodotRideVM.cs
  - source/OpenTP.Files.Tests/RseMachineTests.cs
related:
  - ../summary/current-state.md
  - ../concepts/rendering-order.md
  - ../concepts/animation-system.md
  - ../projects/godot-runtime.md
  - ../projects/open-tp-files.md
  - ../formats/rse-scripts.md
---

# Runtime Roadmap

## Purpose

Capture where OpenTP stands now, what has already been delivered, and what should come next to reach gameplay-exact Theme Park Inc behavior with an adaptable Godot presentation layer.

Gameplay's critical path is the deterministic simulation core. Mesh, animation, and presentation remain a parallel visual track; they cannot define simulation rules or delay executable-backed gameplay reconstruction.

## Responsibilities

- Summarize the highest-value work that is already done.
- Identify the major gaps still affecting visual/runtime fidelity.
- Propose a practical execution order so work stays focused instead of spreading across too many partial systems.

## Entry Points

- `scripts/Runtime/Loading`
- `scripts/Runtime/Rendering`
- `scripts/Runtime/Animation`
- `scripts/Runtime/VM`
- `source/OpenTP.Files/Formats`
- `source/OpenTP.FileTools`
- `source/OpenTP.Simulation`

## Dependencies

- `OpenTP.csproj`
- `source/OpenTP.Files/OpenTP.Files.csproj`
- original game data under `OGData/Data`
- FileTools for inspection and regression verification
- Ghidra notes/scripts for executable-side confirmation when semantics are uncertain

## Build / Test

```bash
dotnet build OpenTP.csproj
dotnet build source/OpenTP.FileTools/OpenTP.FileTools.csproj
dotnet test source/OpenTP.Files.Tests/OpenTP.Files.Tests.csproj
dotnet test source/OpenTP.Simulation.Tests/OpenTP.Simulation.Tests.csproj
python3 tools/validate_docs.py
```

## Current State

The project is no longer at the "can we load anything?" stage. The runtime can boot levels, load major asset families, render terrain and objects, bind a meaningful subset of animation data, execute shared RSE bytecode, and inspect many assets through FileTools.

It also now has a first gameplay-domain layer: the exact fixed-step scheduler/timing save transformation, auditable economy transactions, and isolated ports of confirmed advisor-queue, visitor-score, staff-candidate, and RNG arithmetic are independent from Godot and covered by focused tests. Callback bodies and incomplete call chains remain disconnected.

The main shift now should be from broad format coverage to correctness and parity. The biggest remaining risks are not "missing every system"; they are "systems exist but still need to behave like the original game."

## What We Already Did

- Established one primary runtime path in Godot and one primary parser layer in `OpenTP.Files`.
- Moved format knowledge into maintained parser families instead of scattering decoding across runtime-only code.
- Landed shared WAD, texture, MD2, HMP, RSE, sign, save, sound, sprite, and particle parsing for the currently supported families.
- Reworked level loading so category scans, per-WAD install policy, runtime attachment wiring, and interactor binding live in dedicated helpers instead of one giant loader blob.
- Brought terrain/floor rendering to a usable state with per-tile ground, terrain-snapped corners, and better park underlay behavior.
- Fixed major mesh-placement issues around mixed-origin models, child-basis inheritance, helper-node collapse, supplemental attachment placement, and preview-model selection.
- Brought compact MD2 animation playback, HMP-driven state stepping, texture-swap animation, runtime animation inspection, and advisor preview tooling into active use.
- Moved RSE decoding and execution into shared `OpenTP.Files` types, added real corpus tests, and wired FileTools and the Godot runtime to the same decode/runtime core.
- Fixed TPC/FPC sprite decoding enough for real runtime/FileTools use and documented the current working interpretation of the sprite family.
- Set up canonical docs plus an Astro docs site so implementation knowledge is easier to preserve.
- Added `OpenTP.Simulation` for address-backed isolated ports. Removed or disconnected the generic ledger, guessed build/path/land debits, invented monthly accounting, advisor notifications, staff movement, and hiring behavior.

## Priority Order

1. Build the authoritative deterministic simulation spine: tick order, state ownership, RNG ownership, save/load, and original-executable traces.
2. Close the economy loop from proven transaction producers through accounting periods, loans, payroll, and bankruptcy.
3. Port visitor population, navigation, queues, decisions, and post-transaction state machines.
4. Port the complete staff pool and staff AI lifecycle, then rides, maintenance, and research.
5. Finish advisor callbacks after their economy/visitor/staff/ride dependencies exist.
6. Continue mesh, animation, RSE, terrain, sign, sprite, and audio work as a parallel presentation/runtime track.
7. Expand lower-priority formats only when required by a faithful vertical slice.

## Gameplay Gate 1: Deterministic Simulation Spine

### Done

- `GameLoop_Update` fixed-step control flow at `006a501c`–`006a50fb` is ported in isolation.
- The signed 2000 ms catch-up clamp, 31 ms increments, mode/pause gate, exact callback order, cadence timestamps, unsigned three-batch limiter, and later reset are covered by tests.
- The three-read initialization and successful nine-record timing save/load rebase are ported.
- The guarded eight-tick path to `GameTime_UpdateCalendar` is identified; its exact post-conversion `day → month → year` event and side-effect order is ported in isolation.
- The month bus is an unsigned-entity-ID-ordered set, and per-employee payroll orchestration is ported through its finance debit/statistics/salary-effect boundary.
- The ride/stall month receiver is ported through its exact prior-history debit, six 144-entry statistics rollovers, finance withdrawal, and global cost accumulator.
- The staff-event manager's six-category monthly strike cadence is ported through its full strike-decision boundary; the complex decision/state machine remains disconnected.

### Still To Do

- Recover the state ownership and complete bodies behind each scheduled callback.
- Establish one shared deterministic state container, including both known RNG streams and their call ownership.
- Build an original-executable trace harness with per-tick event/state hashes.
- Reproduce funny-time/FILETIME conversion failure behavior and message-bus receiver registration before connecting the proven lower-frequency calendar dispatch.
- Prove partial save-stream failure behavior before claiming byte-level save writer compatibility.

### Exit Criteria

- Identical initial state and commands produce matching per-tick traces against `Game.exe`.
- Save/reload resumes without changing the subsequent event or RNG sequence.
- Godot sends commands to and renders snapshots from the simulation; it does not own gameplay rules.

## Phase 1: Mesh Display Correctness

This should stay the top priority because every later system is harder to judge if meshes are still placed, rotated, skinned, or textured incorrectly.

### Done

- Shared MD2 hierarchy composition is active.
- Translation-only vs parent-basis child links are distinguished.
- Hidden helper nodes are collapsed into visible mesh locals.
- Mixed-origin `base...` footprint normalization is in place for several known bad families.
- Static child-body quarter-turn bases are preserved instead of being flattened away.
- Supplemental meshes can use full transform-delta anchoring.
- FileTools and runtime behavior are closer to one another than before.

### Still To Do

- Build a targeted mesh regression list for known troublesome assets across rides, kiosks, gates, advisor assets, and fixed features.
- Verify mesh-material binding against real texture families where models still appear visually wrong even when transforms are correct.
- Audit remaining hierarchy edge cases where helper collapse, parent basis, or root normalization may still be over-correcting or under-correcting.
- Add stronger side-by-side verification between FileTools preview and runtime spawn for the same assets.
- Introduce a repeatable "known bad mesh pack" test set so fixes stop regressing.

### Exit Criteria

- Representative problematic assets render with stable placement and orientation in both FileTools and the runtime.
- New mesh fixes stop requiring one-off per-asset hacks unless the asset family is genuinely unique.
- The remaining visual problems are mostly animation/state driven rather than static mesh placement failures.

## Phase 2: Animation Correctness

Once meshes are trustworthy, animation becomes the next highest-value area because many objects already load but still do not move the way the game expects.

### Done

- Compact MD2 companion parsing/playback exists.
- Late-binding against `qickload.txt` order is supported.
- `m`-suffix companion looping works.
- Transform-track loop/seek timing now follows authored track ranges.
- HMP-backed assets can animate through the shared runtime controller path.
- Fixed features auto-play their bound compact animations.
- Texture-swap animation and debug inspection are in place.

### Still To Do

- Build an explicit animation parity matrix by asset family: rides, shops, features, obstacles, advisor, and intro/camera sequences.
- Verify which assets depend on compact MD2 only, HMP only, HMP + compact MD2, or RSE-triggered state changes.
- Finish the cases where animations technically bind but still do not start, sequence, or loop like the original game.
- Improve diagnostics for "loaded but visually inert" assets so the failure mode is obvious: missing companion, missing HMP state, unresolved target stem, blocked trigger, or unsupported runtime opcode.
- Add scene-visible regression tests for at least a few representative animated assets instead of relying only on parser/unit tests.

### Exit Criteria

- The main showcase animated assets visibly move in the runtime without manual intervention.
- We can explain, per asset family, why an animation does or does not play.
- Remaining animation gaps are isolated edge cases rather than broad uncertainty.

## Phase 3: RSE Behavior Parity

RSE should remain a top-three priority because it is the control layer that turns many loaded objects from static decoration into behaving rides/features.

### Done

- Shared `RseFile`, `RseProgram`, and `RseMachine` core exists.
- FileTools uses the shared decoder for annotated disassembly.
- The Godot runtime hosts the shared VM through `GodotRideVM`.
- Parser and VM regression tests exist.
- Real-asset corpus coverage exists for camera/install1/test assets.
- Known `EVENT` behavior for intro dialog and camera sequencing has been verified.
- Typed instruction decode, operand decode, and branch-target mapping are already covered in the shared parser/test path.
- Common wait/timing and animation/event host dispatch behavior is already covered in `OpenTP.Files.Tests`.

### Still To Do

- Implement or verify the still-stubbed gameplay/system opcodes.
- Expand host-side bindings for object, audio, lighting, and other game-visible side effects.
- Document concrete RSE/HMP fallback cases asset by asset instead of treating them as one generic animation bucket.
- Add runtime scenario tests where RSE causes visible state changes in scene objects, not just interpreter-state assertions.
- Continue executable-side verification for opcodes whose semantics are still inferential.
- Expand the representative `.rse` asset corpus beyond the current camera/install1/test set so rides, shops, obstacles, and loop/event edge cases stay covered.
- Verify the runtime meaning of currently partial opcode families such as limbo, child-object, bounce, walk, lighting, and audio-side effects.
- Confirm where `TRIGANIM`, `TRIGWAITANIM`, `WAITANIM`, `WAIT4ANIM`, `LOOPANIM`, and `FLUSHANIM` still need runtime-host specialization beyond the current shared `HmpAnimator` bridge.

### Exit Criteria

- Representative rides/features driven by RSE visibly behave correctly in-scene.
- The most common opcodes are implemented with confidence rather than stubs.
- RSE is no longer one of the main reasons an object appears static or incomplete.

### Verification Path

- Parser regression:
  - decode `.rse` assets through `RseFile` and `RseProgram.Decode()` and verify string tables, variable tables, opcode count, operand kinds, and branch targets.
- Shared VM regression:
  - run `RseMachine` against small focused programs that cover arithmetic, branch loops, wait timing, and host callbacks.
- Disassembly regression:
  - compare FileTools annotated disassembly output against known-good decoder output because FileTools and runtime now share the same decode path.
- Runtime scenario regression:
  - place representative rides/features/obstacles in-scene and confirm that RSE actually produces visible animation or event-driven state changes.
- Manual verification:
  - use FileTools plus executable-side notes when semantics are still uncertain, especially for event-heavy or side-effect-heavy scripts.

## Phase 4: Visual/Runtime Polish

After meshes, animation, and RSE are in a stronger place, the next pass should focus on the systems that improve overall fidelity but are less foundational.

### Candidate Work

- Terrain texturing parity from `base.lnd` and related control inputs.
- Better sign text parity and eventual `.bf4` font support.
- Full sprite animation semantics for `.esp`.
- Better audio progression logic instead of simple sequential playback.
- Cleaner docs-site theme and deployment workflow.

## Phase 5: Lower-Priority Expansion

These matter, but they should not preempt the core runtime-fidelity path above.

### Candidate Work

- `.cos`, `.mtr`, `.tgq`, and other less-complete format families.
- Runtime particle playback beyond `.plb` inspection.
- Broader save/edit tooling.
- More complete editor-style workflows once the runtime itself is more trustworthy.

## Recommended Immediate Plan

If we want the next stretch of work to produce the most visible progress, the short list should be:

1. Create a curated regression set of visibly broken or suspicious mesh/animation/RSE assets.
2. Finish mesh-display correctness for that set first.
3. For the same assets, document whether motion depends on compact MD2, HMP, RSE, or a combination.
4. Fix the missing runtime bindings and semantics that keep those assets static or wrong.
5. Add regression checks in tests and FileTools previews so the same issues do not come back.

For the RSE slice specifically, treat these as the first concrete follow-ups once the regression set exists:

1. Expand the current real-asset corpus with more ride/shop/obstacle scripts.
2. Close the most common still-stubbed opcodes that block visible scene behavior.
3. Add at least one Godot-level scenario test where an RSE-driven object visibly changes state.
4. Record per-asset HMP fallback cases so we stop guessing whether a failure is script-side or animation-side.

## Non-Goals For Now

- Chasing every obscure format family before the main runtime path looks right.
- Building a full editor workflow before runtime fidelity is convincing.
- Spending large effort on docs-site polish while core runtime assets are still visibly wrong.
