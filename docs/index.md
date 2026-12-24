---
title: OpenTP Documentation Index
summary: Canonical entrypoint for project, format, concept, and tooling documentation.
kind: index
status: active
audience: both
last_verified: 2026-04-19
source_paths:
  - README.md
  - CLAUDE.md
  - OpenTP.csproj
  - source/OpenTP.sln
related:
  - summary/current-state.md
  - summary/page-catalog.md
  - reference/supported-formats.md
---

# OpenTP Documentation Index

`docs/` is the canonical source of truth for both developers and AI agents. Stable knowledge lives in the pages below.

## Start Here

- [Current state](summary/current-state.md) for a cross-project status snapshot.
- [Progress by topic](summary/progress.md) for what works and what is missing, subject by subject.
- [Sub-agent roster](summary/sub-agent-roster.md) for recurring OpenTP delegation roles.
- [Page catalog](summary/page-catalog.md) for one-line summaries of every maintained page.
- [Supported formats](reference/supported-formats.md) for parser/viewer/runtime support status.

## Concepts

- [Rendering order](concepts/rendering-order.md)
- [Level loading](concepts/level-loading.md)
- [Animation system](concepts/animation-system.md)
- [Sign rendering](concepts/sign-rendering.md)
- [Reverse engineering](concepts/reverse-engineering.md)

## Formats

- [WAD archives](formats/wad-archives.md)
- [FSH and FSHPI textures](formats/fsh-fshpi-textures.md)
- [MD2 models](formats/md2-models.md)
- [HMP animation state data](formats/hmp-animation.md)
- [RSE scripts](formats/rse-scripts.md)
- [Particle assets](formats/particle-assets.md)
- [Park scape (`scape.omp`)](formats/scape-ambient.md)
- [SAM settings](formats/sam.md)
- [Sound assets](formats/sound-assets.md)
- [Sign definition (`.sgn`)](formats/sign-definition.md)
- [Sprite, terrain, and save formats](formats/sprite-terrain-save.md)

## Projects

- [Godot runtime](projects/godot-runtime.md)
- [Simulation core](projects/simulation-core.md)
- [OpenTP.Files](projects/open-tp-files.md)
- [FileTools](projects/filetools.md)
- [Runtime roadmap](projects/runtime-roadmap.md)
- [Docs site](projects/docs-site.md)

## Templates and Tools

- [Documentation templates](templates/format-template.md)
- [Docs site project page](projects/docs-site.md)
- [Legacy asset browser](index.html)

## Maintenance Rules

- Update the touched canonical page when code or reverse-engineering knowledge changes.
- Update [supported formats](reference/supported-formats.md) when parser/viewer/runtime support changes.
- Update both summary pages in the same change so lookup stays cheap for humans and AI.
- Remove stale historical references when the backing pages or artifacts no longer exist in this branch.
