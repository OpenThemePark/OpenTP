---
title: Godot Runtime
summary: Overview of the primary implementation path built on Godot 4 and C# at the repository root.
kind: project
status: active
audience: both
last_verified: 2026-04-07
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
- Consume `OpenTWI.Files` parsers without duplicating format logic.

## Entry Points

- `scripts/App/Main.cs`
- `scripts/Runtime/Loading/LevelLoader.cs`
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
- `LevelLoader` remains the orchestration hub, but its helpers are split into partials by concern.
- This is the implementation path canonical docs should optimize around.
