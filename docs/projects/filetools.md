---
title: FileTools
summary: Overview of the active Avalonia-based desktop inspection tool and its role as the single maintained viewer path.
kind: project
status: active
audience: both
last_verified: 2026-04-07
source_paths:
  - source/OpenTWI.FileTools
  - source/OpenTWI.FileTools/OpenTWI.FileTools.csproj
related:
  - ../reference/supported-formats.md
  - open-twi-legacy.md
---

# FileTools

## Purpose

`OpenTWI.FileTools` is the active desktop inspection tool for archives, textures, models, maps, saves, sound, animation metadata, and sign files.

## Responsibilities

- Browse the original game data and WAD contents.
- Preview supported file types.
- Export or inspect selected assets where helpers exist.
- Act as the maintained desktop viewer path instead of parallel editor experiments.

## Entry Points

- `source/OpenTWI.FileTools/MainWindow.axaml`
- `source/OpenTWI.FileTools/MainWindow.PreviewRouting.cs`
- `source/OpenTWI.FileTools/MainWindow.Previews.cs`

## Dependencies

- `source/OpenTWI.Files/OpenTWI.Files.csproj`
- Avalonia 11 packages

## Build / Test

```bash
dotnet build source/OpenTWI.FileTools/OpenTWI.FileTools.csproj
```

## Current State

- FileTools is now the only maintained desktop viewer path.
- SGN preview support has been absorbed into FileTools.
- `source/Archive/OpenTWI.ModKit` is preserved only as a historical experiment and should not receive new feature work unless something genuinely unique must be recovered from it.
