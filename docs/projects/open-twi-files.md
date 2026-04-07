---
title: OpenTWI.Files
summary: Overview of the parser library that acts as the shared format layer for runtime and tooling.
kind: project
status: active
audience: both
last_verified: 2026-04-07
source_paths:
  - source/OpenTWI.Files
  - source/OpenTWI.Files/OpenTWI.Files.csproj
related:
  - ../reference/supported-formats.md
  - ../formats/render-assets.md
---

# OpenTWI.Files

## Purpose

`OpenTWI.Files` is the shared parser library for archive, texture, model, sound, save, sign, and settings formats. Runtime and tooling should use it as the main source of binary/text format knowledge.

## Responsibilities

- Parse supported file formats.
- Keep format-family code under `Formats/<Domain>/`.
- Expose stable outward-facing wrappers under `Public/`.
- Avoid scattering binary format logic across runtime or tooling projects.

## Entry Points

- `source/OpenTWI.Files/Formats`
- `source/OpenTWI.Files/Public`

## Dependencies

- Used by `OpenTPGodot.csproj`
- Used by `source/OpenTWI.FileTools/OpenTWI.FileTools.csproj`

## Build / Test

```bash
dotnet build source/OpenTWI.Files/OpenTWI.Files.csproj
```

## Current State

- The SGN parser has been moved into `Formats/Sign/` so parser outliers live under `Formats`.
- The project remains the canonical file-format source for both runtime and tooling.
- Some format families are still partial, but the project structure now matches that reality more clearly.
