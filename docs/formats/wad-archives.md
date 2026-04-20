---
title: WAD Archives
summary: Canonical documentation for Bullfrog WAD archive containers and how OpenTP uses them to package theme and object assets.
kind: format
status: active
audience: both
last_verified: 2026-04-19
source_paths:
  - source/OpenTP.Files/Formats/Archive/WadArchive.cs
  - scripts/Runtime/Loading/Installers/LevelWadInstaller.cs
  - source/OpenTP.FileTools
related:
  - ../concepts/level-loading.md
  - ../projects/filetools.md
  - ../reference/supported-formats.md
---

# WAD Archives

## Overview

`WAD` is the main archive container family used across Theme Park Inc. theme data, object sets, rides, shops, facilities, and other packaged asset groups.

## File Location

- Theme-level archives live under paths such as `OGData/Data/levels/<theme>/`.
- Category-specific object archives appear under folders such as `rides/`, `shops/`, `features/`, `facilities/`, and `obstacles/`.
- Shared/global archives also appear outside per-theme folders for common assets.

## Encoding / Binary Layout

- Files are identified by the `DWFB` archive signature in the support matrix.
- A WAD stores a directory of embedded files and exposes them by archive-relative path/name.
- OpenTP currently treats WAD primarily as a file container rather than as a higher-level authored bundle with extra semantics.

## Loader / Viewer Support

- `source/OpenTP.Files/Formats/Archive/WadArchive.cs` provides maintained parser support.
- The Godot runtime uses WAD contents during level loading and object/category installation.
- FileTools can browse archive trees and open supported embedded file types through the normal preview routing.

## Current Knowledge

- WAD installation is active runtime behavior, not just an extraction helper.
- Level loading now routes per-WAD policy through dedicated installer helpers instead of burying that logic directly in `LevelLoader`.
- Archive-relative structure is important because rides, shops, and terrain commonly discover meshes, textures, scripts, and settings from the same WAD family.

## Implemented

- Shared parser support through `WadArchive`.
- Runtime WAD discovery and installation during level/category loading.
- FileTools tree browsing for archive contents.

## Missing

- A canonical manifest page for every known WAD family and its expected contents.
- Deeper authored-bundle semantics beyond archive traversal and file opening.

## Unknowns

- Not every archive-family convention used by the original engine has been documented as a stable rule yet.
- Some install-order assumptions are still derived from observed runtime behavior rather than a fully reconstructed original manifest layer.

## Examples

- `terrain.wad`
- `sharetex.wad`
- ride archives such as `carpet.wad`

## References

- [Level loading](../concepts/level-loading.md)
- [Supported formats](../reference/supported-formats.md)
