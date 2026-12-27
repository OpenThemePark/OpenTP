---
title: Bounded shipped MD2 animation descriptor binding and cloning
summary: SHA-qualified three-theme companion descriptor relocation and exact original-instruction descriptor clone images; full model construction and pose integration remain gated.
kind: reference
status: active
audience: both
last_verified: 2026-12-13
source_paths:
  - OGData/Game.exe
  - source/OpenTP.Files/Formats/Model/NativeAnimationModelBinding.cs
  - source/OpenTP.Files.Tests/NativeAnimationModelBindingTests.cs
  - tools/native_animation_model_binding_x86_oracle.py
related:
  - native-animation-advance.md
  - native-animation-request.md
  - native-animation-section.md
---

# Shipped MD2 descriptor binding: bounded, opt-in, disconnected

## Delivered boundary

`NativeAnimationModelBinding.BindRaw(theme, slot, bytes, fileBase)` implements the
**descriptor graph projection** of `004d6f20` for 21 SHA-qualified original MD2
companions. `CloneDescriptor(cloneBase)` implements `004abd00`: exact 0x48 header,
0x40 section records, conditional 0x34 payloads and count*0x14 nested records.
Tests compare complete descriptor-clone allocations against original instructions,
including pointer identities and all bytes, not only semantic fields or hashes.
All source input is copied **before** SHA qualification; qualification and parsing
use that same private snapshot, so concurrent caller mutation cannot substitute
unqualified bytes between hashing and copying. The copy itself is not an atomic
snapshot of concurrently written caller storage; any copied bytes must still pass
the exact SHA qualification. `RelocatedFile` returns a new detached snapshot on
every access, preserving its `ReadOnlyMemory<byte>` API without exposing private
storage through `MemoryMarshal.TryGetArray`. Internal pointer checks use the private
image length directly and do not allocate public snapshots. Clone allocations
remain independent mutable byte arrays. Unknown theme/slot/hash, altered files,
zero/overflow addresses and source-overlapping clone ranges are rejected, not
routed to a guessed fallback.

This intentionally chooses the bounded raw-descriptor/clone unit rather than
presenting a partial model constructor as complete. **There is no managed
00499720 owner-state allocator, 004aafb0 resource clone, or 004ac0e0 model/channel
clone in this API.** Those original routines execute in the oracle and retain
actual allocations, owner+28, model/channel bytes and identity manifests. They
are not replaced with a fabricated owner+28 or claimed as managed implementations.
`RelocatedFile` contains only descriptor-graph relocation plus file+98; unrelated
geometry/header bytes are not a loaded native model image. It is not suitable
for the production loader or a request/pose host.

## Canonical identity and evidence

PE SHA256: `6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7`.
Research and implementation started at HEAD
`bf8f540266c535a696e23a8d7c674e57d2366126` in an already dirty tree.
The complete retained report was read before the probes, with no broad REA replay:
`../OpenTPI-rea-animation-model-binding-next/REPORT.md` and its actual `probe.py`,
`corpus.py`, `verify.py`, complete loader and descriptor-clone pseudocode.
Key retained REA parents:

- `004ac0e0`: `ev_6c36e5c2d271b8a1378eb96f2c352f6e13cd91b5a3e785b3d1b516ee1ce23652`.
- `004abd00`: `ev_5f1944c04a0653244b1b5721dbc319650d6cbfd5b4ecd8be6c6ed328ac35cd83`.
- `00499720`: `ev_895973a241a4403ee4dc01e2420779c3a7a330e7744df761385174828ba202e2`.
- `00499920`: `ev_b5dd26b65269798c062281ca2aa997bc486e8ce70480d5d0bc1315a3ccdd5b20`.
- `004dc9f0`: `ev_cedae873a157c974c1e25f27c8e73e452ffd617c43b9bcb19a6717ca3ed66d6b`.

The checked-in oracle is self-contained: repo + original OGData + pinned
Unicorn 2.1.4 / pefile 2024.8.26 only. It does not import or execute a sibling
research probe, use a production helper, or require external reports.
Its format-aware DWFB/RefPack reader reads all 142 entries across the three
selected WADs and extracts 27 selected SAM/MD2 entries. There are 21 descriptors,
43 section records and 34 conditional deep payloads. Primary plane/Bird/bird MD2
files have file+98=0: **these descriptors are companion MD2s, not HMPs**.

## Exact raw-file offsets

All offsets below refer to decompressed original companion files. Runtime
addresses use explicit injected allocation identities; they are not observed
original-session addresses. SAM IDs 1170/2170/3170, template indices, RSE serials,
and model handles remain separate namespaces.

| Theme | Animation slot | Companion | file+98 descriptor | descriptor+2c sections | Count |
|---|---:|---|---:|---:|---:|
| science | 0 | `planec.md2` | `0x2c48` | `0x2a88` | 7 |
| science | 3 | `planel.md2` | `0xd0` | `0x0` | 0 |
| science | 4 | `planes.md2` | `0xf18` | `0xe58` | 3 |
| science | 5 | `planem.md2` | `0x1360` | `0x12a0` | 3 |
| science | 6 | `planee.md2` | `0xdf8` | `0xd38` | 3 |
| science | 9 | `planeb.md2` | `0x1360` | `0x12a0` | 3 |
| science | 10 | `planer.md2` | `0x14d8` | `0x1358` | 6 |
| water | 0 | `birdc.md2` | `0x17b8` | `0x1778` | 1 |
| water | 2 | `birdi.md2` | `0x1d10` | `0x1cd0` | 1 |
| water | 3 | `birdl.md2` | `0xab8` | `0xa38` | 2 |
| water | 4 | `birds.md2` | `0x1ec8` | `0x1e48` | 2 |
| water | 5 | `birdm.md2` | `0x1f90` | `0x1f10` | 2 |
| water | 6 | `birde.md2` | `0x1c20` | `0x1ba0` | 2 |
| arabian | 0 | `birdc.md2` | `0xde8` | `0xda8` | 1 |
| arabian | 2 | `birdi.md2` | `0x1ee8` | `0x1ea8` | 1 |
| arabian | 3 | `birdl.md2` | `0x1450` | `0x1410` | 1 |
| arabian | 4 | `birds.md2` | `0x14e0` | `0x14a0` | 1 |
| arabian | 5 | `birdm.md2` | `0x1978` | `0x1938` | 1 |
| arabian | 6 | `birde.md2` | `0x1ae8` | `0x1aa8` | 1 |
| arabian | 9 | `birdb.md2` | `0x17a8` | `0x1768` | 1 |
| arabian | 10 | `birdr.md2` | `0x1628` | `0x15e8` | 1 |

The native 12-entry letter table at 0093b20c is
`C,D,I,L,S,M,E,U,W,B,R,O`. Recovered 004c2080 probes numbered companions first,
then unnumbered fallback. The oracle explicitly selects this retained unnumbered
corpus; it does not execute the full discovery loop. A present zero-section
science L descriptor is not missing content. The managed hash qualification ties
each theme/slot to its exact original bytes, not a basename coincidence.

## Relocation, cloning, and ownership

Version203 loader descriptor pointers +20/+24/+28/+2c/+30/+38/+3c are nonzero
file-relative offsets rebased to fileBase. +20 has count(+0c)*16 records with
pointers +8/+c; +30 has count(+18)*8 selector records with pointer +4. Sections
have their original nested resource graph relocated as in 004d6f20; this does
not assign a gameplay/FPS meaning to unlabelled fields.

004abd00 clones 0x48+count(+12)*0x40 bytes plus the payload tail. It publishes
clone+44=clone and, when present, clone+2c=clone+48. Only sections satisfying
`flags & 0x1000 != 0 && flags & 0x4000 == 0` own deep-copied payloads: 52 bytes
at section+28, then ushort(payload+2)*20 nested bytes, with payload+c rebased.
Other source pointers, including nested leaf-resource references, intentionally
retain source-image identity. This is not wholesale deep ownership. Keep the
source image alive while consuming those addresses. Allocation images include
all bytes; native nonzeroed allocations use poison fill 0xcd in the oracle.

The self-contained original-instruction scenario separately performs:

1. 004d6f20 loader/relocation and 004b6ee0 original primary wrapper.
2. Direct 004abd00 clones **before** primary flag/node binding, producing the
   embedded managed fixtures. These are raw bound descriptor images, not live
   post-rebinding pose images.
3. 004dcbd0 flag marking and 004dc9f0 source-primary node binding.
4. **00499720 -> 00499920**, producing actual owner+28 and traversal state.
5. Explicitly **injected** existing-template assembly: one sentinel 56-byte
   channel, real descriptor directory and eight-byte per-slot selectors.
6. Original 004ac0e0 -> 004aafb0 / 004abd00 full clone. Model+10 points at its
   model+100 channel copy; +18/+1c/+20 are flags/count/eight-byte-entry pointer
   at stride0c, not three descriptor pointers. Resource+8 retains original owner;
   resource+4 is the distinct cloned inline primary descriptor. Null template
   rejection preserves the caller's seeded output pointer.

Backend registration/finalization callbacks 0049a220/0049a2b0/004b7090 remain
logged **injected no-effect boundaries**; original instruction return1 is not
backend success. Template secondary resource+b4=0 is an explicit admission.
Direct descriptor clones add 21 allocations relative to the retained research
run: 111 total native-plus-injected allocations are not 111 native allocator
calls. Their exact identities, archive offsets, decoded hashes, complete arenas
and call manifests are generated in --out, not hardcoded as session identities.

## Reproduction and verification

```sh
dotnet test source/OpenTP.Files.Tests/OpenTP.Files.Tests.csproj \
  --filter FullyQualifiedName~NativeAnimationModelBindingTests
# Use a Python environment with unicorn==2.1.4 and pefile==2024.8.26.
python tools/native_animation_model_binding_x86_oracle.py --out /absolute/external/normal \
  --verify-fixture source/OpenTP.Files.Tests/NativeAnimationModelBindingTests.cs
python -O tools/native_animation_model_binding_x86_oracle.py --out /absolute/external/optimized \
  --verify-fixture source/OpenTP.Files.Tests/NativeAnimationModelBindingTests.cs
```

Managed tests embed zlib JSON containing original MD2 input and native allocation
images; they need neither OGData nor sibling research reports. They verify exact
21/43/34 denominators, source SHA, raw offsets, relocated graph chunks, complete
clone bytes, independent input/clone mutations and rejection. The oracle verifies
that embedded fixture JSON equals freshly executed original-instruction results,
using explicit exception paths that remain enabled with Python -O. Normal and
optimized complete arena bytes/observations were compared separately as well.

TDD RED was a real missing-type compile failure, then GREEN 23 focused tests.
A subsequent behavioral RED admitted a misaligned source base; the original
loader's `(allocation+7)&~7` contract now rejects it. Additional admission and
denominator validation gives 24 focused tests. The complete Files suite passed
1760 tests. A shared
build briefly failed because concurrently written NativeAnimationCarryCore lacked
Transition; one bounded serial retry passed, with no foreign-file edits.

The subsequent binding-integrity fix retained a genuine behavioral RED: recovering
`RelocatedFile`'s array with `MemoryMarshal.TryGetArray` and independently mutating
the descriptor count, descriptor section pointer, or clone-owned payload caused
three failures (count 7 became 248; pointer snapshot and payload clone bytes changed).
After detached snapshots and copy-before-hash qualification, all **28 focused tests**
pass. They also explicitly verify caller input is untouched by binding, caller
post-binding mutation leaves the private image/count/subsequent clones unchanged,
and complete original clone parity still holds for all 21 three-theme cases.
Empty, truncated and corrupt pointer inputs reject at SHA qualification; aligned
32-bit source overflow, left-side clone overlap and touching nonoverlapping ranges
are covered. No oracle or embedded fixture changed. Only focused tests were rerun
for this integrity fix, not the full solution/suite. The hash/copy ordering fix is
verified by inspecting the single private snapshot dataflow; no flaky concurrency
race test or claim of atomic copying is used. Parent independent re-review remains
pending for this revision.

## Remaining gates: no automatic activation or visual claim

- Managed resource-owner initialization and whole model/channel copying remain
  outside this chosen raw-descriptor unit; original execution alone does not port them.
- Replace injected template assembly by full 004c2080 construction; supply actual
  file discovery/root/quickload services and channel initialization 004decb0.
- Execute 004c3710 config-template lookup and 00a327a4 handle publication.
- Execute immediate post-clone 004e0680 -> 004dc9f0 to rewrite section+3c to the
  **cloned primary** node. Copied source-node addresses are not pose-ready nodes.
- Qualify actual 0049a220/0049a2b0 registration and 004b7090 -> 006e20b0/006e22c0
  pose construction/finalization, source-owner backend and cleanup lifecycle.
- Connect qualified images to section application, carry/restoration, time/queue
  execution and a Godot adapter, then verify original-session/visible behavior.

No HmpAnimator, production loader, GUI, automatic normal-launch activation or
visual parity change is included. Existing animation acceptance gates remain open.

## Native placed-object animation attachment trace (2026-12-08)

A further read-only Ghidra pass against `OGData/Game.exe` SHA-256
`6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7` traced
the generic placed-object loader into the animation data attachment path:

- `FUN_004c2e20` derives model flags from the placed object's flags, loads its
  primary MD2 and calls `FUN_004c2080(param_2, flags, ...)` using the object's
  basename. This is a genuine caller path for the native companion discovery,
  not just the previously inspected function in isolation.
- The same function calls `FUN_004a6e50` only under object flag `0x400`. The
  latter loads a separate resource, checks magic `0x640005`, checks the two
  requested dimensions against its header, and regenerates/copies a 3-array
  record when the resource is missing or dimensions differ. It then copies six
  fields into the primary descriptor at `owner+0x80` and stores the record at
  `owner+0xcc`.
- `FUN_004c2080` scans the M slot's numbered companions in order (suffixes `m1`, then `m2`) and writes their descriptor pointers into the slot's 8-byte section table. `FUN_004df220` indexes that table using the first two native request selectors. For this asset the requests `(5,0)` and `(5,1)` therefore resolve to the `arcadem1` and `arcadem2` descriptors, respectively.
- The decompressed original data were parsed with the repository's `WadArchive`, `RseFile`, and `ModelFile` readers. `arcadem1.MD2` SHA-256 `2e69eb3e0c0cb0b3eecd872840c30154c83a7e73fe3a8d8aa68c179bf0b759bc` and `arcadem2.MD2` SHA-256 `a93c58626755f3c976028a1a1af11f559c1617aa807522acc33373532c339da7` each contain one transform track targeting source mesh 7; primary `arcade.MD2` SHA-256 `43eb917e9eb5dc74235b18c8d645ca7b74d08898e7fa441fcb34cf115d560ea1` has mesh 7 named `arm1`. A fresh parser probe reports `frameCount=20`, `FrameDurationMs=666/833`, `track.EndTimeMs=35`, and keys `[0,20,26,31,35,80]` / `[0,20,26,31,35,100]`; each terminal key rotation is exactly equal to the key at 35. A synthetic x86 request probe with a constructed descriptor yielded 1,166 ms for delta 35, numerically close to 35×33.3 ms = 1,165.5 ms; this is not an observation of the Arcade owner. Fresh REA/Ghidra analysis shows the `FUN_004dfa30` `0.03` formula is in a separate ordinary-channel branch, while the descriptor-owner branch calls a generic record evaluator. No evidence maps that timing branch, descriptor end, or evaluator records to these compact MD2 keys. The live route uses `AnimationTickMs` (about 33.3 ms) rather than `FrameDurationMs` (666/833 ms), producing observed playback at the configured multiplier; this remains a bounded runtime hypothesis, not a native cross-check. Parsed `EndTimeMs=35` versus duplicate terminal keys at 80/100 remains unresolved.
- `arcade.hmp` is not an animation-specific outlier: a format-aware scan of all shipped WADs extracted **866/866 HMP entries**, with zero unreadable/short entries. Every one matches native header DWORDs `0xab1e0003/0x00640005` and grid-derived bounds (`offset[0]=0x30`, `offset[1]=0x30+25*w*h`, `offset[2]=0x30+26*w*h`, length `0x30+27*w*h`). The 102 3×3 examples are 291 bytes. This corpus consistency plus `FUN_004a6e50`'s native cache consumer strongly identifies the structure as a terrain byte-cache; the parser's 75/3/3 table count is a reinterpretation of those cache sections.
- The placed-object chain remains source-verified: `PopulateCatalog` registers `sideshow/arcade` from the Arabian sideshow WAD/SAM; its template loads RSE-controlled meshes with compact autoplay disabled. Live RPC confirmed the placed path and the old runtime's `arcade_hmp`, `arcade_rse`, `arcadem1/2_compact_anim` children. A controlled metadata probe observed HMP state `Idle`, step 10, then companion debug frames 16/16. Disabling `AnimationsEnabled` held the debug frames at 16 during a 150-ms window, but the HMP step counter advanced 10→13, so this is not accepted as a physical mesh freeze or visual test.
- `HmpFile.IsNativeTerrainCacheFormat` now recognizes the proven native cache header/layout, and `LevelRuntimeAttachmentInstaller` skips `HmpAnimator` for such files while retaining the RSE VM with a null animation controller. The fake HMP pose driver remains disconnected. A later, deliberately narrow legacy-runtime route now starts the compact MD2 companion for the verified Arabian Arcade request; see the live acceptance below.
- *(Superseded 2026-12-22: `RseCompactAnimationRoute` is removed; `RseClips` applies the native letter table to every object.)* Native slot/section lookup proves `TRIGANIM` selections `(5,0)` and `(5,1)` resolve to `arcadem1/2`, each targeting mesh source 7 (`arm1`). `RseCompactAnimationRoute` accepts only the Arabian Arcade resource path, animation ID 5, sections 0/1, operand3/direction 0 and channel -1, then selects the matching companion node. It starts a one-shot through `LevelLoader`; unknown paths/selectors stay disconnected. This is a legacy `RseMachine.Advance` adapter, not `NativeAnimationRequestCore` or native owner/queue/request-duration semantics; the compact track's `AnimationTickMs` conversion is a separate supported runtime approximation, not proof of exact native owner-clock parity.
- **Isolated rendered acceptance (2026-12-09).** On a disposable project clone loaded with Arabian, direct API smoke `tools/runtime_animation_rse_bridge_test.py` observed both metadata frame counters change (m1 61→79; m2 99→0 in 8.53 s). Two fixed-camera RPC screenshots about one second apart at m1 frames 15→19 differ in 2,410 pixels (>12 threshold) within crop `(1047,573)-(1190,707)`, around the small animated element; no camera movement was seen. The separate geometry-seek regression also passes. This confirms automatic progress and a rendered pose change only for this controlled route, not a fully correct jump/sequence.
- **Main-window rendered acceptance (2026-12-10).** After explicit authorization, the main Godot process was restarted with the current build; direct RPC confirmed `CurrentLevel=arabian` and spawned `sideshow/arcade` at `(24,43)`. A clean-cycle `tools/runtime_animation_rse_bridge_test.py` passed from m1/m2 `0/0`; m1 advanced `2→19→36→53→70→79` at roughly 17 ticks per 0.28 s, and m2 began progressing by 7.12 s. Mesh surfaces 10, 12–16 changed between m1 frames 2 and 24. Two steady-camera screenshots during m1 progress differed by 2,134 pixels above threshold 12 in crop `(600,100)-(1100,600)`, localized around the Arcade. This confirms current main-window RSE progress and a rendered pose, not native sequencing parity; the RSE's literal waits of 100+2,500+300+2,000 ms predict about 4.9 s between triggers and match the observed interval, while exact native wait-handler parity remains open. A later read-only 18.03-s API trace sampled every 100 ms from terminal counters (m1=79, m2=99): m2 advanced 1→99 from 1.367–3.101 s and again 7→99 from 11.366–12.966 s; m1 advanced 7→79 from 6.434–7.634 s and again 4→79 from 16.299–17.632 s. Approximate active spans were 1.73/1.20 s, gaps 3.33/3.73 s, and same-section periods about 9.9–10.0 s. The explicit RSE waits sum to 4,900 ms between triggers, consistent with the observed ~4.9–5.1-s interval; this explains the long pacing at script level, but not exact native `WAITANIM`/`WAIT4ANIM` parity. A new read-only `tools/runtime_animation_rse_geometry_test.py` passed on the main instance (18.051 s, 155 samples, starting m1/m2=79/99): both sections advanced and each frame change coincided with geometry changes on surfaces 10, 12–16. This validates automatic mesh mutation through the RSE route, not native interpolation parity.
- **Secondary feature target from the user's original-game observation (not a hardcoded instruction).** In `arabian/features/atmdesk.wad`, `atmdesk.sam` is ID 104/name `atmdesk`; `qickload.txt` lists `atmdesk.MD2` and `atmdeskm.MD2`. The base `atmdesk.MD2` parses as one static mesh `desk` (232 vertices; SHA-256 `bf60ebda63f1076f51a51b8ac99db35075a4bf158c06813c9e272d4983733b58`). The desk RSE is only `ENDSLICE` plus a branch back to word 2; it has no `TRIGANIM`. `LevelWadInstaller` also sets feature compact-animation autoplay false. The six-entry archive additionally includes `atmdesk.hmp` (696 bytes; SHA-256 `8b7444f09830ed7b988f1eba5027a0d72f04a8adbdf3656dded465b03d3c43a8`); its presence is not evidence of ticket motion. Existing native evidence separates the HMP byte-cache path (`FUN_004c2e20`/`FUN_004a6e50`) from the numbered companion enumeration (`FUN_004c2080`; `docs/decompile/subsystem-rse.md:143-155`). Since `atmdeskm.MD2` is unnumbered, its membership in that request-slot table is not established; no object owner or animation request is known. This establishes a parser/loader gap, not which mesh contains the user's observed spinning tickets or how the original triggers it. The similarly named `atm.wad` is a different object (`Info.Name="Lobby"`). Preserve the user's observation—tickets above the counter rotate slowly in the original—as a second visual acceptance target; do not synthesize motion until the native sidecar and activation path are understood.
- **Decoded sidecar and native string-xref follow-up (2026-12-10).** `WadArchive` returned `atmdeskm.MD2` as 256 decoded bytes (SHA-256 `2bc233088e8540edc65f481bc395ee94ca6286b59fae10be3df4e077ae49458d`); the complete decoded raw bytes and parser-offset checks are retained at `/home/bazzite/.hermes/cache/scratch/atm-ticket-sidecar-and-init-evidence-20261210-04.json`. The current parser reads `meshPtrProbe=0` at `+0x70`, then `animationBlockOffset=0xb8` at `+0x98`; its next field, `secondaryBlockOffset` at `0xb8+0x2c=0xe4`, is zero and fails `IsValidOffset` (`offset > 0 && offset <= length-4`). `TryReadCompactAnimation` therefore returns false at `ModelFile.CompactAnimation.cs:68` before any supported payload decoder can accept it; `ModelFile.ReadFromStream` then throws `Unsupported compact-animation MD2 payload` at `ModelFile.cs:398`. This pinpoints the managed rejection gate, not the sidecar's native format or ticket semantics. The decoded sidecar contains the ASCII bytes `atmdeskm.MD2` at `+0x18`; this is a literal observation, not an identified field. A direct ASCII/UTF-16LE scan of `Game.exe` found the short `atmdesk` label only as UTF-16LE (file offset `0x5d543c`, VA `0x9d543c`); exact `atmdesk.MD2` and `atmdeskm.MD2` literals were absent in both encodings, which does not rule out packed or constructed names. Separately, the only defined-string xref reported for `atmdesk` (`Game.exe` SHA-256 `6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7`) is executable `.text` address `0x647420`: it pushes UTF-16LE string `0x9d543c`, initializes object `0xaa14e8` through `0x7cd9e0`, then passes cleanup stub `0x647450` to `0x86fa6d`. `.data` slot `0x976d3c` contains the pointer `0x647420`; the surrounding entries are similarly shaped initializer stubs. A bounded raw scan found no direct CALL/JMP encoding to `0x647420` and the object-address literals only at the initializer/destructor sites. This is consistent with static string initialization, not proof of a WAD loader, animation owner, clock, trigger, or ticket rotation. Ghidra's defined-string inventory does not cover packed/undefined strings, so the activation path remains unknown.
- **Remaining semantic gap:** the live bridge still runs the legacy dispatcher, which maps `WAITANIM(17)` and `WAIT4ANIM(46)` to the same `IsAnimationBusy` query, unlike the native deadline/request-poll and rewind paths. `AnimationTickMs=33.3 ms` remains a managed timebase choice, not a proven mapping from the native owner clock to compact keys. A controlled 30-FPS API comparison isolated the skip: with global `AnimationSpeedMultiplier=2`, the stable sampled steps were predominantly two ticks; a temporary multiplier of 1 produced one-tick progression. The runtime now exposes `CompactAnimationSpeedMultiplier=1.0` separately, leaving the global multiplier for other systems. On the rebuilt 30-FPS Arabian instance, the 18-s read-only test recorded 144/144 stable positive sample steps of one tick; seven two-tick changes were outside stable polling intervals. Two API screenshots at m1 frames 2 and 24 differed by 2,288 pixels above threshold 12 in a small region adjacent to the visible Arcade. At the restored 60-FPS cap, a second 18-s API trace recorded 1,024 samples (median 60 FPS, minimum 43), 119 positive frame changes all of +1, and 112/112 stable positive steps of +1; one terminal wrap was observed. Both live checks passed. This validates the current OpenTP stepping at the nominal 30/60 caps and a rendered change, but does not prove native timing/interpolation parity or rule out dropped frames under load. Next gate: continue native owner/descriptor and `atmdeskm.MD2` activation work; preserve the unknown `WAITANIM`/`WAIT4ANIM` semantics and avoid broadening the bridge meanwhile.
- `0x006a7dbf` is an interior label in the shared `RSE_VM_Step` frame, not a standalone Ghidra procedure. Direct PE x86 disassembly is saved at `/home/bazzite/.hermes/cache/scratch/opentpi_triganim_entry_disasm_20261208_k.txt`. The label decodes the selector operands, handles the optional third operand when its tag is `0x40`, and calls request thunk `0x004022a7`; the executor derives speed factor from signed `context+0xc0` as `short * *(float*)0x0093ad04 + *(float*)0x0093aa78`. The returned duration is reduced by 300 and clamped to a minimum of 300, then stored at `context+0x48` and copied to the optional variable destination.
- The handler next calls `0x0040519b` with `ECX=0x00a03bc0`. That helper chain reaches the accumulated clock (`0x0041bde0 → 0x0041b9d0 → 0x0041bc60 → 0x0041c150`); it computes an absolute tick candidate as `clock + trunc(duration / speedFactor)`, stores it at `context+0xa4`, and writes `-1` to `context+0xa8`. This is native timing behavior for `TRIGANIM`, not evidence that the HMP tracks drive it.
- **Fresh-import clock slice (2026-12-08).** REA imported the exact `Game.exe` SHA-256 above in `ephemeral-source-immutable` mode. Fresh Ghidra dossiers decompile `FUN_0041bde0`, `FUN_0041b9d0`, `FUN_0041bc60`, `FUN_0041c150`, `FUN_007ccb50` and `FUN_007ccac0`; direct PE disassembly confirms the intervening 5-byte unconditional-jump thunks. The handler's `0x0040519b` entry jumps to `0x0041b760 → 0x00402cc5 → 0x0041bde0`; `0x0041bde0` then reaches `0x0041b9d0` through thunk `0x0040b6a4`, `0x0041bc60` through thunk `0x00401c67`, and `0x0041c150` through thunk `0x0040b92e`. `FUN_0041bde0` adds the DWORD at `ECX+0x48` to `FUN_0041b9d0`; `FUN_0041b9d0` returns the cached DWORD at `ECX+0x3c` when `ECX+0x38` is nonzero, otherwise adds `ECX+0x44` to `FUN_0041bc60`; `FUN_0041bc60` returns `ECX+0x28 - ECX+0x2c` when `ECX+0x30` is nonzero, otherwise subtracts `ECX+0x2c` from `FUN_0041c150`. `FUN_0041c150` samples `FUN_007ccb50`, stores the sample at `ECX+0x10`, accumulates the unsigned delta times the double at `ECX+0x20` into the double at `ECX+0x18`, then calls `0x0086fab0`. `FUN_007ccb50` only calls `FUN_007ccac0`; that helper gates on `*ECX`, uses `QueryPerformanceCounter`, and on success returns the 32-bit result of `(QPC_now - pair_at_ECX+0x10) / dword_at_ECX+0x04 + dword_at_ECX+0x08`; if the gate is zero or QPC fails, it returns `timeGetTime()`. The 64-bit counter pair, divisor, offset, cache fields, and units are not semantically named by these functions alone. This verifies the clock-helper call chain but not a cause for the visible Arcade jump. Fresh pseudocode evidence is in `/home/bazzite/.hermes/cache/scratch/opentpi_fresh_ghidra_probe_20261208_y`, `_z`, `/home/bazzite/.hermes/cache/scratch/opentpi_fresh_ghidra_probe_20261208_a1`, `_b1`, `_a2`, and `_a3`; the `procedure_references`/`procedure_info` proof for the initial thunk is in `/home/bazzite/.hermes/cache/scratch/opentpi_fresh_thunk_inspect_20261208_b`. The direct jump instructions were also checked against `OGData/Game.exe` with `objdump`.

Next native gate: trace the item-level entry selected by the `Sideshow` branch
(`DAT_00a0a588` / `0x0043cc91`) through `FUN_0043d580` and `FUN_0043d890`
to the actual Arabian Arcade descriptor and owner slot. Then connect that owner
to the known compact sections and distinguish the model-loader branch from the
separate RSE-instance owner chain. The narrow transform-time conversion now uses
`AnimationTickMs`; do not widen it into global scheduler, binding, or merge changes.
The remaining native gate is the actual owner clock/section timing and WAIT cycle,
plus the separate `atmdesk` sidecar and its activation path.

Focused evidence: `/home/bazzite/.hermes/cache/scratch/opentpi_arcade_hmp_native_exact_import_20261208_a` and `/home/bazzite/.hermes/cache/scratch/opentpi_arcade_hmp_native_placement_loader_exact_20261208_b` (target `Game.exe` SHA-256 `6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7`; exact project fingerprint `a430a587223eef74ec0f1d6a307b5cf56812ce871eeebb267fa4831d3d77d3a6`). The earlier batch `_07` used the existing repository project and is not fresh-import evidence.

A separate bounded direct-PE disassembly checked `0x004cbb60` and `0x004df220` against this same `Game.exe`. `0x004df220` reads the selected descriptor's section table at `model + slot*12 + 0x20`, then the entry's pointer at `section*8 + 4`; it passes selected values to `0x0040bbb8` under a flag condition and to `0x00408576`, confirming descriptor/section request handling but not any HMP-column mapping. `0x004cbb60` scans twelve 12-byte groups from `object+0x1c`; for each, it compares a requested DWORD against records with 8-byte stride and key at `+4`, writes optional group/record/count outputs, then dispatches through the table at `0x004cbc60`. No call/dataflow evidence connects this helper to `arcade.hmp` or animation. The full HMP-column-to-section relation therefore remains unknown.

## Targeted live pose crop (2026-12-09)

A fresh direct-API A/B sought `arcadem1` from frame 0 to frame 60 and `arcadem2` from frame 0 to frame 75, waiting 250 ms before each screenshot so the renderer could apply the selected pose. The crop around the Arcade's live projection (approximately screen `(796,41)`, crop `x=540..1040, y=0..360`) shows a visible geometry/pose change for `arcadem1` (8,552 differing pixels in the crop); the corresponding `arcadem2` crop was pixel-identical (0 differing pixels). Both components were returned to frame 0 afterward. Capture contact sheet: `/home/bazzite/.hermes/cache/scratch/opentpi_arcade_target_frame60_crop.png`.

This confirms that a manual compact seek on `arcadem1` reaches a rendered pose on the placed Arcade. It does not show that `arcadem2` is broken in general, nor establish RSE-triggered playback, time advancement, queue consumption, or a corrected jump. Immediate screenshots taken before a render-settle interval can miss the pose update; future live checks must wait for rendering and target the Arcade silhouette.

## Gates native vertex-track path and Water binding gap (2026-12-13)

Freshly re-read retained REA/Ghidra dossiers for the original `Game.exe` (SHA-256 `6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7`) establish this portion of the Water path:

- `FUN_004dc9f0` binds each compact track's `+0x14` target index to the primary mesh-state array (`model+0x70 + index*0xa0`) or, when the target is beyond the primary count, the supplemental array (`model+0x74 + (index-primaryCount)*0x58`). For Water, the decoded/extracted `Gates.MD2` member has primary count `+0x44 = 9`, table pointer `+0x70 = 0x53b8`, and mesh 5 record at file offset `0x56d8`; target 5 therefore takes the primary-array branch. The WAD-backed parser test `Water_ice_gate_track_exposes_its_native_deforming_vertex_count` passed (1/1), confirming `Meshes[5]` is `ice gate` (21 vertices). Native binding stores the selected state pointer at track `+0x3c` and marks target word 0 with `0x800`; this is an index-to-record binding, not by itself a render-buffer mapping.
- `FUN_004dfa30` iterates the tracks and calls `FUN_004ddae0`. For the Water `0x1000` track, `FUN_004ddae0` tests the `0x1000`/`0x4000` bits and reaches `FUN_004dd680` when the vertex path is admitted. Water's payload has `payloadFlags & 2` and three 0x14-byte descriptors; `FUN_004dd680` selects descriptor index 2 for the `FUN_004dcfd0` vertex decoder. The shipped M1/M2 payload targets source mesh 5 (`ice gate`) and contains indices 0..6. The native decoder microprobe on that payload returned different Y values at keys 0 and 9 for all seven indices. That is function-level execution with a controlled buffer, not a full native animation or rendered-pose capture. In the retained Ghidra pseudocode, `FUN_004dd680` passes the target-state field at `+0x60` as `FUN_004dcfd0`'s destination. The decoder uses the packed vertex ID's upper bits to select a `0x30`-byte block and the low two bits to select one of four lanes, then writes three float component planes at offsets `+0`, `+0x10`, and `+0x20`. This establishes an in-place write to the model's file-backed vertex data; it does not establish final render submission.
- **Pointer origin and allocation ownership:** `FUN_004d6f20` (`ev_6ae0b97a3cb327f82570fbce4083c1b4f9ba29a7082330f78452603915c5a273`, `/home/bazzite/.hermes/cache/scratch/gates-mesh-target-buffer-init-01/evidence.json`) allocates one model image, stores its original allocation pointer at header `+0xb0`, relocates the primary record table at header `+0x70`, and walks records at stride `0xa0`. In that loop, `piVar6` points to each record `+8`; `piVar6[0x16]` is therefore record `+0x60` (`8 + 0x16*4`), and the loader rebases each nonzero file-relative offset by adding the image base. In the decoded Water `Gates.MD2`, record 5's `+0x60` value is `0xa90`, an in-image vertex-data offset; the parser reads this field as `VertexOffset` and reads four-lane X/Y/Z component planes, matching the decoder's writes. Thus the track mutates the original model-image vertex data, not a separately allocated per-mesh animation buffer. The explicit relocation loop is bounded by the 16-bit count at header `+0x44` (9 for this sample) and advances through exactly those primary-table records at stride `0xa0`; the root is at `table + 9*0xa0`, one record beyond that loop. Consequently this function's primary-record pass does not rebase the root record's `+0x60/+0x64` values (`0x5458/0` in the sample). That does not rule out a later fixup elsewhere, but no such runtime adjustment is established yet, so those root-side values cannot be treated as valid absolute buffer pointers on this evidence alone.
- **Release paths:** `FUN_004b6f20` (`ev_f6831f3ae7f167a9114cf251bcb08e0558666ff9181f8a42948d59d7a3e4365f`, `/home/bazzite/.hermes/cache/scratch/gates-model-instance-prepare-08/evidence.json`) calls `GlobalFree` on the image's `+0xb0` allocation pointer. `FUN_004c4860` and `FUN_004c4c60` (`ev_d42c6aa9f8eb16235857b3098d951b85780b7a0de3a59b0ee6f2961d13e21541`, `ev_7b65acaca209b0b763982597c6152295588afc4ce65ac7f509521fce4f102530`; `/home/bazzite/.hermes/cache/scratch/gates-model-release-call-sites-02/evidence.json`) call this helper for each entry in an owner array at `+0xdc` with count `+0xa8`, then free the array. `FUN_004c2080` also has a failure cleanup at `0x4c260e–0x4c260f` (`PUSH EDI; CALL 0x402095 -> FUN_004b6f20`) when the loaded model's `+0x98` is zero. These establish the allocation/free mechanisms, but the exact Water owner's array slot and its normal teardown invocation remain untraced.
- **Argument-offset correction from the original call sites:** `FUN_004dfa30` calls `FUN_004ddae0` with the model-state pointer as argument 2 and the per-mesh state from `track+0x3c` as argument 4. At `0x004dde4a–0x004dde71`, `FUN_004ddae0` reads `modelState+0x30 & 4` and pushes it as `FUN_004dd680`'s fifth argument; `FUN_004dd680` forwards that mode to `FUN_004dcfd0` for overwrite versus accumulation. This is **not** `targetState+0x30`. The new original-instruction regression `tools/test_native_animation_gate_mode_source_x86.py` uses opposite model/target sentinel bits and captures fifth arguments `0` then `4`, confirming which field the call site reads; it stops before executing the handler. A separate bounded load/bind oracle for Water `Gates.MD2` plus `GatesM1.MD2` measured the loaded model state's `+0x30` as `0x21` after binding (bit `0x4` clear); it did not run the full evaluator. Evidence: `/home/bazzite/.hermes/cache/scratch/gates-water-target-mode-native-01/output-02/water-gate-target-mode.json`. These sampled values are distinct from the mesh target's `+0x30` data and from the final rendered pose.
- A focused Ghidra dossier for `FUN_004dffc0` (`ev_2e0706467cfa58b6884d8c591c6a159c6a7562fc60adade8a61660bcea7d90d2`, `/home/bazzite/.hermes/cache/scratch/gates-water-render-consumer-01/rea-run-01/evidence.json`) narrows the buffer consumer: it reads the target record's `+0x60` buffer, uses packed face indices to fetch three positions, calculates a normalized cross product, and writes that vector to a separate table referenced at target `+0x64`. `FUN_004e0450` calls it over primary mesh records only when the model-level `+0x30 & 4` bit is set. This establishes an intermediate geometry-derived read, not a copy of the deformed positions into the final render mesh. In the bounded Water load/bind sample the model bit is clear, and no full evaluator or renderer consumer has been proven.
- The WAD parser records `VertexOrder` before expansion: `mesh.Vertices[i]` is built from the raw source vertex `vertices[VertexOrder[i]]`. On Water's `ice gate` mesh, each payload source index 0..6 maps to two emitted surface vertices. Runtime binding must therefore map a raw source ID to every matching emitted corner; it must not use that raw ID as a direct index into the reordered vertex array.
- The existing Godot path still consumes only morph and transform playback: `TryBindCompactTerrainAnimation` does not carry `VertexAnimationTracks` into `CompactTerrainAnimationState`, and `RebuildTransformAnimatedMesh` rebuilds from `BaseLocalVertices`. The retained MCP regression `tools/runtime_animation_water_gate_vertex_geometry_test.py` goes RED after seeking M2 from frame 0 to 50: `icegate` (runtime surface 4, 30 vertices) retains hash `1355171605` although the animation frame advances. This establishes the managed missing-consumer cause of the immobile surface, but not a correct native-equivalent vertex application mode or final visual fix.

- **Downstream geometry-preparation path, freshly traced with REA (2026-12-13).** In `FUN_004e0450`, let `iVar2 = *(int *)(param_1+8)`; it can call `thunk_FUN_00499ab0` after its optional normal-generation loop when `*(int *)(iVar2+0x28) != 0`, `((param3 & 8) == 0 || (*(byte *)(*(int *)(iVar2+4)+0x30) & 4) != 0)`, and `(*(uint *)(param_1+4) & 0x20000000) == 0`. `FUN_00499ab0` loads the root at `*(int *)(*(int *)(iVar2+4)+0x78)`, obtains a matrix through `FUN_004da200`, and passes the output table `*(int *)(*(int *)(iVar2+0x28)+4)` into recursive `FUN_00499b30`. In its node mode (`*node & 0x20000000`), `FUN_00499b30` reads positions/normals through the parent/root pointer in `node[1]`, at offsets `+0x60/+0x64`, transforms vertices, and copies a 16-DWORD block to the output pointer stored at `outputTable + (meshIndex-startIndex)*0x14 + 4`. In the opposite node-flag branch it calls `thunk_FUN_004dbfc0`; the separately analyzed helper composes a 4×4 transform matrix, not a draw submission. `FUN_00499b30` can call `FUN_004dffc0(node)` only when both `*node & 0x10000000` and `*node & 0x10000` are set. `FUN_0049a0a0` performs the observed weighted 3-vector arithmetic; `FUN_00499350` writes a transform record through its helper chain. These are intermediate mesh/vertex-preparation operations, **not** proof of a final draw.
- **Water node/target-record identity from the original asset bytes.** The extracted `water-Gates.MD2` is 23,136 bytes, SHA-256 `22a6db896463307f6141112122c2cd5b9bf9b4ef43f3a2cd543fb6e8877df88f` (seven independent extractions matched). Its primary count is 9, table pointer is `0x53b8`, and root pointer is `0x5958`; root `+0x0c` points back to `0x53b8`. Mesh 5 is at `0x56d8 = 0x53b8 + 5*0xa0`, has mesh index 5 at `+0x50`, and links to root `0x5958` at `+4`. Thus, for the loaded image layout, the node traversed by `FUN_00499b30` is the same primary record to which `FUN_004dc9f0` binds track target 5 and over which `FUN_004e0450` iterates. `FUN_00499b30` can pass that same node to `FUN_004dffc0` under its two flag gates; the raw node flags are `0x1`, which does not establish those runtime gates. The node's raw `+0x60/+0x64` pointers are `0xa90/0x26ec`, while its parent root's raw `+0x60/+0x64` values are `0x5458/0`; the mode branch reads through the latter. The target-record identity is therefore established, but the exact runtime parent-side vertex/normal dataflow into the transformed output is not. Reproducible parsed offsets and evidence links: `/home/bazzite/.hermes/cache/scratch/gates-water-node-tree-identity-01.json`.
- **Adjacent generic model/vertex paths (not yet Water-specific).** `FUN_004c3710` sets `0x10000` on each primary record, sets `model+0x30 |= 0x40000`, then calls `FUN_004e01e0`; that helper calls `FUN_004dffc0` for every primary record at stride `0xa0` and clears `0x40000`. This is a model-initialization route distinct from `FUN_004e0450`'s optional `model+0x30 & 4` loop. One generic parent, `FUN_0046e880` (`ev_56968ffc82ac9e2984288f7ea16d1b8daef1cf53e5a43cb18fb0e7ee5921938f`), calls `FUN_004c3710` and later calls `FUN_004e0450` twice; the model selected by that path has not been matched to Gates. Separately, `FUN_004790c0` selects a primary/supplemental mesh record, writes interpolated four-lane position planes into its `+0x60` target buffer when `*record & 0x200` is clear, then calls `thunk_FUN_00499ab0` for the owning model. Its observed caller, `FUN_0047f220`, reaches it only when `(*(byte *)puVar12[1] & 1) != 0`. These show other native buffer-write/transform-preparation routes, but none is tied by current evidence to the Water Gates instance or to final draw submission. REA dossiers: `FUN_004c3710` `ev_4b3f94795c51ec870e64ab1b4dad9af41bf5e2f4d4ea7eac5e38974ce3b06bd0`, `FUN_004790c0` `ev_892e35f4838e52c1482aa3366b7da02fb212ea299d315e62392334cb91b86354`, and `FUN_0047f220` `ev_0a10444745ce7e861d88db3834f008196ec405ae1115fd361de296a37bffdff6` under `/home/bazzite/.hermes/cache/scratch/gates-water-adapter-callers-01/` and `/home/bazzite/.hermes/cache/scratch/gates-water-owner-writer-01/`.
- **Caller-side output-table read (not a draw).** In `FUN_0046e880` (`ev_56968ffc82ac9e2984288f7ea16d1b8daef1cf53e5a43cb18fb0e7ee5921938f`), after calls to `FUN_004e0450`, the code follows the model owner's `+0x28` holder to its `+4` table pointer, reads an entry pointer at `table + 4 + param_2[0xb]*0x14`, then reads `entryPointer+0x34` if nonzero. This is a real downstream read of an output-table block in that generic path; the index's relation to Water mesh 5, the field's semantics, and any final renderer/API consumer remain unproved. The `FUN_00499ab0` call inside `FUN_004e0450` is still conditional.
- `GameLoop_Update` also calls the same `FUN_00499ab0` adapter on one branch; its following `FUN_006e0490` body is only a 16-DWORD copy (`MOVSD.REP`), not evidence of a draw call. This is a separate caller path, not proof that the Water instance takes it.

No production runtime fix is claimed here. The bounded Water sample's model-level `+0x30` value remains `0x21` (bit `0x4` clear), so it skips the `FUN_004e0450` normal-generation loop; the later transform call is separately gated and is not ruled out by that bit alone. The loaded-image identity between track target 5 and the tree's mesh-5 record is now established, correcting the earlier record-identity gap. Water's evaluator-time node flags, the parent-root `+0x60/+0x64` dataflow into transformed output, final draw/API submission, exact Water owner's array slot, and normal teardown invocation remain unresolved. Verify payload-to-surface mapping separately. Arabian's right-blade pose still requires a native pose comparison and remains unresolved.

New retained dossiers for the call-chain follow-up: `FUN_00499ab0` (`ev_5f3fff34304a7c63b68e256d417e4513c274553109c303dc0ddda28d13ff7ca3`), `FUN_00499b30` (`ev_cfcd4e268454d234160b1e216c5f44f75afe4e1d68e23c729dbbe6295c5c94af`), `GameLoop_Update` (`ev_1bdba2e3ca154be48f85bcb045392c87d016b3e68f6b697bcb9081eee8d1b73d`), `FUN_006e0490` (`ev_1a0ad37c7e3418d13fb981eb87d97ea944d1494b18662fa289b80de5f9d72332`), `FUN_0049a0a0` (`ev_56d9afd307919e6aa79fecc12133702caca0cdec9cb4567a1c1944ef6dab9a4e`), and `FUN_00499350` (`ev_b393f2331200fa505587cac9a98f0409854232bff85d147df352d31870a3d50b`) under `/home/bazzite/.hermes/cache/scratch/gates-water-render-*/`. The newly traced `FUN_004dbfc0` matrix helper is retained as `ev_341c3e9cc3ae2af5a7a855047273c0e60fbcf8a51903ce1bf047ca8011e9462a` in `/home/bazzite/.hermes/cache/scratch/gates-water-render-node-helper-01/evidence.json`. The batches used the original `Game.exe` SHA-256 above and exported Evidence with zero unknowns.

## Arabian quaternion application branch (2026-12-13)

The retained Ghidra dossier for `FUN_004ddae0` (`gates-track-pose-04/evidence.json`, same original executable SHA above) shows a second mode-dependent pose path for ordinary quaternion tracks:

- For ordinary quaternion tracks, `FUN_004ddae0` tests bit `0x4` at `modelState+0x30` (its argument 2), not at the per-mesh target pointer (argument 4). The set branch calls thunk `0x00404a89 -> FUN_004dceb0` at `0x004ddfd4`; the clear branch calls thunk `0x00406b5e -> FUN_004db400` at `0x004ddff1`. `FUN_004e14b0` samples/interpolates the quaternion and calls `FUN_004e0c30` to produce the 3×3 input.
- `FUN_004dceb0` combines the sampled 3×3 with the destination basis. `FUN_004db400` copies three 3-float groups into the destination slots at `0`, `4`, and `8`; these are distinct native behaviors. The loaded model-level `+0x30` value and the evaluator-time value for Arabian remain to be established; there is one model-level mode, not separate values per sword target.
- The current managed path unconditionally forms `CreateFromQuaternion(sampled) * localTransform` in `ModelTransformComposer.ComposeMeshTransforms` (lines 59–62). A textual order difference alone is not proof of a bug: native matrix storage/conversion, the two branch modes, and the final composed pose must be compared before changing the generic transform path.

This narrows the native question but does not explain the reported right-blade inversion. Do not add a per-blade or global transform-order fix until the two Arabian target-state modes and a native pose comparison are verified.

## Node visibility

Read in `Game.exe` with Ghidra 12.1.4 (decompilation only, not traced at run time).

- A clip header holds a node list: count at `+0x1a`, pointer at `+0x38`, 16-bit node indices (below `model+0x44` a mesh record of `0xa0` bytes, else a helper of `0x58`).
- Starting a clip (`004df220`) calls `004defa0`, which sets node flag `0x10` on each listed node unless the node has `0x80000000`.
- Replacing it (`004df220` calls `004de800` with the old clip) clears `0x10` on the old list and on every node the old clip's tracks target. With owner flag `8`, every node is cleared.
- A track with flag `0x20000` (`004ddae0`) takes the last key whose absolute tick has passed: a positive key clears `0x10`, zero or negative sets it.
- The transform walk (`00499b30`) does not test `0x10` and recurses into all children; it skips subtrees only on `0x40000000`. The save writer (`004c4f80`) stores the bit per node. The draw call that reads it was not located.
- At instance creation (`00499720`) a marker with type bits `0x30` on a node flagged `0x400` starts with `0x10` in its marker state.

