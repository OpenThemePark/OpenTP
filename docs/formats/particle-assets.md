---
title: Particle Assets
summary: Canonical summary for `.plb` particle libraries, their fixed-record layout, and current FileTools inspection support.
kind: format
status: active
audience: both
last_verified: 2026-04-07
source_paths:
  - source/OpenTWI.Files/Formats/Particle/PlbFile.cs
  - source/OpenTWI.FileTools/MainWindow.PlbPreview.cs
  - source/OpenTWI/VM/Includes/ParLib.cs
related:
  - ../reference/supported-formats.md
  - ../archive/game_exe_decompile.md
---

# Particle Assets

## Overview

`.plb` files are particle libraries. The currently verified sample, `Data/Particle/Tp2.plb`, is a fixed-record archive rather than a compressed container.

The parser now exposes two layers:

- a primary particle-definition table with 105 records in `Tp2.plb`
- a secondary auxiliary-effect table embedded in the trailing chunk

## File Location

- Main particle library: `Data/Particle/Tp2.plb`
- Particle IDs also appear in legacy VM include material such as `source/OpenTWI/VM/Includes/ParLib.cs`

## Encoding / Binary Layout

Verified `Tp2.plb` layout:

- File header:
  - `uint32 entry_count`
  - `uint32 record_size`
- Primary table:
  - `entry_count * record_size`
  - `Tp2.plb` uses `105 * 320`
- Trailing chunk:
  - second header with its own `entry_count` and `record_size`
  - `Tp2.plb` uses `20 * 104`
- Footer:
  - `8` bytes remain after the secondary table in `Tp2.plb`

Verified primary record layout for `320`-byte particle entries:

- `0x000-0x0D7`: scalar/control words, semantics still mostly unknown
- `0x0D8-0x117`: 16 packed ARGB color keys
- `0x118-0x137`: fixed ASCII name field
- `0x138-0x13F`: zero padding

Verified auxiliary record layout for `104`-byte entries:

- `0x000-0x04F`: scalar/control words
- `0x050-0x067`: fixed ASCII name field

## Loader / Viewer Support

- `PlbFile` parses the primary and auxiliary tables.
- FileTools can preview `.plb` files and summarize:
  - entry counts
  - record sizes
  - primary particle names
  - packed color-ramp range per effect
  - auxiliary effect names and non-zero control words

## Current Knowledge

- Primary entry order matches the legacy particle enum names in `ParLib.cs`.
- The 16-color ramp is stable and decoded confidently.
- The scalar/control words are preserved and exposed, but most field meanings are not yet named.
- The trailing chunk is not random padding; it is a second table containing auxiliary effect definitions such as `Coll`, `Coll2`, `UIAttr`, `UIRepel`, `KeyAttr`, and `UiBigRepel`.

## Implemented

- Fixed-record `.plb` parser in `OpenTWI.Files`
- Auxiliary table parsing
- ARGB ramp decoding for primary particle entries
- FileTools text preview for `.plb`

## Missing

- Field-by-field naming for the scalar/control word ranges
- Runtime particle playback wired to the Godot renderer
- Authoring/export support

## Unknowns

- Exact semantics of most scalar/control words
- Precise role of the 8-byte footer after the auxiliary table
- How the auxiliary table maps into engine-side collision/UI behavior beyond the known names

## Examples

- `Tp2.plb`
- Primary entries: `Sparks`, `Smoke`, `Firework1`, `WaterFall`, `Create2`
- Auxiliary entries: `Coll`, `Coll2`, `UIAttr`, `UIRepel`, `KeyAttr`, `UiBigRepel`

## References

- [Supported formats](../reference/supported-formats.md)
- [Archived executable notes](../archive/game_exe_decompile.md)
