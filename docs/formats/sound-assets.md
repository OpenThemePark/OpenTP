---
title: Sound Assets
summary: Canonical summary for SDT sound archives, BANK/SFX mapping files, and BFMU encoding tables used by the current tooling.
kind: format
status: active
audience: both
last_verified: 2026-04-07
source_paths:
  - source/OpenTP.Files/Formats/Archive/SDTArchive.cs
  - source/OpenTP.Files/Formats/Sound/SoundCatBankFile.cs
  - source/OpenTP.Files/Formats/Sound/SoundCatSfxFile.cs
  - source/OpenTP.Files/Formats/String/BFMUReader.cs
  - source/OpenTP.FileTools/MainWindow.Previews.cs
related:
  - ../reference/supported-formats.md
---

# Sound Assets

## Overview

The active sound/tooling path currently focuses on archive inspection rather than full runtime audio-system recreation. The repo has maintained parser support for SDT archives, sound category mapping files, and BFMU encoding tables used by localization assets.

## File Location

- Theme sound archives typically live under `levels/<theme>/Music/` and `levels/<theme>/Sound/`.
- `BANK.map` and `SFX.map` files sit alongside their theme audio content.
- BFMU tables live under language folders.

## Encoding / Binary Layout

- `SDT` is an archive of sound entries with per-track headers and payloads.
- `BANK.map` maps category entries to archive paths.
- `SFX.map` maps sound references and spatial data.
- `BFMU` tables map multibyte and Unicode character representations.

Detailed historic binary notes remain available in the archive.

## Loader / Viewer Support

- All four formats have maintained parser support.
- FileTools can preview/export SDT tracks and inspect BANK/SFX/BFMU data.
- The Godot runtime does not yet treat these formats as a primary gameplay system.

## Current Knowledge

- SDT byte `+27` of an entry header is the sound type: `36`/`37` are MP2, `2` is raw 22050 Hz 16-bit PCM (50 `.wav` entries, including `mk_bus_1.wav`). The runtime reads both.

- Tooling coverage is better than runtime coverage.
- Sound archive inspection is a mature FileTools feature.
- Runtime sound reconstruction is still secondary to file-format support.

## Implemented

- `SdtArchive`
- `SoundCatBankFile`
- `SoundCatSfxFile`
- `BFMUReader`
- FileTools playback/export helpers for SDT tracks

## Missing

- Full runtime sound category integration.
- A consolidated audio-system concept page once runtime sound becomes a primary implementation target.

## Unknowns

- Some engine-side sound routing and higher-level semantic behavior remain outside the maintained runtime path.

## Examples

- `MusicHD.sdt`
- `AmbientHD.sdt`
- `cat_musicBANK.map`
- `MBToUni.dat`

## References

- [Supported formats](../reference/supported-formats.md)
