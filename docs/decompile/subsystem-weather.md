---
title: Weather System
summary: Weather entity (type 0xf) struct layout, intensity ramp, lightning/thunder system, and named functions.
kind: reference
status: active
audience: both
last_verified: 2026-12-23
source_paths:
  - OGData/Game.exe
related:
  - index.md
  - subsystem-peep.md
  - subsystem-sound.md
---

# Weather System

> **Scope:** The weather simulation entity (entity type `0xf`) that drives ambient wind sound,
> particle weather effects, and lightning/thunder events.

---

## Overview

The weather system is a single entity of type `0xf` in the entity dispatch table. Its per-frame
tick is `WeatherSystem_Tick` (`00642230`). It drives:
1. **Intensity ramp** — smoothly transitions current intensity toward target
2. **Weather-type particle effects** — heatwave/rain/storm/snow visuals
3. **Lightning/thunder** — timed random intervals with ambient SFX
4. **Wind ambient sound** — volume controlled by intensity percentage

Its constructor is `WeatherSystem_Construct` (`00641420`), and its message receiver
is `WeatherSystem_ReceiveMessage` (`00641f60`). The constructor subscribes the entity
to monthly message `0x0c`.

---

## Entity Struct Layout

All offsets are byte offsets into the weather entity object.

| Offset | Type | Role |
|--------|------|------|
| `+0x14` | int | Scheduled absolute month |
| `+0x18` | int | Scheduled weather type |
| `+0x1c` | int | Scheduled quality/value |
| `+0x20` | int | Scheduled duration |
| `+0x24` | byte | Scheduled-record pending flag |
| `+0x28` | int | Current weather start month |
| `+0x2c` | int | Current weather type |
| `+0x30` | int | Current weather quality/value |
| `+0x34` | int | Current weather duration |
| `+0x38` | byte | Current descriptor active flag |
| `+0x3c` | int | Current quality/value copy consumed by apply/tick logic |
| `+0x44` | int | **Current intensity** — ramps toward target each tick |
| `+0x48` | int | **Target intensity** — set externally to change weather |
| `+0x4c` | byte | **Lightning active flag** — enables lightning/thunder when set |
| `+0x50` | int | Lightning interval countdown — decremented each tick; fires on < 0 |
| `+0x54` | int | Lightning strike count |
| `+0x58` | int | Thunder delay — counts down to 0 before playing thunder SFX |
| `+0x5c`/`+0x60`/`+0x64` | vec3 | Lightning bolt origin position |
| `+0x70` | int | **Weather type** — see table below |

The monthly scheduler uses two five-field records:

| Offset | Role |
|---|---|
| `+0x14/+0x18/+0x1c/+0x20/+0x24` | scheduled month, weather type, value, duration, pending byte |
| `+0x28/+0x2c/+0x30/+0x34/+0x38` | current month, weather type, value, duration, active byte |

## Monthly scheduling

For message `0x0c`, `WeatherSystem_ReceiveMessage` obtains the current absolute month
index through `006089c0`. When it reaches scheduled month `+0x14` and pending byte
`+0x24` is non-zero, it calls `WeatherSystem_ApplyScheduledWeather` (`00642a80`) on
the scheduled record, clears the pending byte, and broadcasts the applied value,
duration, and weather type in that order.

With no pending record it compares signed `currentMonth % 12 + 1` against
`(currentDuration + currentMonth - 1) % 12 + 1`. Once the current value reaches that
end-month value it calls `WeatherSystem_GenerateScheduledWeather` (`00642770`).
Generated weather types 1, 2, 3, and 4 queue advisor response IDs `0x154`, `0x157`,
`0x15b`, and `0x15a` respectively. `WeatherMonthlyCore` ports this receiver order and
signed arithmetic. Its application call remains an explicit receiver dependency and is
implemented separately by `WeatherApplyCore`.

### Schedule generation (`00642770`)

`WeatherScheduleGeneratorCore` ports the generator through `00642962`, including the
Microsoft CRT `rand()` call order. It computes `monthOfYear = absoluteMonth % 12 + 1`,
sets the next scheduled month to `absoluteMonth + 1`, and uses
`monthOfYear % 3` (with zero changed to 3) as the normal-weather duration.

Only duration-3 boundaries can enter the exceptional-weather selection, and only when
the value returned by `00608dc0` is at least `DAT_00a024ec`. That path consumes one
`rand() % 100`, walks four probabilities sequentially, and consumes a second `rand()`
only after a type is selected. Falling back to type 0 consumes one range roll. Every
exceptional type receives duration 3.

The probability address is exactly
`00a024a0 + (monthOfYear / 3) * 0x10`. Consequently December reads
`00a024e0`, `00a024e4`, `00a024e8`, and `00a024ec`; the final address is also the gate
value read earlier. This executable behavior is retained rather than normalized to a
four-season model.

### Applying a descriptor (`00642a80`)

`WeatherApplyCore` ports the descriptor copies and branch order through `00642da4`.
Types 0/other use effect mode 2 with zero target intensity; type 1 first plays sound
`0x3e` and then deliberately falls into that same branch. Type 2 plays `0x41`, uses
effect mode 0 and presentation value `5.0`; type 3 plays `0x47`, also uses the **rain**
quality range and effect mode 0, sets presentation value `4.5`, and enables lightning.
Type 4 plays `0x44`, uses the snow range, effect mode 1 and presentation value `0.8`.

For precipitation branches, a zero quality range produces 100%; otherwise the signed,
wrapping expression is `(quality - minimum) * 100 / (maximum - minimum)`. Target
intensity is `(100 - percentage) * DAT_00a02540 / 100`, with only an upper clamp.
The final factor is `(100 - quality) * 0.01`, clamped to `[0,1]`. The subsequent angle
path calls `ParkMap_NextRandom`, takes its unsigned remainder modulo 90, evaluates
`abs(previousAngle - 45.0 + remainder)`, then applies x87 `FPREM` with divisor 360.0.
`WeatherAngleCore` ports this arithmetic and its position in the call sequence. Audio,
renderer and presentation calls remain explicit environment boundaries.

`WeatherEffectModeCore` separately ports `00642ed0`–`00642f70`. Mode 0 selects external
effect 1 and starts ambient sound `0x21` only when handle `+0x68` is zero. Mode 1 selects
effect 2, then stops and clears an active handle. Mode 2 first clears current intensity
`+0x44`, calls the presentation reset, then stops and clears the handle. Other mode values
only update `+0x6c`.

---

## Weather Type Codes (`+0x70`)

| Value | Type | Render function |
|-------|------|-----------------|
| 0 / other | Normal | `Weather_RenderNormal` (`00550950`) |
| 1 | Heatwave | `Weather_RenderHeatwave` (`00550790`) |
| 2 | Rain | `Weather_RenderRain` (`00550800`) |
| 3 | Storm/lightning | `Weather_RenderStorm` (`005508e0`) |
| 4 | Snow | `Weather_RenderSnow` (`00550870`) |

---

## Intensity Ramp

Each tick:
```c
if (abs(current - target) >= step) {
    current += (target > current) ? +step : -step;  // step = DAT_00a024f0
    clamped = min(current, DAT_00a02540);            // max intensity
}
pct = (current * 100) / DAT_00a02540;
Weather_SetWindIntensity(pct);
```

`WeatherIntensityTickCore` ports the exact prefix at `0064223b`–`006422fe`. A negative
target skips both ramping and rendering. Otherwise the signed wrapping absolute
difference is compared with `DAT_00a024f0`; a full step moves current intensity toward
the target, clamps only the value sent to presentation, and computes wind percentage
from the **unclamped** current field. If the difference is below one step and the target
is zero, effect mode 2 is called before wind is set to zero. Rendering follows unless
the initial target was negative.

`Weather_SetWindIntensity` (`00657200`) plays/adjusts ambient SFX ID `0x21` on `cat_ambient`
(`DAT_00ae0118`) at volume = percentage. Stops SFX when pct ≤ 0.

---

## Lightning / Thunder

When `+0x4c` is set and lightning countdown (`+0x50`) expires:

1. Calls `WeatherLightning_GenerateGeometry` (`00642550`) — compute lightning bolt geometry
2. Calls `Renderer_EnqueueLightningBolt` (`006edc50`) — enqueue the bolt for rendering
3. Decrements thunder delay (`+0x58`); when it hits 0: plays ambient SFX `0x20` on `cat_ambient`
4. Resets interval to random value (`% DAT_00a02530`); emits debug `"LIGHTNING__BZZZZT__"` /
   `"THUNDER__RUMBLE_RUMBLE__"`

`WeatherLightningTickCore` ports `006422fe`–`00642437`. With lightning disabled it
clears strike count `+0x54`, but the thunder delay `+0x58` is still decremented every
tick. On a strike it computes/renders geometry, schedules thunder only when the existing
delay is non-positive, stores the second returned vector at `+0x5c`, increments the
strike count, then consumes a separate ParkMap RNG value for the next lightning
countdown. Thunder plays exactly when the unconditional delay decrement reaches zero.
Renderer dispatch, debug logging and the final sound-device dispatch remain explicit
dependencies; the renderer queue, positional conversion and sound request wrapper are
ported independently.

`WeatherLightningGeometryCore` ports `00642550`–`006426f6`. The function reads map
logical width and height from `DAT_00a2abe4` and `DAT_00a2ac44` as unsigned DWORDs,
multiplies both by `10.0f`, then consumes four `ParkMap_NextRandom` values in ground-X,
ground-Z, upper-X, upper-Z order. Each value is masked with `0x3fffffff` and scaled by
`2^-30`. The ground point begins at Y=0 over the full map extent; the upper point is
offset by `[-50,50)` on X/Z and fixed at Y=300. The upper point is computed before the
ground X/Z coordinates are clamped to `[1, mapExtent]`, so it may remain outside the
map. The third stack argument passed by `WeatherSystem_Tick` is the current thunder
delay, but the callee never reads it. Focused tests cover unsigned dimensions, masking,
call order, post-endpoint clamping, and this unused argument.

A strike therefore consumes four geometry RNG values unconditionally, a fifth only
when a new thunder delay is scheduled, and one final value for the next lightning
countdown. `WeatherTickCore` composes the intensity/render prefix, lightning/thunder
block, and reset suffix in executable order across `0064223b`–`006424a5`. It remains
an isolated simulation core and is not connected to the Godot runtime.

### Renderer lightning queue (`006edc50`)

`LightningRenderQueueCore` ports `Renderer_EnqueueLightningBolt` at
`006edc50`–`006edd7e`. The renderer singleton holds a maximum of 16 entries at
object `+0x3008`, with stride `0x30`, and the signed entry count at `+0x3308`.
When the count is already at least 16, the function returns success without changing
state or reading the timestamp counter.

For an accepted entry it writes the two input vectors at `+0x00` and `+0x0c`, the
signed lifetime from `DAT_00a02534` at `+0x24`, and a visual seed at `+0x2c`. A zero
seed flag writes zero; any non-zero flag reads the low DWORD of `RDTSC` through
`007070a0` and forces bit 0 to one. DWORD `+0x28` is not written. It then stores
`start - end` at `+0x18`, normalizes it using the executable's Z², Y², X² accumulation
order, leaves a zero-length vector unchanged, and increments the count last.

The consumer at `006ec4c0` confirms that `+0x24` is a millisecond lifetime: it is
decremented by the renderer frame delta, and expired entries are removed by copying
the final active `0x30`-byte entry over them. The visual seed is used only by the
renderer path. This queue core remains disconnected from Godot; the weather tick keeps
an explicit presentation boundary named `QueueLightningBolt006edc50`.

### Renderer lightning queue consumer (`006ec4c0`)

`LightningRenderQueueConsumerCore` ports the queue-management and visual-state prefix
at `006ec4c0`–`006ec64d`, while retaining the final graphics work as the explicit
`006ec260` boundary. When renderer `+0x04` is non-zero, the function first calls
`006ec3a0` and returns zero without touching the queue if that guard fails. It then
walks entries from `count - 1` down to zero, subtracting `renderer+0x9d9c` from each
signed lifetime. Entries at or below zero decrement `+0x3308` and copy all 12 DWORDs
from the former final active entry when the expired index differs from it; the copied
entry is not revisited in that pass.

For a live entry, `+0x9da0` receives the current index. A zero visual seed reads RDTSC
into `+0xa198`, writes `-1` to `+0xa19c`, and clears `+0xa1a0`. A non-zero seed instead
writes `+0xa198`, evaluates signed `(lifetime % 500) * 0.002` against `0.9`, uses x87
and `__ftol` to derive a brightness adjustment, adds `rand() & 0x3f`, packs the result
into `+0xa19c`, and sets `+0xa1a0` to 4. It calls `006ec260(end, start)` and returns
zero immediately on failure, preserving all mutations already made. The x87 conversion
and all graphics calls remain explicit dependencies; no Godot connection exists.

### Thunder positional sound (`006423fb`)

When thunder delay reaches zero, `WeatherSystem_Tick` converts saved position Z, Y,
then X through MSVC `__ftol` (`0086fab0`). That helper temporarily selects x87
round-toward-zero, stores a signed 64-bit integer, and the caller passes only EAX — the
low DWORD — to `Sound_PlayAtPos` (`00652860`). It then loads `cat_ambient` from
`DAT_00ae0118` and requests sound ID `0x20` with dispatch parameter zero.

`WeatherThunderSoundCore` preserves the truncation, low-DWORD behavior, category read,
sound ID and final argument order. `SoundPlayAtPositionCore` separately ports
`00652860`–`006528e7`: it returns zero unless `DAT_00adf07c`, `DAT_00adf088`, and the
sound ID are all non-zero; otherwise it constructs the original 0x1c-byte request with
vtable `0093ed3c`, category handle, sound ID, integer coordinates converted back to
float, and a zero tail DWORD. It returns the result of sound-device virtual method
`+0x08`. The device dispatch remains disconnected from Godot.

The final reset branch (`00642437`–`006424a5`) runs only when `DAT_009d5278 == 1`.
`WeatherResetTickCore` saves the current descriptor, clears current intensity, saves the
target, applies `{month=0,type=0,value=80,duration=2,active=1}`, clears the global flag,
reapplies the saved descriptor with active byte forced to 1, then restores the original
target intensity after both application calls.

### Lightning visual renderer

The renderer-only bolt path is now represented as isolated cores, without any Godot
call path:

1. `006ec4c0` mutates the descending queue and establishes `+a198/+a19c/+a1a0`.
   Its seeded brightness branch (`006ec572`–`006ec5f3`) uses signed `lifetime % 500`,
   the original x87 constants, `__ftol` truncation and one CRT `rand() & 0x3f`.
2. `006ec260` selects the optional frame UV rectangle, requests renderer state through
   `006c1960`, resets depth zero, generates branches, emits the terminal null-start
   primitive, then flushes and finishes renderer work. An allocation refusal returns
   success without resetting the branch state.
3. `006eb8b0` advances the shared visual RNG five times. It chooses a signed `% 3`
   orthogonal construction, maintains signed `% 0x1fff`, and carries the original
   zero-over-zero cross contribution rather than substituting a generic vector helper.
4. `006ebd10` always invokes that point helper, consumes one gate draw and one final
   threshold draw, recursively splits only when `(draw & 0x1ff) < 9` with signed depth
   below the cap, and visits final segments `point→second` then `first→point`.
5. `006eaf60` owns the per-depth ribbon accumulator. Its external transform and final
   `006c24d0` submission stay injectable renderer boundaries; state mutation, count
   increment, zero-length exits, UV layout and failure propagation are isolated.

The old hardware buffer allocator/index helper remains an explicit environment boundary.
It is visual presentation only and is deliberately not connected to the Godot runtime.

---

## OpenTPI park weather

`scripts/Runtime/Rendering/Weather/ParkWeather.cs` (`LevelLoader.SetWeather`)
shows clear, rain, storm or snow over a park with OpenTPI's own particles, bolts,
light and fog, plays rain (global ambient event 33) and thunder (event 32), and
strikes every 4 to 11 s in a storm. It is presentation only: it is not driven by
the native scheduler or simulation core above. The debug menu (Weather tab) calls
it today; game events are to use the same call.

---

## Key Globals

| Address | Role |
|---------|------|
| `DAT_00a024a0 + (monthOfYear / 3) * 0x10` | Four sequential exceptional-weather probabilities |
| `DAT_00a024ec` | `00608dc0` gate; also December's fourth probability because of the executable indexing |
| `DAT_00a024f0` | Intensity ramp step size per tick |
| `DAT_00a02504`/`DAT_00a02508` | Normal quality maximum/minimum (exclusive maximum) |
| `DAT_00a0250c`/`DAT_00a02510` | Heatwave quality maximum/minimum |
| `DAT_00a02514`/`DAT_00a02518` | Snow quality minimum/maximum |
| `DAT_00a0251c`/`DAT_00a02520` | Rain quality minimum/maximum |
| `DAT_00a02524`/`DAT_00a02528` | Storm/lightning quality minimum/maximum |
| `DAT_00a02540` | Maximum intensity value |
| `DAT_00a0252c` | Lightning interval decrement per tick |
| `DAT_00a02530` | Lightning interval modulo (randomised period) |
| `DAT_00a02534` | Lightning renderer-queue lifetime in milliseconds |
| `DAT_00a02538` | Thunder delay base |
| `DAT_00a0253c` | Thunder delay modulo |
| `DAT_009d5278` | Reset flag — when set, resets intensity to 0 and re-triggers |
| `DAT_00a2abe4`/`DAT_00a2ac44` | Unsigned logical map width/height consumed by lightning geometry |

---

## Named Functions

| Address | Name | Confidence | Role |
|---------|------|------------|------|
| `00642230` | `WeatherSystem_Tick` | confirmed | Entity type 0xf per-frame handler; complete body composed by `WeatherTickCore` |
| `00641420` | `WeatherSystem_Construct` | confirmed | Construct type-`0xf` entity and subscribe to monthly message `0x0c` |
| `00641f60` | `WeatherSystem_ReceiveMessage` | confirmed | Apply/generate scheduled weather on monthly message |
| `00642770` | `WeatherSystem_GenerateScheduledWeather` | confirmed | Seasonal probability/RNG state machine filling the scheduled record |
| `00642a80` | `WeatherSystem_ApplyScheduledWeather` | confirmed | Copy scheduled record and apply audio/particles/intensity/lightning state; arithmetic/orchestration ported by `WeatherApplyCore` |
| `00642ed0` | `WeatherSystem_SetEffectMode` | confirmed | Select rain/snow/normal presentation mode and manage ambient sound handle `+0x68` |
| `00657200` | `Weather_SetWindIntensity` | confirmed | Play/adjust ambient wind SFX 0x21 at given 0–100% volume |
| `00550790` | `Weather_RenderHeatwave` | confirmed | Enable emitter `0x52`, select config 0 / resource `0x157` |
| `00550800` | `Weather_RenderRain` | confirmed | Enable emitter `0x52`, select config 1 / resource `0x158` |
| `00550870` | `Weather_RenderSnow` | confirmed | Enable emitter `0x52`, select config 2 / resource `0x159` |
| `005508e0` | `Weather_RenderStorm` | confirmed | Enable emitter `0x52`, select config 3 / resource `0x15a` |
| `00550950` | `Weather_RenderNormal` | confirmed | Disable emitter `0x52` |
| `00642550` | `WeatherLightning_GenerateGeometry` | confirmed | Four-RNG ground/upper lightning point generator; exact arithmetic ported |
| `006edc50` | `Renderer_EnqueueLightningBolt` | confirmed | Append one normalized bolt to the renderer's 16-entry queue |
| `006ec4c0` | `Renderer_ConsumeLightningQueue` | confirmed | Descending lifetime update, expiry compaction, visual-state setup, and `006ec260` dispatch |
| `006ec260` | `Renderer_RenderLightningBolt` | confirmed | Renderer allocation, UV setup, recursive branch dispatch, terminal segment, flush and finish |
| `006eb8b0` | `Renderer_GenerateLightningBranchPoint` | confirmed | Five-draw visual-RNG midpoint perturbation helper |
| `006ebd10` | `Renderer_GenerateLightningBranches` | confirmed | Recursive visual bolt-segment generator |
| `006eaf60` | `Renderer_AccumulateLightningPrimitive` | confirmed | Per-depth ribbon accumulator and `006c24d0` submit boundary |
| `006c24d0` | `Renderer_SubmitLightningRibbon` | confirmed | Capacity-guarded vertex/index renderer helper |
| `00652860` | `Sound_PlayAtPos` | confirmed | Guarded 0x1c-byte positioned category-sound request dispatched through device vtable `+0x08` |
| `007070a0` | `CPU_ReadTimestampCounterLow` | confirmed | Return low DWORD of `RDTSC`; used as an optional visual seed |
