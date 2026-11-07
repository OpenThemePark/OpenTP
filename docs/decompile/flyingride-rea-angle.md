---
title: FlyingRide native x87 angle boundary
summary: Opt-in Linux AMD64 FPATAN provider, SHA-bound original-instruction differential capture, precision admission, and FPU-state restoration.
kind: reference
status: active
audience: both
last_verified: 2026-11-07
source_paths:
  - OGData/Game.exe
  - source/OpenTP.Simulation/FlyingRides/FlyingRideAngleCore.cs
  - source/OpenTP.Simulation.Tests/FlyingRideAngleCoreTests.cs
  - tools/flyingride_angle_x86_oracle.py
  - tools/native/flyingride_angle.c
related:
  - flyingride-rea-numeric.md
  - flyingride-rea-movement.md
  - subsystem-flyingride.md
---

# Native x87 FPATAN boundary

## Outcome and scope

`FlyingRideAngleCore` is an executable, opt-in numerical provider, not a
fixture-driven response or a `Math.Atan2` approximation. It can supply the existing
`IFlyingRideMovementEnvironment.AtanScaledTruncated` boundary. This new-file-only
batch does **not** edit that environment, replace its current fixtures, connect
Godot, or demonstrate whole-game parity. Earlier numerical-service documentation
which leaves FPATAN unresolved predates this provider; its managed-only services
and their limits are unchanged.

The provider executes signed-DWORD `FILD z; FILD x; FPATAN; FMUL m64`, then
truncating signed-QWORD `FISTP`, returning the low signed DWORD exactly as
`0086fab0` returns EAX. No angle is stored as binary64 between FPATAN and conversion.
The double constants are the **actual** `-652` / `+652`, not an assumed exact
radians-to-4096-turn conversion.

### API

```csharp
using var angle = FlyingRideAngleCore.Load(absoluteNativeLibraryPath);
int result = angle.AtanScaledTruncated(z, x, scaleAddress, controlWord: 0x037f);
```

- `IsSupportedPlatform` reports Linux x86_64 process capability only.
- `Load` requires an absolute library path and validates native ABI version 1.
  Missing libraries/exports and unsupported platforms fail explicitly.
- `scaleAddress` must be `0093f270` (-652) or `0093f280` (+652).
- Admitted CWs are canonical masked-exception PC53 or PC64, with any RC:
  `027f/067f/0a7f/0e7f` and `037f/077f/0b7f/0f7f`.
  PC24, reserved precision, unmasked exceptions and noncanonical words are rejected.
- The default `037f` is an **explicit caller-selected PC64/nearest assumption**,
  not proof of the original game's runtime control word. Pass `027f` where PC53
  is the admitted runtime state; these can produce different integers.
- Arguments are already signed wrapped int32 operands. The caller retains the
  movement subtraction/overflow and ordering logic. FILD supplies positive zero
  for integer zero, including the zero/zero case.
- Calls and disposal are serialized per provider. Dispose the provider after its
  last use; using a disposed provider fails. Production code never builds a library
  implicitly and contains no fallback for other architectures/operating systems.

## Original evidence

PE SHA-256:
`6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7`.

Retained REA dossiers, reused rather than rerunning whole-binary analysis:

| Source | Evidence |
| --- | --- |
| `006b25f0` movement and both FPATAN sites | `ev_b9859fc63d94c73c3f8a4535abd5f1fef67346967ddb749c5411a9a227402395` |
| `0086fab0` complete ftol dossier | `ev_eac22815ca931cb4d71f2a5fd4ffb0050d7d194d61b5945bf04d1dcd3871abd4` |
| Original scale bytes | `ev_2179c15d8933996065b8b4bccece33fe01355a89bc3382407970f7ec29f0937a` |

At `006b2864/006b286e` the movement code FILDs the signed z/x differences;
`006b2872` is FPATAN, `006b2874` multiplies `0093f280`, and `006b287a`
calls ftol. The other site is `006b3947/006b3951`, FPATAN at `006b3955`,
FMUL of `0093f270` at `006b3957`, and ftol at `006b395d`.

The helper at `0086fab6..0086fad6` saves CW, ORs AH with `0c`, loads that
truncation CW, FISTPs a signed QWORD, restores CW, and returns EDX:EAX. Both
full scales and the helper bytes are read from the SHA-bound PE by the oracle.
A retained source projection lives in the evidence directory below.

## Native execution and state isolation

The library uses a single GNU-style inline-assembly block. `FXSAVE64` saves an
aligned 512-byte state; `FNINIT` provides an empty stack; the admitted CW is
loaded before FILD/FPATAN/FMUL; only conversion switches RC to truncate;
`FXRSTOR64` restores the caller state. It does not assume that a managed caller
has an empty stack or the desired control word. SSE registers are caller-saved
under the C ABI; the scale may be moved using SSE, but no SSE arithmetic computes
the angle. MXCSR is restored unchanged.

The native restoration diagnostic starts with **seven occupied x87 registers**,
sticky masked-invalid status, and an ambient PC/RC deliberately different from
the requested operation's CW. It compares bytes 0..159 of before/after FXSAVE64:
control/status/tag, opcode, 64-bit instruction/data pointers, MXCSR/mask and
all eight 80-bit register slots. Caller-saved XMM contents are not asserted.
The diagnostic also restores its own caller. Eight admitted CWs passed.
An explicit runtime check requires `FXSAVE64`/`FXRSTOR64` in the actual production
entry point, avoiding reliance on legacy environment formats for AMD64 pointers.

This preserves caller status instead of publishing the original operation's
new exception flags. The ported environment boundary returns an integer only;
it does not model a caller consuming the game's post-FPATAN status word.

## Independent original-instruction oracle

Unicorn's host-double transcendental implementation is not an authority here.
The oracle runs a native RX thunk on the actual x87 hardware. Its two FILDs and
FPATAN are copied from the bound PE. FMUL's addressing is relocated from the
original absolute address to a pointer holding the original PE double. The full
original ftol arithmetic body is copied unchanged, with only AMD64 frame setup
adapted. The thunk's wrapper also saves/restores caller FPU state. Its emitted
bytes are retained as `thunk_hex` in the capture; this is **not execution of the
complete original Windows function**.

Expected integers always come from that instruction thunk, not the C provider,
software high precision, Python libm, or the managed port. Decimal Taylor series
and continued fractions select rational **input slopes** close to integer
`FPATAN*652` boundaries; they do not compute goldens. Other inputs include a
16,384-point full-circle sweep, nearby-radius boundary vectors, deterministic
random signed DWORDs, zero vectors/axes and an int32-extreme Cartesian grid.

Observed on AMD Ryzen 7 5700X3D, Linux x86_64, GCC 16.2.1:

- **96,767 distinct z/x vectors**, both scales and eight CWs.
- **1,548,272 original-thunk/native-library comparisons**, all equal.
- All **65,528 unadmitted ushort CWs** rejected without changing the output cell;
  unknown scale and null result pointer also rejected.
- **21 focused managed tests** pass, including a replay of every capture row,
  native state restoration, precision-sensitive regressions, invalid inputs,
  concurrent calls, explicit deployment failure and disposal. The complete
  simulation suite passed **462 tests**, with no failures or skips.
- Negative controls are caught: omitted FNINIT fails the seven-entry-stack probe;
  forced PC53 changes a required PC64 boundary; wrong scale sign flips the result.

A separate diagnostic over nearest-rounding capture rows found **9,660** result
differences between PC53 and PC64 and **9,668** between host-double atan2/multiply
and native PC64. Each count includes both signs of the scale, not distinct vectors.
These host-double calculations are negative evidence only, never golden values.
For example, `z=-2147260155, x=-338151268, scale=+652` yields **-1125**
with PC64, but **-1126** with PC53 and this host's double calculation.

## Reproduce and deploy

From the repository root (Python standard library, existing `cc`, `objdump`,
.NET 8, and the original PE are sufficient; no new dependencies were installed):

```sh
EVIDENCE=/home/bazzite/Documents/repos/OpenTPI-rea-angle-worker
python3 tools/flyingride_angle_x86_oracle.py --build --output "$EVIDENCE"
export OPENTPI_FLYINGRIDE_ANGLE_LIBRARY="$EVIDENCE/libopentpi_flyingride_angle.so"
export OPENTPI_FLYINGRIDE_ANGLE_CAPTURE="$EVIDENCE/angle-capture.json"
dotnet test source/OpenTP.Simulation.Tests --filter FullyQualifiedName~FlyingRideAngleCoreTests
dotnet test source/OpenTP.Simulation.Tests
```

The oracle's actual native build is:

```sh
cc -std=c11 -O2 -Wall -Wextra -Werror -fPIC -shared \
  -o "$EVIDENCE/libopentpi_flyingride_angle.so" tools/native/flyingride_angle.c
```

Tests can also run without those two environment variables: on the supported
platform they explicitly build and run the oracle in a fresh scratch directory.
Unsupported-platform native cases return without running hardware checks, while
the capability test asserts the explicit platform rejection. Passing such a suite
on another architecture is not native angle verification.

Retained evidence directory:
`/home/bazzite/Documents/repos/OpenTPI-rea-angle-worker/`.
It contains the actual `.so`, JSON capture, summary/build command, assembly,
retained REA source projection, RED/GREEN/full-suite logs, precision observations
and negative-control sources/libraries/results. The .so is a reproducible local
artifact, not checked-in deployment machinery. Test-only mutants are not the
production library. No shared project/build files were edited.

## Optimization-safe verification correction

The original Python oracle used `assert` for verification, including calls to
native calculation, ABI admission and restoration probes. Under `python -O`
those statements (and their calls) disappeared; a summary from that version in
optimized mode is **not evidence of native comparison**. Every verification now
uses an explicit `require` that raises `RuntimeError`, preserving evaluation in
optimized Python. The native provider and original-instruction arithmetic are
unchanged. Summaries also record `native_source_sha256` and
`oracle_source_sha256` alongside the PE and library hashes.

Fresh evidence is retained separately, without overwriting the earlier worker
artifacts, at `/home/bazzite/Documents/repos/OpenTPI-rea-angle-verification-fix/`:

- `red.log` demonstrates optimized calls skipped and corrupt bytes/SHA checks
  bypassed by the original oracle; `red-source-hashes.log` records the separately
  failing provenance regression.
- `green.log` and `green-optimized.log`: six regression tests pass in each mode.
  The controlled AST fixtures execute the actual guard statements with counted
  boundary calls. Negative controls include corrupt PE/instructions, wrong ABI,
  failed restoration, calculation failure/result mismatch, invalid admissions,
  incorrect scales and missing 64-bit state-save instructions. These small
  fixtures test guard behavior, not hardware parity.
- `normal/` and `optimized/` were each produced by the actual tool with `--build`
  (the latter using `python -O`), executing the SHA-bound original thunk and
  native C library over all **96,767 vectors / 1,548,272 comparisons** per run,
  plus eight restoration probes and 65,528 rejected control words per run.
  Unknown scale and null output rejection also ran in both modes.

Run the focused guard suite with
`python3 -B tools/test_flyingride_angle_x86_oracle.py -v` and repeat with `-O`.
For another hardware capture, pass a fresh output directory to the oracle; do
not reuse any retained evidence directory.

## Remaining boundaries

This is instruction-equivalent execution on the **observed host CPU**. It is not
a proof that every historical Intel/AMD x87 implementation returns the same last
bits near these integer thresholds, nor an exhaustive proof for every int32 pair.
Requalify on other CPUs; the platform capability property is not such a proof.
The original application's effective PC/RC must still be established for a real
runtime adapter. PC53 must not be collapsed into PC64, or vice versa.

No software high-precision fallback is offered: correctly rounded mathematical
atan would not by itself prove identity to hardware FPATAN's implementation.
Terrain/resources/scheduling and existing movement adapters remain separate;
there is no whole-game or Godot activation/parity claim.
