---
title: Godot Runtime
summary: Overview of the primary implementation path built on Godot 4 and C# at the repository root.
kind: project
status: active
audience: both
last_verified: 2026-04-14
source_paths:
  - OpenTPGodot.csproj
  - scripts/App
  - scripts/Runtime
  - scenes/main.tscn
related:
  - ../concepts/rendering-order.md
  - ../concepts/level-loading.md
---

# Godot Runtime

## Purpose

`OpenTPGodot.csproj` is the primary runtime for this repo. It is the preferred place for rendering, level loading, runtime animation, sign work, and gameplay-facing implementation.

## Responsibilities

- Bootstrap the original game data through `TpiLoader`.
- Load theme levels and spawn scene geometry.
- Bind animations, signs, camera limits, skybox, and UI overlays.
- Expose stable runtime module contracts so post-load systems do not depend on the full loader type.
- Route load-time category/WAD installation and post-load interactor binding through dedicated helper services.
- Consume `OpenTWI.Files` parsers without duplicating format logic.

## Entry Points

- `scripts/App/Main.cs`
- `scripts/Runtime/Loading/LevelLoader.cs`
- `scripts/Runtime/Loading/Installers`
- `scripts/Runtime/Modules/LevelRuntimeContracts.cs`
- `scenes/main.tscn`

## Dependencies

- `source/OpenTWI.Files/OpenTWI.Files.csproj`
- original game data under `OGData/Data` or `OPENTPI_DATA`

## Build / Test

```bash
dotnet build OpenTPGodot.csproj
```

## Current State

- Folder layout is subsystem-first under `scripts/App` and `scripts/Runtime`.
- `LevelLoader` remains the orchestration hub for one-shot level assembly.
- Install-time WAD/category logic and interactor binding are now explicit top-level helpers instead of private loader-only recursion.
- Post-load runtime behavior now routes through explicit clock, animation, and terrain module contracts.
- This is the implementation path canonical docs should optimize around.
