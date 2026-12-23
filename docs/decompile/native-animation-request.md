---
title: Bounded native animation request state
summary: SHA-bound idle request initialization and pending-request replacement, with explicit raw-image and engine-service limits.
kind: reference
status: active
audience: both
last_verified: 2026-12-10
source_paths:
  - OGData/Game.exe
  - source/OpenTP.Simulation/Animation/NativeAnimationRequestCore.cs
  - source/OpenTP.Simulation.Tests/NativeAnimationRequestCoreTests.cs
  - source/OpenTP.Files.Tests/RseNativeAnimationIntegrationTests.cs
  - source/OpenTP.Files.Tests/RseNativeInstructionTests.cs
  - tools/native_animation_request_x86_oracle.py
related:
  - rse-native-instruction-tick.md
---

# Native animation request state

## Result and limits

`NativeAnimationRequestCore` is a bounded raw-image port of
`004022a7 -> 004df610`, the idle-entry branch of `004df220`, and restart=1 in
`00408576 -> 004decb0`. It admits a first request on an idle channel and subsequent
pending-request replacement on an active channel. The request core itself does not consume that queue, advance animation time, render, or install an adapter to the core; a separate legacy bridge exists below and bypasses this component.
The actual VM has controlled TRIGANIM16/WAIT17/LOOP18 dispatch paths into this core
through explicit **test-only** `IRseNativeAnimationRuntimeHost` fixtures. The existing
full-image connected corpus covers WAIT/LOOP; a separate focused test connects
TRIGANIM through request and section-core fixtures. This is not ordinary-level
activation.

The next required engine service is **`00409b79 -> 004defa0`**, reached by
ordinary TRIGANIM/WAIT/LOOP first requests (flags0/1). The core exposes that exact call as a
required `Action<uint,uint>` in original argument order: **section descriptor,
model/resource pointer from model+8**. The oracle replaces only this boundary with
explicit live-image mutations. Supplying that fixture is not implementing the
callee. No busy boolean or frame-advance callback is invented.

A separate active/immediate transition would require `0040bbb8 -> 004de800` and
the carry/restart=0 branch of `004decb0`; it is explicitly rejected. Special
animation IDs13/14, activation through `0040b186`, and queue consumption remain
unimplemented. Those layers are outside this request-core component; the separate narrow Godot legacy bridge and its live acceptance are documented below.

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
committed `NativeAnimationRequestCore` → the declared `00409b79 -> 004defa0`
section-boundary fixture. The Files test project already references Simulation and
no production adapter to `NativeAnimationRequestCore` was added.

A separate test connects `TRIGANIM16 → fixture host → NativeAnimationRequestCore →
NativeAnimationSectionCore` on a synthetic raw model, and checks its returned-duration
publication, deadline/sentinel, selected channel state, and request/attachment/clock
order. It establishes a controlled cross-layer path, not a joined original-VM/request
instruction oracle, shipped Arabian resource binding, or Godot pose/render result.
The original opcode's complete context/variable image and ordered-boundary parity are
covered separately by `RseNativeInstructionTests`; the request and section components
retain their own SHA-bound executable corpora.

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

## Native RSE context-to-owner lookup (2026-12-09)

On the exact PE SHA above, `arcade.RSE` begins with `RSSE` (`52 53 53 45`),
matching `FUN_006aec50`. `FUN_005de610` uses the object's 16-bit field at `+0x16`
to resolve the `.rse` resource path. Separately, it calls the thunk
`0x004080e9 -> FUN_006375c0` with `ECX=this`; the helper copies the object's
first 16-bit word to the parser's key argument. The loader also passes a `0`/`1`
mode selected by `DAT_00a03c94`. Thus the resource-path key and RSE context key
are distinct fields.

`FUN_00637100` initializes the first word through `FUN_00649270`: the latter
allocates an entry from the free list rooted at `DAT_00ad39a4`, stores the object
pointer in the 20-byte node pool at `DAT_00aa18b0`, links it under
`DAT_00aa116c`, and writes the node's 16-bit runtime/list ID to an output word;
`FUN_00637100` then copies that ID into object word zero. This is the key copied by
`FUN_006375c0`; it is not the descriptor key at `+0x16`.

`FUN_005db1b0` writes its second constructor argument to `+0x16`, initializes
its other fields, then calls `FUN_005df740(0)` **before** `FUN_005de610`.
`FUN_005df740` looks up the descriptor selected by `+0x16`; according to its
`+0x3c` field it prepares one of two native owner configurations (`0x32f` or
`0x361`) and calls `0x0040a63c -> FUN_004c3710`. That routine creates/registers
the native owner record in the array anchored at `DAT_00a327a4` and returns its
slot; `FUN_005df740` stores the result in object `+0x28` before the RSE is
parsed. This establishes that `+0x28` is the owner's native slot for this
constructor path, not the resource-path key.

`FUN_006aec50` uses the runtime/list ID to get the object's pointer from
`DAT_00aa18b0[key*5]`, reads that object's `+0x28` owner slot, and stores the
slot in RSE context `+0xc8`. It queries `DAT_00a327a4[slot]` while building
section-count metadata; opcode 16 later reads that same context slot and indexes
`DAT_00a327a4` before calling `0x004022a7`. This statically establishes the
generic RSE-instance -> owner-record route.

Ghidra reports nine direct CALLs through the `FUN_005db1b0` tail-jump thunk
across six callers. Several pass a descriptor lookup's first word as the
`+0x16` resource key; `FUN_00669aa0` instead passes the low word of
`DAT_00b17e90`. None of the observed callsites is yet tied to Arabian's
`sideshow/arcade` instance. `arcade.sam` declares `Info.Id 3300`, but that does
not identify the runtime/list ID, and its relation to the constructor's `+0x16`
key remains unproved. The generic owner chain is now established, but the Arcade
owner slot and its mapping to compact sections `arcadem1/arcadem2` are not.
No RSE-triggered rendered transition has been validated; do not add a production
host from this static route alone. Next, identify the Arcade descriptor passed
to the constructor and trace its owner record to compact sections 0/1.

## Candidate upstream model-loader route (2026-12-09)

A focused exact-PE caller trace found seven CALLs from `FUN_0043cab0` to
`thunk_FUN_0043d580` at `0x0043cb3a`, `0x0043cb73`, `0x0043cc27`,
`0x0043cc5c`, `0x0043cc91`, `0x0043ccc6` and `0x0043ccfb`. Each lookup calls
`FUN_00455910` with one of seven distinct global keys, then passes the returned
entry and caller context to `FUN_0043d580`. That routine iterates eligible
entries and invokes `FUN_0043d890`; the latter in turn calls the generic model
loader `FUN_004c2e20` through its thunk. This corrects the earlier negative
search for a direct `FUN_0043cab0 → FUN_0043d580` edge: the calls go through a
five-byte thunk.

The seven keys are initialized from these native category strings: `Rides`,
`Upgrades`, `Shops`, `Sideshow`, `Features`, `Facilities` and `Obstacles`.
Specifically, constructor code at `0x0043a710` initializes
`DAT_00a0a588` from `0x009a7e54` (`"Sideshow"`), and the Sideshow lookup at
`0x0043cc91` dispatches into `FUN_0043d580`. This positively identifies a
category-level Sideshow → generic model-loader path compatible with the folder
containing `arcade.sam`.

It does not identify which Sideshow item is the Arabian Arcade. No evidence yet
maps the selected list entry, its owner slot, or the RSE instance to
`arcade.sam` `Info.Id 3300` or compact sections 0/1. Keep this category path
separate from the established RSE-instance owner chain until the specific
entry and runtime owner slot are tied together.

## Current Godot runtime boundary (2026-12-10)

The live wrapper constructs `RseMachine(RseData, _runtimeHost, TourHost)` with
no `nativeServices`; `GodotRideVM._Process` therefore calls the legacy
`RseMachine.Advance` path rather than `ExecuteNativeInstruction`. In that
legacy dispatcher, `TRIGANIM` takes the last decoded operand as `direction` and
passes it to `IRseRuntimeHost.TriggerAnimation`. The proven native handler
instead treats operand 3 as a raw optional result destination and writes the
returned duration there only when it is a tagged variable. This is a semantic
mismatch in the current legacy route.

The live `GodotRideVM` still constructs `RseMachine` without `nativeServices`, so ordinary execution uses legacy `RseMachine.Advance`, not `ExecuteNativeInstruction`. That legacy dispatcher interprets the last `TRIGANIM` operand as a scalar `direction`; the verified native handler instead treats operand 3 as a raw optional result destination and publishes request duration. The narrow bridge admits only `(5, section 0/1, direction 0, channel -1)` for `arabian/sideshow/arcade`, resolves `arcadem1/2.MD2`, and starts a one-shot compact clip through `LevelLoader`. Other selectors/paths are ignored. It bypasses `NativeAnimationRequestCore` and does not create the native owner/queue or map native request duration/owner clock. Compact transform playback now uses `AnimationTickMs` (33.3 ms in the live instance) instead of `FrameDurationMs`; the native 0.03 scale and live frame/render measurements support this scoped conversion, but exact owner-clock/key-time parity is not established.

After explicit authorization, the main Godot process on port 9090 was restarted with the current build; direct RPC confirmed `CurrentLevel=arabian` and spawned the Arcade at `(24,43)`. A clean-cycle `tools/runtime_animation_rse_bridge_test.py` passed from m1/m2 `0/0`; m1 advanced `2→19→36→53→70→79` between 2.02 and 3.43 s, and m2 began progressing by 7.12 s. Mesh surfaces 10, 12–16 changed; steady-camera screenshots during m1 progress differed by 2,134 pixels above threshold 12 around the Arcade. This verifies normal-launch activation and a rendered pose after the cadence change, but not the complete native sequence. The trigger interval of roughly 4.9–5.1 s matches the script's literal waits (`WAIT 100`, `WAIT 2500`, `WAIT 300`, `WAIT 2000`; sum 4,900 ms). That accounts for the long gaps at the RSE-script level, but does not establish exact native WAITANIM/WAIT4ANIM parity.

**Do not treat this as native wait/sequence parity.** The current legacy dispatcher routes both `WAITANIM(17)` and `WAIT4ANIM(46)` through the same `IsAnimationBusy` query. The original handler evidence distinguishes them: WAITANIM uses the `+a0` deadline/request-poll path; WAIT4ANIM reads `+a4` and rewinds by one. The compact transform timebase is now supported by a native-scale cross-check and live output, while exact owner clock, clip-end mapping and waits remain unresolved. The user's separate observation that tickets above the `atmdesk` counter rotate slowly in the original is retained as a second visual target, not a hardcoded animation; its `atmdeskm.MD2` sidecar is currently rejected by the parser. Next gate: decode that sidecar and identify the original activation path, while resolving the Arcade's owner/wait timing before broadening the bridge. Do not route it through HMP or claim the reported jump fully fixed.
