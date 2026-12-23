---
title: Simulation Subsystem
summary: Fixed-step simulation tick hierarchy — peeps, rides, entities, SFX animation. Park bounds, peep struct layout, PeepGroup state machine. Entity animation slot layout. Per-frame visual interpolation pipeline.
kind: reference
status: active
audience: both
last_verified: 2026-12-14
source_paths:
  - OGData/Game.exe
related:
  - index.md
  - subsystem-gamescreen.md
  - subsystem-sound.md
---

# Simulation Subsystem

> **Scope:** Fixed-step simulation tick architecture. Render pipeline is in `subsystem-gamescreen.md`.

---

## Tick Architecture

The simulation runs on the fixed-step block at `GameLoop_Update` `006a501c`–`006a50fb`. The maintained Ghidra project names the owning function `GameLoop_Update` at `006a4fd0`.

The exact scheduling order is:

| Every | Function | Address | Role |
|-------|----------|---------|------|
| tick | `SFX_AnimationTick` | `006598b0` | Advance SFX animation list |
| tick | `Peep_CollisionTick` | `00696770` | Per-peep collision resolution |
| tick | `Ride_SimulationTick` | `006a6cf0` | Ride car advancement + sound emission |
| 2 ticks | `PeepGroup_MovementTick` | `006b25f0` | PeepGroup pathfinding state machine |
| 2 ticks | `ParkScriptVM_SchedulerTick` | `004e3a70` | Timed script scheduler (slot array `DAT_00a48684`) |
| 8 ticks | `Person_SimulationTick` | `00649450` | Person AI/type dispatch, followed by shared systems including calendar transition detection |
| 8 ticks | unknown ride/audio selector | `006b0d50` | Always runs on the 8-tick branch, even after the heavy-work budget is exhausted |

### Catch-up and gating details

- `DAT_00b8b49c` receives the current time before the loop.
- The subtraction and all loop comparisons are signed 32-bit operations. If `current - lastProcessed > 2000`, `lastProcessed` becomes `current - 2000`.
- The loop condition is strict `lastProcessed < current`. Each iteration first adds 31 and increments the simulation tick, so the last step can intentionally pass the current time.
- Time and the simulation tick advance even when gameplay callbacks are gated off.
- Gameplay callbacks run when `(DAT_00a2c9f4 & 8) != 0 || (DAT_00a2ca84 & 1) == 0`; the same condition gates the later render/update block at `006a517e`–`006a5186`.
- Startup `FUN_00497290` clears `DAT_00a2c9f4`; `FUN_004973a0` sets bit 3 at `004976a6` after display dimensions are selected. `FUN_004d0960` clears bit 3 on `WM_ACTIVATEAPP` deactivation and sets it on activation. It is a display/activation gate, not a game-speed setting.
- In the fallback configuration path, `FUN_00497290` initializes `DAT_00a2ca84` to `0x000c0e15` (bit 0 set); successful loading of `dialog.tcf` can replace it from `DAT_00a10298`. `FUN_00497290` opens the file named by the string at `0x009aea58`, then calls thunk `0x00406fe6 -> FUN_0045b640` at `0x004972d9` with `ECX=0x00a101e0`. The mode-0 path of `FUN_0045ae20` reads four bytes to `this+0xb8`, which is `DAT_00a10298`; `DAT_00a102b0` records successful loading. `FUN_004a0510` also uses bit 0 for fullscreen selection. The actual `dialog.tcf` payload value is not established.
- The existing Ghidra program reports 83 exact-address incoming references to `DAT_00a2ca84`, including 29 typed `WRITE` sites. The retained function dossiers map all 29 stores to 11 parents: `FUN_00423120` (`0x423407`, `0x423543`), `FUN_00497290` (`0x4972bc`, `0x49731f`), `FUN_0049fa20` (`0x49fa71`, `0x49fa8d`, `0x49faaa`, `0x49fac7`, `0x49fc9f`, `0x49fcc2`), `FUN_0049ffd0` (`0x4a0079`), `FUN_004a00e0` (`0x4a010a`, `0x4a016f`, `0x4a01b2`), `FUN_004a0510` (`0x4a07c8`), `FUN_004b00b0` (`0x4b00cd`, `0x4b00e9`), `FUN_004b0100` (`0x4b0112`), `FUN_006a5ef0` (`0x6a5f1e`, `0x6a5f45`, `0x6a5f74`, `0x6a5f93`), `FUN_006a5ff0` (`0x6a6011`, `0x6a602b`, `0x6a6046`, `0x6a605e`), and `FUN_006d5fd0` (`0x6d5fee`, `0x6d601c`, `0x6d603a`). The startup stores `0x004972bc` (fallback `0x000c0e15`) and `0x0049731f` (loaded config word) are the only ones that can set/replace bit 0; all other 27 preserve it. For example, `FUN_0049fa20` uses `AND 0xffbfffff` or `OR 0x00400000` at `0x49fcc2`, and `FUN_006d5fd0` changes bits 11–13 only. No post-startup mutation appears in this direct-xref set; computed-pointer aliases and Ghidra analysis omissions remain possible.
- The heavy-work guard uses an **unsigned** comparison of `DAT_00b8c008 < 3` (`JAE` at `006a5080`, `006a50ac`, and `006a50d2`).
- On even ticks, `DAT_00b8b5ac` is updated before the guarded 2-tick callbacks. On ticks divisible by eight, `DAT_00b8b844` is updated before the guarded entity callback.
- The 8-tick branch increments the budget immediately before `Person_SimulationTick`. `006b0d50` remains outside that budget guard.
- `DAT_00b8c008` is reset much later at `006a574e`, after rendering/coaster work and optional screenshot capture.

### Native process-clock source and callback cadence

`GameLoop_Update` obtains its timestamp through the timer abstraction: `0x0040519b -> FUN_0041b760 -> thunk 0x00402cc5 -> FUN_0041bde0`, then the timer methods `FUN_0041b9d0` / `FUN_0041bc60` / `FUN_0041c150` reach `0x007ccb50 -> FUN_007ccac0`. `FUN_007ccb50` loads `ECX=0x00c59a30` and tail-jumps to the getter. In `FUN_007ccac0`, a nonzero mode flag at `+0` plus a successful `QueryPerformanceCounter` selects QPC; the 64-bit count delta is divided by the positive divisor at `+4` (`IDIV` at `0x007ccb10`) and added to the `timeGetTime` base at `+8` (`0x007ccb12`). If either condition fails, it calls `timeGetTime` at `0x007ccb21`. Both routes therefore supply a 32-bit millisecond-valued clock to the 31-ms scheduler.

The unlabelled initializer code at `0x007cca30` is confirmed by bounded x86 disassembly, with REA instruction/xref checks at its global stores. It clears the mode flag (`0x007cca3c`), records `timeGetTime()` at `+8` (`0x007cca42`–`0x007cca48`), queries `QueryPerformanceFrequency` through import pointer `0x00c68e78` (`0x007cca50`), then records the initial `QueryPerformanceCounter` through `0x00c68e74` at `+0x10` (`0x007cca5e`). It stores the normalized per-millisecond divisor at `+4` (`0x007cca9a`) and enables QPC mode only after range checks (`0x007ccaa6`). The image's initial bytes for `DAT_00c59a30` are zero; `0x0097b26c` contains a pointer to initializer thunk `0x007ccb30`, but the CRT startup path that invokes it has not been traced, so QPC-mode activation in an ordinary run is not established. The getter's fallback remains explicit. The returned clock is 32-bit; wrap-edge behavior in the scheduler has not been tested.

The outer Win32 loop `FUN_004b5970` drains pending messages and, on each eligible empty-queue pass, calls thunk `0x004092dc -> FUN_006a1e10` at `0x004b5c03`. `FUN_006a1e10` measures the timer interval and invokes `(*DAT_00b8ac34)()` at `0x006a1e95` only when `DAT_00b8c028 == 0`. The park-screen route stores thunk `0x00401514` (a jump to `Screen_ParkRelease` at `0x006a43a0`) in `DAT_00b8bc58` at `0x006a101b`; screen-transition functions copy that pointer into `DAT_00b8ac34`, and `Screen_ParkRelease` calls `GameLoop_Update` through thunk `0x004058bc` at `0x006a46be`. This establishes a callback per eligible main-loop pass on that route, not a strict one-callback-per-rendered-frame contract. The direct xref set also contains an exit-path callback site in `FUN_006a1ee0` and a site in `FUN_006a2ea0`; the latter had no direct incoming xrefs in the queried Ghidra set.

This control flow is ported without runtime hookups in `source/OpenTP.Simulation/Timing/GameLoopFixedStepCore.cs` and covered by focused order, gate, catch-up, signedness, and budget tests. A targeted run on 2026-12-13 passed 9/9 `GameLoopFixedStepCoreTests`; no reference to this core exists under `scripts/Runtime`, whose `LevelLoader._Process` still advances the placeholder clock from render delta.

### Initialization and save semantics

`Game_InitGameMode` initializes the three time bases with **three distinct clock reads** at `006a37cf`–`006a37f2`, then clears the simulation tick and `DAT_00b8b4a0` at `006a37fe`–`006a3804`. `Screen_ParkRelease` repeats the same sequence at `006a43f3`–`006a442d` when its state-change flag is set.

`006a2160` writes nine consecutive 32-bit timing records:

1. absolute last-processed time;
2. absolute 2-tick time;
3. absolute 8-tick time;
4. simulation tick count;
5. `DAT_00b8b4a0`;
6. an uninitialized stack DWORD, retained as an explicit reserved value in the port;
7. last-processed time minus current time;
8. 2-tick time minus current time;
9. 8-tick time minus current time.

`006a2390` reads the same order. After all nine reads succeed, `006a2524`–`006a254a` rebases the three timestamps on the current process clock using records 7–9; the absolute copies read first are therefore replaced. The port models this completed-read transformation but does not yet claim parity for partial stream-I/O failures.

Counter globals that gate each tier are in the fixed-step loop body.

---

## SFX Animation — `SFX_AnimationTick` (`006598b0`)

Walks the SFX animation list and advances frame indices.

| Global | Role |
|--------|------|
| `DAT_00af3954` | Signed 16-bit head index, not a base pointer; negative skips traversal. |
| `DAT_00ae9b34` | Entry base, stride `0x140`; signed next index at entry `+0xd0`, captured before processing. |
| `DAT_00af3978` | Nonzero gate; exact type/meaning not established here. |

Static REA `tools/rea/fixed-step-frontier-20261215-r1-evidence/evidence.json`, parent `006598b0`: `006598b0..cb` increments `00ae9b0c` only with the gate open and skips processing for signed result ≤ 1. `006598d2..f9` sign-extends the head, forms `5*index << 6`, loads the next word at `00ae9c04 + offset` and forms `ESI = 00ae9b34 + offset`. `00659bd0..d4` follows the saved nonnegative index. A negative head still reaches `0065aa30` and `0065b140` after admission, unlike the early gate exit. No execution or visible effect inferred.

Static REA `tools/rea/particle-tick-20261215-r1-evidence/evidence.json`, parent `0065aa30`: the first tail call walks a **separate** list. At `0065aa3f..4c` a negative signed word at `00af3956` returns without entering the loop. `0065aa60..78` computes `index * 0x68` and saves the signed word at `00af3194 + offset` on the stack before mutation. When the word at `00af317e + offset` is zero, `0065aa7e..85` decrements the DWORD at `00af3180 + offset`. At `0065ad5b..65` the saved index, not a reread of the link, controls continuation. These addresses do not establish a time unit, a PLB field or a rendered effect. See `docs/formats/particle-assets.md` for the particle context.

**Particle expiry, controlled original x86.** REA parents `0065b140` (particle-tick) and `0065b610` (particle-lifecycle) in `tools/rea/*-20261215-r1-evidence/evidence.json`. The second tail call reuses the `00af3954` list; it skips owners with word `+2 != 0`. Signed owner `+6` selects a 52-byte record under `[00ae9b30]`. `0065b18f..198` saves its next word `+30` before `0065b1b8..1bc` decrements DWORD `+20` and branches on sign clear. Expiry is the sign bit of the wrapped result, not a signed comparison on the original value. Record `+26` selects the owner used for counter `+8` and optional spawn (`+98` nonnegative); the global count is `00ae9b08`. `0065b610` unlinks and repurposes `+30` for the previous free head `00af395c`, clearing word `+24` and setting `+32` to -1. The caller follows the saved word at `0065b466..46d`.

`tools/particle_expiry_x86.py` with the oracle venv, normal and `-O`, matches `tools/rea/particle-expiry-x86-20261215-r1.json`. Seven synthetic inputs, original instructions, no replacement calls. Slots 5→2→8 all expire in order despite free head 11. Initial 1 and INT_MIN reach `0065b20a` (stop before survivor processing); 0 and -1 expire. Complete data/pool images checked within the fixture. The disabled owner skips processing. Negative spawn selector only; no proof of spawn, normal-level scheduling, rendering or a C# port.

**Full survivor fixture.** `tools/particle_expiry_x86.py --survivors` → `tools/rea/particle-survivors-x86-20261215-r1.json`. Ten full returns from `0065b140`, five lifetime triples crossed with record states 1 and 2. For `[1,0,3]`, live slots 5 and 8 link to each other in both directions after removal of slot 2; 2 points to former free head 11. `0065b388..398` subtracts owner DWORD `+80` from record `+10` (11 to 8 here). State 2 changes to 1 without adding velocity to position this pass; state 1 adds all three updated components (`0065b39b..3be`). Thus the surviving record at slot 8 moves from `(108,200,-300)` to `(101,208,-283)` only in the state-1 fixture. No RNG, secondary spawn, division or bounds accumulation in this selection. Full data/pool byte comparison and ordered unlink calls, not a game session.

**Signed bounds fixture.** `tools/particle_expiry_x86.py --bounds` → `tools/rea/particle-bounds-x86-20261215-r1.json`. In `0065b3c4..460`, a nonzero owner byte `+5` bypasses all six accumulators. Otherwise `MOVSX` from record word `+28`, `CDQ`, negative bias correction (`AND 3ff`, `ADD`) and `SAR 10` give truncation toward zero, not floor. For each post-step coordinate, take the signed minimum with wrapped `coordinate - quotient` at owner `+128/+12c/+130`, and signed maximum with wrapped `coordinate + quotient` at `+134/+138/+13c`. No absolute value or reordering: −1023 gives zero, −1025 gives −1. With empty extrema, state 1, slots 5 and 8 surviving, −1025 gives Y lower 209, upper 207. The 23 passes include INT32 boundary coordinates, mixed prior extrema, the bypass and all-expired controls. Synthetic states, not proof that negative scales occur in shipped effects.

**Survivor interpolation prefix.** `tools/particle_interpolation_x86.py` → `tools/rea/particle-interpolation-x86-20261215-r1.json`. Original `0065b140` to `0065b2c1` exclusive, one synthetic survivor. Let t be the decremented record DWORD `+20`, d the signed record DWORD `+1c`. With owner `+58=0`, positive signed owner DWORD `+78` selects table index `IDIV(15*t,d)` at `0065b24e`, otherwise index zero. Only indices 0..15 admitted. Mode 2 bypasses this store. Nonzero signed owner word n at `+96` independently enters `0065b27a` for nonnegative t: compute low word of `n-1-IDIV((n-1)*t,d)`, reset to zero if its unsigned value is at least n. For positive `+78`, `0065b2b2` computes `IDIV((s16(owner+74)-s16(owner+a6))*t,d)`; add the second endpoint and store the low word at record `+28`. Otherwise copy the first endpoint. Products wrap to 32 bits before signed division. Nine prefix completions, three zero-divisor and two quotient-overflow #DE stops; pre-fault writes checked across both fixture regions. No RNG path or completion of the rest of the tick claimed.

**Particle RNG, controlled full passes.** `tools/particle_expiry_x86.py --rng` → `tools/rea/particle-rng-x86-20261215-r1.json`. The two helpers in the particle-lifecycle bundle share DWORD `00ae9b18`. Both return zero without advancing for zero divisor; otherwise store `(214013 * state + 0x269ec3) mod 2^32`. `0065b5c0` masks the upper word with `0x7fff` before signed remainder; `0065b570` sign-extends the upper word instead. In `0065b140`, an odd owner DWORD `+58` draws with divisor 16 for record `+18`; mode 0 uses the deterministic path, mode 2 preserves the prior field. Unequal signed endpoints `+be/+c6` trigger a masked draw with divisor `end-start` for `+2e`. Nonzero owner byte `+6f` then issues three signed calls in `+84/+88/+8c` order, even for zero arguments. The receipt checks 39 synthetic passes, 318 ordered entries and 243 advances, including a zero-only triple retaining seed 42. A middle expiry does not consume these draws when secondary spawn is suppressed. No inference about engine seeding, unrelated RNG consumers or normal gameplay.

**Connected allocation through reuse.** The two spawn paths call `0065bbe0` and `00659e20` at `0065be35/0065c016` and `0065b817/0065b98b`, respectively (static only). `00659e2a` calls `0065a800`: pop free head `00af395c`, insert at owner word `+6`, and link the old live head back to the new slot. `00659e61..74` increments global and owner counts, sets state 2 and stores owner index. `00659ebc..cf` stores remaining and initial duration but substitutes 1 for a zero divisor, not for the remaining lifetime. REA: particle-allocation and particle-tick parent bundles.

`tools/particle_lifecycle_x86.py` → `tools/rea/particle-lifecycle-x86-20261215-r1.json`. Four continuous x86 fixtures with owner index 3, owner DWORD `+78` from 0 to 3, free slots 5→2→8. Only the initial owner and free pool are supplied. Three original `00659e20` calls build 8→2→5. A fourth returns −1 with both mapped data regions byte-identical. Original `0065b140` passes keep records alive through remaining zero; the next pass unlinks 8, 2, 5 in order via `0065b610`. The free chain becomes 5→2→8 and the next allocation reuses 5. Checks cover counts, heads, live links in both directions, free forward links, flags and durations. No assertion of reciprocal free links. No execution of the two outer spawn paths, asset loader, secondary spawn, frame scheduling or rendering.

**Outer paths now executed, synthetic definition only.** `tools/particle_lifecycle_x86.py --outer` → `tools/rea/particle-outer-x86-20261215-r1.json`. Both `0065bd10` and `0065b6e0` admit index 7, pop owner 3 from `00af3958`, copy a 320-byte definition from `00ae0fa8 + 7*320` and preserve owner links `+d0/+d2` rather than definition sentinels 23/24. Return `12340003` combines initial serial `1234` and slot 3. Position `(33,-17,81)` becomes `(2,-2,5)` by arithmetic shift. The five-argument path overrides `+20/+d4` with 19; the seven-argument path uses `+b0=513` to scale `(7,-7,1024)` to `(3,-3,513)` at `+38/+3c/+40`, truncating toward zero. `0065bbe0` is a scaling helper, not the admission gate: with `+c0=0`, count `+60` of 6 at scale 512 or 3 at 1024 produces three original allocations. Both cases continue through direct pool exhaustion, two survivor passes, expiry and direct reuse. The owner itself is not retired here.

For both entries, disabled `00af3978`, index −1 or 105, or empty owner head return `ffffffff`. The distinct `00ae9b10` plus definition byte `+c1` gate returns zero. All ten rejection cases leave mapped non-stack data unchanged. No shipped PLB loading, nested effects, rendering or live game integration established.

**Owner retirement and serial reuse.** `tools/particle_lifecycle_x86.py --retire` → `tools/rea/particle-retirement-x86-20261215-r1.json`. Twelve continuous synthetic scenarios cross both spawn entries, lifetimes 0/2 and initial serials 0/0x1234/0xffff. Starting from counter zero, the first `006598b0` only warms up. The owner timer becomes negative before its particles are gone. `00659a24..30` checks the unsigned count *before* the later `0065b140` pass. Draining returns slots to `00af395c` but leaves the owner active until the next eligible tick. Then `00659d50` clears the owner state and serial and moves slot 3 from `00af3954` to `00af3958`. The same outer entry reuses the owner and all three particles, with the next 16-bit serial.

`0065c320` checks nonzero handle, enabled global, low word below 120 and high word equal to the slot serial (`0065c320..350`). It does **not** check active membership. With the owner already free, handle `00000003` still passes while `00000000` and `00000078` fail. Thus a prior serial-zero handle can pass after retirement, and a serial wrapping from `ffff` to zero can match before respawn. This is a controlled comparison, not evidence of ordinary game seeding or a stale handle consumed by a live caller. No PLB loading, nested effects, Godot or rendering involved.

**Independent handle boundaries.** `tools/particle_handle_x86.py` → `tools/rea/particle-handle-x86-20261215-r1.json`. 735 distinct original-instruction queries exercise all 120 slots with zero-initialized inactive records except the serial words. Zero handle bypasses the enable read; disabled or out-of-range nonzero handles read only `00af3978`. Admitted queries additionally read just the 16-bit serial at `00ae9b34 + 320*slot + 10`. Both 1 and `80000000` enable matching. All 120 slots accept their matching nonzero handle, including serial zero at slot 3. No data-region writes. This is a separate synthetic corpus, not extra retirement events.

**Initial series and pools, controlled setup.** `tools/particle_init_x86.py` → `tools/rea/particle-init-x86-20261215-r1.json`. REA `particle-init-20261215-r1-evidence` distinguishes `00658bf0` setup → `0040265d` → `00658d40` reset from `00658810` stream handling. Unicorn executes setup with explicit external responses at `00658070` (table pointer only) and `007cbb70` (two mapped heap blocks); no x87 table generation or allocator fidelity claimed. Capacity requests 1, 137 and 32768 yield 100, 137 and 32767 slots. Full byte comparisons verify 120 owners (stride 320), 20 secondary entries (104) and the configured particle pool (52), including forward/backward links and signed end sentinels. Both active heads start at −1, all three free heads at 0. `00658d60` sets ESI to 1; `00658d8a` stores SI to `00ae9b20`. Both serial words and particle RNG read back as 1.

With only a synthetic definition supplied after setup, first `0065bd10` returns `00010000`. Re-entering setup while enabled preserves mapped data and particle pool. Four original ticks warm up, update, drain and retire. Respawn returns `00020000`; the first handle now fails `0065c320`. Thus zero is **not** the initial serial on this path. This does not establish save restoration, other callers, normal game seeding or shipped definition loading.

---

## Peep System — `Peep_CollisionTick` (`00696770`)

Resolves peep-to-peep and peep-to-world collisions for all active peeps.

### Peep Array

| Global | Role |
|--------|------|
| `DAT_00b8a288` | Peep array base |
| `DAT_00b8a28c` | Active peep count |

**Struct layout** (stride `0xAC` = 43 DWORDs):

| Offset | Type | Role |
|--------|------|------|
| `+0x00` | DWORD | Magic guard: `0x4A454747` (`"JEGG"`) |
| … | … | Position, velocity, state (not yet fully mapped) |

---

## PeepGroup System — `PeepGroup_MovementTick` (`006b25f0`)

Runs every 2 simulation ticks. Manages groups of peeps walking paths around the park.

### Layout

- 100 groups total at `DAT_00b8ec24`
- Up to 20 peeps per group
- Stride: 0x39 DWORDs per group entry

### 9-State Pathfinding Machine

| State | Role (inferred) |
|-------|----------------|
| 0 | Idle / uninitialized |
| 1 | Walking to target |
| 2 | Queuing for ride |
| 3 | On ride |
| 4 | Exiting ride |
| 5 | Wandering |
| 6 | Buying food/souvenir |
| 7 | Sitting / resting |
| 8 | Leaving park |

State transitions driven by pathfinding result and park state.

### Park Bounds Globals

| Address | Role |
|---------|------|
| `009d94b4` | Park bounds — min X |
| `009d94b8` | Park bounds — min Z (or max X) |
| `009d94bc` | Park bounds — max Z (or min Z) |
| `009d94c0` | Park bounds — max (4th bound) |

4096-entry trig lookup table used for peep movement direction.

---

## Ride System — `Ride_SimulationTick` (`006a6cf0`)

Advances ride cars along spline, emits sound events, updates per-car state.

| Global | Role |
|--------|------|
| `DAT_00b8c5c8` | Ride render list head (linked list) |
| `DAT_00b8c5b8` | Ride system active flag |

Each linked list node represents one ride instance. The tick advances car position along the spline and triggers sound category lookups (→ `Sound_Update` path via `SFX_AnimationTick`).

---

## Person system — `Person_SimulationTick` (`00649450`)

`GameLoop_Update` can call this routine only on its guarded eight-step branch, with
the top-level gameplay gate open and the heavy-work budget below three. At 31 ms per
scheduler step, that gives a nominal 248-ms opportunity, not a guarantee of one
callback per rendered frame.

Every invocation increments the active map's ParkTurn at `+0x1eab40` first
(`0x649457`–`0x649460`). It loads `ECX=0x00a6e158` at `0x649485` and calls thunk
`0x00404b51` → `FUN_005beea0` at `0x64948a`; the callee returns byte `[ECX+0x2e]`. A nonzero value takes an alternate
loop and returns before `FUN_005d65e0`; the byte's meaning and writer set remain
unresolved. It belongs to the object at `0x00a6e158`, not to ParkMap. On the zero
branch, the suffix calls `FUN_005d65e0` and then `FUN_0041d8c0`; the full Person
object and state-machine mapping lives in [Peep Subsystem](subsystem-peep.md).

`FUN_005d65e0` calls `FUN_005bcb10`, then `FUN_00631b40`, then
`GameTime_UpdateCalendar`. Afterward it tests
`(*(uint *)(*DAT_00aa131c + 0x1eab40) % 100)` and, at zero, invokes
`FUN_006a1c70`; if that returns other than `0x11`, it invokes `FUN_00606b30`.
The alias between `*DAT_00aa131c` and `DAT_00ade6b0` in this branch is not yet
proven. `GameTime_UpdateCalendar` compares the converted date with the saved
year/month/day and handles changes in order day `0x0b`, month `0x0c`, year `0x0d`;
its inspected body does not loop over intermediate dates.

### ParkTurn → GameTime calendar

On the observed map-creation path, `FUN_00428440` stores the constructor result in
`DAT_00aa1484` and passes that same pointer in ECX to thunk `0x00406230` →
`FUN_00647680`. The latter stores the pointer in `DAT_00ade6b0` at `0x00647683`.
`GameTime_UpdateCalendar` reads its turn from
`DAT_00ade6b0 + 0x1eab40`, so this path ties the calendar to the same ParkTurn
that `Person_SimulationTick` increments. This establishes the alias for this
initialization path, not every lifecycle/reinitialization writer.

The calendar computes `((ParkTurn × GameTime[+0x1c]) / 4) × 10,000,000` using
64-bit helpers, passes the delta through `FUN_007d8df0` for the funny-time origin,
then uses `FUN_007d91e0` to convert FILETIME to calendar fields. At the constructor's
default scale `15,000`, one ParkTurn represents `3,750` funny seconds (62 min 30 s).
If the eight 31-ms steps arrive steadily, the derived average is 5.71392 real
seconds per game day; this is arithmetic from static constants, not a live timing
measurement, and the message-loop, budget and early-return gates can change it.

For changed date fields, the observed post-broadcast calls are: day →
`0x004f82c0`, `0x00622f80`; month → `0x00563ad0`, `0x0053ec60`,
`0x0054a730` (month + 1), `0x00582780`; year → `0x0042a340`, `0x00621300`,
`0x006231d0`. The saved calendar fields are written after these comparisons.
An alternate `FUN_006a5a90` routine also contains a Person call at `0x006a5c18`,
but its active caller/slot-reader path is unproven and is not included in the
cadence model. The isolated scheduler/calendar cores remain disconnected from
the Godot runtime.

### Person dispatch → shared ParkMap RNG

The full entity `Person_TypeDispatch` loop is only entered on the ordinary
`FUN_005beea0()==0` path when `FUN_006a1c70()!=0x11`, raw global
`DAT_00c65b80!=3`, ParkMap sub-mode `+0x1eab78!=4`, the active list exists,
and the current list entry's `+3` byte is zero. Otherwise the zero-byte path can
use the separate type-3 helper branch and still reach the calendar; meanings of
`DAT_00c65b80` and status `0x11` are not assigned here.

`Person_TypeDispatch` switches on entity byte `+0x02`. Its direct RNG calls go
through thunk `0x0040a92f` → `ParkMap_NextRandom` (`0x006493e0`). A direct-caller
query on the target alone returned no callers; resolving the thunk and querying
`0x0040a92f` returned 64 caller functions. Cross-matching that wrapper set with
the dispatcher's 29 direct callees identifies these immediate handler callsites:

| Entity `+0x02` | Dispatcher call order | Direct RNG callsites in handler bodies |
|---|---|---|
| `0x01` | `0x00619b50` → `0x00619ff0` | `0x00619b50`: `0x00619e85`; `0x00619ff0`: `0x0061a09f`, `0x0061a0bb`, `0x0061a0c4`, `0x0061a193` |
| `0x04` | `0x00628050` → `0x005da280` | `0x005da2a7`, `0x005da30f` |
| `0x05` | `0x005d5000` → `0x005d5710` | `0x005d5737`, `0x005d5869` |
| `0x06` | `0x005d1960` → `0x005d1e20` | `0x005d1ecd`, `0x005d1f23` |
| `0x07` | `0x005d3b40` → `0x005d3c60` | `0x005d3cf5`, `0x005d3d81` |
| `0x08` | `0x00628050` → `0x0061b620` | `0x0061b640`, `0x0061b743` |
| `0x0f` | `WeatherSystem_Tick` | `0x00642397`, `0x006423dd` |
| `0x14` | `0x005d2820` → `0x005d2a60` | `0x005d2a87` |

These are conditional instructions, not fixed draws per Person tick. For type
`0x01`, the first handler can draw once under its tick-phase/state guards; the
second draws three times in state `+0x2c0==1` when `FUN_006501d0()!=0`, or once
in state `+0x2c0==7`. Types `0x04`–`0x08` draw on their `+0x1b4` state-0/state-1
branches; type `0x14` draws in state 1. `WeatherSystem_Tick` draws only when its
lightning countdown expires and can take one or two draws. The handler call trees
also contain deeper direct RNG consumers (including `0x005d1a30`, `0x005d52a0`,
`0x005d4100`, `0x0062bba0`, `0x00609f70` and state helpers called by
`0x00619ff0`); alternate early-return handlers and the whole per-tick draw
interleaving are not closed. The draws mutate ParkMap `+0x1eab3c`, whose
`mRandomSeed` save/load cell is documented above; this proves native state
persistence, not a connected Godot RNG service or complete RNG parity.
The state-entry frontier is now narrowed: `Person_SetState` has 46 callers
through `0x004096e2`, but `Person_StateMachineTick` does not directly pass
state 3. Its state-2 helper `00615a80` conditionally requests state 3
after `0060b460()==0` and `0064fa30()!=0`; state-3 helper `00615b40`
contains another conditional direct RNG draw before requesting state 5.
The setter's preceding `00406a37 → 005d0f90` helper only writes
`person+0x20=3`; it has no nested call. The state-3 setter arm therefore
contains exactly one RNG call. The preceding gate `0060b460` is effectful:
it updates the person through nested calls, clears `+0x1b0`, and returns 0
only after `+0x1a4==0`, `0063e8d0(person+0xec)==0x10000` and a
`+0x2c` write. `0064fa30` only reads DWORD `+0x1eab44` from the
object selected by `[00ade6b0]`, without calls or writes. Raw field meanings
remain unresolved. Nested `0063e8d0` returns `0x10000` for byte
`subobject+0x60==1`, a zero `+0xa0` denominator, or a zero signed
scaled quotient; it is not merely a boolean getter. `0063dd20` mutates
the same subobject, invokes per-entry indirect callbacks, and calls
`0063e8d0` before updating `+0xac/+0xb0`. No direct RNG call appears
in these two bodies, but transitive callback/helper effects remain
unqualified. The next retained pair `0063a690` is two-component subtraction;
`0063f5d0` is a neighbor-pair predicate with ordered direction checks through
`005d7b60` and a possible `00aa0f44` write, not a pure read. The latter
callee is now retained: it compares source/neighbor 0x48-byte records,
returns 1 at outward boundaries (outer predicate rejects), and has mode-dependent
entity traversal and nested service calls. Its decompiler omits ECX receivers,
so repeated getter names must not be collapsed. `0067f6b0` is now proven
to compare receiver DWORD+8 with 4; `005c17b0` returns a 0x28-stride
record indexed by receiver WORD+0. Both are call-free and consume no RNG.
The latter supplies a WORD+0x10 index, not the next service receiver:
the caller constructs that receiver separately for `006855e0`.
`006855e0` returns whether receiver BYTE+0xe has any low-nibble bit set,
without writes, calls or RNG. `004666e0` reads the indexed DWORD at
`00a327a4+4*argument`, calls `004080a8 -> 0049a3d0` with it, `0x1000`,
and `1`, then normalizes EAX to 0/1. The callee scans 0x14-byte records
and returns a zero-based matching index or `0xffffffff`, with no nested
calls or persistent writes/RNG. Thus the wrapper returns 0 only for index 0,
not for failure; later matches and no match both return 1. The mode-2 caller
passes the first type-3 linked entity’s full DWORD+0x28, not its list link
or tile index (`005d7d81..005d7d85`); it inverts the wrapper result and returns
immediately. The mode-2 neighbor gate `0067f720` rejects when BYTE+0xf bit 2
is set and DWORD+0x24 is zero; otherwise `0067f600` admits traversal only
for DWORD+8==9, with false falling through to `005d7d0d`. Both use the same
receiver and are read-only, call-free, with no RNG. Retained Evidence:
`scratch/simulation-spine-neighbor-gates-20261214-0755/evidence.json`.
The false `0067f600` result enters the `005d7d0d` fall-through in `FUN_005d7b60`. Its first three short-circuit calls use `ECX=ESI` and branch to a `true` return at `005d7ee9`: `0067eca0(0x40)` tests `(WORD[ECX+0x0e] & 0x40) != 0`; `0067f780` tests `DWORD[ECX+8] ∈ {2,5,7,8}`; `0067f590` tests `DWORD[ECX+8] == 2`. The later calls deliberately switch between ESI and EDI, so the same helper does not necessarily inspect the same record. `0067f5b0` tests `DWORD[ECX+8] == 1`, `0067f5d0` tests `DWORD[ECX+8] ∈ {3,9}`, `0067f6b0` tests `==4`, `0067f620` tests `==10`, `0067f600` tests `==9`, and `0067f6d0` tests `==0`. The additional helpers `0067f6f0` and `0067f750` are also call-free predicates elsewhere in this parent: respectively `(DWORD[ECX+8] == 0x1e && DWORD[ECX+0x24] == 0)` and `DWORD[ECX+8] ∈ {0x1e,0x20}`; they are not the first three fall-through checks.

Two byte-returning helpers preserve raw field semantics. `0065cb00` returns `BYTE[ECX+0x22]` only when `DAT_00b1a94c != 0 && BYTE[ECX+2] == 2`, otherwise `BYTE[ECX+0x0c]`; the parent tests the selected byte's bit `0x10` for `param_3==0`, `0x01` for `param_3==2`, `0x40` for `param_3==1`, and `0x04` for other values in that branch. `0065cc40` simply reads `BYTE[ECX+0x0d]`; the final branch compares it with `0x10`, `0x40`, `0x01`, or `0x04` for `param_3` values 0, 1, 2, or 3. No semantic names are assigned to these bytes.

The composite reads are now bounded as well. `005c17b0` returns `DAT_00ade6b4 + 0x11ffd8 + WORD[ECX] * 0x28`. `0067f890` uses that record: it tests `00685760` (`DWORD[ECX+8] ∈ {0xc,0x11}`); when true, a zero `WORD[record+0x10]` returns 0, otherwise it builds a second record from `[00aa1484]` and that index and returns `006856d0` (`DWORD[ECX+8] ∈ {0xb,0xd,0x10,0x12,0x19}`). When the first test is false, it applies `006856d0` to the original record. `0067f900` calls `005c17b0` and tail-jumps to `00685760`, so its result is that state-set test despite the void return shown by its pseudocode. If `0067f890` is true, the parent selects either `WORD[ESI]` or `WORD[record+0x10]`, constructs a separate receiver from `DWORD[DWORD[0x00aa131c]] + 0x120438 + index * 0x28`, then calls `006855e0`; that helper returns whether `(BYTE[ECX+0x0e] & 0x0f) != 0`. The globals' ownership and the indexed record fields remain unnamed.

These checked fall-through helpers contain no RNG calls or persistent stores; this does not establish the gameplay meaning of `FUN_005d7b60`'s boolean or close its other branches. REA Evidence: parent `scratch/simulation-spine-edge-20261214-0512/evidence.json`; gates `scratch/simulation-spine-neighbor-gates-20261214-0755/evidence.json`; new leaf batches `scratch/simulation-spine-neighbor-gate-followup-20261214-r1/evidence.json`, `scratch/simulation-spine-neighbor-gate-leaf-20261214-r1/evidence.json`, and `scratch/simulation-spine-neighbor-gate-tail-20261214-r1/evidence.json`; earlier record/predicate leaves `scratch/simulation-spine-edge-leaves-20261214-0544/evidence.json`.

### Person suffix: layout replay completion — controlled native acceptance

The [connected controller follow-up](person-replay-controller-night-followup.md)
executes native writer → startup → seek/read → token-55 dispatch → EOF completion
in 18 cases, then explicitly clears the blocks. Engine handlers, initial stream
fields and the token55/class8 table cell remain controlled inputs; no scheduler
internals or live gameplay execute. Normal and optimized Python outputs agree.
The [producer acceptance](../../tools/rea/person-replay-producer-probe-20261215/REPORT.md)
now executes original `0041cd50` through that same writer and controller: 18
connected cases plus eight scalar-only cases, with 68 accepted and 144 rejected
producer calls. Full-width inputs confirm low-byte recording and full-DWORD
logging; five instruction mutations verify guard, source/count and getter-receiver
checks. Normal and optimized Python outputs agree, and the original controller
baseline is byte-identical. Independent static review found no blocking issue;
parent execution independently verified the outputs and counts.
The [table-prefix acceptance](../../tools/rea/person-replay-table-probe-20261215/REPORT.md)
removes that single-cell admission in a separate connected probe: original
`004097aa → 0041c2a0` initializes 31 sparse classification cells, including
`0041c345` storing class8 at owner+110 (token55). All 18 producer/controller cases
reuse this native-produced table; 43 ordered prefix stores and complete arena
images are checked. Normal/optimized and fresh parent reruns agree; suppressing
that store is detected. Execution stops before `0041c419 → 007ce7a0`, so this is
not a full-constructor acceptance: backend pointers and companion flag are
explicitly re-admitted, without restoring table cells.
The [complete-constructor acceptance](../../tools/rea/person-replay-constructor-probe-20261215/REPORT.md)
now executes the successful constructor return, all three capacity512 stream
bindings and token231 plus its 128-byte zero header without re-admitting backend
pointers or payload. It appends native producer token55, reads back all 130 bytes
and executes native block clear with exactly one free. Two poison-initialized
cases and three mutation negatives pass; fresh parent normal/optimized reruns
match retained observations. CRT allocation/free, CreateSemaphoreA,
InterlockedIncrement and diagnostics remain injected boundaries. This separate
probe verifies header bytes separately. The subsequent
[connected header acceptance](../../tools/rea/person-replay-header-probe-20261215/REPORT.md)
executes constructor → producer → mode0 startup/controller → token231/class11
(`0041e4f2`, actual 128-byte read at `0041e500`) → token55/class8 → EOF →
block clear, retaining native-created storage throughout. Two poison cases and
five mutation controls pass; parent normal/optimized reruns match retained JSON
exactly. Each case checks the full arena and 87 ordered events. Mode0 preserves
owner+30, unlike the zero explicitly admitted by the earlier controller fixture.
The [connected teardown acceptance](../../tools/rea/person-replay-teardown-probe-20261215/REPORT.md)
now retains those objects through `0041c600 → 007f8c00 → 007f8d50/007f8d70 →
00815340`, including the original CloseHandle callsite at `00815343`.
Two poison cases and two mutation controls pass; fresh parent normal/optimized
reruns match retained JSON. Complete arena and pre-free images, 42 teardown
ordered events, three handle-close requests and four frees are checked.
Windows/CRT services and engine effects remain injected, not real OS teardown.
A separate [token55 handler acceptance](../../tools/rea/token55-slice-20261215-0701-report.md)
now executes `00409aa7 → 0048d490` and the replay-active guard of `0041cd50`.
It clears object bit 0x2000, conditionally clears global bits 0x4040, then publishes
`00a25640=0` and `00a2560c=1`. Thirty-seven controlled cases and three mutation
controls pass in fresh parent normal/optimized reruns with identical output.
Complete mapped PE/object effects are compared; stack changes are retained, not
claimed as stack/register parity. This is not yet integrated with the teardown
probe. A subsequent [downstream acceptance](../../tools/rea/token55-downstream-20261215-0742-report.md)
executes `00403e4f → 004748c0 → 0086fab0` without a downstream stub in a separate
connected token55 probe. Fresh parent normal/optimized reruns match: 68 cases
(67 returns, one null-selection fault), three rejected instruction mutations,
complete PE/object comparisons and ordered output stores. Numerical observations
are controlled Unicorn PC53 fixtures, not hardware x87 qualification. Next bounded
step: connect this continuation to the constructor/controller/teardown acceptance
with explicit owner/node/configuration admissions. Ordinary-session activation,
nontrivial reference chains, other record classes and gameplay remain unproven.

The connected `00649450 → 0040832d → 0041d8c0` suffix includes an action/layout replay controller, not just visitor processing. Its handler-zero completion calls the RSE scheduler `006a6cf0` eight times before `WalkLinkedNodeRecordArrays` (entry `00479f70`) and publication to the entity selected by `0064ebe0`. The walker follows `00a14c28` via node+`0x18`, reads count/base at `+0xf4`/`+0x128`, and calls `00479e10` once per `0x80`-byte record through wrapper `00402261`; call sites are `0041d797`, `0041db8c`, and `0041dc57`. This maps traversal and several record effects, not complete node/record gameplay semantics or ordinary runtime execution; see the [record-walker and callback Evidence note](../../tools/rea/person-record-walker-20261215/REPORT.md). The callback first calls `ClearRecordDwords54to70` (`0047a310`), which conditionally dispatches on prior tail values and then zeros record dwords `+54..+70`; its `00657950` path (now labeled `DispatchWhenLookupNonzero`) conditionally calls the current `Sound_PlayAtPos` symbol when a lookup is nonzero. The target `Sound_PlayAtPos` (`00652860`) gates on the same two globals plus argument 3, builds a seven-dword local block, and calls the global object's vtable slot `+8`; the virtual method remains unresolved. On the third-argument-zero branch it calls `UpdateRecordSelectorAndValue68` (`0047a500`) with `(record,2,100)`; its helper chain `0040881e → CheckGlobalsAndDispatchVtableSlot0C` (`00652390`) → `DispatchThisPlus4VtableSlot0C` (`0089c860`) tests two globals before dispatching vtable slot `+0x0c`. Another caller, `FUN_0047a1e0`, reaches the shared `0040881e` wrapper twice under `DAT_00a03c94 == 0`, passing `(ESI+0x64, ESI+0x58, EBX)` and `(ESI+0x68, ESI+0x58, 0x64-EBX)`; each result replaces its corresponding field. The `00466720` result is tested by `GetGlobalDwordWhenFlag4AndGateNonzero`: it returns `DAT_00a145e8` only when bit `0x4` of byte `DAT_00a1465c` and `DAT_00a14518` are both nonzero, otherwise zero. The caller compares that result with the dword at `[ESI+0x34]+0x0c` and selects the triple at `ESI+0x3c` on equality or `ESI+0x48` otherwise. It converts the selected components to integers and passes them through `ConvertTripleAndCallTargetWhenGlobalsNonzero` (`00652c40`), which checks `DAT_00adf07c`/`DAT_00adf088`, converts the three integer arguments to floats, loads `ECX` from `DAT_00adf080`, and calls `0089c840` with the first argument and pointer to the local triple. The callee `DispatchThisPlus4VtableSlot14` (`0089c840`) loads `ECX` from `[ECX+4]` and dispatches vtable slot `+0x14` with its two arguments; the constructor path statically resolves this slot to `0089faa0` (vtable `00948c78`, slot cell `00948c8c`), now labeled `ProcessNonzeroArgumentViaThisPlus20`. `ProcessNonzeroArgumentViaThisPlus20` (`0089faa0`) loads the container from its receiver's `+0x20` and calls `DispatchFoundEntrySlot24AndCheckResult` (`0089d340`). Its constructor `InitializeObjectAndBlockContainer` (`0089f460`) allocates a `0x54`-byte container there; `InitializeLinkedBlockContainer` (`0089cd70`) initializes that container's critical section at `+4`, linked-block head at `+0x1c`, and container vtable `0x00948ca4`. `FindEntryByField2CUnderLock` (`0089d590`) uses `FindLinkedBlockEntryAtIndex` (`0089d8e0`): it masks the parameter to 16 bits, follows `/100` links at `+8`, and computes `block+0x0c+0x50*(value%100)`; it accepts the entry only when `entry+0x2c` equals the full parameter. `0089d340` dispatches on the returned entry's vtable slot `+0x24`; the specific live target is unknown; see the conditional entry-table mapping below. See the [REA mapping](../../tools/rea/person-record-walker-20261215/REPORT.md) and [raw Ghidra/Evidence readback](../../tools/rea/receiver-00adf080-slot14-20261215-evidence/GHIDRA_READBACK.md). The second getter caller, `ProcessLinkedNodeChainAndDispatchDwordD8` (`006b0d50`), tests the same getter result and, when nonzero, walks the linked structure rooted at `DAT_00b8c5c8` via first-DWORD links. It compares node `+0xc8` with the result, requires `+0x10 == 0` and `+0xd8 != 0`, and returns without dispatch if `+0xd8` is negative. Otherwise it calls `ProcessDwordOnChangeWhenGlobalsNonzero` (`006534c0`) through tail-jump thunk `00408283` with `+0xd8`; if the getter is zero, the root is null, or no node qualifies, it calls the same target with `DAT_00a02888`. `006534c0` returns unless `DAT_00adf07c`/`DAT_00adf088` are both nonzero and the input differs from `DAT_00ae01ac`; on that branch it stores the input, prepares local dwords `local_4 = param_1` and `local_8 = &PTR_LAB_0093ece0`, sets `ECX = DAT_00adf080`, and calls `0089c8b0` with pointers to those locals. The callback chain is now bounded: `0089c8b0 → 0089fc80` reads the supplied callback cell; for this caller, `local_8 = &PTR_LAB_0093ece0` and Ghidra MCP data resolves `[0x0093ece0] = 0x0089c970`, which calls `008a1650`. The callback target and its Evidence are documented in the [record-walker REA note](../../tools/rea/person-record-walker-20261215/REPORT.md); the initializer's sibling descriptor `&PTR_LAB_0093ece4` resolves to `0089c0f0`, which stores its incoming `ECX+4` dword through a nested receiver `+0x2c` and clears the dword through its first argument. The global, node-field, and fallback-value gameplay meanings remain unknown. A second caller, `FUN_005bd890`, also invokes the thunk with `DAT_00a02888` after calls at `00401b72` and `00404313`. These static effects do not prove normal-level activation. Timed modes still decrement controller+30 after completion; mode 1 conditionally applies an unsigned clamp to 2. The constructor-bound stream route is now identified: wrapper vtable 0093a0f0 forwards slot+8 to backend read 007f8dd0 and slot+10 to seek 007f8fb0 through backend vtable 00941a10. Completion `(0,2)` seeks to logical end; it does not free the stream. Thirteen original-instruction read/seek scenarios pass on admitted memory blocks. A [connected write/block follow-up](person-replay-write-night-followup.md) now executes `0040704a → 0041c580 → 007f8ea0 → 007f9050`, read-back and `007f8dc0 → 007f90e0` reclamation in ten scenarios: block headers/links are native-produced; initial backend fields and CRT heap responses remain admitted. Partial allocation failure preserves earlier bytes and returns their count. General reference-count/chaining behavior and complete replay remain unresolved; the connected single-reference destructor path is now executed as described above. See [stream binding, execution and teardown evidence](person-replay-stream-night-followup.md). See the [bounded native follow-up](arabian-hierarchy-night-followup.md#connected-person-suffix-layout-replay-completion) for exact receivers, branch addresses, complete parent Evidence IDs and the next unresolved reader boundary. No managed replay port or runtime execution is established.

Startup of this controller is now bounded separately: `Game_InitGameMode` calls `0040c24d → 0041d800` with mode 0 on one conditional path. `0041d800` sets +24/+28, clears the selected entity's +11c, calls embedded stream slot+10 with `(0,0)`, and immediately enters `0041d8c0`; it does not initialize +30. Sixteen original-instruction startup cases passed with synthetic engine/stream boundaries, including full controller/entity image and call-order checks. This does not execute the replay reader or scheduler internals. See [startup evidence and admission limits](person-replay-start-night-followup.md).

### Outer Person caller closure — static only

The state-2 helper `FUN_00615a80` calls `0x0040989a` at `0x00615ad6`; the original-image chain is `0040989a JMP 0060b440 → JMP 004069f6 → JMP 0060b460`. `FUN_0060b460` calls `0x00402eaa` at `0x0060b481`, followed by `00402eaa JMP 0063eef0 → JMP 00401e1f → JMP 0063dd20`. At `0x0063de9b`, `FUN_0063dd20` performs `CALL DWORD PTR [0x009d524c]`; the file-backed slot contains `0x00405efc`, whose `JMP` reaches `FUN_0063f5d0`. That function calls `0x0040a358`, which is a five-byte `JMP` to `FUN_005d7b60`. All listed CALL/JMP bytes were checked against the pinned `Game.exe` SHA-256 `6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7`.

This path is conditional, not a claim that the predicate executes on every Person tick. `FUN_00615a80` consumes `FUN_0060b460`'s result: only a zero result reaches `FUN_0064fa30`; nonzero there requests state 3, otherwise it requests state 4. Original `E8 rel32` bytes now verify all 83 call sites to thunk `0040a358`, across eight parents: `00467930` (4), `005e0940` (1), `0063c630` (20), `0063f5d0` (16), `0063fb80` (2), `0063fe80` (5), `00640320` (31), and `00640cc0` (4). The wrapper frontier is also byte-checked: seven wrapper-entry `E9 rel32` jumps and 25 incoming transfers (24 CALLs, one JMP), with retained `procedure_references` and xref sets matching. A `GameLoop_Update` call site at `006a5313` reaches wrapper `0040943a → 00467930`, whose direct calls reach `0040a358 → 005d7b60`. The updated read-only acceptance is preserved at `scratch/simulation-spine-neighbor-callpath-acceptance-20261214.json`. This verifies a conditional static path, not execution of the routines or Godot behavior.

A direct `procedure_callers(0063f5d0)` query is empty, but the outer dossier `FUN_0063dd20` establishes an indirect caller at `0063de9b` through `[009d524c] → 00405efc → 0063f5d0`. `0063dd20` tests the returned EAX at `0063dea4`: zero sets the low bit of the raw DWORD at receiver `+0xb0` (`SHL` then `OR 1`); nonzero copies two computed stack values into receiver `+0x08/+0x0c`. The original bytes for this call/branch and both effects are checked in the acceptance report; the field meanings remain unnamed. The later `CALL 0040ceff` at `0063df0d` targets `0063e8d0`, not `005d7b60`, so it is a separate helper path.

A sibling consumer is reached through the static pointer at `0x0093eb2c`: `FUN_0063abe0` stores that address at the object's first DWORD, and its first entry contains `0x00402a90 → JMP 0x0063c630`. A full `analyze_function` dossier for `0063c630` is now retained; its 20 calls to `0040a358` are confirmed from incoming-reference rows and checked as original `E8 rel32` sites. The table is vtable-like from this layout, but its class/object identity and an actual runtime dispatch path remain unknown. A focused incoming-reference query on thunk `00401ab4` records a CALL at `0063abb5`; `resolve_containing_procedure(0063abb5)` finds no Ghidra function there, and `procedure_callers(00401ab4)` returns an empty list. Original bytes at `0063abb0..0063abc5` show `MOV ECX,0x00aa0b98; CALL 00401ab4 → 0063abe0; PUSH 0x0063ac30; CALL 0x0086fa6d; POP ECX; RET`. `0063abe0` copies ECX to EDX and writes `0x0093eb2c` to `[EDX]`. This establishes a static initializer stub for address `0x00aa0b98`, not whether or when it runs, who calls the stub, object identity/lifetime, or a dispatch route to `0063c630`. The callsite/thunk query and raw stub-byte Evidence are retained in `scratch/simulation-spine-neighbor-table-init-callers-20261214-r1/evidence.json` and `scratch/simulation-spine-neighbor-table-init-site-20261214-r1/evidence.json`. Important reference-type correction: REA's xref row labels `00402a90 → 0063c630` `UNCONDITIONAL_CALL`; original bytes are `E9 rel32` (`JMP`), and `resolve_containing_procedure` finds no procedure at `00402a90`. Treat it as an unowned veneer, not a confirmed call site.

`DAT_00aa0f44` has two reads and two stores of `1` in `0063f5d0`; its gameplay meaning is still unknown. `DAT_00aa0f48` has three observed read sites (`0063c680`, `0063de60`, `0063de7d`) feeding helper calls; its Ghidra-image bytes read as zero, but REA reports no authoritative file mapping for that address, so its owner and runtime value remain unresolved. The function-pointer slot `009d524c` is file-backed and resolves to `00405efc`; this does not identify who initializes/replaces it at runtime.

The connected follow-up dossier batch B retains 11 additional inventory-eligible non-thunk entries: `0062c900`, `0062d650`, `0062eb10`, `00638960`, `00638d10`, `00638d50`, `00639aa0`, `0064ed90`, `0065dac0`, `0065dae0`, and `00872f3d`. The plan is `/home/bazzite/.hermes/cache/scratch/simulation-spine-neighbor-b-plan-20261214.json`; its bundle manifest records 22 Evidence records, including 11 `analyze_function` dossiers, zero unknowns, and target SHA-256 `6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7`. Independent verification confirms 11 unique entries, nonempty pseudocode, the same Ghidra project fingerprint, and presence in the current full-Evidence scan. This is connected static REA work only; it assigns no gameplay semantics and proves no runtime execution. Bundle and manifest: `/home/bazzite/.hermes/cache/scratch/simulation-spine-neighbor-b-20261214-r1/evidence.json` and `.../manifest.json`.

The connected batch C extends the direct callee frontier of the retained batch-A/B parent dossiers after resolving each wrapper through the pinned `thunk_target` chain. It analyzes 22 eligible non-thunk functions: 20 new dossier addresses (`004e3e90`, `004e4810`, `00485690`, `00485d00`, `00486060`, `00486280`, `00486480`, `00486970`, `00486bb0`, `0048ab40`, `0048b520`, `004a63f0`, `004b9730`, `004db4f0`, `004f8be0`, `005d81f0`, `0060b8e0`, `0060bb50`, `0062ba20`, `0063ee80`) and two refreshed historical ledger-only dossiers (`004dbfc0`, `00870692`). The two multi-parent candidates are `004e3e90` (four selected parents: `005d1000`, `005d1050`, `00638960`, `00638d10`) and `004e4810` (two: `005d1000`, `00638960`). Plan: `/home/bazzite/.hermes/cache/scratch/simulation-spine-neighbor-c-plan-20261214.json`; bundle: `/home/bazzite/.hermes/cache/scratch/simulation-spine-neighbor-c-20261214-r2/evidence.json`; manifest: `.../manifest.json`. The bundle contains 44 Evidence records, 22 unique `analyze_function` dossiers and zero unknowns. Independent validation confirms nonempty pseudocode for all 22, the pinned `Game.exe` SHA-256, matching Ghidra project fingerprint, non-thunk eligibility, and presence in the current full-Evidence scan. This documents static connectivity only; no gameplay semantics or runtime execution are claimed.

Batch D follows the direct callee frontier of batch-A/B/C dossiers, again resolving wrappers through the pinned `thunk_target` chain. It analyzes 26 new inventory-eligible non-thunk addresses: `0041d120`, `0041d1b0`, `00486aa0`, `0048af40`, `0041cd50`, `00472230`, `00473b90`, `00473bc0`, `004748c0`, `00480cb0`, `00486720`, `004877f0`, `00487830`, `00487880`, `00489940`, `0048afb0`, `0048aff0`, `0048d2f0`, `004cdfa0`, `004ce0b0`, `004e46a0`, `0052fd60`, `005d8260`, `005e0a50`, `0063e3a0`, and `0068e8d0`. Four candidates were independently referenced by two selected parents: `0041d120` (`00485d00`, `00486280`), `0041d1b0` (`00486060`, `00486480`), `00486aa0` (`00486970`, `00486bb0`), and `0048af40` (`0048ab40`, `0048b520`). Plan: `/home/bazzite/.hermes/cache/scratch/simulation-spine-neighbor-d-plan-20261214.json`; bundle: `/home/bazzite/.hermes/cache/scratch/simulation-spine-neighbor-d-20261214-r1/evidence.json`; manifest: `.../manifest.json`. The bundle contains 52 Evidence records, 26 unique `analyze_function` dossiers and zero unknowns. Independent validation confirms nonempty pseudocode, pinned binary SHA-256, matching Ghidra project fingerprint, eligible non-thunk entrypoints, and presence of all 26 dossiers in the current scan. This is static connected research only; no gameplay semantics or runtime execution are claimed.

Batch E extends the direct callee frontier of batch-A/B/C/D dossiers through the resolved wrapper chain. It analyzes eight inventory-eligible non-thunk functions: `00471970` (parent `00486aa0`), `004b6df0` (`004cdfa0`), `004b6e30` (`004ce0b0`, refreshed historical ledger-only entry), `004cda60` (`004ce0b0`), `0052e1a0` (`0052fd60`), `005d91b0` and `005d9530` (`005e0a50`), and `0068e850` (`004e46a0`). Plan: `/home/bazzite/.hermes/cache/scratch/simulation-spine-neighbor-e-plan-20261214.json`; bundle: `/home/bazzite/.hermes/cache/scratch/simulation-spine-neighbor-e-20261214-r1/evidence.json`; manifest: `.../manifest.json`. The bundle contains 16 Evidence records, eight unique `analyze_function` dossiers and zero unknowns. Independent validation confirms nonempty pseudocode, the pinned binary SHA-256, matching project fingerprint, eligible non-thunk entrypoints, and current full-Evidence presence for all eight. This is static connected research only; no gameplay semantics or runtime execution are claimed.

Batch F traverses upstream through two selected parents, `00486970` and `00486bb0`: eight previously absent callers (`00486cd0`, `00486f30`, `00489e60`, `0048b780`, `0048c0a0`, `0048cea0`, `0048daa0`, `0048e270`) are each referenced by both parent dossiers. A ninth target, `004dd680`, is a caller of the already selected `00870692` and refreshes a historical ledger-only entry. Plan: `/home/bazzite/.hermes/cache/scratch/simulation-spine-neighbor-f-plan-20261214.json`; bundle: `/home/bazzite/.hermes/cache/scratch/simulation-spine-neighbor-f-20261214-r1/evidence.json`; manifest: `.../manifest.json`. The bundle contains 18 Evidence records, nine unique `analyze_function` dossiers and zero unknowns. Independent validation confirms nonempty pseudocode, pinned binary SHA-256, matching project fingerprint, eligible non-thunk entrypoints, and current full-Evidence presence for all nine. This is static connected research only; no gameplay semantics or runtime execution are claimed.

Batch G follows the newly opened direct-call frontier from batch F and combines six high-fan-in callees: `0086fab0` (referenced by six retained parents), plus `0046ef00`, `00487270`, `0048bc70`, `0048c640`, and `004f8bc0` (each referenced by two). It also includes the directly connected Person-neighbor callee `005d92a0` and two historical ledger-only callers of `00870692`, `004793c0` and `0047f220`. Plan: `/home/bazzite/.hermes/cache/scratch/simulation-spine-neighbor-g-plan-20261214.json`; source bundle: `/home/bazzite/.hermes/cache/scratch/simulation-spine-neighbor-g-20261214-r1/evidence.json`; durable byte-identical plan, manifest and Evidence copies: `/home/bazzite/.hermes/cache/opentpi-neighbor-evidence-batch-g-20261214-r1/`. The bundle contains 18 Evidence records, nine unique `analyze_function` dossiers and zero unknowns. Independent validation confirms nonempty pseudocode, pinned binary SHA-256, matching project fingerprint, eligible non-thunk entrypoints, and current full-Evidence presence for all nine. This is static connected research only; no gameplay semantics or runtime execution are claimed.

Batch H expands upstream from the two retained parents `0086fab0` and `00870692`: 16 previously absent callers are each referenced by both dossiers. It also analyzes the shared callee `00475570`, called by selected parents `00487270` and `0048cea0`, plus two historical ledger-only entries: `004790c0` is a caller of `004793c0` and a callee of `0047f220`, while `0047ffb0` is also a callee of `0047f220`. Plan: `/home/bazzite/.hermes/cache/scratch/simulation-spine-neighbor-h-plan-20261214.json`; source bundle: `/home/bazzite/.hermes/cache/scratch/simulation-spine-neighbor-h-20261214-r1/evidence.json`; durable byte-identical plan, manifest and Evidence copies: `/home/bazzite/.hermes/cache/opentpi-neighbor-evidence-batch-h-20261214-r1/`. The bundle contains 38 Evidence records, 19 unique `analyze_function` dossiers and zero unknowns. Independent validation confirms nonempty pseudocode, pinned binary SHA-256, matching project fingerprint, eligible non-thunk entrypoints, and current full-Evidence presence for all 19. This is static connected research only; no gameplay semantics or runtime execution are claimed.

Batch I follows the shared high-fan-in frontier from H. The caller `00481b30` is referenced by three retained parents (`00482290`, `00482710`, `00484760`). Callee `0087066a` is referenced by six retained functions (`0047a5f0`, `0047e2c0`, `0047e5c0`, `0047f220`, `00484760`, `004e3010`) and refreshes a historical ledger entry. Six new shared callees are `0047dd30` (parents `00475570`, `0047e5c0`), `00480d20`, `00480f00`, `004811c0`, and `004da470` (each parents `004814c0`, `00484760`), and `004dc8f0` (parents `00484760`, `004b7ba0`). Plan: `/home/bazzite/.hermes/cache/scratch/simulation-spine-neighbor-i-plan-20261214.json`; source bundle: `/home/bazzite/.hermes/cache/scratch/simulation-spine-neighbor-i-20261214-r1/evidence.json`; durable byte-identical plan, manifest and Evidence copies: `/home/bazzite/.hermes/cache/opentpi-neighbor-evidence-batch-i-20261214-r1/`. The bundle contains 16 Evidence records, eight unique `analyze_function` dossiers and zero unknowns. Independent validation confirms nonempty pseudocode, pinned binary SHA-256, matching project fingerprint, eligible non-thunk entrypoints, and current full-Evidence presence for all eight. This is static connected research only; no gameplay semantics or runtime execution are claimed.

Batch J analyzes the complete eligible direct-callee frontier of the retained A–I parent set, resolving thunk chains to terminal internal non-thunk functions. It contains 87 targets: 68 new ledger dossiers and 19 historical ledger recoveries, including the previously scan-missing address `00499ab0`. Plan: `/home/bazzite/.hermes/cache/scratch/simulation-spine-neighbor-j-plan-20261214.json`; source bundle: `/home/bazzite/.hermes/cache/scratch/simulation-spine-neighbor-j-20261214-r1/evidence.json`; durable byte-identical plan, manifest and Evidence copies: `/home/bazzite/.hermes/cache/opentpi-neighbor-evidence-batch-j-20261214-r1/`. The bundle contains 174 Evidence records, 87 unique `analyze_function` dossiers and zero unknowns. Independent validation confirms nonempty pseudocode, pinned binary SHA-256, matching project fingerprint, eligible non-thunk entrypoints, and current full-Evidence presence for all 87. This is static connected research only; no gameplay semantics or runtime execution are claimed.

Batch M analyzes the 67 eligible game-image direct callees exposed by the A–L parent set. Seven targets have multiple selected parents; the plan contains 67 targets total, 60 new ledger dossiers and seven historical recoveries. Evidence contains 134 records, with zero unknowns. Plan: `/home/bazzite/.hermes/cache/scratch/simulation-spine-neighbor-m-plan-20261214.json`; source Evidence: `/home/bazzite/.hermes/cache/scratch/simulation-spine-neighbor-m-20261214-r1/evidence.json`; durable byte-identical plan, manifest and Evidence: `/home/bazzite/.hermes/cache/opentpi-neighbor-evidence-batch-m-20261214-r1/`. Independent validation confirms nonempty pseudocode, pinned binary SHA-256, matching project fingerprint, eligible non-thunk entries, and current full-Evidence presence for all 67. This is static connected research only; no gameplay semantics or runtime execution are claimed.

Current cache reconciliation: the latest scan has 1,023 dossiers versus the 1,332-entry cumulative ledger (309 absent, zero scan-only). The prior scan snapshot at `2026-12-14T16:11:12+01:00` counted 1,027, but its address set was not retained; current is lower by four. A stale task-list snapshot reported 992 ledger / 958 scan, 45 ledger-only and 11 scan-only; its timestamp and address sets are unavailable, so no per-address reconciliation is possible. Current revalidation is 1,332/1,023 with 309 ledger-only and zero scan-only. Batches J–L recovered five of the six previously identified missing addresses; `006e0490` remains absent. A content-preserving base archive preserves the pre-G 710 currently available dossiers (732 original Evidence records): `/home/bazzite/.hermes/cache/opentpi-neighbor-evidence-snapshot-20261214-r1/evidence.json` (SHA-256 `c637cfbef8ed4965fa708f6db258c47f86fa499e1f92d719f9204b598c54e63e`). It is complemented by the durable batch-G through batch-M packages above; the archives preserve accessible Evidence but do not recover the 309 missing ledger entries.

Key Evidence: `FUN_00615a80` `ev_73b246dcdd47feebd257cb03d096a9084196d16e7de45fe1f41759d0797250ba`; `FUN_0060b460` `ev_00fd8566c4cd6cae08b5f38a0c9dff14dc1d21521ad4f05249ff2dc17c891b6b`; `FUN_0063dd20` `ev_ad8501c0167c3727dbfc233d92220f576a142315a48429407d4632005b38f5de`; `FUN_0063f5d0` `ev_bd8b345a8840d7b1446efcf3a443259072896b095b275b58b6320b8e402676c5`; `FUN_005d7b60` `ev_50d2eae3d55d35baf86fd55baa3b7011e9503084accec0f0c4c8fb77fcead33a`. `FUN_0063abe0`'s dossier and its caller/xref evidence are in `scratch/simulation-spine-neighbor-owner-20261214-r1/evidence.json`; the `00402a90` bytes, `0093eb2c` pointer-slot evidence and references to `0063c630` are in `scratch/simulation-spine-neighbor-veneer-402a90-20261214-r1/evidence.json` and `scratch/simulation-spine-neighbor-veneer-table-20261214-r1/evidence.json`; `0063c630`'s full dossier is in `scratch/simulation-spine-neighbor-dispatch-owner-20261214-r1/evidence.json`. The outer call-site and wrapper bundles are `scratch/simulation-spine-neighbor-callers-20261214-r1/evidence.json`, `scratch/simulation-spine-neighbor-wrapper-frontier-20261214-r1/evidence.json`, `scratch/simulation-spine-neighbor-upstream-parents-20261214-r1/evidence.json`, and `scratch/simulation-spine-neighbor-outer-callees-20261214-r1/evidence.json`. The direct-call-site byte acceptance and updated call-path manifests are `/home/bazzite/.hermes/cache/scratch/simulation-spine-neighbor-callsite-acceptance-20261214.json` and `/home/bazzite/.hermes/cache/scratch/simulation-spine-neighbor-callpath-acceptance-20261214.json`.

RNG Evidence: `Person_TypeDispatch` `ev_58300ec55b2ad8dde1575eca010d41fcc94469c9f74051b44672fce2f1d63654`;
wrapper callers `ev_f78088df0a23bfd0c29173e99833e78794ebce14c92d96eae6209378fc2d07e1`;
consumer dossiers `/home/bazzite/.hermes/cache/scratch/simulation-spine-person-rng-consumers-20261214-r1/evidence.json`;
Weather `ev_5f0784e2dca7e64c276ffa98e99de3da7e129c906ed19d5bd4bb2bc42a2ada04`.

REA Evidence: `GameLoop_Update` `ev_0e826a265b4996da4b6899bde7b0b464f3cb86d2dffc0d489a47a0728f5e8d44`;
`Person_SimulationTick` `ev_071d1803b902627cc33664a7018d61b0ccecf24013c39f67d89281520b849c0c`;
`FUN_005beea0` `ev_960c3daca2e3a9864c419e34a835fbc3606921f01b34646b96e1cdaa1c0024de`;
`FUN_005d65e0` `ev_b4750742055c57e269ad25ff410ade5d6fc216987b073cbec1d111514d0f03d4`;
calendar `ev_45789ac3533c74e0084cc0a24d94b159ac44757b19ef606900943b04c4cce4d0`;
map-pointer setter `ev_4f19343f48fc8223b0a28cb5b5aeeb28369bdd2ee3cf50976e96e11aca64aeed`.
Alternate callback probes are retained under `/home/bazzite/.hermes/cache/scratch/simulation-spine-person-alt-*` and `simulation-spine-alt-loop-*`.

---

## Native indexed linked-block lookup (static only)

The `0x0089faa0 → 0x0089d340 → 0x0089d590 → 0x0089d8e0` path selects a `0x50`-stride linked-block entry and validates its `+0x2c` field, with distinct first-DWORD writers depending on how the entry was populated. Seven other `0x0089d590` callers use the same lookup implementation and have different post-lookup operations; the dossiers do not prove common runtime receiver identity or shared gameplay meaning ([caller bundle](../../tools/rea/d590-caller-classification-20261215-evidence/evidence.json)).

A separate `0x0089d3b0` path scans the pointer table at `receiver+0x40`, initializes a `0x50`-stride object under `receiver+0x3c` via `0x0089dfe0`, dispatches its slot `+0x10`, then publishes its pointer in the table when the result is nonnegative. It does not itself write the `receiver+0x1c` list head or a `block+8` link, so this pool is not proven to contain the entries returned by `0x0089d8e0` ([insertion bundle](../../tools/rea/receiver-entry-insertion-0089d3b0-followup-20261215-evidence/evidence.json)). The linked container is constructed through `0x0089f460 → 0x0089cd70`; the constructor explicitly zeroes its head at instruction `0x0089cdab` (`[ESI+0x1c] = 0`). That establishes null-head initialization, not the non-null chain inserter or the `block+8` writer. Both were open in the [historical REA ledger/report](../../tools/rea/receiver-linked-entry-vtable-field2c-20261215-ledger-r1-evidence/REPORT.md). `0x0089dfe0` installs vtable `0x00948ec8` on those pool objects ([initializer Evidence](../../tools/rea/receiver-entry-vtable-writers-20261215-evidence/entry-lifecycle/evidence.json)). Ghidra MCP table readback resolves that table's slot `+0x24` to `0x008a3330` (`0x00948eec`) and slot `+0x28` to `0x008a31d0` (`0x00948ef0`); `0x008a31d0` is not the `+0x24` target. `0x008a3330` is now labeled `CopyThreeDwordsAndDispatchToGlobalSlot10` and retained in the [static target bundle](../../tools/rea/static-vtable-slot24-8a3330-20261215-evidence-r2/evidence.json). This pool is not evidence for linked entries. The separate linked-entry paths below support conditional targets only. See the [detailed readback](../../tools/rea/receiver-00adf080-slot14-20261215-evidence/GHIDRA_READBACK.md) and [receiver report](../../tools/rea/person-record-walker-20261215/REPORT.md).

### Conditional producers and dispatch (2026-12-15)

**Static facts.** `0089f4be` publishes the container at `outer+0x20`; both `00948f60` and the replacement `00948c78` (`0089ca3c`) expose `+0x10 → 0089f8e0` and `+0x14 → 0089faa0`. Creation, load and lookup read that field separately (`0089fa03`, `008a162e`, `0089faac`). `0089d630` and `0089db40` reach `0089d710`: `0089d76b` publishes the head, `0089d762` appends via `block+8`, `0089d786` initializes each `entry+0x2c` from the counter. `0089d704` adds the incremented container generation shifted by 16; the loader instead finds a free slot by low word (`0089d6d0`) and restores the full key at `0089dd63`. `0089d590` compares the full key after indexed lookup. `0089d35d` dispatches on the entry, not its container.

**Conditional only.** For an unchanged entry table, `00948d68` and `00948cb8` select `008a51c0`; `00948dc0`, `00948d10`, `00949258`, `00948e70`, `00948e18` and `009492b0` select `008a3330`. See the [writer/cell matrix](../../tools/rea/person-record-walker-20261215/REPORT.md) and [Ghidra 12.1.4 byte Evidence](../../tools/rea/receiver-owner-static-20261215-r2-evidence/evidence.json). Matching field paths do not prove the same live object, loader activation, or table after callbacks. No gameplay meaning or single target follows.

## ParkMap

- Size: `0x1EAB90` bytes (~1.9 MB)
- Pointer: `DAT_00aa1484`
- `+0x1EAB78`: game sub-mode (`4` = coaster editor)
- Allocated by `ParkMap_Create` as one contiguous block
- `+0x428`: the 0x20-byte `GameTime` sub-object. `ParkMap_Init` sets `ECX=ParkMap+0x428` at `006474e7` before the `GameTime_Construct` thunk; the archive wrapper `FUN_005d6500` passes the same object to `GameTime_SaveLoad` at `005d6537`–`005d653d`.
- `+0x1EAB3C`: map-owned RNG state consumed by `ParkMap_NextRandom` (`006493e0`); current map pointer selects the shared stream. The initializer stores a time/timezone-helper result at `00648166`. The native archive writes it as `mRandomSeed` in `FUN_0064a230` and restores it in `FUN_0064bc00`.
- `+0x1EAB40`: ParkMap turn / archive label `mGameTick`, incremented at the start of `Person_SimulationTick` (`0064945d`) and read by `GameTime_UpdateCalendar` (`006083f1`). Save/load persist/restore the four-byte value. This turn is advanced by the guarded eight-tick Person opportunity, not by each 31-ms fixed step.

---

## Entity Animation Slot Layout

Confirmed from `Entity_AnimIsComplete` (`004df880`) and `Entity_AnimSlotQuery` (`004e09a0`).

Each entity has an animation slot array at `entity+0x10` (count at `entity+0xe` as ushort). Stride is **0x38 bytes** per slot.

| Byte offset | Type | Role |
|-------------|------|------|
| `+0x00` | byte | Flags (bit 0x40 = high-precision timing mode) |
| `+0x04` | int | State: `0xc` = done/idle; other = playing |
| `+0x0c` | float | Playback speed scale |
| `+0x10` | DWORD | Tick timestamp at animation start |
| `+0x14` | DWORD | Current tick timestamp |
| `+0x18` | DWORD | End tick timestamp |
| `+0x1c` | float | Duration (total frames / sections) |
| `+0x20` | float | Current progress fraction (updated each tick) |

`Entity_AnimIsComplete` returns true when all slots have state `0xc`.

`Entity_AnimSlotQuery` (`004e09a0`): takes `(entity_ptr, &out_state2, &out_state3, slot_index)` — returns `slot[0]` (flags+state DWORD), writes `slot[1]` and `slot[2]` to the output pointers.

**GETANIM** opcode check: reads slot 0 via `Entity_AnimSlotQuery`; if bit 2 of return is set → write -1 (idle). Maps to state `0xc & 4 != 0` → idle.

The entity animation tick `FUN_004e0450` (`Entity_AnimTick`):
- Polls completion with `Entity_AnimIsComplete`; if still running, advances with `thunk_FUN_004df610` (up to 3 steps per call)
- Then calls `thunk_FUN_004dfa30(entity, slot_ptr, param)` per slot to advance frame state
- Bit 0x40000000 on entity flags triggers a pylon "dirty" flag propagation (`DAT_00be2328 |= 0x80000000`)

---

## Per-Frame Visual Interpolation Pipeline

After each render frame (outside the fixed step loop), three interpolation passes smooth visual positions between physics ticks. All three use a fractional time `(current_time - last_tick_time) * scale`:

| Address | Name | frac source | Entities covered |
|---------|------|-------------|-----------------|
| `0064e380` | `Ride_PosInterp` | `(cur − last_31ms) × scale1` | Type 3 (ride entity) with position handler at `+0x30` |
| `006b50f0` | `FlyingRide_PeepGroupInterp` | `(cur − last_2tick) × scale2` | Flying-ride peep group slots (100 × 20 sub-slots) |
| `0064e270` | `Entity_PosInterp` | `(cur − last_8tick) × scale3` | Types 1/4/5/6/7/8/0x12/0x14 → peep interp; type 3 → ride-rider interp |

Entity type codes (confirmed from `Entity_PosInterp`):

| Type byte | Role |
|-----------|------|
| 1 | Standard peep |
| 3 | Ride entity / peep-on-ride |
| 4 | Staff: mechanic |
| 5 | Staff: handyman |
| 6 | Staff: guard |
| 7 | Staff: entertainer |
| 8 | Staff: researcher |
| 0x12 (18) | Staff: gardener |
| 0x14 (20) | Special/ride-vehicle |

---

## ParkScriptVM Scheduler (`004e3a70`)

Every-2-tick scheduler for the secondary ParkScriptVM. It also coordinates timed script/sequence
records; the older `AnimScheduler_Tick` name is therefore incomplete.

| Global | Role |
|--------|------|
| `DAT_00a48684` | Dynamic VM slot pointer-array base |
| `DAT_00a48688` | Slot-array capacity/count used for iteration and persistence (initial 100; grows by 50) |
| `DAT_00a486a8` | VM initialized flag (0 = skip) |
| `DAT_00a48690` | Current tick timestamp |
| `DAT_00a4869c` | Accumulated processed count (output) |
| `DAT_00a486a4` | Maximum handler dispatches per VM scheduling pass (50) |
| `DAT_00a486ac` | Current executing VM record |

Each slot is a heap object with:
- `+0x18` = state: `4` = expired (freed via `FUN_007cbb90`)
- `+0x7c` = next-run deadline timestamp
- `+0x80` = tick interval (period between runs)

`thunk_FUN_004e3580(slot)` advances one running slot; returns count.

---

## Simulation Functions

| Address | Name | Confidence | Role |
|---------|------|------------|------|
| `006598b0` | `SFX_AnimationTick` | likely | Advance SFX animation list per tick |
| `00696770` | `Peep_CollisionTick` | likely | Per-peep collision each tick |
| `006a6cf0` | `Ride_SimulationTick` | likely | Ride car advancement + sound each tick |
| `006b25f0` | `PeepGroup_MovementTick` | likely | PeepGroup pathfinding every 2 ticks |
| `004e3a70` | `ParkScriptVM_SchedulerTick` | confirmed | Secondary park-script VM scheduler every 2 ticks; see [subsystem-parkscript-vm.md](subsystem-parkscript-vm.md) |
| `00649450` | `Person_SimulationTick` | confirmed | Person simulation and shared tail every 8 ticks |
| `006083d0` | `GameTime_UpdateCalendar` | confirmed | FILETIME calendar conversion and ordered day/month/year transition dispatch |
| `004df880` | `Entity_AnimIsComplete` | confirmed | Poll entity animation slot completion |
| `004e09a0` | `Entity_AnimSlotQuery` | confirmed | Read entity animation slot state record |
| `004e0450` | `Entity_AnimTick` | likely | Per-entity animation frame advance + pylon dirty propagation |
| `0064e380` | `Ride_PosInterp` | likely | Per-frame ride visual position interpolation |
| `006b50f0` | `FlyingRide_PeepGroupInterp` | confirmed | Per-frame flying-ride peep group position lerp |
| `0064e270` | `Entity_PosInterp` | likely | Per-frame peep/staff visual position interpolation |
