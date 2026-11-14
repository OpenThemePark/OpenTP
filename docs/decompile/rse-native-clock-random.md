---
title: Opt-in native RSE clock and random primitives
summary: Original-instruction-qualified RAND, SETTIMER, GETTIMER and GETTIME core with explicit shared services and per-VM native result/deadline cells.
kind: reference
status: active
audience: both
last_verified: 2026-11-14
source_paths:
  - source/OpenTP.Files/Formats/VM/RseNativeClockRandomCore.cs
  - source/OpenTP.Files.Tests/RseNativeClockRandomCoreTests.cs
  - tools/rse_clock_random_x86_oracle.py
  - OGData/Game.exe
related:
  - subsystem-rse.md
  - flyingride-rea-domain.md
---

# Scope and evidence

This is a standalone, explicit-service primitive core in `OpenTP.Files`. It does
**not** change `RseMachine`, any legacy host, decoding, Godot, or scheduling.
`OpenTP.Files` gains no Simulation dependency. Tests use the existing test-project
reference to the actual `FlyingRideMapRandomState`, not a replacement generator.

Canonical PE SHA-256:
`6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7`.

Retained investigation: sibling `OpenTPI-rea-scheduler-next/REPORT.md`, sections
4 and 6; original `native-opcode-probes.json`, `rand-handler.asm`, `timers.asm`,
`result-store.asm`, `new-0x6ad380.txt`, and `new-0x6adb90.txt`.
REA dispatcher parent:
`ev_01ebb2dfa6cfcac33462047cd7a8deb3205d46d0131f05a83fd138803c405cf4`,
from `OpenTPI-rea-identity-20261107/rea2/evidence.json`; its complete retained
projection is `retained-006a73a0.json`. Scalar/operand helper records are in
`followup/evidence.json`.
Shared-clock parent:
`ev_527d3b0609a4b791e2e0d66d155addd155eb6dea68aefa5ba90d5c9972eba3cd`
(`clock-fp/evidence.json`). Ghidra's incomplete indirect dispatcher body alone
is not proof of handler semantics: the narrow original PE instructions and
full-dispatcher instruction probes supply that evidence.

Port evidence and RED/GREEN logs are retained separately at
`/home/bazzite/Documents/repos/OpenTPI-rea-clock-random-port/`.

# Exact public API (namespace `OpenTP`)

```csharp
public sealed class RseNativeClockRandomContext
{
    public RseNativeClockRandomContext(Action<int>? publishResult = null);
    public int Deadline { get; set; } // context+c4; starts at zero
    public int Result { get; set; }   // context+48; starts at zero
}

public sealed class RseNativeClockRandomCore
{
    public RseNativeClockRandomCore(Func<int> absoluteNow, Func<int> nextRandom);
    public void Rand(RseNativeClockRandomContext context, uint rawDestination,
        uint rawBound, Action<int, int> writeVariable);
    public void SetTimer(RseNativeClockRandomContext context, uint rawDuration,
        Func<int, int> readVariable);
    public void GetTimer(RseNativeClockRandomContext context, uint rawDestination,
        Action<int, int> writeVariable);
    public void GetTime(RseNativeClockRandomContext context, uint rawDestination,
        Action<int, int> writeVariable);
}
```

Both constructor services are mandatory and null-rejected. There is no local
clock accumulator, random fallback, implicit seed, timer dictionary or scheduler.
`absoluteNow` must represent the shared absolute clock at `00a03bc0`, not
VM elapsed milliseconds, frame delta, or tick count. `nextRandom` returns the
original signed 32-bit return bits of the same shared ParkMap stream used by
TOUR and other consumers. The embedding host owns seed/save restoration and
serialization of **all** consumers; passing the same seeded cell to only two
VMs does not establish complete gameplay draw interleaving.

Variable callbacks receive the **low-24-bit variable index**, not an operand
position. The core handles the exact high-byte `0x40` tag test and signed16
immediates itself. The caller snapshots raw operand words in original fetch
order before calling; only `SetTimer` reads a scalar variable, and that read
is deferred until execution. Do not predecode a tagged RAND bound.

Allocate one context per VM, not per owner/map. A core may be shared because
it holds only explicit service callbacks. The optional synchronous result
publisher runs after the context result cell is stored and before a destination
write; it can update existing VM branch flags. When wiring the VM later, keep
`context.Result` synchronized with **all** other writers of the same native
register (COPY/TEST/CMP/TOUR etc.), not only these primitives. The publisher is
an outward notification, not an automatic read-through of an existing VM field.
It should update VM flags, not recursively mutate this context's result.

# Native operation and failure order

| Opcode | Original instructions | Ordered behavior |
| --- | --- | --- |
| RAND 28 | `006a8c47..006a8c9c`, tail `006a75f6` | Fetch raw destination, raw bound; draw through `0040a92f -> 006493e0`; logical unsigned SHR1; signed remainder by `sign_extend_16(rawBound)+1`; publish result; write only tagged destination. |
| SETTIMER 95 | `006ab2c8..006ab2e6`, scalar `006ad380` | **One** raw duration; decode variable or signed16 immediate once; call absolute clock; replace deadline with wrapping `now+duration`; leave result and variables unchanged. |
| GETTIMER 96 | `006ab2f7..006ab338` | **One** raw destination; call clock; **then** read deadline; wrap subtraction, clamp signed negative to zero; publish result and optionally write destination; do not update deadline. |
| GETTIME 7 | `006a75d5..006a7612` | **One** raw destination; same absolute clock; publish unmodified 32-bit result and optionally write destination. |

RAND's shifted dividend is nonnegative, so its original absolute-value sequences
are redundant even with a negative signed16 divisor. A conventional bound N
means **0..N inclusive**. Bound zero still consumes one draw. `0x40000001`
means divisor 2 even if variable 1 is 456. Low-word `0xffff` means divisor zero:
managed `DivideByZeroException` corresponds to native **#DE at `006a8c93`**.
The draw has already happened, but neither result nor destination has been
written. Do not catch this and invent a safe result. An arbitrary provider's
`INT_MIN` return becomes `0x40000000` after logical SHR1; it is not `Abs(INT_MIN)`.

The callback boundary ordering is intentional. Native mutation probes establish:

- SETTIMER caches variable duration 456 **before** a clock callback changes it
  to 999 (and deadline to 888): final deadline is **1456**, not 1999 or 888.
- GETTIMER calls clock before reloading deadline. A clock callback changing
  deadline 1500 to 1700 at now 1000 yields **700**, not 500. Changing the raw
  destination word during that callback does not retarget the already fetched
  destination.
- RAND snapshots both words before RNG. Mutating bound to `0xffff` and
  destination to an untagged word inside RNG does not create a divide fault
  or suppress the original tagged store.
- GETTIME likewise retains its pre-clock destination and publishes negative
  absolute-clock return bits unchanged.

Managed boundary-failure tests additionally verify: a scalar-read exception
prevents the clock/store; a clock exception prevents core publication/store;
a destination exception occurs **after** the RNG draw and result publication.
These are managed callback policies, not claims that native engine calls throw
managed exceptions. No implicit rollback of external callback mutations occurs.

# Verification and reproduction

The C# test embeds literal JSON observations from **all 62 existing original
full-dispatcher probes**: 40 RAND, 2 destination cases, 8 SETTIMER, 12 GETTIMER.
Five RAND rows are expected divide faults; all other 57 native rows return.
For every row it compares variables, result, deadline, actual shared RNG state,
and ordered service/result/destination events. Native PC is retained in the
fixture for provenance; this standalone core does not own PC/fetch or bytecode
validation. Those remain a future dispatch-integration acceptance test.

The oracle re-executed all 62 rows against the SHA-bound original PE and compared
complete retained row objects, including PC, calls and fault EIP, under both
normal Python and `python -O`. Validation uses explicit exceptions, never
optimization-removable `assert`. Both modes also generated six extra original
handler probes: three mutation cases, two GETTIME cases (one mutation), and one
explicit forced-RNG-return logical-shift boundary case. Clock returns/mutations
and the forced RNG return are declared synthetic boundaries; the original
62 RAND cases execute the original generator instructions.

An additional two-draw native chain establishes seed 1 → result 5/state
3412190274 → result 3/state 3050233438. The managed two-context test uses one
actual shared RNG instance and clock, verifies these observations, independent
deadlines, expiry, overwrite and shared GETTIME. This does not activate scripts
or prove the complete original clock's pause/freeze/scaling implementation.

```sh
# Dependencies belong in an external venv, not the repository or system Python.
uv venv /home/bazzite/Documents/repos/OpenTPI-rea-clock-random-port/venv --python python3
uv pip install --python /home/bazzite/Documents/repos/OpenTPI-rea-clock-random-port/venv/bin/python unicorn==2.1.4 pefile==2024.8.26

/home/bazzite/Documents/repos/OpenTPI-rea-clock-random-port/venv/bin/python tools/rse_clock_random_x86_oracle.py \
  --exe OGData/Game.exe \
  --corpus /home/bazzite/Documents/repos/OpenTPI-rea-scheduler-next/native-opcode-probes.json \
  --out /home/bazzite/Documents/repos/OpenTPI-rea-clock-random-port/native-replay.json
# Repeat with python -O and a distinct --out for optimization-independent replay.

dotnet test source/OpenTP.Files.Tests/OpenTP.Files.Tests.csproj \
  --filter FullyQualifiedName~RseNativeClockRandomCoreTests
dotnet test source/OpenTP.Files.Tests/OpenTP.Files.Tests.csproj
```

Observed: **76 focused tests pass; 134 complete Files tests pass**. Executed RED
before any production source: the missing core failed a runtime assertion, not
a compile failure. Each subsequent timer/GETTIME method was introduced only
after its missing-method assertion failed; logs preserve each RED/GREEN cycle.
The final tests use direct typed calls rather than the temporary RED reflection
checks. No original data, existing repository source, host or scheduler was edited.
