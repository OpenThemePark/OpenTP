---
title: Particle Assets
summary: Canonical summary for `.plb` particle libraries, their fixed-record layout, and current FileTools inspection support.
kind: format
status: active
audience: both
last_verified: 2026-04-14
source_paths:
  - source/OpenTP.Files/Formats/Particle/PlbFile.cs
  - source/OpenTP.FileTools/MainWindow.PlbPreview.cs
  - OpenTP.gpr
  - OpenTP.rep
  - tools/ghidra/FindParticleStringRefs.java
  - tools/ghidra/FindParticleFunctionContext.java
  - tools/ghidra/DumpDecompiledFunction.java
  - tools/ghidra/DumpFunctionRefs.java
  - tools/ghidra/ListFunctionsInRange.java
related:
  - ../reference/supported-formats.md
  - ../concepts/reverse-engineering.md
---

# Particle Assets

## Overview

`.plb` files are particle libraries. The currently verified sample, `Data/Particle/Tp2.plb`, is a fixed-record archive rather than a compressed container.

The parser now exposes two layers:

- a primary particle-definition table with 105 records in `Tp2.plb`
- a secondary auxiliary-effect table embedded in the trailing chunk

## File Location

- Main particle library: `Data/Particle/Tp2.plb`
- Particle IDs also appear in archived reverse-engineering material and older VM notes.

## Encoding / Binary Layout

Verified `Tp2.plb` layout:

- File header:
  - `uint32 entry_count`
  - `uint32 record_size`
- Primary table:
  - `entry_count * record_size`
  - `Tp2.plb` uses `105 * 320`
- Trailing chunk:
  - second header with its own `entry_count` and `record_size`
  - `Tp2.plb` uses `20 * 104`
- Footer:
  - `8` bytes remain after the secondary table in `Tp2.plb`

### Native load versus state transfer

`006580e0` reads the two count/stride pairs, both tables and the footer. The original loader is distinct from `006586b0`/`00658810`, which write/check DWORD `0x5054434c` and transfer runtime blocks including the `0x8b60` bytes of definitions. A raw PLB begins with `0x69`, not this state marker. Evidence: particle-stream and particle-init bundles under `tools/rea/`.

Controlled reproduction: oracle venv `tools/particle_init_x86.py --plb OGData/Data/Particle/Tp2.plb`, receipt `tools/rea/particle-plb-x86-20261215-r1.json`. 131 reads consume all 35,704 original bytes. Footer DWORDs 33 and 1024 land at `00ae05f4/00ae05f8`. The complete runtime definition block matches the two payloads after `00658343..377` clears the first word of each primary, substitutes 1000 for zero word `+a2`, and clears each auxiliary first DWORD. `0065837d` calls reset via `0040265d`. Original `0065bd10` then creates one record for index 63 (`LaserRing`), handle `00010000`. This is a direct test selection, not evidence that a shipped level requests it. File open/read/close and heap responses are fixtures; `00658070` and the x87 conversion run in Unicorn with requested CW `027f`, not independently validated hardware arithmetic. No rendering claim.

**Loaded LaserRing lifecycle.** Add `--cycle` to the PLB invocation above; receipt `tools/rea/particle-laserring-x86-20261215-r1.json`. In one emulated memory image, call `006598b0` directly after the index 63 spawn. Call 1 warms up. The first particle reaches remaining zero at call 18 and is removed at 19. The still-active owner emits again at 20 (`00659e20 → 0065a800` before `0065aa30 → 0065b140`), reusing slot 0. Remaining zero at 42 precedes removal at 43. Call 44 retires the owner through `00659d50`. The next direct spawn returns `00020000` and the prior handle fails. The test checks ordered events, counters and the partition of all 120 owner and 137 particle slots at every checkpoint. Call numbers are not rendered frames. Exact fixture only: shipped bytes, controlled coordinates, emulated x87, explicit I/O and heap responses, no normal-level activation or Godot rendering.

**Managed definition image.** `PlbNativeTable.Build(PlbFile)` in `source/OpenTP.Files/Formats/Particle` builds a separate 35,680-byte image for the complete observed layout only. The raw parser retains all source bytes. `PlbNativeTableTests` checks both hashes against original-instruction receipts: the shipped payloads already match after header/footer removal, so that comparison alone cannot test normalization. With `--plb OGData/Data/Particle/Tp2.plb --normalization-probe`, the oracle changes the first/last records and a nonzero control in memory only. Sixteen byte offsets differ after the native pass; C# matches the full table digest and exact changed set (`particle-normalization-x86-20261215-r1.json`). Missing secondary table or incomplete footer are rejected by the projection, not claimed native parser behavior. No Godot call site.

**FileTools comparison.** `MainWindow.PlbPreview.cs` shows the changed byte count and raw → projected little-endian bytes with the target PE address for primary `+00/+a2` and auxiliary `+00`. Other layouts retain the raw preview. `xvfb-run -a dotnet run --project tools/PlbPreviewCheck -- OGData/Data/Particle/Tp2.plb` invokes the actual Avalonia preview and changes selection. The shipped file has no changes; a separate in-memory UI fixture changes six bytes across primary 0 and auxiliary 0/19 (not the sixteen-byte native oracle fixture). This checks visual-tree values, not file-tree routing or pixel fidelity.

**Stream boundary refinement.** Current `--plb` runs execute original `007cc930` and `007cc440` instead of replacing those wrappers. Open `004038a0 → 00770800` remains a fixture. The synthetic stream supplies virtual slot +8 (read count), +4 (close) and +0 (release with argument 1). `007cc944` reads the optional fifth argument after callee cleanup; `007cc950..95a` publishes equality between returned and requested counts through argument 1. The probe checks success for all 131 reads; a deliberately short result fails the harness, not a claim that the loader itself aborts. The same saved input, table and lifecycle receipts still match. Static parents `00658070`, `00658660`, `00770800` in particle-services bundle. Heap backend and physical file opening remain external.

**Open fallback (static).** `tools/fixed_step_frontier.py --plb-open` checks 19 direct calls from `00770800` against r8, retaining E9 paths in `plb-open-20261215-r1-edges.json`. `00770851` reaches `00455990` (receiver +4); its non-null result becomes ECX at `00770864` for `0044d390` (receiver +38). The fallback instead reloads ECX from `00a0658c` at `007709bc` before `007709d0 → 004064ec → 004557c0`. The latter reads `[ECX]`, then head +4 if non-null. It captures node +4 before calling the object at node +0 via vtable +8 with both incoming arguments and `80000001`. Only EAX exactly 1 succeeds (`004557eb`); exhaustion returns zero. This does not identify a concrete provider or prove which route opens the shipped PLB. No native open call executed.

**Fallback execution, controlled only.** `tools/plb_fallback_x86.py` → `tools/rea/plb-fallback-x86-20261215-r1.json`. Ten original `004064ec → 004557c0` runs with synthetic nodes and virtual responders. Clearing the first node’s link inside its callback does not suppress the second call. Replacing the second node’s object changes the next receiver and result: the next **node** is retained, not its object. Empty paths return zero; 2 and −1 do not count as success. The probe checks call order, ECX, stack arguments and cleanup, preserved registers and the complete fixture page. It does not execute the surrounding open service, a real provider or a disk read.

**Base stream wrapper, controlled execution.** The current PLB probe reuses the constructor evidence from `person-replay-stream-night-followup.md`, not its derived controller vtable. `007ce610` initializes `00941260` and null +4. After attaching a synthetic backend, each of 131 reads goes through `007cc930 → [00941260+8] → 004026c1 → 0041c550`. The probe checks the wrapper receiver on entry and the distinct backend receiver and identical buffer/count at backend slot +4. `007cc440` calls real `007ce6b0`, then `007ce620`; the backend release is observed once before wrapper deletion with a cleared +4. External responses remain at open, backend read, `007f8c00` and `0086fece` (plus setup heap). This does not identify the physical PLB provider. All existing output receipts still match.

Verified primary record layout for `320`-byte particle entries:

- `0x000-0x0D7`: scalar/control words, semantics still mostly unknown
- `0x0D8-0x117`: 16 packed ARGB color keys
- `0x118-0x137`: fixed ASCII name field
- `0x138-0x13F`: zero padding

Verified auxiliary record layout for `104`-byte entries:

- `0x000-0x04F`: scalar/control words
- `0x050-0x067`: fixed ASCII name field

## Loader / Viewer Support

- `PlbFile` parses the primary and auxiliary tables.
- FileTools can preview `.plb` files with a structured inspector that shows:
  - entry counts
  - record sizes
  - selectable primary particle and auxiliary-effect lists
  - palette-ramp strips and a palette-driven sprite approximation per primary entry
  - packed color keys, auxiliary names, and interpreted control-word tables
  - raw record words and hex for deeper reverse-engineering

## Current Knowledge

- Primary entry order matches the legacy particle enum names in `ParLib.cs`.
- The 16-color ramp is stable and decoded confidently.
- The scalar/control words are preserved and exposed, but most field meanings are not yet named.
- The trailing chunk is not random padding; it is a second table containing auxiliary effect definitions such as `Coll`, `Coll2`, `UIAttr`, `UIRepel`, `KeyAttr`, and `UiBigRepel`.
- Repo-backed Ghidra tracing against `OpenTP` `/Game.exe` shows the particle system does use external textures for at least weather effects.
  The verified paths are `Data\Generic\Weather\raindrop.tga`, `Data\Generic\Weather\lightning.tga`, and `Data\Generic\Weather\snow.tga`.
- The `Tp2.plb` string is referenced from `FUN_006a3150`, and that same function calls `FUN_006a2860`, which references the weather textures above.
  This strongly suggests `Tp2.plb` is one input to the broader particle subsystem, while some rendered particle families bind their sprite textures from engine-side paths instead of storing texture names inside PLB records.
- Decompilation of the authoritative project shows `FUN_006ea7c0` builds runtime sprite resources from those weather TGAs and stores them in a render object, while `FUN_006a27a0` and `FUN_006a2860` are higher-level setup helpers that register the same texture set with the particle/weather subsystem.
- Decompilation also exposes the runtime particle-manager path:
  - `FUN_0065bd10` and `FUN_0065b6e0` are generic particle-spawn entrypoints that accept a primary particle index `< 0x69`, seed a live emitter from the PLB-backed runtime definition store, and then call `FUN_00659e20` to allocate live particle instances.
  - `FUN_006598b0` is the main particle update/spawn tick and `FUN_0065b140` is a live-particle update/expiry pass.
  - `FUN_006ad3c0` is a higher-level effect dispatcher that routes effect type `1` and `2` into the particle spawn APIs above, while effect types `3+` branch into sound spawning instead.
- Common SAM particle IDs now map cleanly onto `Tp2.plb` primary-entry names:
  - `77` → `Destroy3`
  - `81` → `Create3`
  - `82` → `Create4`
- The `wIntro/obstacles/Camera/camera.RSE` intro script does not use the `SPARK` opcode.
  Its verified behavior is animation triggering plus `EVENT` timing for dialog and camera-path cues, which means the visible desk/lightning-style effects in `camera.MD2` are more likely authored mesh/material content than direct RSE particle spawns.
- The current maintained reproduction path is a single-process `analyzeHeadless` run against the repo-backed `OpenTP` project, not a temporary scratch import.

## Arabian Cliff — native particle packets

Run from the repository root with the x86 probe dependencies installed.

```sh
for id in 16 24 79 92; do
  python3 tools/particle_init_x86.py --plb OGData/Data/Particle/Tp2.plb \
    --sprite-esp extracted/Data/esprites/Generic/Particles/Spr_pa.esp --trace-effect "$id"
done
```

Each run starts with an empty 137-slot pool, the native PLB loader, one
directional spawn (0065b6e0, zero position and direction), and one draw list
(00657b90) after each update (006598b0) with live particles. Follow slot 0 by
list rank until removal. Rows give tick, remaining, divisor, packed ARGB,
relative frame, sprite index, packet size, flags, rotation, live count and packet XYZ. These are isolated runs,
not a replay of RSE timing or random state.

| ID | Sequence | Initial write | First → last packet | Observed sprite indices | Samples |
|---|---:|---|---|---|---:|
| 16 Smoke2 | 10 | FFE5E2E4 | FFDED8D8 → 006C7886 | 33–39 | 131 |
| 24 LargeExplosion | 5 | B9FFFFFF | B9FFFAD2 → 2DFF0000 | 57–69 | 21 |
| 79 Create1 | 12 | FFFFABC1 | FFFFABC1 → FFFFABC1 | 71–85 | 41 |
| 92 BigSmokePuff | 3 | 00FFFFFF | 4CFFFFFF → 00FFFFFF | 25–31 | 36 |

Mode 0 starts at key 15 (00659f64). With remaining life R and divisor D,
0065b24e selects key floor(15 R/D) at owner +0xd8, stride 4. Mode 2 holds
the initial random key here. For N frames the relative index is
N−1−floor((N−1) R/D). Size is end + trunc((start−end) R/D), using signed
words +0x74 and +0xa6. The 3D packet copies color unchanged at +12, doubles
size at +20 and sets flag 0x4000 in addition to the definition flags.
For #24 the first update sampled R=20, D=21. Sequence 5 has 14 entries
starting at 56. This schedule first sees offset 1. Tick 7 gives ACFF8A00,
tick 17 gives 71FF0000 and tick 22 still has alpha 0x2d. No continuous
color interpolation or extra fade appears in this path.

### ESP reads, dimensions and blend states

The probe executes 0068eb07–0068eb59 and 0068ebac–0068ec04 with a memory
stream. It skips filename construction. Reads of 8, 4, 256, 1 and 1 bytes
precede 16 sequences of 2, 1 and 1 bytes. Thus ESP +0x10e maps to object
+0x220. Object +0x21e counts nonempty sequences. The category registry
remains a fixture with opaque frame pointers. Native 006908e0 selects the
24-byte records allocated by 006f9b70.

006fa650 stores width/height at frame +8 as a float, zero for zero height.
For a textured 3D particle, 006e63fa–006e6513 computes half-height as
unsigned packet size / 2048 and half-width as half-height times this ratio.
006e6556 converts XYZ by 1/1024 before the view transform. 006e65d3 builds
the corners before optional rotation. In Spr_pa.tpc frame 57 is 64×64 and
frame 58 is 63×59. The first two #24 packets therefore have different aspect
ratios. The half-heights are 4240/2048 and 4430/2048 in view units.

006e60c7 registers 00409f57 → 00657b90 at manager +0x94. 006e63d5
calls it. 006fa4f0 initializes texture mode 0x100 and 006fa350 optionally
switches to 0x200. The probe executes 00706630 for both mode fixtures,
then 006e6517–006e6556 on the first packet of each trace and checks that
flags stay constant. Mask 0x04 overrides texture
options with 0x200522 or, with mask 0x2000, 0x200552. Mask 0x4000 adds
0x800. 006c2a70 passes options to RenderDevice_BeginBatch. On the ordinary
006c4fe2 path the setter 006c51c0 extracts the high and low nibbles of
the low byte. The probe calls this setter separately with an empty state
cache and records the device calls.

| Effects | Options for 0x100 / 0x200 | State 19 / 20 | RGB with blending enabled |
|---|---|---|---|
| #24, #79 | 0x200d52 / 0x200d52 | 5 / 2 | source × source alpha + destination |
| #16, #92 | 0x2f56 / 0xd56 | 5 / 6 | source × source alpha + destination × (1 − source alpha) |

These are requested factors. The alternate branch at 006c4f95 when
[00be1808] has its high bit set explicitly chooses 0x52 or 0x22. The
probe does not run batching, that branch, texture upload, texture-stage
modulation or GPU rasterization. Final pixels and first visible frame
remain unverified. See Microsoft [render states](https://learn.microsoft.com/en-us/windows/win32/direct3d9/d3drenderstatetype)
and [blend constants](https://learn.microsoft.com/en-us/windows/win32/direct3d9/d3dblend)
for the numeric mapping.

### Godot presentation and regression checks

`scripts/Runtime/Rendering/ParticleSprite.cs` loads Spr_pa.esp and Spr_pa.tpc
through the game filesystem. A shared RGBA atlas and two MultiMesh materials
replace procedural circles, extra explosion layers and category-specific
tints. Current presentation uses 33 ms steps (PLB footer), the native
signed and masked random remainders (0065b570 / 0065b5c0), phase selection
(00659ce0), allocation (00659e20), drag and gravity (0065b140), emitter
motion (0065a8d0) and the packet calculations above. The first call after
native manager reset is idle. The regression starts at the first active
update. The RNG stream is shared per RSE host, independent of gameplay.

00499720 binds table index i to ordinal u16(+0x46) + i in the model.
0049a3d0 checks the number and mask 0x100. 006acbd0 normalizes the third
matrix axis and reverses it for runtime flag 0x10 (model bit 0x400).
Cliff event 1 selects ordinal 43 (ex4), event 4 ordinal 37 (ex2), and
event 61 ordinal 84 (DummyE10). Names and level-specific guesses are no
longer used to select the emitter. Science and wIntro use the same lookup.

Run Godot .NET with a real renderer, the original data mounted, and the
extracted TPC for the independent size check. The dummy rendering backend
does not retain MultiMesh readback. For example, from the project root:

```sh
godot --fixed-fps 30 --script res://tools/test_particle_packets.gd
godot --fixed-fps 30 --script res://tools/test_rse_particles.gd -- arabian obstacle cliff
godot --fixed-fps 30 --script res://tools/test_rse_particles.gd -- science
godot --fixed-fps 30 --script res://tools/test_rse_particles.gd -- wIntro
godot --fixed-fps 30 --script res://tools/test_rse_particles.gd -- science catalog
godot --fixed-fps 30 --script res://tools/test_particle_browser.gd -- --capture
```

`tools/rea/particle-render-cliff.json` contains the rows from the four
native commands above keyed by decimal effect ID. The packet test reads
the first slot from the real Godot instance buffer after each step and
checks color, image index, dimensions, rotation, live count, position and
material blend selection. It covers 229 samples in isolation. It cannot
establish final pixel identity, shared pool pressure, cross-emitter RNG
order, alternate device modes, auxiliary templates, terrain bounce or
all animated orientations. Effects without a sprite use the untextured
quad path. Weather debug rendering is separate.

## Fountain Case Study

The fountain is the current anchor example for keeping particle evidence separate from authored mesh animation.

- Particle track:
  - `fountain.sam` uses `Info.CreateParticleEffect = 81` and `Info.DestroyParticleEffect = 77`.
  - Those IDs map to `Create3` and `Destroy3` in `Tp2.plb`.
  - `Create3`, `Destroy3`, and the other nearby `Create*` / `Destroy*` entries share the same warm orange/yellow palette family, not a blue water palette.
  - No current executable trace proves that the fountain's visible looping water spray is coming from those lifecycle particle IDs.
- Texture-animation track:
  - `fountain.MD2`, `fountainm.MD2`, and `fountainc.MD2` reference authored water/spray content such as `water1` through `water12` and `spray`.
  - The fountain asset folders also contain water-specific textures such as `water2.tga` and `waterdown.tga`.
  - `fountain.RSE` only drives object animation timing and uses `ADDOBJ 3`, not `SPARK`.
  - That means the visible fountain spray/water loop is currently best explained as authored mesh/material animation plus HMP/RSE playback, not as a verified particle-system effect.

## Evidence Rule

- Treat a visual effect as particle-driven only when the executable trace shows a particle ID or effect type reaching the particle manager.
- Treat a visual effect as authored animation when mesh references, `HMP`, `RSE`, and texture folders explain it without a particle-manager handoff.
- Do not use weather-particle texture binding as proof that unrelated fountain water visuals are particles.

## Implemented

- Fixed-record `.plb` parser in `OpenTP.Files`
- Auxiliary table parsing
- ARGB ramp decoding for primary particle entries
- FileTools structured particle inspector for `.plb`

## Missing

- Field-by-field naming for the scalar/control word ranges
- Runtime particle playback wired to the Godot renderer
- Authoring/export support
- General particle texture binding rules outside the weather paths

## Unknowns

- Exact semantics of most scalar/control words
- Precise role of the 8-byte footer after the auxiliary table
- How the auxiliary table maps into engine-side collision/UI behavior beyond the known names
- Which non-weather particle families use external sprite textures versus palette-only/generated rendering
- The exact executable path that copies `CreateParticleEffect` / `DestroyParticleEffect` SAM keys into the runtime effect records consumed by `FUN_006ad3c0`
- Whether fountain lifecycle events actually trigger `Create3` / `Destroy3` in gameplay, versus only carrying those IDs as dormant metadata

## Examples

- `Tp2.plb`
- Primary entries: `Sparks`, `Smoke`, `Firework1`, `WaterFall`, `Create2`
- Common object metadata IDs: `77=Destroy3`, `81=Create3`, `82=Create4`
- Auxiliary entries: `Coll`, `Coll2`, `UIAttr`, `UIRepel`, `KeyAttr`, `UiBigRepel`

## References

- [Supported formats](../reference/supported-formats.md)
- [Reverse engineering](../concepts/reverse-engineering.md)
