---
title: SAM Settings
summary: Stable summary of the plain-text SAM configuration format used for object definitions, level settings, and mission data.
kind: format
status: active
audience: both
last_verified: 2026-04-20
source_paths:
  - source/OpenTP.Files/Formats/String/SAMParser.cs
  - scripts/Runtime/Data/SamLoader.cs
  - scripts/Runtime/Data/TpiObjectInfo.cs
  - scripts/Runtime/Data/TpiLevelInfo.cs
  - scripts/Runtime/Data/TpiMissionInfo.cs
  - OGData/Data/levels/water/shops/Shops.sam
  - OGData/Data/levels/water/rides/Rides.sam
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

- Parser: `SAMParser` in `OpenTP.Files`.
- Structured loaders: `SamLoader`, `TpiObjectInfo`, `TpiLevelInfo`, and `TpiMissionInfo`.
- FileTools currently treats `.sam` as raw text rather than a specialized structured preview.

## Current Knowledge

- SAM is a primary source of gameplay and placement metadata.
- Category folders can provide shared defaults through a top-level SAM such as `rides/Rides.sam`, `shops/Shops.sam`, `sideshow/SideShow.sam`, `features/Features.sam`, `facilities/facilities.sam`, or `upgrades/Upgrades.sam`.
- The runtime loader now mirrors the shipped data layout by parsing an object SAM with its category-default SAM as fallback data. Object-local keys win; missing keys inherit from the folder default.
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

## Object Inheritance

- Placeable object folders are not always self-contained. The original data commonly stores category-wide defaults in a SAM that lives directly inside the category folder.
- Verified examples:
  - `OGData/Data/levels/water/shops/Shops.sam` supplies default shop values such as `Info.HasQueue=0`, `Info.WhichUIType=1`, `Info.GotoExitMode=1`, preview animation defaults, usage/economy defaults, and baseline upgrade records.
  - `OGData/Data/levels/water/rides/Rides.sam` supplies default ride values such as `Info.HasQueue=1`, `Info.WhichUIType=0`, attraction/weather defaults, preview animation defaults, and baseline upgrade records.
- Effective load order for placeable objects:
  - Read the object-local SAM first.
  - Fall back to the category-level default SAM for any missing keys.
  - Keep multiline blocks such as `Info.Shape` and `Info.Hoarding` from the object-local file.

## Verified Metadata Meanings

- `Info.WhichUIType` is an enum used by the original data and by the runtime catalog filters:
  - `0` = rides
  - `1` = shops
  - `2` = sideshows
  - `3` = features
  - `4` = not shown in UI
  - `5` = facilities
- `Info.PreviewAnimType` selects the preview animation family used by the attraction/build catalog preview:
  - `"m"` = main loop
  - `"c"` = construct animation, typically a one-shot build clip where authored sub-meshes rise into their finished pose
  - `"x"` is observed in shipped ride SAMs, but its exact meaning is still unverified
- `Info.PreviewAnimNum` is the animation index within that preview family. Most category-default SAMs set it to `1`, while a few object-local overrides use `0`.

## References

- [Level loading](../concepts/level-loading.md)
