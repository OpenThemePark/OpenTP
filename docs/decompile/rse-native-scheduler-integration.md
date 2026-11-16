---
title: Native scheduler to live TOUR integration admission boundary
summary: Live owner-image routing connects native scheduler setters to the authoritative TOUR registry without snapshots.
kind: reference
status: active
audience: both
last_verified: 2026-11-16
source_paths:
  - scripts/Runtime/VM/FlyingRideNativeSchedulerAdapter.cs
  - source/OpenTP.Simulation/FlyingRides/FlyingRideScriptTickCore.cs
  - source/OpenTP.Files.Tests/RseNativeSchedulerIntegrationTests.cs
related:
  - flyingride-script-tick.md
  - rse-native-tour-integration.md
---

# Outcome: controlled live scheduler → TOUR connection

At base `3da931d`, the approved accessor API removes the previous storage
obstruction. `FlyingRideNativeSchedulerAdapter` routes the original scheduler
port directly into actual `FlyingRideIslandState.Image` objects and the same
`FlyingRideIslandTable` used by the native TOUR VM adapter. No owner snapshots,
copy-back, second simulation registry, substitute scheduler, or duplicate setter
implementations are used. This is **controlled acceptance execution**, not a
normal-launch/Godot integration or a completed movement tick.

## Address and membership contract

- The existing byte-array constructor and `Image` API of
  `FlyingRideScriptTickMemory` retain their behavior. Byte-accessor and
  width-aware scalar-accessor constructors are opt-in; their providers own
  address admission. Width-aware access preserves atomic registry DWORD writes.
- Explicitly admit an exact object identity at a unique, nonoverlapping native
  address range. This bounded adapter admits owner images **outside** its raw
  data array, excludes the registry range, rejects overlapping ranges,
  duplicate identities, zero and overflowing ranges, and does not allocate
  engine resources or infer original process addresses.
- Native owner cells `00b8ec24 + index*4`, index **1..99**, read the current
  authoritative table on every load. A present but unadmitted object throws.
  Index zero/header storage remains ordinary raw data, not an owner mapping.
- Aligned registry DWORD writes accept null or an exact admitted base pointer
  and update that same table. Partial, crossing and unknown-pointer writes
  reject before membership changes. They do not publish intermediate bytewise
  pointer values. Ordinary memory and owner scalar writes remain little-endian.
- Object-address identity survives table replacement/removal. Later registry
  loads follow the replacement, but already-retained addresses still access
  their original object. Mappings last for the adapter lifetime; address reuse,
  native heap/free emulation and inferred pointer relocation are not admitted.
- Lifecycle allocation callbacks admit the new object before returning it;
  the real constructor publishes it before RNG/resource/model calls. Free
  callbacks observe membership before the real destructor clears it. Tests
  inspect both timings and constructor-retained storage after callback-driven
  membership replacement.

## Original instruction contract

Retained complete REA parents (reused, not re-decompiled):

- `/home/bazzite/Documents/repos/OpenTPI-rea-script-tick-port/ev_2fc0ab28bed8bb6a400db2f86c6d8743d1b280ab02d364c3f5033be1a767019b.json`
- `/home/bazzite/Documents/repos/OpenTPI-rea-script-tick-port/ev_48a82be4b327d06c5a5ccd2c28d4fd21784fa8ee7fe6794c209dd25267f0449f.json`

Original PE setter instructions: `006b5e60..006b5f10`. Game.exe SHA-256:
`6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7`.

- Tick loads owner before speed at `006a6e0a`, then reloads owner and signed
  short context `+c0` for control at `006a6e21`.
- Speed writes signed rawSpeed/64 (truncation toward zero) at selected owner
  `+10`. `006b5e8c` reloads the live owner registry for each of twenty signed
  timer clamps at `+e0 + i*e4`.
- Control guards signed owner 1..99, reads the current registry pointer and
  writes signed input/10 at owner `+50`.
- Those bodies remain owned exclusively by `FlyingRideScriptTickCore`.
  The adapter recognizes them as intrinsic, not external implementations.
  Optional entry observers support mutation probes, never replacement setters.
  Supplying a setter as an external service rejects before scheduler writes.
- Every reached nonintrinsic boundary needs an explicit service delegate:
  dispatcher `006a73a0`, animation maintenance `004e0a70`, controller
  `0047c690`, entity controller `00694370`, effect position `00652c40`, context
  destruction `006af510`. Missing services throw at the reached boundary,
  preserving preceding native partial effects. A supplied delegate is a caller
  declaration, **not proof** of a native/Godot engine implementation or rollback.

## Immutable water acceptance and honest next boundary

The new test uses the existing original-loader corpus, not a rewritten program.
Main RSE SHA-256 is
`5de4b7faf6252cca07c1a8f320b76b46021844d7c5fa9461c336bc98bda66573`.
It executes registry loading, actual NAME/SPAWNSOUND and companion COPY (sound
slots 0=157 and 10=31), then the original animation prefix and TOUR constructor
at word **12**. The actual owner is **1**, next native relative word PC **15**.

Unlike the previous stopping test, that constructor tick now **finishes both
006b5e60 and 006b5ee0 writes in the actual owner object**, and the shared live
registry resolves its admitted address. The existing prefix maintenance capture
fixture is then **removed**, not carried forward as an engine implementation.
On the next tick, the native dispatcher executes immutable TOUR12 at word
**15**, publishing PC **18**; tick then reaches the missing `004e0a70` service
and throws `Unprovided scheduler service 004e0a70`. That partial tick has not
completed its later setters. No rollback is invented. The last completed
shipped instruction is word **15**, the first unexecuted is TOUR9 at word
**18**. TOUR9 is **not dispatched**, and following TOUR14 and ENDSLICE are
**not claimed executed**. There is also no explicit TOUR9 engine admission;
providing maintenance alone would not authorize later engine operations.

Controlled prerequisites are explicit, not native engine claims: construction
asset/type/position/model/resource responses, an explicit seed, animation
request durations, and a registered `004e0a70` argument-capture fixture. The
maintenance fixture records calls and validates the resource argument; it is
not an implemented animation-maintenance engine. No implicit no-op services are
installed. Removing an external service causes a reached-boundary failure.
Missing navigation/audio/resource engine operations still throw. The bridge
cannot authorize further shipped execution merely by forwarding an opcode.

Synthetic constructor/destructor and mutation tests are separate from shipped
execution. They prove publication/free timing, old-object retained addresses,
live registry replacement, callback owner/short reload, immediate scalar
publication, twenty timer clamps and rejection of duplicate setter services.
They do not extend the shipped-script endpoint or prove native allocation.

## Verification

All **85 original scheduler oracle cases** are replayed through **both** new
accessor forms (170 managed comparisons), with complete five-region post-images,
ordered calls and return values. The embedded evidence is identical to the
existing baseline fixture, bound to the Game.exe hash above. Existing default
array tests remain unchanged. Normal and optimized original-instruction oracle
runs each verify **85 cases / 162 ordered calls**. Full-suite commands and final
source hashes are recorded in the external bridge `REPORT.md`.

`GameLoopFixedStepCore` already supplies 31-ms RSE-before-even-tick movement
ordering. This batch adds no timer and does not wire another fixed-step host.
No movement completion, resource/audio allocation, rendered flight, Godot
project change or ordinary-level activation is claimed. Parent independent
review remains required before any commit; this worker stages/commits nothing.
