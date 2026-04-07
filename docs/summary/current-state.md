---
title: Current State
summary: Cross-project snapshot of what is implemented, what is partial, and which implementation paths are active.
kind: summary
status: active
audience: both
last_verified: 2026-04-07
source_paths:
  - scripts/App/Main.cs
  - scripts/Runtime/Loading/LevelLoader.cs
  - source/OpenTWI.Files
  - source/OpenTWI.FileTools
related:
  - ../index.md
  - page-catalog.md
  - ../reference/supported-formats.md
---

# Current State

OpenTPI currently has one primary runtime path and one primary desktop inspection tool:

- Primary runtime: the Godot 4 C# project at repo root.
- Primary parser library: `source/OpenTWI.Files`.
- Primary desktop inspection tool: `source/OpenTWI.FileTools`.
- Secondary legacy runtime: `source/OpenTWI`.
- Archived editor experiment: `source/Archive/OpenTWI.ModKit`.

## Implemented

- Level bootstrapping through `Main` and `LevelLoader`.
- Terrain perimeter loading from `terrain.wad` plus `base.map` tile classification.
- Shared texture caching with override precedence.
- Obstacle, feature, ride, shop, and fixed-layout loading paths in `LevelLoader` partials.
- Shared MD2 mesh transform composition for runtime model spawning.
- Runtime MD2 hierarchy composition now supports both translation-only child links and parent-basis child links, depending on the asset's mesh-attachment pattern.
- Hidden MD2 helper nodes are collapsed into visible mesh locals during parsing, and transform-track playback now uses helper-collapsed local bases directly instead of the static spawn sanitizer path.
- Mixed-origin ride models now normalize corner-based `base...` footprint roots against center-based sibling meshes during spawn.
- Near-corner footprint roots with centered child-body meshes now use the same recentering path, which fixes offset kiosk/shop assets such as `drinks`.
- Static ride-body meshes inside articulated hierarchies now keep authored 90°/quarter-turn local bases during spawn. The shared static-basis sanitizer is restricted to roots and helper-collapsed meshes, so FileTools and the runtime stay aligned without flattening visible child bodies.
- Multi-root assemblies that share one authored quarter-turn basis now keep that basis across the whole root family. This fixes gate-style features where sparks, locks, and support meshes were being split apart by partial basis cleanup.
- Supplemental meshes can be anchored through a full transform delta when the asset set provides a stable attachment point, instead of using position-only snapping.
- Park HUD ride previews now prefer authored paired `p...` preview families when present, so tracked rides can show their compact showcase model instead of the full in-park assembly.
- Compact animation parsing and playback for supported MD2 companion layouts.
- `m`-suffix compact animation companions now loop as idle animations during runtime playback.
- Transform-track compact animations now use authored track ranges for loop/seek timing, avoiding long static holds at the end of short motion clips.
- HMP and RSE parsing, with runtime animation/VM integration paths present.
- HMP-only feature asset sets now bind through the same runtime controller path as RSE-backed features, so multi-part feature animations load completely and idle-loop by default.
- Fixed feature assets now auto-play their bound compact animations in the main park view by default, matching the expected always-animated showcase behavior.
- FileTools previews for mesh, texture, text, map, save, sound, HMP, RSE, SGN, and PLB files.
- Sequential music playback from level `musichd.sdt` archives via `MusicPlayer` component (ffmpeg-based MP2→WAV conversion).
- Parsers for the currently supported formats listed in [supported formats](../reference/supported-formats.md).

## Partial

- Ground/floor texturing is still placeholder-driven rather than a full procedural terrain recreation.
- SGN sign support is parsed and attached, but full in-game sign text parity is not complete.
- ESP, LND, OMP, and some save/state-related formats are only partially understood or partially integrated.
- `source/OpenTWI` remains buildable legacy code, but it is no longer the preferred implementation path.

## Missing

- Full Bullfrog font (`.bf4`) implementation.
- Full procedural terrain texture recreation from `base.lnd` and related control textures.
- Complete coaster/material/video format support for `.cos`, `.mtr`, `.tgq`, and full particle runtime playback beyond `.plb` parsing.
- Music progression tied to player movement and park state (currently plays sequentially by track name only).
- Strong documentation automation or site generation. The docs are structured for it, but generation is deferred.

## Active Structure

- `scripts/App` contains scene bootstrapping and one-shot intro flow.
- `scripts/Runtime/Loading` contains `LevelLoader` and closely related load/bind helpers, including `MusicPlayer`.
- `scripts/Runtime/Rendering`, `Animation`, `UI`, `Data`, and `VM` group the runtime by subsystem.
- `source/OpenTWI.Files/Formats` is the parser home; `Public` remains the outward-facing wrapper layer.
- `source/OpenTWI.FileTools` is the only active desktop inspection tool path.

## Update Rule

When a new feature lands or a file format understanding changes:

- update the affected canonical page,
- update [supported formats](../reference/supported-formats.md) if support status changed,
- update [page catalog](page-catalog.md),
- update this page if the overall project state changed.
