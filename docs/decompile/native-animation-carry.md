---
title: Native animation immediate carry restoration
summary: Original-instruction checked raw baseline/live component restoration and opt-in immediate requests; connected nonzero-token managed advance remains a separate gate.
kind: reference
status: active
audience: both
last_verified: 2026-11-16
source_paths:
  - OGData/Game.exe
  - source/OpenTP.Simulation/Animation/NativeAnimationCarryCore.cs
  - source/OpenTP.Simulation/Animation/NativeAnimationRequestCore.cs
  - source/OpenTP.Simulation.Tests/NativeAnimationCarryCoreTests.cs
  - tools/native_animation_carry_x86_oracle.py
related:
  - native-animation-request.md
  - native-animation-section.md
  - native-animation-advance.md
---

# Immediate requests and baseline restoration — controlled raw images

## Implemented gate, not entire animation completion

`NativeAnimationCarryCore.Restore` implements **0040bbb8 → 004de800..004debb2**.
`NativeAnimationRequestCore.RequestLive` is an opt-in request entry using mapped
clock cells and real restoration. The existing `Request` signature, legacy raw
image constructor and legacy admission remain unchanged. `Transition` supplies
ordinary active **004df220**, including restart0 **004decb0** and actual section
application through the caller's required live section adapter. No default no-op
restoration exists.

The old advance documentation describes the earlier state. This page adds a
separate bounded implementation; it does **not** claim the existing
`NativeAnimationAdvanceCore.Advance` now supports nonzero applyToken. Its private
transition hardcodes suppression8 and cannot invoke this carry unit. Connecting
it requires an authorized Advance API change. The new connected oracle therefore
reports **native-only** and refuses `--verify-fixture` for that mode.

## Proven original operations

- Baseline owner = `model[0] → +8 → +4`; live owner = `model+8 → +4`.
- Live owner `+42/+44` are ushort total/split counts; primary and secondary arrays
  at `+70/+74` have native strides a0h and58h. Selected records and old descriptor
  records clear bit10h only where native high-bit checks permit it. Model8 direct
  restoration clears all records; model100000h modifies the local control gate.
- Old descriptor count at ushort `+12` clears exactly that many **bytes** at global
  scratch00a3cec4. Record ushort `+14` subsequently indexes scratch **DWORDs**.
  The caller supplies scratch byte capacity; each actual DWORD access is checked.
  No count-times-four clear or invented native correction is used.
- Scratch first receives old component masks at record `+4`; incoming masks are
  subtracted (`old & ~new`) in native order, including duplicate-index overwrite
  behavior. Owner flag4 selects native record clear mask800000h rather than
  f40000h. Control1/model100000h can suppress payload copies; owner flag4 overrides
  that suppression.
- Remaining mask289h copies twelve transform DWORDs at offsets10/14/18,
  20/24/28,30/34/38,40/44/48, preserving padding. Mask1000h copies
  `((ushort live+58 +3)/4)*48` bytes through +60 pointers and six DWORDs at+78.
  Mask10000h copies `((ushort live+5e +3)/4)*32` bytes through +68 pointers.
  Copies are forward sequential DWORD copies, not memmove. Zero counts and null
  source/destination pointers skip the corresponding native payload copy.
- Descriptor flag2 plus global control8 clear dirties flagged owner+50 eight-byte
  records: low-byte40 → OR byte1 with4, zero bytes2/3.
- Request restoration precedes incoming state publication and section application.
  Request flags4 or8 suppress restoration; only8 suppresses section. Active count
  and owner80000h accounting reload the live table after section callbacks, while
  the originally selected channel pointer remains retained for the return.

## Timing

The admitted finite domain reproduces startup x87 **PC53**, nearest binary32
publication, original constants42055555h and3cf5c28fh, separate operations and
native low-EAX signed-QWORD `ftol` consumption. It does not infer FPS.

For expired progress>span, subtract in PC53 then publish binary32 carry, clear
channel bits6, and initialize incoming timing with restart0. Compare carry to the
unrounded uint section difference and, if larger, publish that difference to
binary32 before scaling. Origin and+18 become wrapped `+14 - lowEAX(ftol(carry *
constant42055555 / incomingSpeed))`; +14 is preserved. Nonexpired forced/held
requests restart from the selected live global clock. Progress equality does not
select expired carry. ID12 restores against a null incoming descriptor before
clearing native stop timing fields.

## Evidence and executable verification

Canonical PE SHA256:
`6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7`.
Reused complete REA parents, not summary projections:

-004de800: `ev_232aa71f9b020f167690a73bfe26706ca0a29e46459923d2d76dc092bf129a33`
-004decb0: `ev_83187e7141832b55057e27837bf246b14194969f08c26979510e8a42b97096cc`

Retained originals and004df220 disassembly reside in sibling
`OpenTPI-rea-animation-advance-next` and `OpenTPI-rea-animation-advance-recovery`.
No new REA session or live Game.exe run is claimed. The oracle executes original
PE bytes with Unicorn2.1.4/pefile2024.8.26. Its retained instruction runner source
is pinned by SHA256; only direct entry shape and declared fixture mutation timing
are adapted. No instructions/constants or pose responses are fabricated.

The managed corpus compares **33 complete64KiB post-images, ordered carry/section
entries and meaningful request returns**:14 direct restorations and19 active
requests, including nonzero old-minus-new transform/vertex/other masks, controls,
duplicates, high-bit records, channels0/1/2, forced/held requests, cap, negative
speed, fullwidth span, wrap, tiny carry, exact equality, and callback-mutated clocks,
channel table and pending cells. Six further admission tests check scratch width,
special IDs, ±0 carry speed and nonfinite speed. Genuine missing-feature REDs are
retained externally before each implementation slice.

The native-only connected scenario executes actual scheduler→WAIT17/LOOP18→
request→section→advance→carry→section→queue consumption on shared allocations,
including pending overwrite, equality vs strictly expired, and nonzero component
payload restoration. Pose consumers remain explicit scripted engine boundaries;
their arithmetic is **not** proved by image equality across the supplied boundary.
No managed connected-carry approval is claimed.

Reproduce from repository cwd:

```sh
/home/bazzite/tools/opentpi-oracle-venv/bin/python tools/native_animation_carry_x86_oracle.py --verify-fixture --output /absolute/output/carry.json
/home/bazzite/tools/opentpi-oracle-venv/bin/python -O tools/native_animation_carry_x86_oracle.py --verify-fixture --output /absolute/output/carry-optimized.json
/home/bazzite/tools/opentpi-oracle-venv/bin/python tools/native_animation_carry_x86_oracle.py --connected --output /absolute/output/connected-native-only.json
dotnet test source/OpenTP.sln -m:1
```

## Admission and first remaining dependency

All resources are caller-admitted mapped raw arrays. Native array bounds are not
asset-format definitions. Owner indices and scratch capacity are checked; other
reads/writes must remain in the supplied mapped image. Admission failures can
leave earlier effects, just as callback errors are not rolled back. Vertex payloads
on secondary58h records, nonfinite timing, signed-QWORD `ftol` overflow, activation
services and request IDs13/14 are explicitly unsupported. The legacy entry retains
its old explicit active-transition restriction; use `RequestLive` only when its
baseline/scratch/clock requirements are supplied.

**First integration gate:** authorize and qualify nonzero applyToken routing in
Advance through this shared transition. **First pose dependency:** real
004ddae0/004dce10 consumers and their resource-owner arrays. **First binding
dependency:** reachable004c3710→004ac0e0 template/channel allocation/relocation
against actual shipped companion descriptors. Original outer cadence, production
Godot activation, rendering and cleanup remain separate and unproved.
