---
title: Native terrain sample resource recovery
summary: Proven HMP byte-cache and MD2 descriptor provenance, with shipped-corpus original-instruction checks and explicit integration limits.
kind: reference
status: active
audience: both
last_verified: 2026-11-14
source_paths:
  - OGData/Game.exe
  - source/OpenTP.Files/Formats/Model/NativeTerrainSampleData.cs
  - source/OpenTP.Files.Tests/NativeTerrainSampleDataTests.cs
  - tools/native_terrain_source_oracle.py
related:
  - flyingride-rea-terrain.md
  - subsystem-parkmap.md
---

# Native terrain sample sources

## Result and limits

The `owner+0xcc` source is an **HMP byte-cache resource**, not a quantization of
`base.MD2`'s float corner grid. The pre-relocation descriptor is directly addressed
by the MD2 file's DWORD at `+0x78`. Both structures now have format-backed raw
extraction. No rendering height interpolation, guessed byte conversion, generated
flat grid, runtime-ID mapping, or live-engine activation is added.

`NativeTerrainSampleData.FromHmpBytes(hmp, expectedWidth, expectedDepth)` retains
the raw 48-byte header, all three byte sections and their file offsets.
`FromBytes(model, hmp, expectedWidth, expectedDepth)` additionally retains the
raw source record and the exact DWORDs at record `+40/+44/+48`. A caller must
select the resources; this API does not prove that arbitrary two inputs form a
reachable runtime pair. The model admission is deliberately restricted to the
observed `0xdd` self-relative layout with model flag mask `0x1`. Rejected/missing HMP
caches do not produce substitute data.

This is an extraction component, not a live adapter. Existing synthetic/default
sources are outside this worker's new-files-only ownership and are not removed.
It would be incorrect to claim that global map-height queries now have real data.
The original `004a8430` fallback for the base landscape remains unimplemented.

## Executable identity and retained evidence

All executable claims below bind to `OGData/Game.exe` SHA-256
`6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7`, verified before
analysis and by the oracle on every run. Analysis used REA with the existing
Ghidra project in private-copy/read-only mode, Node
`/home/bazzite/tools/rea-node/node_modules/.bin/node`, Ghidra
`/home/bazzite/tools/ghidra_12.1.4_PUBLIC`, and `tools/rea/native-batch.mjs`.

Existing terrain dossiers and `flyingride-rea-terrain.md` were read first.
Their full parent records were recovered from the exported bundles, rather than
mistaking summary projections for decompilation. New evidence and asset copies
are retained in `/home/bazzite/Documents/repos/OpenTPI-rea-terrain-source-next/`.
Nine successful batch exports (`rea-2` through `rea-10`) were read back by the
batch helper. Across them there are **19 unique analyze_function parent records**
and **2 value traces** (21 dossier occurrences because the trace export also
retains two prior-equivalent dossiers). `record-provenance.json` lists every
record ID and bundle. Both value-trace graph projections report truncation;
the complete retained function assembly and bounded instruction execution, not
an assertion of complete interprocedural value-flow coverage, support the fields.

| Function / use | Full retained Evidence ID |
|---|---|
| `004c2e20` resource acquisition / HMP name / gate | `ev_fbce8414398b7bc5fcab85c1a7a2217bdd584064bb27ae0c4e8375de05d61ade` |
| `004c2080` model-to-owner construction | `ev_70980da40a12dc4fb2b90f0f9ce6e2cb0ee54c96acda16b7831abd083dacc6ce` |
| `004d6f20` disk model relocation | `ev_5617fcc6653ad7c029db23fe4626c53d14445c622ff5519cb3ad0efbf8a2e968` |
| `004b6ee0` wrapper construction | `ev_544d8321adab39346b4e9d62e3598ba2a9ed17861f8dfd4b91cedcc7be039156` |
| `004a6e50` HMP load/accept/generate/attach | `ev_d303adfcc0afa035a064fff072f803f0070f46d5a22bff4c63cd4b331091c5b2` |
| `004a7120` byte-cache generation and dimensions | `ev_79a1f36e5473aea1855d14f829799f2bc4385cd59edf1419488c3b741ebe98a0` |
| `004044d5` HMP loader thunk caller | `ev_622876e92e267e6aa48e79eea0a34dea929277dd044dfef44841711787bbc146` |
| `004a4dd0` distinct base-landscape loading | `ev_3232ecc6458093fc32c4ce32e4d72e072727d3b9119743b8312d269d35bc5359` |
| HMP loader bounded value trace | `ev_23476f1a21995f67759de2b6b262f4dcc92a0c3054e66b1efc8e01f9be4a2d50` |
| MD2 relocation bounded value trace | `ev_d3d133b46153aeb0cc7b5e973d3ed537ff8dbf820e041217929eb15d951eeab1` |

The initial batch included an invalid, unobserved `00401a64` entry and stopped
before producing dossiers. It was not evidence of a loader. The corrected batch
used observed functions; no canonical project repair/import was performed.
A direct-PE instruction scan located the `+cc` writer at `004a707f`; its whole
function was then decompiled with REA. `pe-disassembly.txt` and `cc-writes.txt`
retain the corroboration, not a substitute decompiler claim.

## Actual instruction chain

### MD2 file to descriptor `+78`

1. `004c2e20` calls `004c1740` for resource search registration, then `004c2080`
   to build the owner from the requested model.
2. `004c2080` loads the actual model buffer through `004d6f20`; the cached-model
   path `004c1e20` constructs a wrapper with `004b6ee0`. The alternate
   `004d7830` path also calls `004d6f20`, then `004b6ee0`.
3. `004d6f20` opens and reads immutable resource bytes via
   `00770800/004d9d00/00770aa0/00770ad0`, checks magic `1cd15d46`, and accepts
   the admitted `0xdd` branch. At `004d708f..004d7098`, a nonzero **file DWORD
   `+78` is incremented by the actual buffer base**. This is the original
   address relationship, not an offset inferred from plausible floats.
4. `004b6ee0` allocates a zeroed `0x40` wrapper and stores the relocated file
   buffer at wrapper `+4`; `004c2080` stores that wrapper in owner `+8`.
5. The previously retained `004aafb0` copy dossier
   `ev_b2737de9082e3568e4419269d1c15d5ff1faf6524f50175b2d1ecdd42c8c19e0`
   proves the record copy sizes: `0xa0`, or `0x58` when record flag `0x200` is set.
   Its copy-with-arrays branch rebases the record pointer instead. The existing
   `004ac0e0` dossier proves owner `+cc` is retained by the owner-image copy.

Thus the pre-relocation source record is `file + LE32(file[0x78])`, while runtime
sampling follows `owner+8 -> wrapper+4 -> relocated descriptor+78 -> record`.
The extractor deliberately preserves unrelocated record bytes; internal pointers
inside that record are still file-relative, not a usable runtime memory image.

### Resource to owner `+cc`

1. Inside `004c2e20`, the raw fifth stack dword's bit **`0x400`** gates byte-cache acquisition at `004c31db` (`test bh,0x4`). Do not confuse this with the earlier `004c2eb4` test of raw bit `0x4000`, which sets a separate normalized local `EBP` bit `0x400`.
   `004c31f3..004c3267` replaces/appends the model extension with the literal at
   `009af0b4`, verified from the PE as **`.hmp`**.
2. `004c327e` calls `004044d5 -> 004a6e50` with owner, requested width, requested
   depth, HMP path, placement-data pointer and caller `flags & 0x800`.
3. `004a6e50` opens that resource in `rb`, allocates and reads it. At
   `004a6eb7..004a6ec6` it accepts only DWORDs `ab1e0003` and `00640005`.
4. At `004a6ec8..004a6edd`, header DWORDs `+0c/+10/+14` become absolute pointers
   by **adding the loaded HMP allocation base**. At `004a6efd..004a6f0f`, header
   ushort `+8/+a` must equal the two requested dimensions.
5. Failure or dimension mismatch takes `004a7120`, which constructs the cache
   from model geometry. The loaded/generated grid's six DWORDs `+18..+2f` are
   copied to model descriptor `+80..+97` at `004a7066..004a707a`.
   **`004a707f` writes the grid pointer to owner `+cc`.** If a secondary owner
   exists at owner `+d0`, `004c3294..004c329a` shares this exact grid pointer.

The accepted HMP branch is now executable-checked across the shipped corpus.
The geometry-generation branch is not ported: the extractor refuses instead of
rasterizing with a guessed formula or writing generated caches into original data.
The loader also has a disk-write cache path after generation; the oracle forbids
entering that branch and never hooks it into real original files.

## Proven HMP data layout

| File offset | Source-backed meaning |
|---|---|
| `00` | DWORD `ab1e0003` |
| `04` | DWORD `00640005` |
| `08/0a` | unsigned ushort grid width / depth |
| `0c` | file-relative pointer to `25 * width * depth` fine byte samples |
| `10` | file-relative pointer to `width * depth` coarse sample bytes |
| `14` | file-relative pointer to `width * depth` mask bytes |
| `18..2f` | six raw bounds DWORDs, copied unchanged into descriptor `+80` |

`004a7120` allocates `27*width*depth` bytes and places the sections consecutively.
Its `004a754b` onward loops take the maximum over each 5x5 fine block into the
coarse sample section on the `param_5 == 0` branch; the other branch has separate
conversion arithmetic and is not implemented. This does not turn these bytes
into animation-frame tables. Existing `HmpFile` animation-oriented naming is not
used as native terrain evidence or modified by this worker.

The existing sampler at `004a8760` reads unsigned byte
`*(grid[+10] + wrap32(column - row*ushort(grid[+8])))`, multiplies by the exact
binary32 `0093afc4=3ec8c8c9`, and adds record `+44`. Neither this arithmetic nor
base-landscape float heights establish a byte source without the loader chain.
The new extractor does **no height arithmetic** and preserves NaN payloads,
signed zero and other record bit patterns without float conversions.

Managed input bounds/positive-dimension checks are explicit safety admission,
not a claim that malformed original native files fail with managed exceptions.
Pointers are read from the header, not inferred from expected contiguous layout.

## Corpus and original-instruction verification

`WadArchive` was used for DWFB entry data and RefPack decoding. The test enumerates
all **624 physical WADs** under immutable `OGData/Data/levels`, recursively walks
archive directories and checks every HMP and every `base.MD2` entry:

- **869/869 HMP resources** decoded and extracted, zero unreadable/empty selected
  entries. All have the admitted signatures and length `48 + 27*width*depth`.
- **7,859 coarse sample bytes**, **719 distinct HMP SHA-256 values**;
  **864/869** caches contain nonzero coarse samples and **450/869** are nonconstant.
- **8/8 `base.MD2` resources**: arabian, fantasy, hallow, jungle, science, space,
  wIntro and water. All are version `0xdd`. **No `base.hmp` entry** was found in
  this levels-WAD corpus. That bounded absence does not mean no loose or generated
  cache can ever exist, nor that every WAD resource is selected in live gameplay.

`corpus.json` stores resource paths, byte lengths, SHA-256, dimensions and offsets.
`native-manifest.json`, `native-results.json` and `corpus-summary.json` are
retained externally. Exact base record file offsets:

| Level | `file[+78]` | record flags | raw `+40/+44/+48` DWORDs |
|---|---:|---:|---|
| arabian | `18ba40` | `4` | `0 / 0 / 0` |
| fantasy | `11daf8` | `300` | `0 / 0 / 0` |
| hallow | `11b090` | `300` | `0 / 0 / 0` |
| jungle | `150548` | `300` | `0 / 0 / 0` |
| science | `18f1e0` | `4` | `0 / 0 / 0` |
| space | `1229c0` | `300` | `0 / 0 / 0` |
| wIntro | `155e94` | `4` | `0 / 0 / 0` |
| water | `196fac` | `200` | `0 / 0 / 0` |

The new oracle runs original PE instruction bytes in pinned **Unicorn 2.1.4**,
with **pefile 2024.8.26**. It verifies **877 original-instruction resource probes**:
869 accepted HMP loads and 8 complete base-MD2 relocations. Every HMP post-image
must equal the entire source file except exactly three relocated pointer cells;
owner `+cc` and the six descriptor-bounds writes are checked. Every MD2 must
return its allocated buffer, rebase its original `+78` offset and preserve the
three record DWORDs. IO service order is checked as open/size/allocate/read/close.
All model string searches are actual byte searches in the fixture service.

IO/allocation services and the HMP branch's surrounding owner/wrapper/descriptor
images are declared fixtures, **not captured Windows state**. No rasterizer,
terrain arithmetic, runtime owner lookup or resource-path resolver is substituted
and then claimed verified. This is original-instruction emulation, not native
x87/hardware execution or whole-game parity. Execution outside admitted function
ranges and fixture services fails; the instruction budget is 500,000 per resource.

Strict RED was observed before each production slice: missing source type
(behavioral assertion, not compile failure), missing dimension rejection,
missing combined-record method, then missing executable oracle. Logs
`red-1.log` through `red-4.log` retain those failures. Final focused tests:
**7/7 passed**; normal complete Files test project: **58/58 passed**; normal
Simulation test project: **533/533 passed**, no skips.
A malformed HMP is rejected with `not native HMP` under Python `-O`; no result
file is written (`rejection-result.json`). `git diff --check` passed and the
index remained empty. Documentation validation is blocked by existing frontmatter
errors in `flyingride-rea-terrain-angle-integration.md`, `subsystem-camera.md`,
`subsystem-rse.md` and `tpw-hoardings-and-land-buying.md`; the new page passed.

```sh
dotnet test source/OpenTP.Files.Tests/OpenTP.Files.Tests.csproj --no-restore --filter FullyQualifiedName~NativeTerrainSampleDataTests
# Test creates a real-resource manifest under ~/.hermes/cache/scratch/native-terrain-*.
/home/bazzite/tools/opentpi-oracle-venv/bin/python tools/native_terrain_source_oracle.py --manifest /absolute/manifest.json --output /absolute/new-result.json
```

The oracle finds the repository relative to its own file and independently pins
the original PE. It does not require a worker dossier to execute. Output paths
must be new. Test execution requires the original data and the pinned Python
environment; `OPENTPI_ORACLE_PYTHON` can select an equivalent environment.

## Genuinely remaining loader/integration gaps

1. **First live-source unknown:** for the actual sampled owner ID from
   `00a327a4`, identify its selected registered resource, the request dimensions
   and creation flags/path reaching `004c2e20`. The filename transformation and
   attachment above are proven; a per-owner live mapping is not. Same-basename
   archive membership is not substituted for this mapping.
2. If that owner has no accepted shipped cache, native `004a7120` plus
   `004a7830` geometry rasterization and its rendering/animation dependencies
   must be reconstructed or an actual relocated grid captured. The new parser
   cannot honestly supply a substitute. The native generator has not been run
   against the shipped models in this batch.
3. Raw disk record `+40/+44/+48` is not automatically the runtime placed triple.
   Runtime placement/transform writers, orientation and origin overrides still
   require their own trace before building a sampler memory image. The full raw
   record is retained so those writes can be applied without losing source bits.
4. The distinct `base.MD2 +6c` float corner grid belongs to the `004a8430`
   fallback path. It is not the HMP byte buffer. Elimination of a flat global
   fallback requires that original extended-arithmetic sampler, not this parser.

No existing repository file was edited, staged, committed or deleted by this
worker. Original assets/executable and canonical Ghidra project remain read-only.
