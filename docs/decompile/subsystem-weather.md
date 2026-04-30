---
title: Weather System
summary: Weather entity (type 0xf) struct layout, intensity ramp, lightning/thunder system, and named functions.
kind: reference
status: active
audience: both
last_verified: 2026-04-26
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
2. **Weather-type particle effects** — sun/cloud/rain/storm visuals
3. **Lightning/thunder** — timed random intervals with ambient SFX
4. **Wind ambient sound** — volume controlled by intensity percentage

---

## Entity Struct Layout

All offsets are byte offsets into the weather entity object.

| Offset | Type | Role |
|--------|------|------|
| `+0x28` | int | World position X |
| `+0x2c` | int | World position Y |
| `+0x30` | int | World position Z |
| `+0x34` | int | World position W / extent |
| `+0x44` | int | **Current intensity** — ramps toward target each tick |
| `+0x48` | int | **Target intensity** — set externally to change weather |
| `+0x4c` | byte | **Lightning active flag** — enables lightning/thunder when set |
| `+0x50` | int | Lightning interval countdown — decremented each tick; fires on < 0 |
| `+0x54` | int | Lightning strike count |
| `+0x58` | int | Thunder delay — counts down to 0 before playing thunder SFX |
| `+0x5c`/`+0x60`/`+0x64` | vec3 | Lightning bolt origin position |
| `+0x70` | int | **Weather type** — see table below |

---

## Weather Type Codes (`+0x70`)

| Value | Type | Render function |
|-------|------|-----------------|
| 1 | Sunny | `Weather_RenderSunny` (`00550790`) |
| 2 | Partly cloudy | `Weather_RenderCloudy` (`00550800`) |
| 3 | Storm | `FUN_005508e0` |
| 4 | Rain | `FUN_00550870` |
| else | Overcast / default | `FUN_00550950` |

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

`Weather_SetWindIntensity` (`00657200`) plays/adjusts ambient SFX ID `0x21` on `cat_ambient`
(`DAT_00ae0118`) at volume = percentage. Stops SFX when pct ≤ 0.

---

## Lightning / Thunder

When `+0x4c` is set and lightning countdown (`+0x50`) expires:
1. Calls `FUN_00642550` — compute lightning bolt geometry
2. Calls `FUN_006edc50` — render bolt
3. Decrements thunder delay (`+0x58`); when it hits 0: plays ambient SFX `0x20` on `cat_ambient`
4. Resets interval to random value (`% DAT_00a02530`); emits debug `"LIGHTNING__BZZZZT__"` /
   `"THUNDER__RUMBLE_RUMBLE__"`

---

## Key Globals

| Address | Role |
|---------|------|
| `DAT_00a024f0` | Intensity ramp step size per tick |
| `DAT_00a02540` | Maximum intensity value |
| `DAT_00a0252c` | Lightning interval decrement per tick |
| `DAT_00a02530` | Lightning interval modulo (randomised period) |
| `DAT_00a02534` | Lightning render param |
| `DAT_00a02538` | Thunder delay base |
| `DAT_00a0253c` | Thunder delay modulo |
| `DAT_009d5278` | Reset flag — when set, resets intensity to 0 and re-triggers |

---

## Named Functions

| Address | Name | Confidence | Role |
|---------|------|------------|------|
| `00642230` | `WeatherSystem_Tick` | confirmed | Entity type 0xf per-frame handler |
| `00657200` | `Weather_SetWindIntensity` | confirmed | Play/adjust ambient wind SFX 0x21 at given 0–100% volume |
| `00550790` | `Weather_RenderSunny` | confirmed | Particle emitter 0x52 — sunny sky config |
| `00550800` | `Weather_RenderCloudy` | confirmed | Particle emitter 0x52 — partly cloudy config |
| `00550870` | `FUN_00550870` | suspected | Particle emitter — rain |
| `005508e0` | `FUN_005508e0` | suspected | Particle emitter — storm |
| `00550950` | `FUN_00550950` | suspected | Particle emitter — overcast/default |
| `00642550` | `FUN_00642550` | suspected | Compute lightning bolt origin/geometry |
| `006edc50` | `FUN_006edc50` | suspected | Render lightning bolt |
