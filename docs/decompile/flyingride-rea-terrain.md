---
title: TOUR Terrain Query Core and Native x87 Evidence
summary: Original-image distance cost and descriptor/grid sampling, with PC53/PC64 dyadic arithmetic and explicit unported engine boundaries.
kind: reference
status: active
audience: both
last_verified: 2026-11-07
source_paths:
  - OGData/Game.exe
  - source/OpenTP.Simulation/FlyingRides/FlyingRideTerrainCore.cs
  - source/OpenTP.Simulation.Tests/FlyingRideTerrainCoreTests.cs
  - tools/flyingride_terrain_x86_oracle.py
related:
  - subsystem-flyingride.md
  - flyingride-rea-navigation.md
  - flyingride-rea-services-adapter.md
---

# TOUR terrain query core

## Scope and admission

`FlyingRideTerrainCore` implements `006b4df0..006b4f80` and the **null third-argument**
path through `004a8760..004a89d4`, followed by the caller's `0086fab0` conversion.
It reads the original relocated memory layout through `IFlyingRideTerrainMemory`:
raw grid bytes, raw descriptor float bits, registry pointers and map globals.
It does not accept a Godot float height or infer a descriptor from a rendering mesh.
The memory adapter must provide coherent, side-effect-free byte reads; mutation is
synchronous at the named services, not concurrent with arbitrary byte loads.

Surface arithmetic is implemented using exact signed dyadics, rounding each x87
arithmetic instruction to explicitly admitted nearest-even PC53 or PC64, preserving
binary32 stores separately. This is not a binary64 approximation. FPU status flags,
traps, PC24, other rounding modes, the non-null cached-owner argument, the fallback
interpolator, and live-engine activation are **not implemented** by this batch.

## Public API and original data dependencies

```csharp
int FlyingRideTerrainCore.GetDistanceCost(int x, int z,
    IFlyingRideTerrainMemory memory, IFlyingRideTerrainServices services,
    FlyingRideNumericAdmission admission);
int FlyingRideTerrainCore.ReadTerrainHeightTruncated(int cellX, int cellZ,
    IFlyingRideTerrainMemory memory, IFlyingRideTerrainServices services,
    FlyingRideNumericAdmission admission);
```

The memory contract exposes `byte ReadByte(uint address)`. Bounds, dimensions,
registry and descriptor pointers are re-read from their original cells; they are
not copied into a guessed terrain model. Mapped-address failure belongs to the
adapter: there is no invented grid clamping when native code performs unchecked
pointer arithmetic.

| Source | Native meaning consumed here |
|---|---|
| `009d94b8/b4/c0/bc` | signed minimum/maximum X/Z world bounds |
| `00a2abe4/ac44` | signed cell-count X/Z used by the cost clamp |
| `00b8ec28..00b8edb0` | 99 IslandSim presence pointers; header `+14/+1c` supplies X/Z |
| `*(00aa1484)+120438+40*((128*cellZ+cellX+1)&ffff)` | original map-cell entry; `+4` owner ID, `+8` type, `+10` ushort parent link |
| `*(00a327a4+4*ownerId)` | retained owner image; `+cc` points at the sampling grid |
| `grid+8`, `grid+10` | unsigned 16-bit row stride; byte-buffer base pointer |
| `owner+8 -> wrapper+4 -> descriptor+78 -> record` | exact descriptor pointer chain |
| `record+40/+44/+48` | contiguous binary32 triple; middle member is the additive term |
| `wrapper+10` | integer orientation: only 90/180/270 get special transforms |

`00686dd0` is executed/reconstructed, not replaced with a guessed owner lookup:
types 12 and 17 use the ushort parent link, while a zero link calls the original
diagnostic boundary then returns owner ID zero. Zero surface owner queries the
object-ID service; only object kind byte 3 enters its alternate-owner path.
The selected object address is retained across `HasOriginOverride`, but its `+28`
owner ID is loaded **after** that callback. The override flag is cached. A true
flag re-queries the object ID and performs **two** definition callbacks; their
`+34/+38` cells supply the two grid offsets. Definition pointers are not cached
across those calls. The registry/descriptor/grid are resolved afterward.

Explicit unported service boundaries:

- `ReadCellObjectId(cellX,cellZ)`: `00407036 -> 00666d20`, returns the dereferenced ushort.
- `HasOriginOverride(objectAddress)`: `00401357 -> 005e8b20`, original ECX receiver, AL result.
- `ReadObjectDefinition(objectAddress)`: `004022f2 -> 005df6d0`, original ECX receiver.
- `MissingTrackMesh()`: `00403e45 -> 004d15a0(6,009d6a64)`, diagnostic only.
- `ReadFallbackHeightTruncated(float x,float z)`: `0040ade4 -> 004a8430` plus original
  caller `0086fab0`. Inputs are the exact native binary32 stores of `cell*10`.
  Output must be original ST0 truncated through signed QWORD FISTP, returning low
  signed EAX; **do not implement this callback as a double height cast**. The
  interpolator's full extended arithmetic remains external.

## Bounds and arithmetic

The cost helper first rejects the signed, wrapping extended rectangle (bounds
expanded by 20000), returning 100000. Its next operation scans all 99 non-null
IslandSim pointers, with no active-flag filtering. It subtracts in signed DWORD,
divides each difference by 32 toward zero, wraps both squares and their sum,
then converts `FSQRT` through `0086fab0`, shifts low EAX left by five and compares
signed against 10000. Negative wrapped square sums produce masked indefinite,
whose low EAX is zero: they therefore trigger the 30000 proximity result.
The existing proven `FlyingRideNumericCore.SqrtTruncated` supplies this domain.

Only after proximity does strict-outside return zero. Strict maximum edges are
exclusive and minima inclusive. Inside candidates use signed `/3000`, lower clamp
zero, then upper clamp to `count-1` (zero dimensions therefore produce -1), sample,
truncate and multiply by 300 with DWORD wrapping.

The sampler uses `FILD cell`, multiplies by binary32 10 and stores binary32.
Normal descriptor offsets subtract triple members 0 and 2. Override offsets use
integer cell offsets times 10 instead. The first transformed coordinate is stored
binary32, while the second stays extended until its orientation-dependent spill.
90/180/270 apply the original sign/swap/subtract-10 sequence. Then:

1. Multiply second coordinate by binary32 `-0.1` (`0093afc8=bdcccccd`); original FTOL.
2. Read unsigned row stride; multiply retained row integer by it, DWORD-wrapped.
3. Multiply stored first coordinate by binary32 `+0.1` (`0093aa74=3dcccccd`); FTOL.
4. Read grid buffer and sample `buffer + wrap32(column-row*stride)`.
5. Multiply the unsigned byte by **binary32** `0093afc4=3ec8c8c9`
   (`0.3921568691730499`, the shipped approximation to 100/255), then add the
   binary32 middle member loaded from `record+44`, still in extended precision.
6. `0086fab0` temporarily selects truncation, writes signed QWORD, restores the
   control word, and returns its low EAX. Nonfinite/out-of-QWORD results return
   zero low EAX, not Int32.MinValue. Finite out-of-Int32 values wrap their low word.

Do not replace step 5 with rational `100/255`, `float` addition, or `double`
addition. A native counterexample is byte 1 plus middle `-2^53`: PC53 returns low
EAX 0 while PC64 returns 1. The latter would be lost by a binary64 intermediate.
The dyadic implementation preserves this difference. Its only binary64 use is
exact materialization of an already-rounded binary32 fallback argument (at most
24 significant bits); it is not used by the sampled surface arithmetic.

## Loader source: bounded evidence, not an asset guess

Retained subsystem evidence already identified `004aafb0` descriptor copying.
This batch reuses it and follows only its thunk and two immediate copy callers:

- `004aafb0` reads input wrapper `+4`, copies its 0xb8-byte descriptor into the
  new wrapper allocation, and relocates/redirections its `+78` source pointer.
  With flag 1 absent, the record copies 0xa0 bytes, or 0x58 when record flag 0x200
  is set (`004ab428..004ab47e`). With flag 1 present, the record is redirected
  relative to the copied contiguous record arrays instead.
- `004abf60` obtains that wrapper from its input `+24`, calls the descriptor copy,
  and keeps the resulting wrapper pointer at output `+24`.
- `004ac0e0` obtains its primary wrapper from input `+8`, copies the 0x100-byte
  owner image, then replaces output `+8` with the copied wrapper. The owner `+cc`
  grid pointer is preserved by that owner-image copy, not synthesized from floats.

This does **not** identify the ultimate disk resource populating input owner `+cc`
or the pre-relocation descriptor record. No broad asset rediscovery was performed.
A live adapter must supply the actual relocated source bytes/pointers, or separately
prove the original loader chain before constructing equivalent images. This batch
has no shipped-level grid capture and makes no claim of whole-game terrain parity.

## Evidence and executable validation

Original PE SHA-256:
`6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7`.
Evidence is persisted outside the checkout under
`/home/bazzite/Documents/repos/OpenTPI-rea-terrain-worker/`.
Each REA export was read back by `native-batch.mjs` before closing the MCP session.

| Evidence | Full retained parent ID |
|---|---|
| Terrain sampler | `ev_8fecdbc762e9123a07db8027946cc63f4bdb6497d3f0136ed34083d14418e7b6` |
| Distance cost | `ev_3aecf2b17866a52199c29663a7d896fbbae914242c507437e78cba54986dfbe9` |
| Descriptor copy | `ev_b2737de9082e3568e4419269d1c15d5ff1faf6524f50175b2d1ecdd42c8c19e0` |
| Cell surface owner | `ev_97e54ddd3904bbeaae552c908948e3e3702e88bd48fec59578a83133e9e96116` |
| Sampler value trace | `ev_5803ffccc15cb8b9df3850ac84f11445fd28132647873ef5e774fc1a51c2358e` |
| Descriptor thunk callers | `ev_e8cb5efd018a996141410fb4b8ec783b830269f9b8f0ff17f172163b128d110d` |
| Immediate secondary wrapper copy | `ev_7701c341694aab5362d660dc198f9a8240727a54031315a932471da9ce5b7320` |
| Immediate owner template copy | `ev_6c36e5c2d271b8a1378eb96f2c352f6e13cd91b5a3e785b3d1b516ee1ce23652` |

`tools/flyingride_terrain_x86_oracle.py` executes original helpers under version-
pinned Unicorn with a strict instruction whitelist and 20000-instruction cap.
`--native-x87` additionally builds and runs a standalone Linux i386 ELF mapping
those same SHA-bound original PE instructions at their original addresses. Only
the named object/definition/fallback engine services are replaced with fixtures;
no terrain arithmetic or conversion instruction is replaced. Native and Unicorn
results must agree for every record. The height continuation directly calls
original FTOL without spilling ST0 through binary64. The fallback fixture returns
exact -17 via FILD; it does **not** validate the missing fallback interpolator.

**659 original-instruction probes**, all corroborated on native x87: 639 sampler
queries and 20 complete cost queries. Coverage includes every byte at both admitted
precisions; 90/180/270/unrecognized orientation; negative coordinates and cell
boundaries; NaN/infinity/subnormal middle values; low-QWORD conversion behavior;
strict/extended bounds; zero dimensions; negative wrapped square sums; track parent
links; missing owners/grids; alternate object origins; and callback mutation that
changes owner ID, selected owner/grid and descriptor `+78` pointer. Managed tests
compare returns, actual sampled byte addresses and ordered service calls, asserting
callback arguments too. Fixture map/owner/grid memory is explicitly constructed,
not claimed to be a captured original Windows session. Expected values come from
original instructions, never a second handwritten terrain algorithm.

The managed tests run the native generator directly, so no ignored fixture or
external evidence directory is required for test execution. They require the
original PE, pinned Python dependencies and Linux i386 execution. Set
`OPENTPI_ORACLE_PYTHON` to another environment containing the admitted versions.

```sh
/home/bazzite/tools/opentpi-oracle-venv/bin/python tools/flyingride_terrain_x86_oracle.py --native-x87
# To retain a new snapshot (existing paths are refused):
/home/bazzite/tools/opentpi-oracle-venv/bin/python tools/flyingride_terrain_x86_oracle.py --native-x87 --output /absolute/new-snapshot.json
/home/bazzite/tools/opentpi-oracle-venv/bin/python tools/flyingride_terrain_x86_oracle.py --native-x87 --check /absolute/new-snapshot.json
dotnet test source/OpenTP.Simulation.Tests/OpenTP.Simulation.Tests.csproj --no-restore --filter FullyQualifiedName~FlyingRideTerrainCoreTests
```

TDD was observed in three vertical slices: normal surface threw NotImplemented
before its implementation (then 1/1 passed); alternate-object/fallback tests failed
before those branches (then 3/3 passed); complete cost failed NotImplemented before
its implementation (then 4/4 passed). The current file contains six Fact methods;
focused/full current acceptance is recorded by the parent consolidation rather
than treating the earlier 5/5 snapshot as a current total. The simulation suite passed **463/463** during this
batch; parent integration may add more tests afterward. Native snapshot check
passed against `oracle-final.json`; an intentionally invalid snapshot was rejected
with `terrain oracle snapshot mismatch` under Python `-O`. `git diff --check`
passed and the index remained untouched. Documentation validation still reports
only the pre-existing frontmatter failures in `subsystem-camera.md`,
`subsystem-rse.md`, and `tpw-hoardings-and-land-buying.md`.
No existing repository files were edited, staged, committed or deleted.
