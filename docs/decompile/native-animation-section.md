---
title: Bounded native animation section application
summary: Actual 004defa0 flag writes connected to WAIT and LOOP requests in controlled raw-image acceptance, not rendering or queue advancement.
kind: reference
status: active
audience: both
last_verified: 2026-11-16
source_paths:
  - OGData/Game.exe
  - source/OpenTP.Simulation/Animation/NativeAnimationSectionCore.cs
  - source/OpenTP.Simulation.Tests/NativeAnimationSectionCoreTests.cs
  - source/OpenTP.Files.Tests/RseNativeAnimationIntegrationTests.cs
  - source/OpenTP.Files.Tests/NativeAnimationSectionConnectionFixture.cs
  - tools/native_animation_section_x86_oracle.py
related:
  - native-animation-request.md
  - rse-native-instruction-tick.md
---

# Actual native section application — bounded raw images

## Outcome, not a whole-animation claim

`NativeAnimationSectionCore.Apply` ports **00409b79 JMP 004defa0**, previously
substituted at the request core's required attachment boundary. A separate added
acceptance now executes real managed WAIT17/LOOP18 → committed request core → new
section core → the first subsequent unprovided engine service, absolute clock
**0040519b**. Original native dispatcher/request/section instructions execute
together for the corresponding goldens. Nothing substitutes the section body.

The recovered body only marks flags. It neither evaluates a pose nor advances a
frame, consumes a pending request, allocates resources, transfers ownership, calls
another engine function, or draws anything. There is **no callback inside 004defa0**.
For WAIT the next engine service is the clock, after the section returns and the
request finishes its existing count/owner-flag recomputation and duration return.
LOOP itself makes no clock call. This is actual section **flag application**, not
rendering, queue advancement, ordinary-level activation or completed animation.

The old seven-case integration remains unchanged and deliberately keeps its old
attachment fixture. Its documentation describes that historical fixture gate;
this new acceptance is additional, not a relabelling of those observations.

## Original identity and focused evidence

Game.exe SHA256:
`6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7`.

Reused the request and connection reports and the complete retained request parent
records in `../OpenTPI-rea-animation-request-next/rea-procedures/evidence.json`.
Fresh, focused REA only filled the missing section/thunk dossier. Complete parents
are exported in `../OpenTPI-rea-animation-section-next/rea/evidence.json`:

| Procedure | Complete parent Evidence |
|---|---|
|004defa0|`ev_07141fb66c1a42c45b01f61907b914ab9857da02d518311885c157d02e4f7fa3`|
|00409b79|`ev_90db5e7f0d576ebeed6a3847b54abd0cd19c8e233823d2a694fbc74d5c87489f`|

Original PE disassembly corroborates the full 004defa0..004df10f body. The native
cdecl words are **(descriptor, resource)**. The resource is read from model+8 by
004df220 before calling the section thunk. Section entry caches **owner =
DWORD[resource+4]**; this function does not change model+8 or resource+4. These
are pointer relationships, not evidence of which HMP/MD2 asset owns them.

REA correctly recovers `void`. Incidental EAX at its return depends on the last
loop path; it is **not a duration or successful-attachment bool**. The meaningful
request EAX is computed by the caller afterward, and that value is compared.

## Proven raw layout and ordered writes

Names here are descriptive analyst labels, not asset-format identifications.
In particular descriptor flag records are not the request model's 56-byte channels.

| Address | Executable-backed use |
|---|---|
|descriptor+12, ushort|number of 64-byte flag-propagation records|
|descriptor+2c, DWORD|base of those records|
|record+4, DWORD|source flags|
|record+3c, DWORD|pointer to a target flag DWORD|
|descriptor+1a, ushort|number of selection ushorts|
|descriptor+38, DWORD|selection array pointer; null skips selection processing|
|resource+0, bit4|selects ID-search mode versus direct-index mode|
|resource+4, DWORD|cached owner pointer|
|owner+42, ushort|total number of selectable records|
|owner+44, ushort|split index between two differently strided arrays|
|owner+70, DWORD|primary array, stride a0h|
|owner+74, DWORD|secondary array, stride 58h|
|selectable record+50, ushort|ID compared in resource-bit4 search mode|
|selectable record+0, DWORD|flags: high bit prevents OR10h|

004defc8..004df007 processes each descriptor flag record in order:

1. OR target with **40000h** unconditionally.
2. Source bit1000h additionally sets target **200000h**.
3. Source bit10000h additionally sets target **400000h**.
4. Any source bit in mask289h additionally sets target **100000h**.

These source flags are re-read in native instruction order. Duplicate target
pointers are allowed; metadata/target aliasing is not admitted by this port.

004df009..004df10f then processes each selection:

- With resource bit4 clear, the ushort is a direct unsigned index. Indices below
  owner+44 select primary[index]; later indices select secondary[index-split].
- With resource bit4 set, scan indices0..total-1 in order for the first record
  whose +50 ushort equals the selection. A missing ID changes no record. A match
  with its high flag bit set still terminates the search without OR10h.
- A selected record with its high flag bit clear receives OR10h. No other selected
  record bytes change. There is no reset, allocation, free, refcount or callback.

## Explicit admitted domain

The caller must provide `NativeAnimationSectionDomain`, declaring exact descriptor
identities, exact resource/owner identities, flag-record/selection/primary/secondary
allocation bases and capacities, and exact allowed flag targets. The caller also
owns the contiguous `NativeAnimationRequestImage`. No asset binding is inferred
from mapped memory or accepted because a pointer happens to be readable.

Before section writes, the port checks nonnull/admitted identities, mapped backing
ranges, disjoint metadata/target allocations, cached owner identity, live pointer
identities, counts versus capacities, split/total consistency, all flag targets,
and every consumed direct index. Duplicate flag targets are admitted. Null or empty
selection lists, empty flag-record counts, search misses, empty search and high-bit
records have native behavior. Other/unsafe layouts fail closed with
`NotSupportedException`; invalid direct indices are not clamped or interpreted as
IDs. Some valid-but-unadmitted original layouts deliberately reject.

This preflight is **section-local**. Through the request callback, request/channel
initialization has already happened; a section admission failure does not roll back
those caller writes. The adapter must admit the complete intended request domain
before production dispatch. This test-only adapter is not such a production host.

No new floating-point arithmetic was introduced. The committed request core's
separate binary64 operation order, binary32 stores, wrapped unsigned difference,
PC53 admission and original duration scale remain unchanged. No FPS is inferred.
Carry/restart=0 and active immediate transitions still reject in that core; the
section port does not make them supported by silently ignoring their effects.

## Executable verification

- Genuine missing-core RED, followed by original-image GREEN; a separate genuine
  missing-connected-adapter RED precedes the connected implementation.
- **24 standalone original-section cases**, covering each flag mask independently,
  direct and search modes, repeated targets, high-bit records, empty lists,
  first-match/missing IDs, and both record strides. Managed comparison uses SHA256
  of the entire 64-KiB post-image, not selected output fields.
- **4 additional connected scenarios /25 VM entries**. They compare both complete
  f4-byte contexts, entire 64-KiB shared image, ordered six-word request arguments,
  real request returns, actual section-entry arguments and subsequent clock calls.
  First WAIT/equality/expiry, LOOP cache hit/miss/initial-zero, two shared-image VMs
  and independent native channel views are included. The initial-zero cache case
  deliberately executes no section or request; it is not counted as an attachment.
- A real first-WAIT clock callback replaces model+10, model+8, a section-table
  entry, the live variable-table pointer and result. Later requests actually use
  the replacement channel allocation, descriptor and resource and execute a new
  actual section. The next-clock mutation is not an attachment substitute.
- **21 additional managed safety cases** reject null/stale descriptor/resource/
  owner/target pointers, out-of-capacity counts, invalid full-width ushort indices,
  metadata/target aliasing and truncated allocations, comparing unchanged images.
- Normal and `python -O` oracles use exception-based SHA/version/count checks,
  both verify the embedded observations, and their output JSON files compare equal.
- The old **7/49 connection**, **71/169 request**, and **893/960 +283/304 VM**
  corpora are unchanged and freshly reverified in both interpreter modes.

Four additional cases verify expired, forced and native stop-state requests reject
before reaching section application, without request-image writes.
The new Simulation file contributes26 xUnit cases (one replays24 original rows).
The integration addition contributes one Files test. The serial complete solution
run passed **Files1735 / Simulation864**, no failures/skips, including concurrently
present out-of-scope tests. These observed workspace totals are not attributed
solely to this work; the requested baseline was Files1733 / Simulation774.
Independent parent review and whole-animation acceptance are still required.

Reproduce from the repository root:

```sh
/home/bazzite/tools/opentpi-oracle-venv/bin/python tools/native_animation_section_x86_oracle.py --output ../OpenTPI-rea-animation-section-next/section-normal.json --verify-fixture
/home/bazzite/tools/opentpi-oracle-venv/bin/python -O tools/native_animation_section_x86_oracle.py --output ../OpenTPI-rea-animation-section-next/section-optimized.json --verify-fixture
/home/bazzite/tools/opentpi-oracle-venv/bin/python tools/native_animation_section_x86_oracle.py --connected --output ../OpenTPI-rea-animation-section-next/connected-normal.json --verify-fixture
/home/bazzite/tools/opentpi-oracle-venv/bin/python -O tools/native_animation_section_x86_oracle.py --connected --output ../OpenTPI-rea-animation-section-next/connected-optimized.json --verify-fixture
cmp ../OpenTPI-rea-animation-section-next/section-normal.json ../OpenTPI-rea-animation-section-next/section-optimized.json
cmp ../OpenTPI-rea-animation-section-next/connected-normal.json ../OpenTPI-rea-animation-section-next/connected-optimized.json
dotnet test source/OpenTP.sln --no-restore -m:1 -p:BuildInParallel=false
```

## Remaining dependency gates — do not close whole animation here

1. **Next observed engine call:** 0040519b absolute clock in WAIT remains explicit
   fixture service. The section itself has no missing internal call.
2. **Active replacement/carry:** 0040bbb8 → 004de800 and restart=0 of 004decb0,
   plus special IDs13/14 and activation0040b186, remain outside the request port.
3. **Actual animation advancement and pending-request consumption:** neither is
   executed here. The retained request/section evidence does not establish the
   live tick caller or all advancement services; their exact entry remains a
   focused next investigation, not an invented callback or host busy predicate.
4. **Asset binding:** runtime model+8 → resource+4 and relocated descriptor/target/
   owner arrays must be tied to the reachable shipped asset. No HMP/MD2 mapping,
   speed convention, frame rate or shipped-resource selection is established here.
5. **Production and rendering:** a real engine adapter, live scheduling/lifetime,
   pose/deformation/transform application and actual Godot playback verification
   are still separate gates. No existing animator, mesh loader or Godot file was
   changed; ordinary levels do not use this new core automatically.

The strongest uncertainty is not the bounded flag arithmetic: it is the missing
reachable asset/runtime allocation binding and advancement path. The parent owns
next implementations and final actual-Godot acceptance. The requested whole chain
must not be marked complete on these raw-image comparisons alone.
