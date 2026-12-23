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

## Font previews

Select a `.ttf` or `.otf` on disk or inside a WAD to render its actual typeface without installing it. The preview includes family name, glyph count, alphabet, numbers, accents and sample text at 16/24/36/48 px, with the existing zoom and PNG export controls. Missing glyphs remain those of the source font (no system-font substitution). Real `fonts.wad` TTF entries are exercised by `tools/ModelThumbnailCheck`.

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
- RSE previews expose raw operand words/tags, offsets, byte hashes and proven GETTIME/RAND/timer semantics with limited-coverage warnings; previewing does not execute scripts. See [native evidence previews](filetools-native-evidence.md).
- Native HMP caches are identified separately from animation HMPs and expose dimensions, section offsets, byte tables and histograms; runtime owner/placement binding remains unknown.
- SAM Tree/Text inspection includes literal-reference links to actual sibling assets, with separate labels for same-package companions and explicit unresolved states. Mesh/script/cache clicks reuse Back/history. See [SAM related-file navigation](filetools-sam-references.md).
- SDT track Play now uses in-process SDL2/mpg123 with Stop, replay and progress, replacing external-player launch. Native queue completion and actual GUI interactions were verified silently; hardware audibility remains unverified. See [integrated audio playback](filetools-audio-playback.md).
- SGN preview support has been absorbed into FileTools.
- `.plb` particle libraries now open in a structured inspector with palette-driven visuals plus control-word and raw-record inspection, instead of a plain text dump.
- `source/Archive/OpenTWI.ModKit` is preserved only as a historical experiment and should not receive new feature work unless something genuinely unique must be recovered from it.
