---
title: Reverse Engineering
summary: Documents how decompilation findings are used in this repo and where the current reverse-engineering knowledge remains incomplete.
kind: concept
status: active
audience: both
last_verified: 2026-04-07
source_paths:
  - docs/archive/uncompile.md
  - docs/archive/game_exe_decompile.md
related:
  - ../formats/sprite-terrain-save.md
  - ../reference/supported-formats.md
---

# Reverse Engineering

## Overview

OpenTPI uses reverse engineering as a support tool, not as the only source of truth. Canonical implementation claims should come from code, assets, and decompilation evidence together. When certainty is low, pages should explicitly say so.

## Render / Data Flow

- Raw findings come from Ghidra work against `TPI_Debug.exe`.
- Archive pages keep session-level findings and structured dumps.
- Canonical docs absorb stable conclusions only after they are correlated with parser or runtime code.

## Current State

- Reverse engineering has already informed terrain, tile, save, animation, and sign work.
- Some important systems remain partially known because obfuscation and missing symbols limit confidence.
- The archive pages remain useful evidence, but they are no longer the primary narrative.

## Implemented

- A structured archive of Ghidra findings.
- Source-map and subsystem notes for the debug executable.
- Canonical documentation rules that require uncertain findings to remain labeled as unknown or partial.

## Missing

- Exhaustive opcode- and struct-level reconstruction for all runtime systems.
- Full clarity on some terrain/material/video/particle-related formats.
- A narrower split between confirmed facts and speculative findings inside some older archive pages.

## Entry Points

- `docs/archive/uncompile.md`
- `docs/archive/game_exe_decompile.md`

## References

- [Sprite, terrain, and save formats](../formats/sprite-terrain-save.md)
- [Archived decompilation reference](../archive/uncompile.md)
- [Archived Ghidra session log](../archive/game_exe_decompile.md)
