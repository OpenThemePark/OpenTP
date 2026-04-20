---
title: Docs Site
summary: Astro-based static documentation site that renders the canonical markdown under `docs/` with metadata-aware navigation and validation.
kind: project
status: active
audience: both
last_verified: 2026-04-19
source_paths:
  - docs-site
  - docs-site/src/content.config.ts
  - tools/validate_docs.py
related:
  - ../index.md
  - ../summary/current-state.md
  - ../summary/page-catalog.md
  - ../reference/supported-formats.md
---

# Docs Site

## Purpose

`docs-site/` is the generated web front end for the canonical markdown in `docs/`. It gives the project a browsable static documentation site without duplicating content into a second authoring system.

## Responsibilities

- Render the existing markdown pages in `docs/` as a static website.
- Validate shared frontmatter and section expectations before site builds.
- Group docs by canonical kind such as `format`, `concept`, `project`, `summary`, and `reference`.
- Surface metadata like `status`, `audience`, `last_verified`, `source_paths`, and `related`.
- Keep documentation publishing decoupled from the Godot runtime and `.NET` parser/tooling projects.

## Entry Points

- `docs-site/src/content.config.ts`
- `docs-site/src/pages/index.astro`
- `docs-site/src/pages/[...slug].astro`
- `docs-site/src/layouts/DocsLayout.astro`
- `tools/validate_docs.py`

## Dependencies

- Astro
- Node.js / npm available in the local environment
- The canonical markdown tree under `../docs`

## Build / Test

```bash
cd docs-site
PATH=/var/home/bazzite/.local/bin:$PATH /var/home/bazzite/.local/bin/npm install
PATH=/var/home/bazzite/.local/bin:$PATH /var/home/bazzite/.local/bin/npm run build
PATH=/var/home/bazzite/.local/bin:$PATH /var/home/bazzite/.local/bin/npm run check
```

## Current State

- The site reads markdown directly from the repo-root `docs/` tree through Astro content collections instead of copying files into a second content directory.
- `tools/validate_docs.py` enforces common frontmatter keys and required section coverage by document kind before builds.
- Static routes are generated for the current canonical docs pages, including concepts, formats, projects, reference, summaries, and templates.
- The current UI is intentionally lightweight and metadata-driven. It is good enough for local publishing and iteration, but not yet a polished public docs theme.
