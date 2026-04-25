---
title: Page Catalog
summary: One-line index of maintained canonical docs.
kind: summary
status: active
audience: both
last_verified: 2026-04-24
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
| [summary/current-state.md](current-state.md) | summary | active | 2026-04-24 | Cross-project implementation snapshot. Flying ride island sim struct (0x122c) fully mapped; 12 new named functions; staff/GameLoop additions. |
| [summary/sub-agent-roster.md](sub-agent-roster.md) | summary | active | 2026-04-14 | Reusable delegation roles for recurring OpenTP work. |
| [summary/page-catalog.md](page-catalog.md) | summary | active | 2026-04-19 | This catalog of maintained and archived pages. |
| [reference/supported-formats.md](../reference/supported-formats.md) | reference | active | 2026-04-19 | Parser/viewer/runtime support matrix with current sprite runtime/FileTools status. |
| [concepts/rendering-order.md](../concepts/rendering-order.md) | concept | active | 2026-04-07 | Render/load order for level objects and visual systems. |
| [concepts/level-loading.md](../concepts/level-loading.md) | concept | active | 2026-04-14 | Level directory structure, terrain height/texturing roles, terrain-snapped per-tile floor rendering, tile-floor theme mapping, loader responsibilities, runtime module boundaries, and installer helpers. |
| [concepts/animation-system.md](../concepts/animation-system.md) | concept | active | 2026-04-17 | M-file, HMP, RSE, texture-swap, bind diagnostics, and runtime animation inspection tools. |
| [concepts/sign-rendering.md](../concepts/sign-rendering.md) | concept | partial | 2026-04-08 | SGN loading, layout hints, and park/Park HUD sign application status. |
| [concepts/reverse-engineering.md](../concepts/reverse-engineering.md) | concept | active | 2026-04-07 | How decompilation findings are used and where they remain uncertain. |
| [decompile/subsystem-peep.md](../decompile/subsystem-peep.md) | reference | active | 2026-04-24 | Peep struct (0xAC stride), PeepGroup AI (9-state machine), entity table, staff slot layout, and tick functions. |
| [decompile/subsystem-research.md](../decompile/subsystem-research.md) | reference | active | 2026-04-24 | Research tick state machine, struct layout, progress/fatigue/salary model, and 9 named sub-functions. |
| [decompile/subsystem-ride.md](../decompile/subsystem-ride.md) | reference | active | 2026-04-22 | Ride struct (linked list), seat array, effect nodes, and simulation/render tick functions. |
| [decompile/subsystem-kart.md](../decompile/subsystem-kart.md) | reference | active | 2026-04-23 | Kart track struct (stride 0xd0), race state machine, bumper car logic, save/load chunk types, and named functions. |
| [decompile/subsystem-sign.md](../decompile/subsystem-sign.md) | reference | active | 2026-04-25 | Ride sign rendering: GDI text → sign1.tga/sign2.tga texture slots, .sgn pre-rendered image cache, Data\Fonts directory, and ride asset table. |
| [decompile/subsystem-flyingride.md](../decompile/subsystem-flyingride.md) | reference | active | 2026-04-24 | Flying ride: island simulation struct (0x122c B, 20 peep sub-slots), visual entity (0x74 B), flying mesh (0x5c B), script keywords, and named functions. |
| [decompile/subsystem-coaster.md](../decompile/subsystem-coaster.md) | reference | active | 2026-04-24 | Roller coaster layout, sim tick, car advancement, pylon/cross-section hierarchy, and save/load notes. |
| [formats/wad-archives.md](../formats/wad-archives.md) | format | active | 2026-04-19 | WAD archive container structure, loader usage, and FileTools browsing support. |
| [formats/fsh-fshpi-textures.md](../formats/fsh-fshpi-textures.md) | format | active | 2026-04-19 | SHPI texture-family coverage for FSH assets and related runtime/FileTools usage. |
| [formats/md2-models.md](../formats/md2-models.md) | format | active | 2026-04-19 | Bullfrog MD2 mesh and compact animation companion coverage. |
| [formats/hmp-animation.md](../formats/hmp-animation.md) | format | active | 2026-04-19 | HMP animation-state tables and current runtime/FileTools support. |
| [formats/rse-scripts.md](../formats/rse-scripts.md) | format | active | 2026-04-19 | RSE bytecode parser/runtime coverage and current verified semantics. |
| [formats/particle-assets.md](../formats/particle-assets.md) | format | active | 2026-04-14 | PLB particle-library structure, FileTools inspector coverage, and palette-driven visualization notes. |
| [formats/sam.md](../formats/sam.md) | format | active | 2026-04-14 | Stable SAM syntax, category-default inheritance, and verified object-metadata semantics. |
| [formats/sound-assets.md](../formats/sound-assets.md) | format | active | 2026-04-07 | SDT, BANK.map, SFX.map, and BFMU support summary. |
| [formats/sign-definition.md](../formats/sign-definition.md) | format | partial | 2026-04-08 | SGN structure plus the current parser/runtime layout hints. |
| [formats/sprite-terrain-save.md](../formats/sprite-terrain-save.md) | format | partial | 2026-04-19 | TPC, FPC, ESP, TPWS, LND, BF4, base.map, and adjacent formats, including the current TPC/FPC interpretation and decode notes. |
| [projects/docs-site.md](../projects/docs-site.md) | project | active | 2026-04-19 | Astro-based generated docs site and markdown/template validation pipeline. |
| [projects/godot-runtime.md](../projects/godot-runtime.md) | project | active | 2026-04-14 | Primary runtime architecture, subsystem map, runtime module contracts, and installer/helper structure. |
| [projects/open-tp-files.md](../projects/open-tp-files.md) | project | active | 2026-04-07 | Parser library structure and extension points. |
| [projects/filetools.md](../projects/filetools.md) | project | active | 2026-04-14 | Active desktop inspection tool, preview architecture, and structured particle inspection support. |
| [projects/runtime-roadmap.md](../projects/runtime-roadmap.md) | project | active | 2026-04-19 | Practical execution roadmap prioritizing mesh correctness, animation parity, and RSE behavior, including the former standalone RSE plan. |
| [templates/format-template.md](../templates/format-template.md) | template | active | 2026-04-07 | Canonical format page template. |
| [templates/concept-template.md](../templates/concept-template.md) | template | active | 2026-04-07 | Canonical concept page template. |
| [templates/project-template.md](../templates/project-template.md) | template | active | 2026-04-07 | Canonical project page template. |
