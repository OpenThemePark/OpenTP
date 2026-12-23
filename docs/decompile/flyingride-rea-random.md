---
title: FlyingRide REA raw shared-map random core
summary: Original-instruction proof of the TOUR random thunk, map-owned rotated LCG state, signed return, and direct raw seed assignment; engine integration remains external.
kind: reference
status: active
audience: both
last_verified: 2026-12-13
source_paths:
  - OGData/Game.exe
  - source/OpenTP.Simulation/FlyingRides/FlyingRideRandomCore.cs
  - source/OpenTP.Simulation.Tests/FlyingRideRandomCoreTests.cs
  - tools/flyingride_random_x86_oracle.py
related:
  - subsystem-flyingride.md
  - flyingride-rea-lifecycle.md
  - subsystem-peep.md
---

# TOUR uses the shared ParkMap RNG, not CRT rand

## Result and scope

The `NextRandom` boundaries reached from `006b2080`, `006b25f0`, and
`006b5ff0` call `0040a92f`, a five-byte unconditional jump to `006493e0`.
The body reads/writes **`ECX + 0x1eab3c`**. The investigated TOUR callers load
ECX from **`[00aa1484]`**, also used by the independently checked simulation
consumer `006902f0` (staff sprite selection). This is a map-owned state cell
selected through a global map pointer: the investigated consumers share one
stream while that pointer selects the same map. It is not a CRT `rand()`
recurrence, a process-global scalar independent of the map, or an independent
stream per TOUR owner/slot. Replacing the map pointer can select different
storage; these results do not prove how many maps are live in the full game.

`FlyingRideRandomCore` implements only the proven raw transition and seed-bit
copy. It is **not connected** to existing lifecycle, movement, navigation,
TOUR, staff, save/load, or real engine adapters. No existing source file was
changed. The existing `Staff/ParkMapRandom` remains untouched; the new raw API
uses a caller-supplied state reference rather than silently creating another
owner-local RNG object. Its class name records this reconstruction's scope,
not exclusive ownership of the original generator.

## Evidence and reproducibility

Target: x86 PE `OGData/Game.exe`, SHA-256
`6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7`.
REA used the existing Ghidra project via read-only private-copy mode, Ghidra
12.1.4, `/home/bazzite/tools/rea-node/node_modules/.bin/node`, and
`tools/rea/native-batch.mjs` with new question-specific external plans. Each
batch exported its evidence bundle and read back that exact JSON export.
Function names may include prior project annotations; instructions, references,
and p-code, rather than those names, establish the contract.

All plans, complete parent dossiers, exported ledgers, bounded original-PE
instruction excerpts, the native corpus, and RED/GREEN logs are retained under:

`/home/bazzite/Documents/repos/OpenTPI-rea-random-worker-new/`

| Record | Evidence ID | External record |
| --- | --- | --- |
| `0040a92f` thunk dossier | `ev_640bb9b72cd515914e4303a95b7cf378750cae8d6245023e211d7efc2e65ac05` | `0x40a92f.json`, parent in `rea/evidence.json` |
| `006493e0` generator dossier | `ev_fa1f09e32f5df2aacf40e634bbdbcc6271ae9545eae92db9fea5b6c3a4931468` | `0x6493e0.json`, parent in `rea/evidence.json` |
| Generator value trace | `ev_d046f3178f8e37aa203f09eba2ba096a9f6f0e74bdc121786946074c0d223977` | `values-rea/random-values.json` |
| `00648070` initialization dossier | `ev_666e63eae448ccdaf258fc2ecbe2b8087e8f58214d1bb561c5f03041ce33e59f` | `0x648070.json` |
| `006b5ff0` mode consumer dossier | `ev_3bf0498d4bb99a8f95f7a8c78334c7fed8c2171f13b7f8b6284c2910034cc27f` | `0x6b5ff0.json` |
| `00872826` seed source dossier | `ev_c8d676cf86f4e755c764a76e97b91b27cad657a2513f577b862c4c4b6d131a31` | `0x872826.json`, parent in `seed-rea/evidence.json` |
| `006902f0` other simulation consumer | `ev_272b1cfde1c92e3709b6362c5db20ee63e662466ac0a7a7533377bb639a6184b` | `0x6902f0.json` |
| `0087d975` clock conversion dossier | `ev_6b3c9bb460723ad49fe89c98f6459f72af1a40a2dd6ff403ac7e434b09319c56` | `conversion-rea/evidence.json` |

The bounded generator value trace has 20 nodes and 21 edges, complete traversal,
no omitted page, and no unknown call frontier. Its native value-flow effects
show the load, both state stores, and sign-conditional return. Completeness is
for this selected leaf, not the whole game's callers or seeding lifecycle.

Retained caller dossiers were reused rather than decompiling whole families:

- Allocation: `/home/bazzite/Documents/repos/OpenTPI-rea-lifecycle-20261107-worker/allocate.json`,
  `ev_fe78b71b29838d4e1a8650b1665b380d3d0645fff628b86bec4cb522d5274ffa`.
- Movement: `/home/bazzite/Documents/repos/OpenTPI-rea-movement-worker/retained-movement.json`,
  `ev_b9859fc63d94c73c3f8a4535abd5f1fef67346967ddb749c5411a9a227402395`.
- Lifecycle callees: sibling `OpenTPI-rea-lifecycle-20261107-worker-callees/`.
  These bound external services, not the RNG algorithm itself.

## Exact storage and output contract

Instruction order in the SHA-bound original:

| Address | Effect |
| --- | --- |
| `0040a92f` | `JMP 006493e0`; no argument/state adaptation |
| `006493e4` | Load raw 32-bit `[ECX+1eab3c]` |
| `006493ea` | `IMUL EAX,EAX,0019660d`; retain low 32 bits |
| `006493f0` | Add `3c6ef35f`, wrapping to 32 bits |
| `006493f8` | Store the unrotated intermediate to the map cell |
| `006493fe` | `ROR` the stack-local 32-bit intermediate by 13 |
| `00649407` | Store the rotated bits to the map cell |
| `0064940d` | Signed `JGE` skips negation if sign bit is clear |
| `0064940f` | `NEG EAX` on negative rotated bits; state is NOT overwritten |
| `00649414` | Return EAX |

Thus, with unsigned raw state `s`:

```text
u = low32(s * 0x0019660d + 0x3c6ef35f)
s = ror32(u, 13)
return bitcast_int32(s) < 0 ? wrap_neg_int32(s) : bitcast_int32(s)
```

The final stored state is the rotation, **not its absolute value**. Return
`0x80000000` is the signed value `-2147483648`, not an exception or a positive
64-bit magnitude. No 15-bit mask or modulus occurs inside this generator.
TOUR callers subsequently execute their own `CDQ/XOR/SUB` absolute-value
sequence and range reduction; those operations must not be moved into this API.

Concrete original-instruction boundary probes:

| Input raw seed | Final raw state | Signed return |
| --- | --- | --- |
| `25d60fe5` | `00000000` | `0` |
| `30eeafe5` | `00000001` | `1` |
| `21696720` | `7fffffff` | `2147483647` |
| `2b625fe5` | `80000000` | `-2147483648` |
| `26f5b720` | `ffffffff` | `1` |

The special seeds were selected by invertible arithmetic, but every expected
output/state was captured by executing the original PE instructions, not by
using that arithmetic as a golden generator.

### Shared pointer proof at call sites

- Allocation: `006b20ca` loads `[00aa1484]`, `006b20d0` calls the thunk;
  subsequent draws at `006b2132`, `006b2146/006b21a7`,
  `006b2179/006b21da`, and `006b22b8` use that map pointer, not the
  allocation's owner or slot image.
- Movement: `006b2af3` loads `[00aa1484]` before `006b2af9`; return-path
  draws start at `006b335b/006b3361` and retain/reload the same map selection
  on the proven axis branches.
- TOUR mode: `006b60b8` loads `[00aa1484]`, then `006b60be` calls the thunk.
- Staff sprite selection: `006902f4` loads `[00aa1484]`, then `00690305`
  calls the same thunk; it uses unsigned `(outputBits >> 2) % spriteCount`.

These prove cross-subsystem sharing for the checked callers. They do not
establish the complete ordering or number of all calls in a live frame.

## Seeding: proven assignment, external clock policy

`00648070` initializes the map. At `00648152` it pushes zero;
`00648159` calls `00872826`; **`00648166` directly stores EAX at
`[ESI+1eab3c]`**, with no hash, mask, normalization, nonzero substitution,
or generator advance. ESI is the retained map pointer in this initializer.

`00872826` calls `GetLocalTime` and `GetSystemTime`, obtains or reuses a
minute-keyed daylight classification using `GetTimeZoneInformation`, and
passes local year/month/day/hour/minute/second and that classification to
`0087d975`. It optionally writes the conversion result through its input
pointer; initialization passed null. Despite the decompiler's inferred `void`
signature, original instructions return with that conversion's EAX intact,
and `00648166` consumes it. `0087d975` contains year-range rejection and
runtime timezone/daylight adjustments. A rejection can return all-one bits;
the seed store does not repair that value.

This establishes an OS-clock-derived initialization path, **not a fixed default
seed**. No historical OS timestamp, timezone configuration, or actual shipped
session's initial raw seed was observed. The clock conversion and its timezone
runtime helpers are not ported. The native ParkMap archive proves the four-byte
cell at `ParkMap+0x1eab3c` is written under `mRandomSeed` by save-side
`FUN_0064a230` (`0064a769`–`0064a793`) and restored by load-side `FUN_0064bc00`
(`0064c0f2`–`0064c11d`). This proves field persistence, not the complete archive
transaction or a TPWS runtime adapter. Boundary seeds in the tests are explicitly analyst-selected raw
inputs, not claimed shipped gameplay seeds.

## Raw API

```csharp
public static int Next(ref uint state);
public static void Seed(ref uint state, uint seed);
```

The ref cell is both storage input and observable final state. `Seed` copies
all bits, including zero and all-one bits, without advancing. There is no
implicit startup seed, owner ID, synchronization, distribution helper, or
engine dependency. A production adapter must select the original shared map
cell and preserve cross-subsystem call order. Copying one state per ride would
be incorrect for these callers. Two explicitly supplied raw map contexts can
be interleaved without affecting each other; that is an ECX-storage contract
test, not evidence for independent TOUR owners.

The native generator performs two memory stores. This API exposes the final
state only and does not reproduce transient memory instrumentation, flags,
stack scratch, or asynchronous/reentrant observation between those stores.

## Verification

Strict executable RED precedes production implementation:

1. `red-next.log`: 18 executed assertion failures because the new core type did
   not exist; reflection ensured this was a real test run, not a compile error.
2. `green-next.log`: the raw transition made all 18 pass.
3. `red-seed.log`: 12 executed missing-method assertion failures, 19 passing
   tests, before adding `Seed`.
4. `green-seed.log`: all 31 focused tests passed. The reflection-only RED
   harness was then replaced by ordinary typed API calls.
5. `full-suite.log`: unmodified complete test-project run passed **420 tests**;
   after the typed-call/readable-corpus refactor, `final-full-suite.log` passed
   **430 tests**, including concurrent workers' additions present at each run.
   No exclusion targets, test-filtering, or `--no-build` were used for either
   full run. `final-focused.log` independently confirms all 31 RNG tests pass.

The new test file contributes **31 tests**: 12 native sequences, 12 raw seed
copy/replay cases, five exact output/storage boundary cases, one two-context
interleaving case, and one shared-cell service-delegate sequence case.

`tools/flyingride_random_x86_oracle.py` is independently runnable from any
working directory. It resolves the repository from its own path, verifies the
original executable SHA and installed Unicorn `2.1.4` / pefile `2024.8.26`,
and executes original code without patching the generator or calling host/OS
services. It has an exact instruction-address whitelist and a 64-instruction
per-call bound. The raw seed store is also executed at `00648166` in isolation;
the rest of initialization and OS clock are not emulated.

The embedded corpus contains **192 sequential calls** (12 seeds, 16 calls each)
and **32 interleaved calls** across two explicitly admitted map cells. The
oracle checks both original stores and their order, final state, signed return,
nonselected-cell preservation, every other byte of both guarded state pages,
callee-preserved registers, and stack cleanup. Tests compare final state and
return against the retained native results; the intermediate store is retained
as additional native evidence, not exposed as a managed API.

```bash
/home/bazzite/tools/opentpi-oracle-venv/bin/python tools/flyingride_random_x86_oracle.py --check
/home/bazzite/tools/opentpi-oracle-venv/bin/python -O tools/flyingride_random_x86_oracle.py --check
dotnet test source/OpenTP.Simulation.Tests/OpenTP.Simulation.Tests.csproj --no-restore --filter FullyQualifiedName~FlyingRideRandomCoreTests
dotnet test source/OpenTP.Simulation.Tests/OpenTP.Simulation.Tests.csproj --no-restore
```

Both normal and optimized checks passed. An intentionally corrupted external
corpus was rejected under `python -O` with exit 1 and `Native RNG corpus
mismatch` (`oracle-negative-check.log`), so verification does not rely on
optimization-removable Python assertions. Generation requires an explicit new
`--output` file and refuses overwrite; checks do not rewrite fixtures.

## Explicit unknown ledger and integration limits

REA Unknown `unk_70c4ec24affc78a25c7037b06d10bf6570c4adb3290d4490897a88ed742ac8d5`
is retained in `values-rea/evidence.json`: historical clock/timezone inputs,
all save-load reseeding paths, and complete live cross-subsystem draw order
remain unobserved. Whole-game RNG/lifecycle parity is not claimed.

This investigation closes the raw generator implementation boundary only.
Existing injectable `NextRandom` methods still need a correctly shared-state
adapter. Other simulation streams (including CRT RNG), engine callbacks,
save integration, and full-frame execution are not validated by these leaf
instruction probes or synthetic service delegates.
