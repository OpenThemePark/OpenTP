---
title: Decoded RSE TOUR script bridge
summary: Original opcode-53 dispatch connected to the existing flying-ride lifecycle, queue, control and movement cores without inventing token-VM semantics.
kind: reference
status: active
audience: both
last_verified: 2026-11-07
source_paths:
  - source/OpenTP.Simulation/FlyingRides/FlyingRideTourScriptCore.cs
  - source/OpenTP.Simulation.Tests/FlyingRideTourScriptCoreTests.cs
  - source/OpenTP.Files/Formats/VM/RseMachine.cs
  - source/OpenTP.Files/Formats/VM/IRseRuntimeHost.cs
  - scripts/Runtime/VM/GodotRideVM.cs
  - OGData/Game.exe
related:
  - flyingride-rea-domain.md
  - flyingride-rea-lifecycle.md
  - flyingride-rea-tour-controls.md
---

# Boundary and outcome

`FlyingRideTourScriptCore` executes the proven **post-token-decode** TOUR
operation on a script context image and the existing simulation registry. It
calls the actual lifecycle, queue, speed, mode, completion and active cores.
Creation also connects the context's construction fields to the real constructor
port instead of accepting a caller-invented owner ID.

It does not decode bytecode, advance an instruction pointer, schedule the VM,
register a Godot service, or claim shipped ride identity from the name TOUR.

## Public API

All types are in `OpenTP.Simulation.FlyingRides`:

```csharp
bool FlyingRideTourScriptCore.Execute(
    int rawCommand,
    FlyingRideTourScriptContext context,
    IFlyingRideTourScriptOperands operands,
    FlyingRideIslandTable table,
    FlyingRideTourScriptEnvironment environment);
```

- `FlyingRideTourScriptContext(byte[] image)` retains the supplied array, requires
  at least `0xcc` bytes and exposes `ReadInt32(offset)` / `WriteInt32(offset,value)`.
  Owner is **context +0x9c**, previous VM result is **context +0x48**. Unrelated
  bytes are preserved; the result is not an invented Boolean return from Execute.
- `IFlyingRideTourScriptOperands` has `bool IsVariableOperand(int index)`,
  `int ReadOperand(int index)` and `void WriteOperand(int index,int value)`.
  Index **0 is the operand after the selector**, not the selector itself.
  Operand identity is fixed for this instruction. Tag checks do not evaluate a
  variable. Read supplies the native decoded value; Write stores the destination
  variable. Reads after writes are deliberate and must not return cached input.
- `FlyingRideTourScriptEnvironment(table)` extends the existing connected domain
  environment. The additional abstract methods are
  `ResolveConstructionPart(asset,category,ordinal)`,
  `ReadConstructionPosition(asset,part)` returning `FlyingRideTourPosition(float X,float Y,float Z)`,
  `TruncateConstructionCoordinate(float)`, `ReadConstructionAngle(asset)` and
  `AllocateIslandImage()`. These are mandatory native engine adapters, not defaults.

Execute returns **false before effects** for unported selectors, including
6/7/13 (native no-op table entries), out-of-range selectors and tagged selector
words. It returns true for a supported operation even when native validation
makes that operation a no-op, e.g. a non-variable Push operand or invalid owner.
Missing operand/engine services are not converted to success.

## Raw selector and decoded operand distinction

`006a9464` calls `006adb90` and dispatches on the **raw fetched dword minus one**.
It does not call `006ad380` on the selector. Thus `0x00010002` is not command 2,
and `0x40000001` does not mean “read variable 1 and dispatch its value.” A VM host
must retain/recover this original word, not blindly use the general GetValue path.

For ordinary scalar operands, `006ad380` checks the full high-byte tag against
`0x40000000`. A variable reads `[context+0x1c][raw XOR tag]`. Every other tag
returns **sign-extended low 16 bits**, not a guessed signed 24-bit immediate.
The bridge deliberately receives this already-decoded value. Its tests' adapter
implements this narrow contract; it does not assert the shared decoder already
does so for every opcode. Commands 3/4/16 instead first require the raw variable
tag. Native malformed/out-of-range variable-memory behavior is not emulated by
adding arbitrary variable bounds policy here.

## Command/address contract

| Raw selector | Opcode case | Proven effect / native callee |
|---|---|---|
| 1 | `006a947e–006a9560` | Decode mode, construct from context/asset callbacks, store returned owner to context +9c; leave +48 alone. `0040941c → 006b1f40`. |
| 2 | `006a9561–006a957a` | Destroy context owner via `0040a3e4 → 006b57b0`; **do not clear context owner** or result. |
| 3 | `006a957b–006a95bd` | Require variable-tag input, read payload, Push via `00409471 → 006b5d20`, write return to context +48. |
| 4 | `006a95be–006a9607` | Require variable-tag destination; Pop via `00402e1e → 006b5a80`; write destination, reload destination, write context +48. |
| 5 | `006a9608–006a962f` | Decode scalar; `0040ceb9 → 006b6300`: write island +4; also write island +0 only if +38 is nonzero. |
| 8 | `006a9630–006a9663` | Decode speed; wrap multiply by 1000 then existing speed core (`00408062 → 006b5e60`). No context-result write. |
| 9 | `006a9664–006a968b` | Decode mode; existing SetMode (`0040a73b → 006b5ff0`), preserving ordered resource/animation/sound calls. |
| 10 | `006a968c–006a96b5` | Evaluate/discard scalar; `00409c55 → 006b6340` returns raw island +3c into context +48. Does not consume it. |
| 11 | `006a96b6–006a96df` | Evaluate/discard scalar; gated completion consume (`0040443f → 006b63c0`) into context +48. |
| 12 | `006a96e0–006a9707` | Decode scalar, write island +44 (`00404750 → 006b6430`). |
| 14 | `006a9708–006a972f` | Decode active value, existing SetActive (`0040bbd6 → 006b5f30`), including mode-3 disabling no-op. |
| 15 | `006a9730–006a9759` | Evaluate/discard scalar; `00406c85 → 006b6370`: result 1 iff island +114 !=0 and first slot +dc ==1; store context +48. |
| 16 | `006a97aa–006a97ef` | Require variable-tag destination; `00408715 → 006b64c0`: result 1 iff queue +48 !=0 OR completion +3c ==0 OR owner count +c !=1. Write destination, reload it, store context +48. |
| 17 | `006a975a–006a9781` | Decode scalar, write island +20 (`00408765 → 006b6460`). |
| 18 | `006a9782–006a97a9` | Decode scalar, write island +24 (`004058fd → 006b6490`). |

All island lookups use the existing 1..99/null-entry guard. +48 in the island
image is the queue count and is **not** context +48, the VM result. There is no
direct Remove command in this proven opcode table; mode 4 can drain using the
existing SetMode/Remove implementation. No separate Remove selector was invented.

## Construction stack/dataflow proof

At `006a948b` the native path reads context +c8 to obtain the asset registry
entry and resolves category `0x800`, ordinal `0x63` through `004080a8`. Rejection
`-1` ends the operation without touching owner. `ReadConstructionPosition` models
`0040bd25(assetIndex,&part,&localTriple)`; context +c8 is reloaded after the first
callback, not cached for the entire creation.

The three stack-local floats are consumed **X, Y, Z** through `0086fab0`, each
truncated before the wrapping multiplication by 300. The host must implement
this x87 conversion boundary, including invalid/out-of-range policy; the
production bridge does not substitute a .NET cast or approximate floating point.
The test engine's finite casts are explicitly synthetic services.

After those conversions, native reloads context +c8 and follows the asset entry
+8 then +10. The signed dword is shifted left 12 with 32-bit wrap and divided
by **360, truncating toward zero**. Constructor arguments at `006a9503–006a9548`
are `(low16(context+ac), context+8, X, Y, Z, transformedAngle, decodedMode)`.
The PUSH of DX can contain unrelated upper bits; only the constructor's consumed
low word is modeled as ushort. A retained original execution with angle -91
produced `(...,60000,900,60000,-1035,0)`, confirming negative division behavior.

The existing lifecycle port owns allocation, image initialization, first-slot
allocation and model/resource callbacks. The returned owner is written only
at `006a9550`, after all lifecycle effects. Engine callbacks may observe or
mutate the old context owner; final constructor return overwrites it. Template
and type are read after the construction callbacks. Map bounds are explicitly
admitted via the existing domain Map property, not reconstructed from an invented
asset schema. Native allocation faults and raw out-of-image corruption remain
subject to the existing lifecycle/managed-image limitations.

## Evidence and reproducibility

Target SHA-256:
`6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7`.
Evidence directory: `/home/bazzite/Documents/repos/OpenTPI-rea-script-worker-new/`.

- Inspected the retained identity VM dossier
  `OpenTPI-rea-identity-20261107/rea2/evidence.json`, parent
  `ev_01ebb2dfa6cfcac33462047cd7a8deb3205d46d0131f05a83fd138803c405cf4`.
  Its Ghidra body excludes these computed-jump cases and its pseudocode cannot
  recover the jump table. **It does not by itself prove the TOUR cases.** Exact
  original PE disassembly and bounded original opcode execution supply that proof.
- Reused controls/extra controls retained pseudocode, including Push
  `ev_f2d716cb8c5fb09aaf6b3b91ec01c390de49b783325989f6ca97955e0e07281b`,
  Pop `ev_32229380a82811bef8d459e8f470ae50b1d15ef74cf62e7e7b99578d17b5d414`,
  mode `ev_a6fec53d8a4e418e1431dce209a740cc1dcbc978946218d6e1d50e0c1e6febe0`,
  active `ev_29c5a2db647ad8fa8eb6c56fad3e3a81f4a80e90813745ee40fb9f2dab3d942b`.
- New private-copy REA batch `rea-corrected/evidence.json` was exported and read
  back: 8 records, 187065 bytes. Full analyze_function parents are scalar decoder
  `ev_6afe22399c6f2ff24f4c34ffac06047d873aa6d9d6798cdc918bef4eefa492b6`,
  selector-5 setter `ev_ecc5cefdadd7f772bd28fcab24913a75ebc4ebd99721bd99f2029a4e2d64c60d`,
  selector-10 query `ev_ff26476a14d7fe5dadd88b214d921cdfacce0b75f86e2728c6c5b5cb15cee449`,
  selector-16 query `ev_fad3b6ed15c4eb26f5b25767db7db548031de1c2f1fbc94662b5faa12e402172`.
  The first batch's rejected `address` argument is retained separately; the retry
  used the actual `procedure` schema. No canonical Ghidra project was modified.
- `probe.py` executes original `006a9464` dispatch, token fetch, scalar decoder
  and whitelisted native helpers. It verifies the executable SHA and pins
  Unicorn 2.1.4 / pefile 2024.8.26 through the existing oracle loader. Each case
  has a 100000-instruction cap and any unlisted target fails. Native create and
  destroy are hooked at their constructor/destructor boundaries; create records
  the real seven pushed arguments. Resource/position services are declared fixtures,
  not Windows execution or real-world terrain/asset parity.
- `native-records.json` retains **31** original executions, complete post-allocation
  hex, allocation digest, ordered boundary calls, owner/result/destination values
  and executed instruction counts. The tests embed **29** of these full-allocation
  digests and result/destination expectations (excluding hooked create/destroy).
  This is independent original-instruction evidence, not a handwritten second model.

Replay without rewriting existing evidence:

```sh
/home/bazzite/tools/opentpi-oracle-venv/bin/python \
  /home/bazzite/Documents/repos/OpenTPI-rea-script-worker-new/probe.py \
  /home/bazzite/Documents/repos/OpenTPI \
  /home/bazzite/Documents/repos/OpenTPI-rea-script-worker-new/native-records.json

dotnet test source/OpenTP.Simulation.Tests --no-restore \
  --filter FullyQualifiedName~FlyingRideTourScriptCoreTests
```

## Exercised acceptance and remaining host work

The connected test creates from context through construction callbacks and real
lifecycle cores, boards two payloads through script commands, consumes completion,
sets speed, ticks the real domain until landing through states 2/3/4/6/7/8/1,
pops LIFO through destination storage and destroys through real cleanup. A second
scenario requests population through command 5, observes actual allocator growth,
changes controller modes, disables/activates via the real active core and checks
queries and scalar fields. No movement-state transition is manually assigned in
these acceptance scenarios. Numerical/resource/terrain adapters remain synthetic.

Recorded RED: missing bridge API at compile time; then missing control selectors
failed Assert.True before their implementation. After integration: **45 focused
script-bridge tests passed**, including tag rejection, context reload/mutation,
destination write/read order, unsupported raw selectors and original goldens.
The unmodified full Simulation project suite passed **430 tests** on the final
verification (an earlier concurrent-worker snapshot passed 429).

Initial inspection found `RseMachine` ignored TOUR by default. The parent
consolidation now provides the optional `IRseTourRuntimeHost` extension, the
`FlyingRideRseTourAdapter`, and `GodotRideVM.TourHost` injection without adding a
Simulation-to-Files dependency. Raw selectors, exact tags, low-word scalar
semantics, lazy destination access, per-script context and result/branch
synchronization are connected and tested. COPY's original result store was also
reconstructed so later TOUR calls retain it.

VM-level tests cover packed commands, constructor reachability from three
SHA-pinned unmodified shipped scripts, missing operands, non-variable query
destinations, separate contexts in a shared registry, and zero/nonzero
query-driven branches. Construction/resource callbacks and startup input remain
explicit fixtures. See `flyingride-rea-vm-integration.md` for exact scope, native
branch traces and the distinction between TOUR-boundary context synchronization
and whole-VM fidelity.

The proven services adapter now binds shared RNG and sine/sqrt/ftol under
explicit numerical admission. Real Godot construction/resource/model registries,
terrain, FPATAN, visitor associations and authoritative scheduling remain
unimplemented. The optional hook is not automatically activated by the level
loader and does not make a live attraction run by itself.
