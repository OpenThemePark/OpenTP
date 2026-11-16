---
title: Native scheduler asset control
summary: Original 0040299b to 004e0a70 channel-word broadcast, connected to an admitted raw-resource water scheduler opportunity.
kind: reference
status: active
audience: both
last_verified: 2026-11-16
source_paths:
  - source/OpenTP.Simulation/Animation/NativeSchedulerAssetControlCore.cs
  - source/OpenTP.Simulation.Tests/NativeSchedulerAssetControlCoreTests.cs
  - source/OpenTP.Files.Tests/RseNativeSchedulerIntegrationTests.cs
  - tools/native_scheduler_asset_control_x86_oracle.py
related:
  - flyingride-script-tick.md
  - rse-native-scheduler-integration.md
  - native-animation-request.md
---

# Exact action, not animation advancement

`0040299b` is a direct JMP to `004e0a70`. The complete callee
`004e0a70..004e0a99` makes **no calls**. It broadcasts the supplied binary32
word to `[[model+10] + i*38 + 30]` for the model's unsigned ushort channel
count at `model+e`. The count is reloaded after each store and the channel
base pointer is reloaded before each store. EAX returns the iteration count,
although the caller ignores it and Ghidra describes a void function.

This is not a frame tick, pending queue consumer, sound-pitch API, section
application or general animation maintenance. The old scheduler acceptance's
capture callback did not implement any of those behaviors. `004df610` writes
pending request speed to the **same channel+30** cell; channel+0c current speed
is distinct and is not changed by this service. This statement names a proven
storage action, not an inferred gameplay effect of later consuming the word.

The scheduler's original FILD/FMUL/FADD/FIMUL/FMUL/FSTP pipeline still supplies
the argument, with the existing explicit startup PC53/nearest admission. The
new service performs only FLD/FSTP binary32 transfer, not arithmetic, fused
multiply-add, time integration or frame advancement. The port has no callbacks
of its own. Its injectable live memory accessors preserve pointer/count reloads
without snapshot or copy-back; outer scheduler callbacks remain ordered.

## Evidence

Original PE SHA256:
`6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7`.

Recovered complete scheduler parent, not just its summary:
`ev_2fc0ab28bed8bb6a400db2f86c6d8743d1b280ab02d364c3f5033be1a767019b`,
retained in sibling `OpenTPI-rea-script-tick-port/`. Its assembly establishes
`006a6db1` model lookup from `00a327a4[context+c8]`, followed by
`006a6ddb CALL 0040299b` and subsequent owner setters.

Focused REA / Ghidra12.1.4 records, complete parent pseudocode and assembly recovered
from sibling `OpenTPI-rea-scheduler-asset-control-next/rea/evidence.json`:

- `004e0a70`: `ev_5ddba6e1d3121eaad21ca874f35d9feb3817c337b5edb7d97746c3e23c78ce1e`.
- `0040299b`: `ev_52e6241c6893bf5fe4d897797dfdb2c85bdc42453d993401aa380a2e034d1fbd`.

Original PE disassembly independently confirms the CALL/JMP edge, ushort
comparison, field widths, stride, reload order and EAX count. The new oracle
executes those actual instructions, not Ghidra pseudocode or a second scalar
implementation. Existing request parent `004df610` is retained separately in
`OpenTPI-rea-animation-request-next/rea-procedures/evidence.json`; its pending
branch and existing request core distinguish channel+30 from current speed.

## Admission and numerical limits

Callers supply actual mapped raw model/channel storage and resolve the model
pointer themselves. The core does not infer an object from a numeric handle,
load an asset, manufacture an empty model, or treat missing storage as zero.
Null model, unmapped bytes and null nonempty channel pointers reject. A genuine
zero channel count returns zero without reading the channel pointer. Faults and
accessor exceptions are not transactional rollbacks; prior writes remain live.

Finite binary32 values, signed zeros, subnormals, infinities and quiet NaNs are
covered by the transfer oracle under masked x87 exceptions. SNaN conversion is
**explicitly unsupported when a channel would be written**. An exploratory
Unicorn run retained the SNaN word unchanged; this is not accepted as hardware
x87 qualification. Two tests prove rejection before channel writes. A zero-count
call does not load its float argument and therefore does not reject that word.
CPU exception flags, traps, x87 stack/register state and arbitrary concurrent
threads are outside the data-image contract. Scripted pointer/count mutations
between stores are test fixtures, not native engine callbacks.

## Connected immutable-water acceptance

The existing no-service row remains: original word15 TOUR12 publishes PC18,
then fails at `Unprovided scheduler service 004e0a70` before later setters.
The additional row declares **only a raw model and three channels** using the
proven layout: model `00210000`, ushort count3, channel base `00220000`, stride38.
Every channel starts with a nonzero pending-speed sentinel, nonzero pending ID7
and a distinct current-speed word. The existing main context+c8 fixture7 maps
through actual scheduler table `00a327a4[7]` to this model pointer. The startup
request fixture receives that same pointer. This proves the storage bridge in a
controlled raw engine image; it is **not a shipped HMP/MD2 loader/resource binding**.
No new parser, GUI, HmpAnimator, rendering or audio adapter is supplied.

After original loader NAME/SPAWNSOUND, companion COPY, startup request-duration
fixtures and actual TOUR constructor word12, the new row replaces the prefix
argument-capture service with the real core. Immutable TOUR12 at word15 executes;
its complete post-control opportunity now returns, updates all three channel+30
words, preserves current speed and pending IDs, and executes both original owner
setters against the live constructor-created owner. PC is18. The next scheduler
opportunity attempts the original TOUR9 at word18 and stops with:

`Native TOUR engine services have not been explicitly admitted.`

PC remains18, no second asset-control call occurs, and TOUR9 is not executed or
bypassed. The last completed shipped instruction is word15; the first unexecuted
is word18. Normal level launch is unchanged. Startup durations, construction
resource/model responses and raw model storage remain labelled fixtures.

## Differential verification

The new corpus contains30 original executions:21 standalone transfers and9
scheduler runs executing the real asset-control body and both owner setters.
It compares EAX, all45 ordered boundary calls and complete admitted byte images:
4MiB model/channel arena, plus five64KiB scheduler images when applicable.
Untouched poison bytes are compared too. Both byte and atomic-width live
accessors replay each row, for60 managed full-image comparisons. Counts0,1,3,
32768 and65535, both signs of extreme controls/factors, pointer replacement,
count growth/shrink, model-registry replacement and later owner reloads are
covered. Scheduler dispatcher services are explicitly fixture-driven PC
increments, not real shipped VM instructions; the separate immutable-water test
executes the actual managed VM.

```sh
uv run --with unicorn==2.1.4 --with pefile==2024.8.26 python tools/native_scheduler_asset_control_x86_oracle.py --check
uv run --with unicorn==2.1.4 --with pefile==2024.8.26 python -O tools/native_scheduler_asset_control_x86_oracle.py --check
dotnet test source/OpenTP.Simulation.Tests/OpenTP.Simulation.Tests.csproj --filter FullyQualifiedName~NativeSchedulerAssetControlCoreTests --nologo
dotnet test source/OpenTP.Files.Tests/OpenTP.Files.Tests.csproj --filter FullyQualifiedName~RseNativeSchedulerIntegrationTests --nologo
```

The oracle validates executable hash, dependency versions, constants, admitted
instructions, termination and embedded observations with exception paths, never
Python assert. Normal and optimized output compare identically. Existing85
scheduler goldens and their byte/width accessor comparisons remain unchanged.

## Whole-animation-chain gate remains open

This service does not close animation fidelity. A runnable whole-chain acceptance
still needs one shared raw model/channel allocation through actual WAIT/LOOP
requests, section application `00409b79 -> 004defa0`, progression/queue
consumption and subsequent expiry/wait/loop transitions. It must cover repeated
pending requests, equality and strictly expired deadlines, callback mutation,
loop caching, selected-channel identity and no duplicate requests or advancement.
The parent's parallel section-application unit is separate and is not claimed
as part of this service's verification. Actual shipped resource/descriptor
loading and ordinary-level activation also remain separate unproven gates.
No absent resource is replaced with zero/no-op to advance that chain.
