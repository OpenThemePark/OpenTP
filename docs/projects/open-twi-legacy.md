---
title: Legacy OpenTWI
summary: Documents the legacy runtime project that remains in-tree for reference but is no longer the preferred implementation path.
kind: project
status: archived-secondary
audience: both
last_verified: 2026-04-07
source_paths:
  - source/OpenTWI
  - source/OpenTWI/OpenTWI.csproj
related:
  - godot-runtime.md
---

# Legacy OpenTWI

## Purpose

`source/OpenTWI` is a legacy runtime path retained for reference, experimentation, and code reuse opportunities. It is not the preferred place for new feature work.

## Responsibilities

- Preserve older renderer/runtime code that may still be informative.
- Provide a reference implementation for subsystems that have not yet been ported or rethought in Godot.

## Entry Points

- `source/OpenTWI/Program.cs`
- `source/OpenTWI/Client`
- `source/OpenTWI/Render`
- `source/OpenTWI/VM`

## Dependencies

- `source/OpenTWI.Files/OpenTWI.Files.csproj`
- Veldrid and related desktop/runtime packages

## Build / Test

```bash
dotnet build source/OpenTWI/OpenTWI.csproj
```

## Current State

- The project stays in-tree and buildable, but its role is reference-first.
- Canonical docs should point to Godot runtime behavior first and mention this project only when a legacy implementation detail matters.
