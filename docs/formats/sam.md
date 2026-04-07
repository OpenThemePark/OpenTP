---
title: SAM Settings
summary: Stable summary of the plain-text SAM configuration format used for object definitions, level settings, and mission data.
kind: format
status: active
audience: both
last_verified: 2026-04-07
source_paths:
  - source/OpenTWI.Files/Formats/String/SAMParser.cs
  - scripts/Runtime/Data/SamLoader.cs
  - scripts/Runtime/Data/TpiObjectInfo.cs
  - scripts/Runtime/Data/TpiLevelInfo.cs
  - scripts/Runtime/Data/TpiMissionInfo.cs
related:
  - ../concepts/level-loading.md
  - ../reference/supported-formats.md
---

# SAM Settings

## Overview

SAM files are plain-text key/value configuration files used throughout Theme Park Inc to describe object definitions, level metadata, missions, and other gameplay-facing settings.

## File Location

- Theme-level files: `levels/<theme>/Standard.sam`, `global.sam`, `Online_Standard.sam`, and related hoarding files.
- Object-level files: folders under `rides`, `shops`, `features`, `facilities`, `sideshow`, `upgrades`, and `obstacles`.
- Mission files: `missions/*.sam`.

## Encoding / Binary Layout

- Text format, not binary.
- Line-oriented key/value syntax with support for arrays and multiline blocks delimited by `---`.
- Parsing depends on preserving line boundaries between keys and values.

## Loader / Viewer Support

- Parser: `SAMParser` in `OpenTWI.Files`.
- Structured loaders: `SamLoader`, `TpiObjectInfo`, `TpiLevelInfo`, and `TpiMissionInfo`.
- FileTools currently treats `.sam` as raw text rather than a specialized structured preview.

## Current Knowledge

- SAM is a primary source of gameplay and placement metadata.
- The parser bug around consuming newlines between key and value has already been fixed in code.
- The archived raw catalog remains the best source for large key inventories, but canonical behavior lives here and in code.

## Implemented

- Text parsing.
- Object, level, and mission loaders.
- Runtime use for lighting, placement rules, and object metadata.

## Missing

- A maintained structured FileTools viewer for SAM data.
- A canonical inventory of every rarely used or unknown key.

## Unknowns

- Some edge-case keys still require confirmation from assets or reverse engineering before being documented as final behavior.

## Examples

- `Info.*` keys for object metadata.
- `Research.*` and `UsageInfo.*` blocks for gameplay rules.
- theme-level lighting fields used by `LevelLoader.ApplyThemeEngine`.

## References

- [Level loading](../concepts/level-loading.md)
- [Archived raw SAM catalog](../archive/sam_reference.md)
