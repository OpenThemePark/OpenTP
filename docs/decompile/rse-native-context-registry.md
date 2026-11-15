---
title: Bounded native RSE context registry and SPAWNSOUND binding
summary: Original-loader context construction, raw string-pool SPAWNSOUND selection, companion COPY initialization and two first-match Resolve walks, without live scheduling or audio allocation.
kind: reference
status: active
audience: both
last_verified: 2026-11-15
source_paths:
  - source/OpenTP.Files/Formats/VM/RseNativeContextRegistry.cs
  - source/OpenTP.Files.Tests/RseNativeContextRegistryTests.cs
  - tools/rse_native_context_registry_x86_oracle.py
  - OGData/Game.exe
related:
  - subsystem-rse.md
  - rse-native-clock-random.md
---

# Implemented boundary

`OpenTP.RseNativeContextRegistry` is a disconnected bounded port over a caller-owned
x86 byte image. It does not modify `RseFile`, the shared VM, a movement service, or
normal Godot launch. Its memory accessors must be ordinary passive byte-image
reads/writes. Its two engine boundaries are `open(path) -> original byte[]?` and
`allocate(size) -> x86 address`; no allocator, WAD path resolver, audio backend,
clock or scheduler is silently supplied.

The caller explicitly seeds gate `00b8c5b8`, serial counter `00b8c5c0`, count
`00b8c5c4` and list head `00b8c5c8`. No seed is inferred from a SAM ID. These
operations are admitted:

- `Load(path, objectAssociation: 0, mode)` reproduces the null-association branch
  of `006aec50`: zero a real `f4`-byte node, increment count and prepend the node,
  fix the old head's previous link, allocate/zero its variable table, load original
  code and raw pool, assign the current serial and increment the counter, then copy
  the source directory. Insertion precedes table/code allocation; serial assignment
  follows pool loading and precedes directory allocation. These ordering points are
  compared at every allocator boundary, not only after return.
- `SpawnSound(ctx)` consumes opcode `80000040` and operand `10000012` at the
  caller-selected raw word PC. Operand payload **18 is a byte offset** in the
  original NUL-delimited pool, not `RseFile.Strings[18]`. It concatenates context
  `+38` directory and pool `+34 + offset`, calls the nested loader with zero
  association/mode, and publishes the returned serial at the retained main node's
  `+14` (`006aa1dd`). It neither executes nor populates the child automatically.
- `InitializeCompanionFirstSlice(ctx, maxInstructions)` explicitly admits a fresh
  companion PC0 and a bounded first scheduling opportunity. This is a separate
  bounded instruction consumer, **not a second general VM or a scheduler**. It
  implements COPY3 (`006a7452..006a74ea`) and stops on ENDSLICE6. COPY supports a
  tagged variable destination, variable source or signed low16 immediate, writes
  the table and reloads result `+48`. Jump-table entry6 targets **006a7441**, not
  `006a743b`: it clears `+98` budget without clearing global `00b8c5b4`.
- `Resolve(mainSerial, signedSelector)` ports `006b0cd0..006b0d27`: retain the list
  head, find the **first** main serial, read that node's `+14`, then start another
  first-match walk at the retained head. Read companion `+1c[selector]` only when
  signed selector is nonnegative and below signed `+8c`. Gate/key/companion failure
  or invalid selector returns the executable's zero. There is no sound-ID map,
  dictionary replacement policy, synthetic owner, or fake-flight fallback.

# Raw format and admissions

File header is 52 bytes: variable count at `+08`, header budget at `+10`, code-word
count at `+30`, code at `+34`, then DWORD pool-byte count and the entire raw pool.
Variable debug-name records follow that pool and are not consumed by the native
loader. The admitted original version bytes are `51 0f 01 00`. Auxiliary counts at
`+0c/+14/+18/+1c` must be zero (true of all six selected shipped scripts); their
nonzero allocation/initialization branches remain unqualified and throw.

The header budget50 is retained at context `+94`; context `+c0` is independently
initialized to50; `+98` starts zero. Node links `+00/+04`, runtime serial `+08`,
separate association `+10`, companion serial `+14`, code `+18/+50`, variables
`+1c/+8c`, raw pool `+34/+90` and directory `+38` remain actual image fields, not
parallel managed state. All `f4` node bytes, variable/code/pool/directory allocation
bytes, list links, globals and allocation order are differentially compared.

Admission limits: ASCII backslash-directory paths at most255 characters, each
allocation below64 KiB, bounded header/code/pool sizes, fresh first slice with an
explicit instruction cap1..1000, and at most4096 nodes per Resolve walk. Malformed,
truncated, out-of-allocation or unsupported operations throw rather than manufacture
a binding. Missing file or disabled native loader gate returns zero; this is not an
engine-service implementation. Object/mesh association other than zero throws;
`mode` has no effect in the admitted null-association branch. Memory callbacks are
not arbitrary reentrant engine services. Native allocator failure/partial teardown,
nonzero auxiliary tables and malformed-file side effects are not qualified.

Trust boundary: path length/encoding validation is **not a filesystem sandbox**
and does not reject traversal. The injected `open` callback must enforce its WAD
namespace or filesystem root before accepting untrusted paths; this port does not
open host files itself. Image pointers/counts and passive memory callbacks remain
caller-trusted. The registry has no independent allocation-ownership map, so callers
must provide valid mapped storage and must not expose it to arbitrary image mutation.

# Original corpus results

The SHA-bound original PE is
`6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7`.
The oracle executes its real loader, dispatcher/SPAWNSOUND/COPY/ENDSLICE and
`00409db3 -> 006b0cd0` thunk. It imports no sibling external probe. Original WAD
entries are read/decompressed directly from repository `OGData`. Main/companion
hashes are explicitly pinned in the tool, and the managed fixture embeds the
original raw RSE bytes and resulting native state (gzip/base64 JSON).

| WAD under `OGData/Data/levels` | First child table after native first yield | Resolve slots0 /10 |
|---|---|---|
| `science/rides/tourride.wad` | eleven zeros; first opcode is ENDSLICE | 0 /0 |
| `water/rides/TourRide.wad` | `[157,143,143,143,143,143,143,143,143,143,31]` from eleven COPYs | 157 /31 |
| `arabian/rides/tourride.wad` | same eleven original COPYs as water | 157 /31 |

Science zero is a genuine initialization result, not a missing-service default.
Water/Arabian157 is a sound-ID input;31 is the adjustment/channel selector used by
movement, **neither is an allocated backend handle**.

Counter admission `0x123456` produces first main1193046, its child1193047, second
main1193048 and second child1193049. Eight snapshots per theme prove preload-zero,
publication, first yield, interleaving/prepend, duplicate companion and duplicate
main first-match behavior. Duplicate keys are generated by explicitly reseeding
the counter before **real native loads**, not by fabricating registry nodes.
Selectors0,10,-1,11,int.MinValue,int.MaxValue, absent key, unbound companion and
disabled gate are replayed. A separate labelled synthetic program exercises signed
COPY `ffffffff` and variable-source COPY through original PE instructions; it is
not counted as shipped continuation. Allocations are poisoned in both replay and
managed tests so native zeroing is not hidden by the host allocator.

Bounded archive inventory: three WADs,142 entries, nine selected SAM/RSE entries,
eight unique selected decompressed hashes, zero selected failures. This is not a
claim to decode all other entries or the entire installation.

# Evidence and reproduction

Read-before-port retained evidence: sibling
`OpenTPI-rea-live-resource-binding-next/REPORT.md`, `probe.py`, complete REA parent
records under `parents/`, plus `spawnsound.asm` and `resolve.asm`.
Loader parent: `ev_8d007c373302c5e35c0b4ea9544c5380d9483862ff57c32462f84ab85b04a448`;
Resolve parent: `ev_a0eb8be3370e6ca9e51b6ccda5ba302ff5a79f32b632a9e030ceb1b6350e5e47`;
dispatcher parent: `ev_01ebb2dfa6cfcac33462047cd7a8deb3205d46d0131f05a83fd138803c405cf4`.
The dispatcher dossier's indirect jump-table recovery remains incomplete; exact
original handler/thunk bytes and original-instruction replay qualify this bounded
set, not an invented complete REA call-path result.

From repository root, with Python packages `unicorn==2.1.4` and
`pefile==2024.8.26` in a venv and original `OGData` present:

```sh
python tools/rse_native_context_registry_x86_oracle.py \
  --output /absolute/external/output \
  --verify-fixture source/OpenTP.Files.Tests/RseNativeContextRegistryTests.cs
python -O tools/rse_native_context_registry_x86_oracle.py \
  --output /absolute/external/output \
  --verify-fixture source/OpenTP.Files.Tests/RseNativeContextRegistryTests.cs
dotnet test source/OpenTP.Files.Tests/OpenTP.Files.Tests.csproj \
  --filter FullyQualifiedName~RseNativeContextRegistryTests
dotnet test source/OpenTP.sln -m:1
```

Normal/optimized output and the embedded fixture are compared structurally using
explicit exception checks, never Python assertions. The managed tests require no
external observations, PE, WADs, Python, sibling report, ResourceCore or TerrainSource
artifact. Regeneration requires original data, as explicitly stated above.

# Remaining native dependency

No original live-session counter/registry/object-placement capture exists here.
The first companion opportunity is explicitly selected, not observed in the full
native schedule relative to movement. Non-null object/mesh association, engine
file lookup/allocation, full loader auxiliary tables, full VM scheduling, audio
allocation, real stream handles, owner lifecycle/cleanup and movement continuation
remain external/unimplemented. Nothing activates a Godot feature or changes a
movement exception to zero. Parent integration must bind the same main serial to
owner `+54` while respecting child allocations; the two old synthetic fixture main
IDs1193046/1193047 cannot both be pasted into this actual interleaved sequence.
