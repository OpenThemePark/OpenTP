---
title: Sub-Agent Roster
summary: Reusable delegation roster for recurring OpenTPI engineering tasks.
kind: summary
status: active
audience: both
last_verified: 2026-04-14
source_paths:
  - scripts/Runtime
  - source/OpenTWI.Files
  - source/OpenTWI.FileTools
  - docs
related:
  - ../index.md
  - current-state.md
  - ../projects/godot-runtime.md
---

# Sub-Agent Roster

Use this roster when work is easier to parallelize into narrow, stable responsibilities.

## Core Roles

- `Loader Architect` owns level-loading structure, `LevelLoader` decomposition, and the boundary between one-shot level assembly and long-lived runtime systems.
- `Animation Agent` owns compact animation playback, HMP/RSE integration, animation debug tooling, and any logic that should stay outside `LevelLoader` after load completes.
- `Parser Agent` owns `source/OpenTWI.Files`, format decoding, and parser-to-runtime contract checks.
- `Runtime Systems Agent` owns post-load systems such as time, terrain interaction, gameplay modules, and other runtime services that should not live inside the loader.
- `Docs Steward` keeps canonical docs in sync, especially `docs/concepts/`, `docs/projects/`, `docs/reference/supported-formats.md`, and the summary pages.
- `Validation Agent` runs focused builds, smoke tests, and regression checks after structural refactors.

## Usage Notes

- Prefer one agent per bounded responsibility instead of overlapping investigations.
- Keep loader changes coordinated with the docs steward whenever architecture or support status changes.
- Route animation work to the animation agent even when the code currently lives under `scripts/Runtime/Loading`; the target architecture is service-oriented, not loader-centric.
