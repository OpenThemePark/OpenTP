---
title: Bounded native animation request state
summary: SHA-bound idle request initialization and pending-request replacement, with explicit raw-image and engine-service limits.
kind: reference
status: active
audience: both
last_verified: 2026-11-16
source_paths:
  - OGData/Game.exe
  - source/OpenTP.Simulation/Animation/NativeAnimationRequestCore.cs
  - source/OpenTP.Simulation.Tests/NativeAnimationRequestCoreTests.cs
  - source/OpenTP.Files.Tests/RseNativeAnimationIntegrationTests.cs
  - tools/native_animation_request_x86_oracle.py
related:
  - rse-native-instruction-tick.md
---

# Native animation request state

## Result and limits

`NativeAnimationRequestCore` is a bounded raw-image port of
`004022a7 -> 004df610`, the idle-entry branch of `004df220`, and restart=1 in
`00408576 -> 004decb0`. It admits a first request on an idle channel and subsequent
pending-request replacement on an active channel. It does **not** consume that
queue, advance animation time, render, or install a production RSE engine adapter.
The managed WAIT17/LOOP18 dispatch is now connected to it in an explicit
**test-only** `IRseNativeAnimationRuntimeHost`, using one live request/VM image.
This is controlled acceptance, not ordinary-level activation.

The next required engine service is **`00409b79 -> 004defa0`**, reached by an
ordinary WAIT/LOOP first request (flags0/1). The core exposes that exact call as a
required `Action<uint,uint>` in original argument order: **section descriptor,
model/resource pointer from model+8**. The oracle replaces only this boundary with
explicit live-image mutations. Supplying that fixture is not implementing the
callee. No busy boolean or frame-advance callback is invented.

A separate active/immediate transition would require `0040bbb8 -> 004de800` and
the carry/restart=0 branch of `004decb0`; it is explicitly rejected. Special
animation IDs13/14, activation through `0040b186`, and queue consumption remain
unimplemented. No animation-defect investigation, GUI, Godot, loader or
`HmpAnimator` changes belong to this work.

## Identity and evidence

Original PE SHA256:
`6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7`.

Retained complete REA parents (not merely summary projections) are exported in
`../OpenTPI-rea-animation-request-next/rea-procedures/evidence.json`:

| Procedure | Complete parent Evidence |
|---|---|
|004df610|`ev_05994d2e1a1ddcf7b7711c77958f9636c951a5ee022b29b5c2c252150306b6db`|
|004df220|`ev_d2cdb7ad252a623edb33ffe4039f7dceaa50fe37a773ad3ab9ab4f3870477be0`|
|00408576 / 004decb0|`ev_9a553864390a7a3174e87507b9c24f76fc3d408bdf92f362ae393abe697929ba`|

The retained seam report and complete dispatcher/tick parents were also consulted:
`../OpenTPI-rea-native-animation-seam-next/REPORT.md` and
`../OpenTPI-rea-live-script-bridge-next/parents-manifest.json`. Original PE
instructions corroborate the thunk edges, unsigned section comparisons and x87
operations. The decompiler's `004df220` float-typed animation ID is a type-recovery
artifact: the assembly compares the integer argument with12/13/14. In particular,
do not invent an immediate-path section bound check from the decompilation:
`004df333..004df342` dereferences the selected table entry without such a check.
This port **rejects** that unsafe domain as an admission restriction instead.

## Six argument words and raw layout

The original cdecl request words are `(model, animationId, sectionIndex, flags,
binary32SpeedBits, channel)`. The port appends explicit values for engine globals
`00a485e0` and `00a485e8`, plus the required section-application boundary. Those
values are caller admissions, not VM-local clock inventions. Startup PC53
arithmetic is required: managed binary64 intermediates reproduce this admitted
precision, and binary32 storage points remain explicit.

| Location | Proven use in this slice |
|---|---|
|model+e, ushort|channel count used by native active-channel recomputation|
|model+10|pointer to56-byte channel records|
|model+18+12*ID|descriptor flags, low bits3 gate validity|
|model+1c+12*ID|unsigned section count|
|model+20+12*ID|8-byte section-entry table; entry+4 is section descriptor pointer|
|section descriptor+4 / +8|raw start/end DWORDs; subtract with wrap32|
|channel+0|native state flags; immediate requests map flag1 to bit1, flag4 to bit20h|
|channel+4 / +8|current animation ID / section index;12 is idle sentinel|
|channel+c|binary32 speed word|
|channel+10 / +14 / +18|timing cells initialized from selected engine clock|
|channel+1c / +20|binary32 duration/progress cells used by request queue gate|
|channel+24 / +28 / +2c / +30|pending animation, section, flags, speed words|
|model+14|recomputed number of current IDs unsigned-less-than12|

These offsets are runtime-image observations. **No HMP/MD2 parser-to-runtime
pointer binding is admitted.** The fixtures are explicitly raw images, not parsed
asset parity or whole-asset compatibility.

## Admitted behavior

- A channel index must be unsigned-less-than the model's ushort channel count;
  negative/full-width out-of-allocation selectors throw rather than wrap into
  unrelated memory. Animation IDs0..11 address explicit descriptor slots;12 is
  the native idle sentinel. Other IDs throw, including13/14's special branches.
- First request requires current ID12. A requested descriptor must be valid, have
  an in-range unsigned section and a nonnull mapped section pointer. An unsafe
  immediate section is rejected before effects, not clamped to section0.
- Immediate flags2 clear pending ID/section/speed to12/0/0, preserving pending
  flags+2c. Flags1 and4 update only their native channel bits. A valid request
  stores current ID/section/speed, converts the wrap32 section difference through
  unsigned FILD semantics to binary32+1c, and initializes three timing DWORDs from
  the clock selected by native channel bit40h. Nonfinite immediate speeds throw.
- For ordinary model flags, initial progress is the binary32 store of
  `uint32(last-start) * binary32Speed * float[0093b814]`, preserving separate
  binary64 operations. Flag8000h retains progress. Flag8 in the request suppresses
  the section-application service; it does not assert renderer completion.
- After the callback, reload model flags and channel-table pointer for active-count
  recomputation. Preserve the originally selected channel pointer for the final
  duration lookup. Callback mutations to descriptors, selected state, channel
  table, model flags and owner flags are covered by original-instruction fixtures.
- A repeated request queues only when the current descriptor/section is valid,
  progress is finite and <=duration, channel bits6 are clear and request bit2 is
  clear. Otherwise this bounded port throws before active-transition effects.
  Queuing overwrites all four pending words, including a LOOP flag, without
  changing current flags/ID/section/speed or issuing an engine call.
- Queue return is the low32 sum of separately truncated remaining-time and
  requested-section terms. The new term is1000 for sentinel12 or an invalid
  requested descriptor/unsigned section. Queued speed is stored as a full word,
  even when it is negative or nonfinite: this branch never evaluates it.
- Section return arithmetic uses native `float[0093b810]` and remaining-time uses
  `float[0093b818]`, both **bits42055555**. Their presence is executable evidence,
  **not permission to infer FPS or substitute Godot frame count**. Section
  differences wrap32 before zero-extension; duration EAX retains low32 after
  signed64 truncation. Only the immediate wrapper replaces a zero result with1000;
  the queued sum is not normalized that way.

Finite remaining-time values outside the admitted signed64 conversion range,
nonfinite current timing, invalid current descriptors, raw unmapped addresses and
unsupported branches throw `NotSupportedException`. The raw-image caller must
provide disjoint, structurally valid model/table/channel allocations as in the
fixtures. It must not alias request state into descriptor storage or pass arbitrary
unqualified pointers. Callback failures and callback-created invalid images are
not transactional rollbacks.

## Verification and controlled managed connection

The retained executable corpus has **71 scenarios /169 native request entries**.
Managed tests compare each meaningful return, ordered boundary calls and a SHA256
of the entire64-KiB admitted image after each operation. They include first and
repeated requests on channels0/1/2, multiple channels sharing one model, loop flags,
queue replacement, equality/negative progress, unsigned duration differences through
ffffffff, signed/opaque speed words, callback mutations and explicit bound failures.
Goldens come from original instructions, not a handwritten second request engine.

Strict RED/GREEN logs are retained externally for first request, queue replacement
and null-descriptor rejection from the original request-core milestone. That
milestone's serial suites were Simulation774 / Files1555, including WAIT17/LOOP18
seam fixtures but not the new connected test. The request
oracle normal and `-O` results are identical and each verifies the embedded managed
fixture; admissions use exceptions, not optimization-removable assertions.

**Verified connection:** `RseNativeAnimationIntegrationTests` executes actual
`RseMachine.ExecuteNativeInstruction` WAIT17/LOOP18 → explicit fixture host →
committed `NativeAnimationRequestCore` → `00409b79 -> 004defa0` fixture callback.
The Files test project already references Simulation and auto-includes the new
source; no project reference or production adapter was added.

The new, separately embedded corpus contains **7 scenarios /49 VM instruction
entries /19 real request entries /7 section-application callbacks**. Original
`006a73a0` dispatch and the request callees execute together under the same PE SHA
and startup PC53. The native request return is observed, never substituted. Each
managed step compares both complete244-byte contexts, the SHA256 of the entire
64-KiB shared image, ordered request arguments, real request returns, attachment
arguments and clock calls. The one caller-provided absolute clock value feeds both
VM clock service and request primary-clock global; the alternate clock remains
an explicit admitted word. The fixtures cover:

- First WAIT, repeated pending polls, deadline equality and strictly expired waits;
  no duplicate request, attachment or per-poll animation-frame advancement.
- Following LOOP cache miss, repeated cache hit, changed animation/section key,
  queued request replacement, and an initial-zero cache hit with no engine call.
- Two machines/contexts sharing the image, service host, clock, descriptors,
  resource and channel allocation. Two explicit model-header views select channel0
  and channel1 of that allocation; WAIT/LOOP themselves always request channel0.
  This header aliasing is a fixture, not a shipped model/resource binding claim.
- Attachment mutations of descriptor duration, result, variable pointer, control,
  deadline, LOOP cache/a4 and channel-table pointer, including retained selected
  channel versus reloaded table. Clock-callback deadline mutation is also compared.

The retained three exploratory cases in `native-expanded.json` were consulted as
seed context, are untouched, and are **not** relabelled as managed proof or added
to the71-case request corpus. The seven connected fixtures were freshly executed
and embedded separately. The earlier denied bulk fixture edit was not replayed;
this new focused test followed renewed authorization. A genuine missing-connection
RED and the final GREEN are retained in
`../OpenTPI-rea-animation-connection-next/` (the initial harness setup error is not
counted as RED). The complete serial suites pass: Files1556 (1555 baseline +1 new
integration test), Simulation774. Both oracle modes verify the embedded connected
fixture byte-for-byte; the original71/169 request corpus and893+283 VM corpora
are unchanged and reverified in normal/optimized modes.

**Still external:** actual `004defa0` section application, active/immediate carry
handling, animation-time advancement and queue consumption. No production host,
parsed asset binding, Godot installation, ordinary-level animation or rendering
parity is claimed. Independent parent review remains pending.

Reproduce from the repository root with the existing pinned oracle environment:

```sh
/home/bazzite/tools/opentpi-oracle-venv/bin/python tools/native_animation_request_x86_oracle.py --output ../OpenTPI-rea-animation-request-next/replay-normal.json --verify-fixture
/home/bazzite/tools/opentpi-oracle-venv/bin/python -O tools/native_animation_request_x86_oracle.py --output ../OpenTPI-rea-animation-request-next/replay-optimized.json --verify-fixture
cmp ../OpenTPI-rea-animation-request-next/replay-normal.json ../OpenTPI-rea-animation-request-next/replay-optimized.json
/home/bazzite/tools/opentpi-oracle-venv/bin/python tools/native_animation_request_x86_oracle.py --connected --output ../OpenTPI-rea-animation-connection-next/connected-normal.json --verify-fixture
/home/bazzite/tools/opentpi-oracle-venv/bin/python -O tools/native_animation_request_x86_oracle.py --connected --output ../OpenTPI-rea-animation-connection-next/connected-optimized.json --verify-fixture
cmp ../OpenTPI-rea-animation-connection-next/connected-normal.json ../OpenTPI-rea-animation-connection-next/connected-optimized.json
dotnet test source/OpenTP.Simulation.Tests/OpenTP.Simulation.Tests.csproj --no-restore
dotnet test source/OpenTP.Files.Tests/OpenTP.Files.Tests.csproj --no-restore
```

The interpreter requires Unicorn2.1.4 and pefile2024.8.26; version mismatches and
PE SHA mismatches are explicit failures. Only the new integration test, this
document and the request oracle change in this acceptance increment; existing
managed production source, project references, Godot adapters and loaders are untouched.
