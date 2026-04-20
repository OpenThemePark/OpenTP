---
title: FileTools
summary: Overview of the active Avalonia-based desktop inspection tool and its role as the single maintained viewer path.
kind: project
status: active
audience: both
last_verified: 2026-04-14
source_paths:
  - source/OpenTP.FileTools
  - source/OpenTP.FileTools/OpenTP.FileTools.csproj
related:
  - ../reference/supported-formats.md
---

# FileTools

## Purpose

`OpenTP.FileTools` is the active desktop inspection tool for archives, textures, models, maps, saves, sound, animation metadata, sign files, and particle libraries.

## Responsibilities

- Browse the original game data and WAD contents.
- Preview supported file types.
- Provide structured inspection UIs for formats whose semantics are still being reverse-engineered.
- Export or inspect selected assets where helpers exist.
- Act as the maintained desktop viewer path instead of parallel editor experiments.

## Entry Points

- `source/OpenTP.FileTools/MainWindow.axaml`
- `source/OpenTP.FileTools/MainWindow.PreviewRouting.cs`
- `source/OpenTP.FileTools/MainWindow.Previews.cs`

## Dependencies

- `source/OpenTP.Files/OpenTP.Files.csproj`
- Avalonia 11 packages

## Build / Test

```bash
dotnet build source/OpenTP.FileTools/OpenTP.FileTools.csproj
```

## Current State

- FileTools is now the only maintained desktop viewer path.
- SGN preview support has been absorbed into FileTools.
- `.plb` particle libraries now open in a structured inspector with palette-driven visuals plus control-word and raw-record inspection, instead of a plain text dump.
- `source/Archive/OpenTWI.ModKit` is preserved only as a historical experiment and should not receive new feature work unless something genuinely unique must be recovered from it.
