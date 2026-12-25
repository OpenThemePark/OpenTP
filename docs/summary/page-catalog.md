---
title: Page Catalog
summary: One-line index of maintained canonical docs.
kind: summary
status: active
audience: both
last_verified: 2026-12-24
source_paths:
  - docs
related:
  - ../index.md
  - current-state.md
---

# Page Catalog

## Canonical Pages

| Page | Kind | Status | Freshness | Summary |
|---|---|---|---|---|
| [index.md](../index.md) | index | active | 2026-04-07 | Canonical docs entrypoint. |
| [summary/current-state.md](current-state.md) | summary | active | 2026-12-24 | Cross-project implementation snapshot. UiText BFST parser + UiString constants added. Research Lab dialog implemented from ResearchScreen_Open (0x00575570). Game data folders and setup wizard. Management windows. |
| [summary/progress.md](progress.md) | summary | active | 2026-12-24 | One row per gameplay topic: what works, what is missing, how it is checked. |
| [summary/sub-agent-roster.md](sub-agent-roster.md) | summary | active | 2026-04-14 | Reusable delegation roles for recurring OpenTP work. |
| [summary/page-catalog.md](page-catalog.md) | summary | active | 2026-04-19 | This catalog of maintained and archived pages. |
| [reference/supported-formats.md](../reference/supported-formats.md) | reference | active | 2026-12-22 | Parser/viewer/runtime support matrix with current sprite runtime/FileTools status. |
| [concepts/rendering-order.md](../concepts/rendering-order.md) | concept | active | 2026-12-23 | Render/load order for level objects and visual systems. |
| [concepts/level-loading.md](../concepts/level-loading.md) | concept | active | 2026-12-22 | Level directory structure, terrain height/texturing roles, terrain-snapped per-tile floor rendering, tile-floor theme mapping, loader responsibilities, runtime module boundaries, and installer helpers. |
| [concepts/animation-system.md](../concepts/animation-system.md) | concept | active | 2026-12-23 | M-file, route following, HMP, RSE, texture-swap, bind diagnostics, and runtime animation inspection tools. |
| [concepts/pad-controls.md](../concepts/pad-controls.md) | concept | partial | 2026-12-25 | Pad rules of the park windows, and the Objectives and Challenges bindings. |
| [concepts/sign-rendering.md](../concepts/sign-rendering.md) | concept | partial | 2026-12-22 | SGN loading, layout hints, and park/Park HUD sign application status. |
| [concepts/reverse-engineering.md](../concepts/reverse-engineering.md) | concept | active | 2026-04-07 | How decompilation findings are used and where they remain uncertain. |
| [decompile/subsystem-renderer.md](../decompile/subsystem-renderer.md) | reference | active | 2026-12-22 | Native transparency rules (texture alpha classes, state words, draw order) and the three Godot surface materials. |
| [decompile/subsystem-challenges.md](../decompile/subsystem-challenges.md) | reference | active | 2026-12-24 | Challenge trigger, offer, preparation, run, win and fail tests in Game.exe, with addresses. |
| [decompile/subsystem-parkmap.md](../decompile/subsystem-parkmap.md) | reference | active | 2026-12-25 | ParkMap block (0x1EAB90 bytes): tile grid (A), path nodes (B), MapEffect array (C, 5-short/cell), effect template table; Section D = Ride Rating Summary Cache; terrain height system; placed-object ground conform; ride queues; 40+ named functions. |
| [decompile/subsystem-peep.md](../decompile/subsystem-peep.md) | reference | active | 2026-12-23 | Peep struct (0xAC stride), PeepGroup AI (9-state machine), entity table, staff slot layout, hiring pool, Hire Staff screen and placement, and tick functions. |
| [decompile/subsystem-visitor-arrival.md](../decompile/subsystem-visitor-arrival.md) | reference | active | 2026-12-25 | Arrival, spawn, gate admission, walking, riding and leaving of visitors, their walk pace, thoughts, voices and card; what is ported and how the runtime runs it. |
| [decompile/subsystem-economy-advisor.md](../decompile/subsystem-economy-advisor.md) | reference | active | 2026-12-23 | Bank/admission/loan fields, account setup, spending, resale and money label rules, authored economy constants, advisor message layout, and confirmed eight-slot priority queue. |
| [decompile/subsystem-research.md](../decompile/subsystem-research.md) | reference | active | 2026-04-27 | Research tick state machine, struct layout, progress/fatigue/salary model, 9 named sub-functions; Research Lab entity (type 0xe), project sub-struct, ride unlock table; UITEXT string loader (`UIText_GetString` `00500f60`), all 31 .str table slots, Research Lab UI screen with full UITEXT index map (0x11D–0x126). |
| [decompile/subsystem-ride.md](../decompile/subsystem-ride.md) | reference | active | 2026-12-22 | Ride struct (linked list), seat array, effect nodes, stall entity (type 3) struct, status panels and script variables, and simulation/render tick functions. |
| [decompile/subsystem-weather.md](../decompile/subsystem-weather.md) | reference | active | 2026-12-23 | Weather entity (type 0xf): intensity ramp, weather types, lightning/thunder system, wind SFX, and 8 named functions. |
| [decompile/subsystem-kart.md](../decompile/subsystem-kart.md) | reference | active | 2026-12-23 | Vehicle system for karts, water and arena rides: layouts, the ported arena simulation and BUMP, save chunks, named functions. |
| [decompile/subsystem-sign.md](../decompile/subsystem-sign.md) | reference | active | 2026-12-23 | Ride sign rendering: GDI text → sign1.tga/sign2.tga texture slots, .sgn pre-rendered image cache, Data\Fonts directory, and ride asset table. |
| [decompile/subsystem-flyingride.md](../decompile/subsystem-flyingride.md) | reference | active | 2026-04-24 | Flying ride: island simulation struct (0x122c B, 20 peep sub-slots), visual entity (0x74 B), flying mesh (0x5c B), script keywords, and named functions. |
| [decompile/lobby-rendering.md](../decompile/lobby-rendering.md) | reference | active | 2026-12-23 | Lobby islands, native camera states, key-locked park entry and the OpenTPI port. |
| [decompile/park-end.md](../decompile/park-end.md) | reference | active | 2026-12-23 | Native bankruptcy, dismissal and win flow, the end.wad celebration and the OpenTPI port. |
| [decompile/subsystem-coaster.md](../decompile/subsystem-coaster.md) | reference | active | 2026-12-24 | Roller coaster layout, sim tick, car advancement, pylon/cross-section hierarchy, save/load notes and port order. |
| [decompile/subsystem-sound.md](../decompile/subsystem-sound.md) | reference | active | 2026-04-26 | SFX/speech/music asset loading (WAD/SDT/BANK.map), sound category handles, advisor music cue table, animation sequencing, and 10 named functions. |
| [decompile/subsystem-music.md](../decompile/subsystem-music.md) | reference | active | 2026-12-25 | Park music: visitor count to intensity group, weighted track draw, joins, damaged archives. |
| [formats/wad-archives.md](../formats/wad-archives.md) | format | active | 2026-04-19 | WAD archive container structure, loader usage, and FileTools browsing support. |
| [formats/fsh-fshpi-textures.md](../formats/fsh-fshpi-textures.md) | format | active | 2026-12-22 | SHPI texture-family coverage for FSH assets and related runtime/FileTools usage. |
| [formats/md2-models.md](../formats/md2-models.md) | format | active | 2026-12-22 | Bullfrog MD2 mesh, routes and compact animation companion coverage. |
| [formats/hmp-animation.md](../formats/hmp-animation.md) | format | active | 2026-04-19 | HMP animation-state tables and current runtime/FileTools support. |
| [formats/rse-scripts.md](../formats/rse-scripts.md) | format | active | 2026-04-19 | RSE bytecode parser/runtime coverage and current verified semantics. |
| [formats/particle-assets.md](../formats/particle-assets.md) | format | active | 2026-04-14 | PLB particle-library structure, FileTools inspector coverage, and palette-driven visualization notes. |
| [formats/scape-ambient.md](../formats/scape-ambient.md) | format | active | 2026-12-22 | `scape.omp` layout, park river/waterfall/sea sounds, splash particles and runtime adaptations. |
| [formats/sam.md](../formats/sam.md) | format | active | 2026-04-14 | Stable SAM syntax, category-default inheritance, and verified object-metadata semantics. |
| [formats/sound-assets.md](../formats/sound-assets.md) | format | active | 2026-04-07 | SDT, BANK.map, SFX.map, and BFMU support summary. |
| [formats/sign-definition.md](../formats/sign-definition.md) | format | partial | 2026-04-08 | SGN structure plus the current parser/runtime layout hints. |
| [formats/sprite-terrain-save.md](../formats/sprite-terrain-save.md) | format | partial | 2026-12-24 | TPC, FPC, ESP, TPWS, LND, BF4, base.map, and adjacent formats, including the current TPC/FPC interpretation and decode notes. |
| [projects/docs-site.md](../projects/docs-site.md) | project | active | 2026-04-19 | Astro-based generated docs site and markdown/template validation pipeline. |
| [projects/godot-runtime.md](../projects/godot-runtime.md) | project | active | 2026-12-25 | Primary runtime architecture, subsystem map, runtime module contracts, installer/helper structure, park sky, lighting prototype and first person view. Game data folders and setup wizard. |
| [projects/simulation-core.md](../projects/simulation-core.md) | project | active | 2026-12-23 | Address-backed isolated gameplay ports, parity boundary, and rules for later Godot integration. |
| [projects/open-tp-files.md](../projects/open-tp-files.md) | project | active | 2026-04-07 | Parser library structure and extension points. |
| [projects/filetools.md](../projects/filetools.md) | project | active | 2026-04-14 | Active desktop inspection tool, preview architecture, and structured particle inspection support. |
| [projects/runtime-roadmap.md](../projects/runtime-roadmap.md) | project | active | 2026-04-19 | Historical execution roadmap prioritizing mesh correctness, animation parity, and RSE behavior. |
| [projects/roadmap-live-gameplay.md](../projects/roadmap-live-gameplay.md) | project | active | 2026-12-07 | Current restart plan: protect the existing worktree, use direct in-game tests, deliver visible animation and TOUR slices, then connect simulation, progression, visual regression, and release gates. |
| [templates/format-template.md](../templates/format-template.md) | template | active | 2026-04-07 | Canonical format page template. |
| [templates/concept-template.md](../templates/concept-template.md) | template | active | 2026-04-07 | Canonical concept page template. |
| [templates/project-template.md](../templates/project-template.md) | template | active | 2026-04-07 | Canonical project page template. |
