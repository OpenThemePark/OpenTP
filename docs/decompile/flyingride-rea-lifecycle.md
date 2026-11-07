---
title: FlyingRide REA lifecycle core
summary: Evidence-backed IslandSim construction, first-free slot allocation, ordered resource cleanup and destruction, with explicit unimplemented service boundaries.
kind: reference
status: active
audience: both
last_verified: 2026-11-07
source_paths:
  - OGData/Game.exe
  - source/OpenTP.Simulation/FlyingRides/FlyingRideLifecycleCore.cs
  - source/OpenTP.Simulation.Tests/FlyingRideLifecycleCoreTests.cs
related:
  - subsystem-flyingride.md
  - flyingride-rea-navigation.md
---

# IslandSim lifecycle core

## Provenance and scope

Static REA/Ghidra function dossiers, including pseudocode and instruction listings,
are the authority for this port. The target is the x86 PE `OGData/Game.exe`, SHA-256
`6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7`.
No game executable was launched. No original-runtime or lifecycle x86-oracle trace
was acquired; these are source-evidence-derived tests, not a whole-game parity claim.

The batch helper `tools/rea/native-batch.mjs` opened the existing project through
REA's read-only private-copy route with Ghidra 12.1.4. Original analysis completeness
and settings remain unknown; the project can contain earlier annotations. Each
batch exported its evidence bundle and read back the exact exported JSON.

Raw evidence is outside the repository:

- `/home/bazzite/Documents/repos/OpenTPI-rea-lifecycle-20261107-worker/`:
  four requested dossiers, target identity, manifest and `evidence.json`.
- `/home/bazzite/Documents/repos/OpenTPI-rea-lifecycle-20261107-worker-callees/`:
  only the necessary `007cbb70`, `006b2470`, `007cbb90` direct-callee dossiers,
  target identity, manifest and `evidence.json`.
- `/home/bazzite/Documents/repos/OpenTPI-rea-lifecycle-20261107-worker-unknowns/`:
  exported explicit external-service/runtime-equivalence Unknown.

| Address | Evidence ID | Implemented boundary |
| --- | --- | --- |
| `006b1f40` | `ev_b588512141e4d512f493d9c81f3263831bad7f86d7481306d4c84c7132ac818a` | `CreateIsland` |
| `006b2080` | `ev_fe78b71b29838d4e1a8650b1665b380d3d0645fff628b86bec4cb522d5274ffa` | `AllocateSlot` |
| `006b5000` | `ev_171e54d48179239fca7193a7dc67f8fba039989270c4ba7fa4ce6aede4dad3d0` | `CleanupSlot` |
| `006b57b0` | `ev_26d3e7ec62fb589369dc239d0f6e820fd7d0cdf4938f2f7c225eedcfbb409a0e` | `DestroyIsland` |
| `006b2470` | `ev_66eb64853bfed2ee3e731e541d54033aa5426f8897cf80bf7291829e5d112ad2` | `ConfigureSlotModel` |
| `007cbb70` | `ev_75312b2ec5df87f4dbd2c8d1136478ce47b6eda1ad7c9fd7511c5e9b9892051a` | malloc-image injection; not calloc |
| `007cbb90` | `ev_39d71172cc7e7095707717adbb3abda222747f6ad463a199b6a9ca6020e55a22` | ordered external image-release callback |

## Construction: `006b1f40`

The table base is `DAT_00b8ec24`. Index 0 is not allocatable: search 1 through 99
in ascending order, return -1 without allocating when full. Publish the supplied
allocation image into the selected entry before initializing it. The malloc
wrapper `007cbb70` calls `_malloc`, not a clearing allocator. Consequently,
`CreateIsland` requires an injected `FlyingRideIslandState` allocation image;
it does not infer that otherwise-unwritten bytes were originally zero.

The constructor writes these island-relative cells in executable order:

- Position X/Y at `+14/+18`; `+20/+24 = 1024`; position Z at `+1c`.
- `+40 = wrap32(1024 - parameter6)`; the low ushort at `+58 = type` (the upper
  two bytes remain unchanged); `+4c = mode`; `+54 = template`.
- `+00/+04 = 1`; `+0c = 0`; `+10 = 300`; `+3c/+44 = 0`;
  `+2c/+38 = 1`; `+48 = 0`.
- Clear only the 20 slot-state DWORDs `island+dc + i*e4`, then write `+28 = 300`
  and `+50 = 5`, and invoke the real slot-allocation core.
- After allocation: `+30 = 5000` when `+4c == 0`, otherwise 2500; `+34 = 1`.

The executable's failed-malloc path proceeds to a null dereference after skipping
initialization. The managed adapter explicitly throws `NotSupportedException`;
it does not invent successful construction, a recoverable -1 status or rollback.

## Slot allocation: `006b2080`

Slot base is **island+5c**, stride **e4**, count **20**. Search the first slot with
slot-relative `+80 == 0`; a full array returns false without RNG or service calls.
All offsets below are slot-relative:

1. Clear `+e0`; write owner index at `+00`; clear `+18/+14/+74/+70/+78`.
2. Consume RNG #1; use the x86 wrapping absolute-value operation, preserving
   `INT_MIN`. Delay is signed `abs32(rng) % 100 + island[28]`, with wrap32 addition.
   Clear `+64/+68/+6c`; state `+80 = 4`; clear `+b8/+b4/+8c/+c4`;
   `+c8 = 1`; `+c0 = 0`; target Y `+50 = 14000`; delay at `+7c`.
3. RNG #2 chooses which axis is sampled by its absolute-value low bit. RNG #3
   supplies `wrap32(abs32(rng)*100) % wrap32(max-min) + min`. Store that coordinate
   **before** RNG #4, which chooses the other coordinate's `min-45000` or
   `max+45000`. The bounds are explicit inputs corresponding to
   `DAT_009d94b8/b4/c0/bc` (minX/maxX/minZ/maxZ).
4. Copy the spawned target into position `+04`; clear `+84`; committed target
   `+58` gets `(wrap32(x-20000),14000,z)`; increment island `+0c`; set
   `+cc/+d0/+d4 = -1`.
5. Create the external resource using island `+54` and each position component
   divided by 300 with signed truncation toward zero; store the returned handle
   at `+e0`. Then consume RNG #5 and store `abs32(rng)` at `+d8`.
6. If the incremented island count is 1, change state to 1, overwrite position
   with island position, clear `+7c`, copy island `+40` to `+10`, set island `+3c=1`.
   **Resource creation used the pre-overwrite spawn position.**
7. Acquire the model through the explicit type/registry boundary; store its handle
   at `+c0`; call `ConfigureSlotModel(...,0,0,0)`; enumerate category `0x80`
   ordinals 1 onward until -1, then store successful count at `+dc`.

Unknown/unwritten cells are retained. No attempt limit, fallback bounds, extra RNG
call, fixed handle or fabricated model-part count is supplied.

`ConfigureSlotModel` reproduces `006b2470`: zero model handle or equal cached raw
triple returns without effects. Otherwise call configuration with the third value
normalized to 0/1, then cache the original raw triple at `+cc/+d0/+d4`. Its external
configuration contract retains the native fixed scale bits `3f800000` and final 0.

## Cleanup and destruction

`CleanupSlot` (`006b5000`) releases nonzero `slot+c4` through `00659300`, clears it,
then calls `004c46f0` with `slot+c0` **even if zero**, clears that handle, decrements
island `+0c` with wrap32, releases nonzero `slot+e0` through `00652cb0`, and clears
it. Repeated native zero stores are retained. It **does not clear slot state**,
reset arbitrary other bytes, or make a repeated cleanup safe/idempotent.

`DestroyIsland` (`006b57b0`) ignores indices <=0, >=100 or absent entries. It scans
slots in ascending order, processing only nonzero `slot+80`. For each active slot,
iterate `remaining = abs32(slot+8c)` down to 1. With nonzero `slot+dc`, calculate
signed `wrap32(slot+d8 + remaining) % slot+dc + 1`. With nonzero model handle,
lookup category `80` at that ordinal; remove the returned part only if not -1.
Then invoke `CleanupSlot`. After all 20 slots, call image release while the table
entry still points to the image, then clear that entry. Inactive slots' stale
handles are not released merely because they are nonzero.

## External contracts and exact limits

`FlyingRideLifecycleBoundary` methods throw `NotImplementedException` by default;
there are no implicit no-op services. The caller must supply actual implementations
or deliberately controlled test fixtures:

- `NextRandom`: the real ordered ParkMap RNG stream, not a seeded replacement.
- `CreateResource`: native `00657950(template,0,DAT_00ae0134,0,x/300,y/300,z/300)`;
  registry/context ownership is outside this port.
- `CreateModel`: dereference type table `DAT_00aa18b0[type*5]`, ushort `+16`,
  call `0043c700`, read returned object `+610`, then call `004c3710` with
  `(descriptor,101,0,0,0,0,0,0,-1,0)` (101 is hexadecimal). This ordered external
  acquisition chain is one explicit callback contract, not reconstructed internals.
- `ConfigureModel` resolves the native model-table entry for `004df610`.
- `FindModelPart` resolves `DAT_00a327a4[model]` for `0049a3d0`;
  `RemoveModelPart` resolves that table entry's `+8` for `0049a820`.
- Release callbacks retain the distinct `00659300`, `004c46f0`, `00652cb0`
  resource identities; the image-release callback represents `007cbb90`.

These external service implementations, registry ownership semantics, original
allocator bytes, whole-runtime behavior, save/load integration and Godot wiring
remain **unimplemented here**. No undocumented gameplay meaning is assigned to
raw numeric fields. Callbacks must not replace the island table or re-enter the
core during an operation; this adapter does not claim general native reentrancy.
Exceptions do not trigger invented rollback. Invalid slot inputs throw the existing
managed slot guard; native invalid-pointer fault behavior is not emulated. Division
faults and pathological native loops are not repaired with gameplay defaults.

## Verification

The independent review found and corrected a second allocation ordering issue:
the fourth RNG callback can mutate the sampled target triple. Instructions
`006b2206–006b2229` reload that triple for position and committed coordinates;
resource arguments subsequently read position and divide signed components by
**300** (not a shift). Six mutation regressions failed before the correction and
now pass. The focused lifecycle suite passes **24 tests**. A SHA-bound native
Unicorn probe verifies both sampled axes and a Y-component mutation at this
boundary. Reproduction script, native results and RED/GREEN logs are retained in
`/home/bazzite/Documents/repos/OpenTPI-rea-lifecycle-20261107-worker/rng4-reread/`.
The final consolidated repository suite passes **351 tests**; the earlier counts
below describe the initial lifecycle implementation only.

Test-first slices were exercised before their production implementations: missing
API/type compile reds for initial cleanup, allocation and constructor; runnable
missing-method assertion reds for destruction and full `006b2470` setup. The
allocator store-order regression produced an actual behavioral red (`Expected: 100`,
`Actual: 0` at RNG #4), then green after moving the coordinate store before that call.
The setup red is retained as `setup-red.txt` outside the repository. Additional edge
assertions cover zero model handles, zero cleanup handles, counter wrap and failed
allocation. Reflection used only to observe missing-method reds was removed after
implementation; final tests call the typed APIs directly.

Final commands and actual output (concurrent workers may subsequently add tests):

```text
dotnet test source/OpenTP.Simulation.Tests --filter FullyQualifiedName~FlyingRideLifecycleCoreTests --nologo
Réussi! - échec : 0, réussite : 18, ignorée(s) : 0, total : 18

dotnet test source/OpenTP.Simulation.Tests --nologo
Réussi! - échec : 0, réussite : 275, ignorée(s) : 0, total : 275
```

Exact stdout is retained in the primary evidence directory as
`focused-tests-final.txt` and `full-tests-final.txt`. Earlier concurrent test-first
work temporarily produced missing TOUR APIs and eight movement state-4 failures;
the final full run above passed without editing those workers' files.

`python3 tools/validate_docs.py` remains blocked by pre-existing frontmatter errors
in `subsystem-camera.md`, `subsystem-rse.md` and
`docs/reverse-engineering/tpw-hoardings-and-land-buying.md`; they are outside this
change's ownership. Only the lifecycle source, lifecycle tests and this document
are authored by this task. Nothing was staged or committed.
