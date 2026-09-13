---
title: Reverse Engineering
summary: Documents how decompilation findings are used in this repo and where the current reverse-engineering knowledge remains incomplete.
kind: concept
status: active
audience: both
last_verified: 2026-04-14
source_paths:
  - OpenTP.gpr
  - OpenTP.rep
  - tools/ghidra
  - docs/formats/particle-assets.md
related:
  - ../formats/sprite-terrain-save.md
  - ../formats/particle-assets.md
  - ../reference/supported-formats.md
---

# Reverse Engineering

## Overview

OpenTP uses reverse engineering as a support tool, not as the only source of truth. Canonical implementation claims should come from code, assets, and decompilation evidence together. When certainty is low, pages should explicitly say so.

## Render / Data Flow

- Raw findings come from the repo-backed `OpenTP` Ghidra project, primarily against `Game.exe`.
- Repeatable evidence should be gathered through repo-tracked headless scripts under `tools/ghidra/`.
- Canonical docs absorb stable conclusions only after they are correlated with parser or runtime code.
- Reverse-engineering notes that are no longer backed by repo content should be removed instead of left as dead references.

## Current State

- Reverse engineering has already informed terrain, tile, save, animation, and sign work.
- Some important systems remain partially known because obfuscation and missing symbols limit confidence.
- The maintained workflow now favors reproducible `analyzeHeadless` runs against `OpenTP` over ad-hoc temporary project imports.
- Recent particle work now keeps executable particle evidence separate from authored mesh/HMP/RSE texture animation, so fountain-like water visuals are not mislabeled as particle effects without a verified manager handoff.

## Implemented

- A repo-backed Ghidra workspace (`OpenTP.gpr` + `OpenTP.rep/`).
- Repo-tracked Ghidra automation for particle tracing and related verification.
- Canonical documentation rules that require uncertain findings to remain labeled as unknown or partial.

## Missing

- Exhaustive opcode- and struct-level reconstruction for all runtime systems.
- Full clarity on some terrain/material/video/particle-related formats.
- Full reproducible coverage for every previously explored subsystem inside the current repo-backed Ghidra project.

## Entry Points

- `OpenTP.gpr`
- `OpenTP.rep/`
- `tools/ghidra/FindParticleStringRefs.java`
- `tools/ghidra/FindParticleFunctionContext.java`
- `tools/ghidra/DumpDecompiledFunction.java`
- `tools/ghidra/DumpInstructions.java`
- `tools/ghidra/DumpFunctionRefs.java`
- `tools/ghidra/ListFunctionsInRange.java`

## References

- [Sprite, terrain, and save formats](../formats/sprite-terrain-save.md)
- [Particle assets](../formats/particle-assets.md)
