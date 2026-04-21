---
title: Current State
summary: Cross-project snapshot of what is implemented, what is partial, and which implementation paths are active.
kind: summary
status: active
audience: both
last_verified: 2026-04-21
source_paths:
  - scripts/App/Main.cs
  - scripts/Runtime/Loading/LevelLoader.cs
  - source/OpenTP.Files
  - source/OpenTP.FileTools
related:
  - ../index.md
  - page-catalog.md
  - ../reference/supported-formats.md
---

# Current State

OpenTP currently has one primary runtime path and one primary desktop inspection tool:

- Primary runtime: the Godot 4 C# project at repo root.
- Primary parser library: `source/OpenTP.Files`.
- Primary desktop inspection tool: `source/OpenTP.FileTools`.
- Archived editor experiment: `source/Archive/OpenTWI.ModKit`.

## Implemented

- Level bootstrapping through `Main` and `LevelLoader`.
- Runtime-facing clock, animation, and terrain interactions now sit behind explicit module contracts so UI and interaction systems no longer need the full loader type for post-load work.
- Level category scans, per-WAD installation, runtime attachment wiring, and interactor binding now live in dedicated helper classes, with `LevelLoader` acting as the stable load-time façade.
- Terrain perimeter loading from `terrain.wad` plus `base.map` tile classification.
- Terrain height now comes from the baked corner grid embedded in `terrain/base.MD2` via the shared `OpenTP.TerrainHeightField` parser, while `base.lnd` remains only partially decoded on the runtime side.
- Tile-floor rendering now uses fixed theme-to-default-texture bindings for the supported park themes instead of a single shared fallback probe.
- The real ground layer now emits one runtime tile instance per `base.map` cell instead of one merged floor mesh, which enables per-tile brightness control.
- Floor tiles now read their 4 corner heights directly from the parsed `base.MD2` heightfield, so the ownership/ground underlay follows authored cliffs and slopes instead of staying perfectly flat.
- Path overlays, tile-center queries, cursor projection, and placed-object Y now reuse those same stored floor heights instead of a separate flat or mesh-sampled terrain path.
- Path and entrance tiles now keep their terrain underlay so the park entrance no longer leaves a floor gap beneath overlaid path surfaces.
- Shared texture caching with override precedence.
- Obstacle, feature, ride, shop, and fixed-layout loading paths in `LevelLoader` partials.
- Shared MD2 mesh transform composition for runtime model spawning.
- Runtime MD2 hierarchy composition now supports both translation-only child links and parent-basis child links, depending on the asset's mesh-attachment pattern.
- Hidden MD2 helper nodes are collapsed into visible mesh locals during parsing, and transform-track playback now uses helper-collapsed local bases directly instead of the static spawn sanitizer path.
- Base MD2 parsing now tolerates unresolved material frame offsets instead of failing the whole mesh load, which allows advisor-style assets with sentinel material entries to open in FileTools.
- Mixed-origin ride models now normalize corner-based `base...` footprint roots against center-based sibling meshes during spawn.
- Near-corner footprint roots with centered child-body meshes now use the same recentering path, which fixes offset kiosk/shop assets such as `drinks`.
- Footprint-root matching now also handles shop bases whose name merely contains `base` and whose flat footprint occupies a non-positive single quadrant, which fixes water kiosk variants such as `costshop` / `brolly` without a bespoke rule.
- Static ride-body meshes inside articulated hierarchies now keep authored 90°/quarter-turn local bases during spawn. The shared static-basis sanitizer is restricted to roots and helper-collapsed meshes, so FileTools and the runtime stay aligned without flattening visible child bodies.
- Multi-root assemblies that share one authored quarter-turn basis now keep that basis across the whole root family. This fixes gate-style features where sparks, locks, and support meshes were being split apart by partial basis cleanup.
- Supplemental meshes can be anchored through a full transform delta when the asset set provides a stable attachment point, instead of using position-only snapping.
- Park HUD ride previews now prefer authored paired `p...` preview families when present, so tracked rides can show their compact showcase model instead of the full in-park assembly.
- If a ride ships multiple paired `p...` preview families, Park HUD now prefers the exact ride-name preview and skips numbered alternates such as `pwalrus2`.
- SGN sign rendering now groups split sign families such as `sign1` / `sign2`, spans rendered text across the combined sign width, and runs in Park HUD previews as well as the main park scene.
- Compact animation parsing and playback for supported MD2 companion layouts.
- Companion animation files can now queue against base meshes that appear later in `qickload.txt`, instead of requiring the base mesh to have spawned first.
- `m`-suffix compact animation companions now loop as idle animations during runtime playback.
- Transform-track compact animations now use authored track ranges for loop/seek timing, avoiding long static holds at the end of short motion clips.
- HMP and RSE parsing, with runtime animation/VM integration paths present. The wIntro camera.RSE intro sequence has been fully decoded: `EVENT 5, 1, X` triggers TPDialog speech (dialog_id → speechHD.SDT entry); `EVENT 2, N, dur` advances named camera path nodes.
- RSE decoding and interpreter semantics now live in shared `OpenTP.Files` types (`RseProgram`, `RseMachine`) instead of only inside the Godot node wrapper, and the repo now has dedicated parser/VM regression tests plus a small real-asset `.RSE` corpus.
- HMP-only feature asset sets now bind through the same runtime controller path as RSE-backed features, so multi-part feature animations load completely and idle-loop by default.
- Fixed feature assets now auto-play their bound compact animations in the main park view by default, matching the expected always-animated showcase behavior.
- Placeable-object SAM loading now inherits category-folder defaults from top-level files such as `Rides.sam` and `Shops.sam`, matching the structure used by the original game data.
- Placement-time compact construct animations are now partially reconstructed: `c`-suffix companions such as `rock_mc` bind as finished-by-default build clips and can be rewound for one-shot play when an object is placed.
- Animation bind failures and unresolved texture-swap companions now leave diagnostic metadata nodes that the debug inspector lists by animation file name.
- Right-click object interaction now includes a dedicated `[DEBUG] Animations` window for per-object animation control and richer runtime diagnostics.
- The F1 debug menu now includes a dedicated Advisor tab that previews `global/Advisor`, lists advisor compact companion animations, and lets us play/stop/seek those states without leaving the game.
- FileTools previews for mesh, texture, text, map, save, sound, HMP, RSE, SGN, and PLB files. The PLB path now uses a structured particle inspector with palette-driven visuals and per-record word inspection, and the RSE preview shows a full annotated disassembly instead of raw hex words.
- TPC/FPC sprite decoding now uses the verified row-packed Bullfrog run-length variant instead of the earlier PackBits assumption, which fixes gardener-style sprite sheets that previously rendered as horizontal stripe noise.
- Runtime and loader sprite consumers now auto-composite matching `.fpc` companion frames on top of `.tpc` body frames when both are present.
- The repo now has an Astro-based docs site in `docs-site/` that renders the canonical markdown under `docs/`, plus a validation script that checks frontmatter and section coverage before site builds.
- Canonical format docs for `WAD`, `FSH/FSHPI`, `MD2`, `HMP`, and `RSE` are now split into dedicated pages instead of one shared render-assets overview.
- The canonical docs set now includes a dedicated runtime roadmap that prioritizes mesh correctness, animation parity, and RSE behavior over lower-priority format expansion.
- The repo-backed `OpenTP` Ghidra project plus the `tools/ghidra/` scripts are now the authoritative reverse-engineering path for reproducible executable-side verification.
- Sequential music playback from level `musichd.sdt` archives via `MusicPlayer` component (ffmpeg-based MP2→WAV conversion).
- Parsers for the currently supported formats listed in [supported formats](../reference/supported-formats.md).

## Partial

- Ground/floor texturing now has theme-specific default tile bindings, but it is still not a full procedural terrain recreation.
- Runtime terrain height uses the confirmed `base.MD2` corner grid, but the exact original diagonal split semantics and full cell-flag naming are still not completely documented.
- SGN sign support is parsed and attached in both park and preview views, but full in-game sign text parity is not complete and the current runtime still uses a temporary debug text string.
- ESP, LND, OMP, and some save/state-related formats are only partially understood or partially integrated.
- Sprite frame decoding and basic composition are now working, but full `.esp` animation semantics and the exact original TPC/FPC naming intent are still being refined.

## Missing

- Full Bullfrog font (`.bf4`) implementation.
- Full procedural terrain texture recreation from `base.lnd` and related control textures.
- Complete coaster/material/video format support for `.cos`, `.mtr`, `.tgq`, and full particle runtime playback beyond `.plb` parsing.
- Music progression tied to player movement and park state (currently plays sequentially by track name only).
- A more polished public docs theme and deployment path for the new Astro site.

## Active Structure

- `scripts/App` contains scene bootstrapping and one-shot intro flow.
- `scripts/Runtime/Loading` contains `LevelLoader` and closely related load/bind helpers, including `MusicPlayer`.
- `scripts/Runtime/Loading/Installers` contains load-time installer services used by `LevelLoader`.
- `scripts/Runtime/Modules` contains shared runtime module contracts that separate post-load systems from the loader itself.
- `scripts/Runtime/Rendering`, `Animation`, `UI`, `Data`, and `VM` group the runtime by subsystem.
- `source/OpenTP.Files/Formats` is the parser home; `Public` remains the outward-facing wrapper layer.
- `source/OpenTP.FileTools` is the only active desktop inspection tool path.
- `docs-site/` is the generated documentation web front end for the canonical markdown tree.

## Update Rule

When a new feature lands or a file format understanding changes:

- update the affected canonical page,
- update [supported formats](../reference/supported-formats.md) if support status changed,
- update [page catalog](page-catalog.md),
- update this page if the overall project state changed.
