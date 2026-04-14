---
title: OpenTPI Documentation Index
summary: Canonical entrypoint for project, format, concept, and tooling documentation.
kind: index
status: active
audience: both
last_verified: 2026-04-07
source_paths:
  - README.md
  - CLAUDE.md
  - OpenTPGodot.csproj
  - source/OpenTWI.sln
related:
  - summary/current-state.md
  - summary/page-catalog.md
  - reference/supported-formats.md
---

# OpenTPI Documentation Index

`docs/` is the canonical source of truth for both developers and AI agents. Historical writeups live under [archive](archive/README.md); stable knowledge lives in the pages below.

## Start Here

- [Current state](summary/current-state.md) for a cross-project status snapshot.
- [Sub-agent roster](summary/sub-agent-roster.md) for recurring OpenTPI delegation roles.
- [Page catalog](summary/page-catalog.md) for one-line summaries of every maintained page.
- [Supported formats](reference/supported-formats.md) for parser/viewer/runtime support status.

## Concepts

- [Rendering order](concepts/rendering-order.md)
- [Level loading](concepts/level-loading.md)
- [Animation system](concepts/animation-system.md)
- [Sign rendering](concepts/sign-rendering.md)
- [Reverse engineering](concepts/reverse-engineering.md)

## Formats

- [Render assets](formats/render-assets.md)
- [Particle assets](formats/particle-assets.md)
- [SAM settings](formats/sam.md)
- [Sound assets](formats/sound-assets.md)
- [Sign definition (`.sgn`)](formats/sign-definition.md)
- [Sprite, terrain, and save formats](formats/sprite-terrain-save.md)

## Projects

- [Godot runtime](projects/godot-runtime.md)
- [OpenTWI.Files](projects/open-twi-files.md)
- [FileTools](projects/filetools.md)

## Templates and History

- [Documentation templates](templates/format-template.md)
- [Archive guide](archive/README.md)
- [Legacy asset browser](index.html)

## Maintenance Rules

- Update the touched canonical page when code or reverse-engineering knowledge changes.
- Update [supported formats](reference/supported-formats.md) when parser/viewer/runtime support changes.
- Update both summary pages in the same change so lookup stays cheap for humans and AI.
- Move transient implementation logs into `docs/archive/` instead of mixing them into canonical pages.
