---
title: FlyingRide REA movement dispatcher reconstruction
summary: Per-island states 1 through 9, integer kinematics, ordered native boundaries, and original-instruction differential fixtures for 006b25f0.
kind: reference
status: active
audience: both
last_verified: 2026-11-07
source_paths:
  - OGData/Game.exe
  - source/OpenTP.Simulation/FlyingRides/FlyingRideMovementCore.cs
  - source/OpenTP.Simulation.Tests/FlyingRideMovementCoreTests.cs
related:
  - subsystem-flyingride.md
  - flyingride-rea-navigation.md
  - flyingride-rea-lifecycle.md
---

# FlyingRide movement: `006b25f0`

## Delivered scope, not whole-game parity

`FlyingRideMovementCore.TickIsland(owner, image, environment)` reconstructs the
**per-present-owner body** of `006b25f0`, including its twenty-slot scan, all
nine recognized dispatcher cases, shared integer movement, pairwise avoidance,
and ordered calls to explicit native-service boundaries. It uses the existing
`FlyingRideNavigationCore` orbit and loiter implementations rather than a second
copy of those algorithms.

This is not a self-contained original-game tick. The native outer scan reads
`00b8ec24[1..99]` in order and skips null owners; this entry point receives **one
already-resolved owner**. Registry iteration, Godot scheduling, actual x87
numeric adapters, native table acquisition, animation/resource services and
lifecycle adapters are not wired here. No engine call or resource is replaced
with an invented default. The existing navigation note's statement that the
1–9 dispatcher remained separate predates this per-owner reconstruction; its
other integration limitations still apply.

Unsupported input images fail before this method changes any bytes or calls
an engine service:

- A dispatcher value outside `0..9`. The original has a default path into the
  shared integrator; that malformed/unknown-state path is deliberately not
  exposed as supported gameplay.
- A nonzero-state slot whose owner word differs from the supplied owner. The
  native orbit helper resolves `slot[0]` through the global registry. Using the
  current island in that situation would silently select the wrong origin.
  Cross-owner lookup requires a future registry-aware implementation.

This preflight is a conservative API restriction, not a claim that the original
performs these checks. Supplied lifecycle callbacks must create valid,
owner-consistent slots. Exceptions thrown by a supplied service are not rolled
back, just as the native code is not transactional.

## Retained REA provenance

The first inspected file,
`/home/bazzite/Documents/repos/OpenTPI-rea-navigation-verified/movement.json`,
is a **summary view**, not the full dossier. Its parent is:

`ev_b9859fc63d94c73c3f8a4535abd5f1fef67346967ddb749c5411a9a227402395`.

The complete parent record was recovered from the same directory's
`evidence.json` bundle, projected to its pseudocode and assembly, and retained
outside the repository at:

`/home/bazzite/Documents/repos/OpenTPI-rea-movement-worker/retained-movement.json`.

That record includes 1,800 assembly records and 251 basic blocks. Its high
p-code value-flow facet is truncated; no completeness claim is made for that
facet. The reconstruction uses the complete retained pseudocode and instruction
listing, not the summary's metadata as if it were a body. No duplicate Ghidra
analysis was needed. The original executable and canonical project were not
modified, and `Game.exe` was never launched.

Executable SHA-256:
`6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7`.

## State image and instruction order

The island remains the existing `0x122c` raw image. Slot `i` starts at
`island + 0x5c + i*0xe4`; the state DWORD is slot `+0x80`, **island `+0xdc`
for slot zero**, not slot `+0x5c` confused with its position.

| Slot-relative offset | Observed use in this routine |
|---|---|
| `+0x00` | Owner-table index consumed by navigation helpers |
| `+0x04..0x0c` | Current XYZ |
| `+0x10..0x18` | Three orientation cells |
| `+0x1c..0x30` | Six-word pre-dispatch position/orientation snapshot |
| `+0x4c..0x54` | Target XYZ |
| `+0x58..0x60` | Committed/previous target XYZ |
| `+0x64`, `+0x6c` | Integrated X/Z step |
| `+0x70` | Turn accumulator |
| `+0x74` | Vertical accumulator |
| `+0x78` | Smoothed movement speed |
| `+0x7c` | Requested speed term |
| `+0x80` | Dispatcher state |
| `+0x84` | Countdown, decremented after dispatch |
| `+0x8c` | Signed association cell used by landing/retirement gates |
| `+0xb4`, `+0xb8` | Retirement and alternate-animation gates |
| `+0xbc` | Approach angle |
| `+0xe0` | Opaque engine handle, replaced by boundary return values |

`006b260f–006b2621` calls `006b2080` when the current-count cell at island
`+0x0c` is less than the requested-count cell at `+0x00`. The scan sees slots
created by that callback. `006b2650` onward snapshots six words before dispatch.
Higher slots receive the retirement flag when requested count is below current
count and current count exceeds one; slot zero is exempt.

The state labels below describe observed transitions, not recovered source
identifiers:

| State | Reconstructed behavior |
|---|---|
| 1 | Halves orientation cell `+0x14`; always resolves selector 10, adjusts a present handle by 80; gated launch consumes RNG, sets countdown/speed, and computes the launch target. Repeated terrain queries and the 14000 floor remain ordered. |
| 2 | Animation 4 and amount 15; at target altitude clears the island approach gate, selects state 3 or 4, and initializes the previous-target grid using the asymmetric negative-multiple rule. |
| 3 | Animation 5/9 and amount 30/60; alternate mode may expire the countdown and halve requested speed. Expiry/retirement enters state 4, invokes loiter planning, then forces target Y to 14000. Otherwise only a near target invokes the planner. |
| 4 | Cruise services; a near target enters state 8 with orbit planning, or state 9 with exactly three ordered RNG calls selecting a map-edge escape target and doubled requested speed. |
| 5 | Cruise services; a near target enters state 6 and computes the short approach. A subsequent retirement/no-association gate can override that transition to state 4, reset target Y and clear the island approach gate. |
| 6 | Cruise services; near-target transition to state 7 copies the island XYZ and selects full or half requested speed using island `+0x4c`. |
| 7 | Above the island Y, animation 6 and amount 30/60. At/below it, clamps Y, enters state 1, sets island `+0x3c`, clears three cells, negates a positive association, and selects animation 3/amount 80. |
| 8 | Cruise services; retirement can advance orbit and force target Y. A separate proximity test can advance orbit again. Acquiring island `+0x2c` computes an angle through the native FPATAN boundary or uses island `+0x40`, then selects state 6 or 5 and the short/sixfold approach. |
| 9 | Cruise services; a near target writes state zero before calling `006b5000`. **The shared integrator still runs after removal**, using whatever image that callback leaves. |

## Shared kinematics

Instruction ranges `006b3637–006b3b98` implement:

- Wrapped signed 32-bit arithmetic and truncation toward zero, including
  the power-of-two divisions represented by signed-bias instruction sequences.
- Speed damping by `500/1024` in resulting state 1, otherwise `900/1024`;
  turn damping by `31/32`; countdown decrement; ordered requested-speed gain.
- Heading-table-based horizontal movement before avoidance and steering.
- Each higher-index nonzero/non-1 slot is tested once. Horizontal proximity and
  vertical separation apply speed/vertical avoidance; a separately recomputed
  3-D distance applies the `+500` separation and opposite `1000` orientation
  impulses. Later slots are mutated **before their own tick and snapshot**.
- Wrapped target-angle steering with the unusual subtraction of **4095**, not
  4096, for the upper half of the 12-bit angular difference.
- State-7 descent using post-movement horizontal distance and a 32/64 scale;
  other flight states use the clamped vertical accumulator, distance-sensitive
  gain and damping. Banking uses nearest 12-bit wrap and seven-to-one smoothing.
- State-1 positive pitch relaxation by 50; final handle-position update after
  signed XYZ `/300` conversion (`006b3b98–006b3bf5`).

Distance inputs are **not** unbounded Euclidean doubles: coordinate differences
wrap as signed DWORDs, each is divided by 32 before squaring, and squares/sums
wrap again before the x87 boundary. The core does not substitute `Math.Sqrt`
or `Math.Atan2` for original extended-precision evaluation.

## Required native boundaries

`IFlyingRideMovementEnvironment` extends the existing navigation environment.
Map getters and numeric table/math operations must be pure and stable for one
tick; engine callbacks may mutate the supplied image in the original order.

| Boundary | Executable source / required result |
|---|---|
| Population | `006b2080`, called before slot iteration |
| Animation | `006b2470(owner, slot, animation, 0, flag)` |
| Opaque selector lookup | `00409db3 → 006b0cd0(island[0x15],10)`, called even without a handle |
| Opaque handle adjustment | `0040881e → 00652390`, returned handle stored at slot `+0xe0` |
| Opaque handle position | `0040c63a → 00652c40`, returned handle stored at slot `+0xe0` |
| Slot removal | `006b5000`, after writing state zero |
| Table values | DWORD reads through `00b8ebf4`, caller masks indices to 12 bits |
| Square root | Signed-DWORD `FILD`, `FSQRT`, original `0086fab0 __ftol`, signed low EAX |
| Angular conversion | `FPATAN(z,x)`, multiply by the original double at **`0093f270` or `0093f280`**, original `__ftol`, signed low EAX |
| RNG/clearance/terrain | Existing navigation contract: signed RNG, ordered clearance calls, terrain after native `__ftol` before multiplying by 300 |

In particular, the port does not guess either angular multiplier, synthesize a
sine table, name a resource from its numeric selector, or silently provide an
engine service. A mutation test checks that an animation callback changing the
alternate-animation flag does **not** retrospectively change the selected
30/60 adjustment branch. The native branch choice precedes that callback.

## Differential verification and TDD

The tests embed **132 original-instruction fixtures** because this task permits
only the new core, its new test file, and this new document—not an additional
repository fixture file. Goldens come from the SHA-bound original PE executing
in Unicorn 2.1.4 x86-32, using the existing oracle's checked PE loader and pinned
pefile 2024.8.26. The external generator executes `006b25f0` itself and the real
orbit/loiter helpers and `__ftol`, with a bounded instruction whitelist.

Each case compares the SHA-256 of the **entire post-image**, ordered engine
calls, all table indices, sqrt inputs, and angular inputs/scale-address choice.
Angular callback results are recorded from the actual native instruction run,
not calculated by a duplicate C# angle algorithm. Fixture sqrt uses bounded
native-matched integer results; this does not establish a production .NET x87
replacement. Synthetic constant/varying table data, RNG, terrain/clearance,
resource results, animation/population mutations and removal are declared
fixtures, **not original implementations of those services**.

Coverage includes all entry states, near/far targets, slot zero and slot 19,
negative coordinates, signed-overflow stress, repeated terrain calls, mode-3
expiry, both escape axes, late-slot retirement, collision ordering, callback
mutation and population creating a late active slot. This is bounded
conditional parity, not exhaustive inputs, whole-game runtime observation or
all engine-side effects.

The development runs retained red failures for each functional dispatcher
slice before enabling its implementation, including a separate native-backed
callback-mutation regression. The initial missing API compilation was followed
by a throwing skeleton and an actual red assertion/exception run before the
first behavior. Focused verification finishes with **135 passing tests**:
132 original-instruction cases plus inactive-byte preservation and two
fail-before-mutation contract tests.

External evidence and runnable isolated test project:

`/home/bazzite/Documents/repos/OpenTPI-rea-movement-worker/`

- `retained-movement.json`, `movement.c`, `movement.asm`: retained REA record and projections.
- `oracle.py`, `oracle-verified.json`: original-instruction generator and complete outputs, including changed DWORDs and full-image hashes.
- `MovementTests.csproj`: links only the core, existing state/navigation files and new tests; avoids other workers' transient incomplete tests.
- `red-*.log`: recorded TDD failures; final project tests also run in the normal repository suite.

Final verified runs:

```text
/home/bazzite/tools/opentpi-oracle-venv/bin/python /home/bazzite/Documents/repos/OpenTPI-rea-movement-worker/oracle.py --check
# 132 original-instruction cases regenerated and matched; verified: true

dotnet test /home/bazzite/Documents/repos/OpenTPI-rea-movement-worker/MovementTests.csproj --no-restore
# 135 passed, 0 failed

dotnet test source/OpenTP.Simulation.Tests --no-restore
# 333 passed, 0 failed (includes concurrently added sibling work)
```

The exact final TRX reports are retained under the external evidence directory's
`results/movement-final.trx` and `results/repository-final.trx`. During TDD,
sibling workers' temporary incomplete tests initially blocked the shared test
project; the linked isolated project allowed work to continue without editing
their files. The final normal project run passed.

`tools/validate_docs.py` still reports pre-existing frontmatter failures in
`subsystem-camera.md`, `subsystem-rse.md`, and
`docs/reverse-engineering/tpw-hoardings-and-land-buying.md`; it reports none for
this new document. No existing repository files were edited, staged or committed
by this movement task.

No original game process, OS API, Claude Code session, resource manager or
terrain engine is launched by this oracle. Its engine call hooks are explicit
fixtures; they are not evidence that the unavailable services were ported.

## Remaining obligations

1. Supply the actual numerical/table and engine adapters above; no production
   environment implementation is included here.
2. The parent consolidation supplies `FlyingRideDomainCore.TickAll` for the
   ordered `1..99` registry scan and `FlyingRideDomainEnvironment` for the proven
   lifecycle/animation callbacks. Godot scheduling is still absent. Cross-owner
   images still require registry-aware navigation rather than the fail-closed contract.
3. Verify real lifecycle/animation/resource side effects together with movement;
   tests cover declared mutations, not every unavailable service effect.
4. Extend original-instruction and real-runtime coverage before asserting
   whole-game parity. The REA high-p-code truncation and lack of whole-game
   runtime evidence remain limitations.
