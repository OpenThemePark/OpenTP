---
title: FlyingRide REA numerical services
summary: Original initialized sine-table capture, exact signed-DWORD sqrt return values, signed-QWORD ftol conversion, and the unresolved FPATAN boundary.
kind: reference
status: active
audience: both
last_verified: 2026-11-07
source_paths:
  - OGData/Game.exe
  - source/OpenTP.Simulation/FlyingRides/FlyingRideNumericCore.cs
  - source/OpenTP.Simulation.Tests/FlyingRideNumericCoreTests.cs
  - tools/flyingride_numeric_x86_oracle.py
related:
  - flyingride-rea-movement.md
  - subsystem-flyingride.md
---

# Numerical boundary: original table and integer return values

## Delivered APIs and limits

`FlyingRideNumericCore` supplies three standalone services:

- `ReadSineTable(int index)`: reads an immutable, captured original-initializer
  table cell, **not** a generated host sine. Valid indices are `0..4095`.
  Existing callers retain their original `& 0xfff` masking. Out-of-range calls
  throw a managed exception rather than model arbitrary native memory reads.
- `SqrtTruncated(int squared)`: returns the signed low EAX of original
  `FILD DWORD; FSQRT; __ftol`. The argument is the **already wrapped signed
  DWORD**, not an unsigned magnitude. Negative inputs return **zero** under
  masked exceptions. Nonnegative inputs return the integer floor of the root.
- `FtolLowEax(double value)`: reproduces the low DWORD of original signed-QWORD
  truncation for an already-binary64 input, including nonfinite and conversion
  overflow. This deliberately does not accept or claim to model arbitrary
  80-bit intermediate results.

These are available for an engine adapter to delegate its existing sine/sqrt
callbacks to. This new-file-only change does **not** replace existing movement
fixtures, edit an engine implementation, or wire Godot/the native game runtime.
`AtanScaledTruncated` remains an explicit unresolved boundary: there is no
`Math.Atan2` implementation or fabricated angle service here.

The returned-value contract assumes masked x87 exceptions and the captured
round-to-nearest PC53/PC64 control words `027f`/`037f`. Managed code does not
model x87 exception flags, control-register mutation, stack faults, or unmasked
traps. The game's live startup control word was not established by this focused
investigation. A genuine PC24 counterexample is retained below; do not broaden
these APIs to arbitrary x87 environments.

## Target and retained REA evidence

All instruction captures bind this exact `OGData/Game.exe` SHA-256:

`6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7`.

Persistent evidence root:
`/home/bazzite/Documents/repos/OpenTPI-rea-numeric-worker-new/`.

| Evidence | Observation |
| --- | --- |
| `rea-boundary/sine-pointer-references.json`, `ev_c1c96828b7f3aaf28c668fc362d0bded8113355a8fed76c893a6b32cee42cad4` | References to dynamic pointer `00b8ebf4`, including writer `006b1eda` and consumer reads. |
| `rea-init/sine-initializer.json`, `ev_b7b6051a555d73f4797a921799f4ebc297d2aea3a8e5f745189ad101f7bf2b4a` | Complete `006b1ea0..006b1f1e` assembly, pseudocode and direct callees. |
| `rea-init/sine-init-values.json`, `ev_6fe78c54c2af81ddcecc623491a38020e84d97a3051c9ca57391a18beb4e0edc` | Bounded REA value-flow investigation of initialization and its callees. |
| `rea-final/allocator.json`, `ev_75312b2ec5df87f4dbd2c8d1136478ce47b6eda1ad7c9fd7511c5e9b9892051a` | `007cbb70` forwards nonzero allocation size to `_malloc`; oracle substitutes only allocation storage. |
| `rea-boundary/ftol.json`, `ev_eac22815ca931cb4d71f2a5fd4ffb0050d7d194d61b5945bf04d1dcd3871abd4` | Complete `0086fab0..0086fad6` conversion helper. |
| `rea-final/sine-constants.json`, `ev_0dfdf0837587c7ce8221650580d2c8d89e904fccc83aff683269a911847dce2e` | Original constant bytes at `0093f250..0093f267`. |
| `rea-final/bias.json`, `ev_a3e38811e7c83ee1604a42e0d305cc589294d459559ec2aa66efea95d095172b` | Original `0.5` at `0093abd0`. |
| `rea-boundary/angle-scales.json`, `ev_2179c15d8933996065b8b4bccece33fe01355a89bc3382407970f7ec29f0937a` | Exact binary64 scale bytes at `0093f270` and `0093f280`. |

Each REA batch exported and read back its full `evidence.json`. The source
movement dossier was reused rather than rediscovered:
`/home/bazzite/Documents/repos/OpenTPI-rea-movement-worker/retained-movement.json`.
The exported `rea-final/evidence.json` also preserves an open transcendental
backend Unknown; its resolution is partial (table captured, general FPATAN not
ported), not a whole-game parity claim.

## Dynamic sine table initialization

REA assembly proves that `006b1ea0`:

1. Tests `00b8ec18`; already-initialized entry returns without rebuilding.
2. Sets initialization globals and clears 100 owner-pointer entries.
3. Requests `0x4000` bytes through `007cbb70` and stores the returned pointer
   at **`00b8ebf4`** (`006b1eda`), not at a fixed table-data address.
4. Iterates ESI through `0,2,...,8190` and writes 4096 DWORDs. At each cell:
   `FILD ESI; FMUL [0093f260]; FSIN; FMUL [0093f250]; FADD [0093abd0];
   CALL 0086fab0; store low EAX` (`006b1ee3..006b1f19`).

The original doubles are `0.00076698974609375`, `1024.0`, and `0.5`, in
that order. **The REA pseudocode omits the post-FSIN scale and bias** in its
high-level presentation; original assembly, bytes and execution settle the
contract. These observations are not permission to regenerate a table with an
assumed `Math.Sin`, assumed pi, or symmetric rounding. In particular, captured
cell 3072 is **-1023**, not -1024; positive/negative cells are not simple
antisymmetric rounded counterparts.

The checked-in table is all **16,384 original output bytes**, little-endian
signed DWORDs, Base64 encoded to avoid extra resource/project edits. SHA-256:

`766be94d53dc4cd13974c2eb10c8119ad61b6947a9c78597cf7e56c8680e02dd`.

It was obtained by executing the initializer and its original conversion helper
under Unicorn 2.1.4, then independently corroborated **cell for cell** on native
AMD Ryzen 7 5700X3D x87, at both PC53 and PC64. The original PE constants remain
mapped at their original addresses. No sine cell or expected root is supplied
by a fixture-controlled numerical callback.

## Why Unicorn alone was insufficient

The retained upstream source `unicorn-2.1.4-fpu_helper.c` (Unicorn release
`2.1.4`, `qemu/target/i386/fpu_helper.c`) shows:

- `helper_fsin`, lines 966–976, narrows its `floatx80` input to host double,
  calls host `sin`, then widens the result.
- `helper_fpatan`, lines 756–764, similarly narrows both inputs and calls host
  `atan2` before widening.

Therefore executing original FSIN/FPATAN instructions **inside that emulator**
by itself is not evidence of a bit-exact hardware x87 transcendental backend.
The finite sine-table outputs happen to agree exactly with the separately
captured native outputs; that exhaustive finite-output comparison is the basis
for admitting the table, not an assertion that Unicorn transcendental math is
universally exact.

The checked-in oracle builds a standalone Linux i386 ELF in scratch containing
the SHA-verified PE image at its original addresses and a small input/output
shim. It enters only the investigated initializer/conversion fragments. It
replaces `007cbb70` with a return of reserved table storage and replaces the
instruction **after** `006b2780`'s FILD/FSQRT/ftol sequence at `006b278b` with
RET. It does not replace any numerical instruction, constant, or result.
Only the harness performs Linux output/exit syscalls; no Windows loader, game
loop or real allocator executes. Native execution is explicitly selected with
`--native-x87`, requires Linux i386 execution support, and has a subprocess
wall-clock timeout. Unicorn execution has an address whitelist and instruction
cap. Neither mode launches the actual game.

## Signed sqrt and conversion: the important invalid-input result

At `006b2780` the caller loads a **signed** DWORD into x87, takes FSQRT, and
calls `0086fab0`. Other movement sites include `006b29af`, `006b2fe9`,
`006b322a`, `006b3315`, `006b351a`, `006b37a4`, `006b38b3`, `006b3a05`
and `006b3a64`; subsequent integer shifts belong to the movement caller.

`0086fab0` saves the control word, ORs in truncation rounding (`0xc00`),
performs **FISTP QWORD** at `0086fac9`, restores the control word, then returns
low EAX and high EDX. It does **not** FISTP DWORD. Under masked invalid:

| Input/result before conversion | EDX:EAX | Managed signed low EAX |
| --- | --- | --- |
| FSQRT of negative signed DWORD | `80000000:00000000` | `0` |
| Positive infinity, negative infinity, quiet NaN | `80000000:00000000` | `0` |
| Binary64 +2^63 (signed-QWORD overflow) | `80000000:00000000` | `0` |
| Binary64 +2^31 | `00000000:80000000` | `Int32.MinValue` |
| Binary64 +2^32 | `00000001:00000000` | `0` |
| Binary64 -1.5 | `ffffffff:ffffffff` | `-1` |

These are actual native original-helper outputs, including invalid conversions,
not the usual direct floating-to-int sentinel assumption. `FtolLowEax` preserves
the signed-QWORD range check before truncation and low-DWORD extraction; signed
zero is immaterial to that returned integer. Arbitrary float80 input remains
outside this explicitly binary64 API.

For nonnegative signed DWORDs at PC53/PC64, roots of exact squares are exact;
non-square roots cannot round across the next integer at this domain's
precision. The production implementation uses integer bisection with a widened
integer square comparison rather than host `Math.Sqrt`.

Native tests captured **139,025** signed inputs at each of PC53 and PC64:
every `k*k-1`, `k*k`, and `k*k+1` in the nonnegative int32 domain for
`k=0..46340`, the int32 upper endpoint, and selected wrapped negatives. Every
nonnegative output satisfies the exact floor inequalities; negatives produce
indefinite high DWORD and zero low DWORD. The retained full row set's compact
JSON SHA-256 is
`26592f0e24ea2d8361fdeca39fdbbfe59ec2c55a7659dc4639b819346d93b52f`.
The managed tests embed **290** SHA-bound native/Unicorn-agreed sqrt rows and
**13** native original-ftol binary64 probes, plus the hash of every sine cell.

**Proven limitation, not a theoretical caveat:** native PC24 (`007f`) changes
`SqrtTruncated(2147395599)`'s original-instruction result to **46340** rather
than PC53/PC64's **46339**, and changes the sine table hash to
`81cea3a404efe5c7644ab8a89574c21b65e44c66016619f852be6d27d9e8c43d`.
See `pc24-limitation.json`. The pure managed services intentionally do not claim
PC24 fidelity or support an arbitrary externally mutated x87 control word.

## FPATAN: scale proven, portable backend unresolved

Original bytes establish these exact binary64 values:

- `0093f270`: `00000000006084c0` = **-652.0**.
- `0093f280`: `0000000000608440` = **+652.0**.

Movement `006b2872` executes FPATAN then FMUL `[0093f280]` before ftol;
`006b3955` executes FPATAN then FMUL `[0093f270]` before ftol. These are the
literal scale values, not an assumed `4096/(2*pi)` conversion. The existing
movement interface already preserves the operand order and scale address.

A host `Math.Atan2` followed by binary64 multiplication is **not** established
as equivalent to original FPATAN plus x87 multiplication/conversion, especially
at truncation boundaries. The backend inspection above identifies an exact
limitation of the available emulator rather than proving a portable replacement.
A complete integer-input backend or an admitted native-x87 angle adapter still
needs separate proof. Do not connect a guessed implementation through these
new services. This investigation deliberately did not widen into unrelated
movement or engine discovery.

## Reproduction and verification

From the repository root:

```sh
/home/bazzite/tools/opentpi-oracle-venv/bin/python \
  tools/flyingride_numeric_x86_oracle.py --native-x87 --check

dotnet test source/OpenTP.Simulation.Tests/OpenTP.Simulation.Tests.csproj \
  --no-restore --filter FullyQualifiedName~FlyingRideNumericCoreTests
```

The pinned oracle requires `unicorn==2.1.4` and `pefile==2024.8.26`. Its root is
repository-relative, and check mode reads the exact checked-in Base64 table and
embedded test goldens; no external retained dossier is required to replay it.
`--output NEW_PATH` additionally retains the full captured rows, table and
machine/control-word metadata, refusing overwrite. Native check compares both
PC modes, the complete native/Unicorn table, the native/Unicorn sqrt sample,
the floor/invalid contract for all native rows, and the checked-in goldens.
This is numeric-helper parity, not complete movement or Windows-runtime parity.

Tests were written and observed RED separately for the missing sqrt, table and
ftol APIs before adding each production implementation. Logs are retained in
`red-sqrt.log`, `red-sine.log`, and `red-ftol.log`. A concurrent worker's temporary
`FlyingRideTourScriptCoreTests.cs` compilation errors required an external
focused-build exclusion during one intermediate phase; **the final normal
unmodified full test project ran with 430 passing tests**, including all three
new numeric tests, without any exclusion. No unrelated source/test file was
changed by this worker.

`original-numeric-full.json` was generated, reopened, and its counts and row
hash verified. Normal and Python `-O` check mode both rejected a deliberately
altered table in an external fake checkout with `embedded sine table mismatch`
(`negative-check-results.json`), so validation does not rely on removable
Python assertions. Final replay also succeeded under `-O`.

The documentation validator still fails on pre-existing frontmatter problems in
`subsystem-camera.md`, `subsystem-rse.md`, and
`docs/reverse-engineering/tpw-hoardings-and-land-buying.md`; it reports no issue
for this new page. Those unrelated pages were left untouched.
