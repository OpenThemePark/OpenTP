---
title: FlyingRide REA speed control port
summary: Signed speed timing, TOUR scaling, and bounded original-instruction parity checks.
kind: reference
status: active
audience: both
last_verified: 2026-11-07
source_paths:
  - OGData/Game.exe
  - source/OpenTP.Simulation/FlyingRides/FlyingRideControlCore.cs
  - tools/flyingride_x86_oracle.py
related:
  - subsystem-flyingride.md
  - subsystem-rse.md
  - flyingride-rea-navigation.md
---

# FlyingRide speed control

## Exact implemented boundary

`FlyingRideControlCore.SetSpeed` ports `006b5e60–006b5eb7`:

- Signed table index must be 1..99 and the entry nonnull. Otherwise no writes.
- `006b5e79–006b5e84` computes `(raw + ((raw >> 31) & 63)) >> 6`.
  This is signed division by 64 **truncated toward zero**, not ceiling.
  The bias cannot overflow for any int32 input.
- `006b5e87` writes island `+0x10`.
- `006b5e8a–006b5eb3` visits exactly 20 cells, physical offsets
  `+0xe0 + i*0xe4`, through `+0x11cc`. Relative to slot base `+0x5c`,
  the field is `slot+0x84`. Every cell is visited, regardless of state/occupancy.
- Signed `old > quotient` is the only clamp predicate. Equality does not write.
  The implementation reloads the table entry each iteration, like the original.
- No called functions or reliable status return. Incidental EAX is not an API result.

Examples: 63→0, 65→1, −63→0, −65→−1, INT_MIN→−33554432,
INT_MAX→33554431. Original high-level speed units remain unresolved.

`ApplyDecodedTour8Speed` ports the **post-decoding** boundary
`006a963d–006a9656`: multiply the decoded DWORD by 1000 with unchecked
32-bit wrapping, then call the setter through thunk `00408062`. VM decoding,
cursor changes and epilogue are not implemented by this helper. The immediate
operand decoder sign-extends 16 bits; variable operands can supply a full DWORD.

The other direct thunk caller `006a6e0a` uses context `+0x9c` as index and
`[[context+0x1c]+0x0c]` as the pre-scale value. Its guards are nonzero index
and signed context `+0x8c > 3`. This corrects the earlier documentation's
incorrect classification as sound positioning / distance checking. The adjacent
`006b5ee0` call remains separately unresolved.

## Evidence

REA/Ghidra decompilation was read back locally from:
`/home/bazzite/.hermes/cache/scratch/opentpi-speed-rea.json`.

- Evidence ID: `ev_14aad2d7f576360079d4aaf217ff887f5154c7f4e6e5438ace013a0bb9a30f0b`.
- Analysis profile: `717e185ee63c0009f65b5d8d376051189c5ed129b420833c16cc8a47ef7a0b10`.
- Original executable SHA-256:
  `6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7`.
- Bounded original PE disassembly and caller ledger:
  `/home/bazzite/.hermes/cache/scratch/opentpi-speed-evidence.txt`.

The speed dossier is also included by the checked-in REA navigation plan.
Its retained bundle and reproduction instructions are in
[`flyingride-rea-navigation.md`](flyingride-rea-navigation.md).
Existing Ghidra project annotations/completeness are not fresh REA discoveries.

## Differential checks

`Fixtures/FlyingRideSpeedOracle.json` records 512 executions of SHA-bound
original x86 instructions in Unicorn: 256 setter cases and 256 post-decoder
TOUR cases. Invalid indices, null entries, index 99, all 20 clamp cells,
negative values, exact division boundaries and multiplication overflow are
covered. Entire 0x122c-byte post-images are compared by SHA-256 against C#;
changed DWORDs and ordered boundary-call lists are also checked.

The TOUR oracle starts at `006a963d`, initializes EAX to the decoded value and
EBP to a synthetic context, executes the original multiply and real thunk/setter,
and stops at `006a9656`, before the unrelated VM stack epilogue. It does not
substitute a handwritten multiplication algorithm for the original instructions.
The setter has no hooked external dependencies.

```bash
/home/bazzite/tools/opentpi-oracle-venv/bin/python \
  tools/flyingride_x86_oracle.py --family speed \
  --output source/OpenTP.Simulation.Tests/Fixtures/FlyingRideSpeedOracle.json --check

dotnet test source/OpenTP.Simulation.Tests/OpenTP.Simulation.Tests.csproj \
  --no-restore --filter FullyQualifiedName~FlyingRide
```

These checks establish bounded helper-level parity, not full VM, Godot runtime,
whole-game or Theme Park World parity. Gameplay wiring remains disconnected.
