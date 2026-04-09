---
title: Rendering Order
summary: Describes how the Godot runtime boots, discovers level assets, and renders game objects in the current implementation order.
kind: concept
status: active
audience: both
last_verified: 2026-04-07
source_paths:
  - scripts/App/Main.cs
  - scripts/Runtime/Loading/LevelLoader.cs
  - scripts/Runtime/Loading/LevelLoader.TextureCache.cs
  - scripts/Runtime/Loading/LevelLoader.MeshSpawning.cs
  - scripts/Runtime/Rendering/SignComponent.cs
related:
  - level-loading.md
  - animation-system.md
  - sign-rendering.md
---

# Rendering Order

## Overview

The primary render path starts in `Main._Ready()`, initializes the virtual filesystem through `TpiLoader`, and delegates level assembly to `LevelLoader`. Rendering is currently data-driven at the level-directory and WAD level, not through a separate scene compiler.

## Render / Data Flow

1. `Main` resolves the game `Data/` path and calls `TpiLoader.Init`.
2. `Main` fetches the scene `LevelLoader` node and calls `Load(LevelName)`.
3. `LevelLoader` resets transient caches, binds the filesystem, and builds the terrain texture cache.
4. Obstacles load first into an `obstacles` node.
5. Terrain perimeter geometry from `terrain.wad` loads next, limited to the primary `base.MD2` path.
6. Bounding-box and theme lighting values are computed.
7. Non-`wIntro` levels then build the floor tile layer from `base.map`.
8. Rides, shops, and features are loaded as fixed-layout level objects.
9. Hoardings load only for themes that still use them in the current runtime rules.
10. Global fonts are loaded once, then SGN sign definitions are cached and attached to spawned meshes where metadata exists.
11. After level load, `Main` wires camera bounds, skybox creation, pause/build UI, debug UI, and the intro camera path when needed.

## Current State

- Rendering order is explicit and centralized in `LevelLoader.Load`.
- Texture cache precedence is intentional: shared textures load first, theme-local terrain data wins last.
- Model mesh construction now uses one shared MD2 hierarchy path with per-link rules: some child links inherit parent basis, shared-object-space links inherit translation only, and mixed-origin footprint roots are normalized before spawn.
- Hidden MD2 helper nodes are now resolved during parsing so transform-only dummies can contribute placement without requiring a visible mesh entry; visible meshes retain a flag indicating whether hidden helper parents were collapsed into their local transform.
- Model spawn also normalizes mixed-space rides where a corner-anchored `base...` footprint mesh coexists with center-anchored sibling roots.
- Footprint recentering also handles near-corner `base...` roots whose visible body is centered in child meshes instead of a separate root sibling. This matters for shop/kiosk hierarchies such as `drinks`.
- Footprint recentering now also accepts flat base roots whose mesh name only contains `base` and whose footprint lives in any single local quadrant. This covers authored roots such as `3 x 3 base`, including rotated shop bases that are not stored in the positive X/Z quadrant.
- Static mesh-basis cleanup is now narrower: the "already upright" basis sanitizer only applies to meshes whose visible transform came through collapsed helper parents, which avoids rotating ordinary structural meshes such as `trckentr`.
- Static mesh-basis cleanup now avoids articulated child bodies that sit inside a visible hierarchy. Shape-based "upright" correction is limited to root meshes and helper-collapsed meshes, so authored quarter-turn ride-body bases survive in both Godot and FileTools instead of being flattened to translation-only.
- Static mesh-basis cleanup now also preserves multi-root assemblies that share one authored quarter-turn basis. This matters for gate-like feature sets where several visible root meshes belong to one rotated object cluster; flattening only part of that family tears the model apart.
- Supplemental meshes now resolve through a full attachment transform: the loader matches an anchor mesh in the primary model, finds the supplemental model's own attachment root, and applies the delta between them instead of snapping position only.
- Animation binding happens during or immediately after mesh spawning rather than as a separate scene pass.
- Ride catalog previews now prefer authored paired `p...` preview families when the `qickload.txt` set proves they exist, instead of rendering the entire tracked ride assembly.
- When several paired `p...` preview families exist for one ride, catalog previews prefer the exact ride-name family and ignore numbered alternates such as `pwalrus2`.
- UI overlays are added after the level is loaded, not baked into the scene.

## Implemented

- Terrain perimeter mesh loading.
- Tile-classification floor generation.
- Theme fog and light application from SAM-derived level info.
- Subdirectory-driven loading for obstacles, rides, shops, and features.
- Shared MD2 mesh transform composition for spawned model geometry, including per-link parent-basis inheritance where the asset hierarchy indicates local attachment offsets.
- Footprint-root recentering for mixed-origin MD2 ride models such as `mummy` / `tvsim`-style layouts.
- Supplemental mesh anchoring with transform-delta placement when a listed companion mesh matches a named anchor inside the main model.
- Compact animation and texture-swap binding for supported assets.
- Sign attachment for objects with SGN metadata.

## Missing

- Full ground texture recreation from original terrain systems.
- A dedicated render graph or separate visibility/culling phase.
- Final parity for all sign surfaces, terrain materials, and unsupported object classes.

## Pitfalls

- Do not assume footprint roots are mathematically exact. Many authored `base...` meshes are only approximately corner-aligned, so footprint tests need a small tolerance.
- Do not assume footprint roots are always named `base...` or stored in the positive X/Z quadrant. Some shops use names like `3 x 3 base`, and some rotated bases occupy a different single quadrant in local space.
- Do not assume the centered object body is a separate root. Some shops keep the centered body entirely under child meshes of the footprint root.
- Do not sanitize only part of a rotated root family. If several root meshes share the same non-vertical authored basis, preserving some while flattening others can throw effects and support pieces far out of bounds.
- Do not assume every paired `p...` family belongs in the same catalog preview. Some rides ship an exact preview family plus numbered alternates, and the preview picker should favor the exact ride-name family.
- Do not treat every `p...` mesh as a preview mesh. Only paired `p`-prefix stems whose unprefixed stem also exists in the same ride folder are preview-family members; ordinary meshes like `pylon`, `pole`, or `plane` must stay excluded.
- Do not recenter preview scenes from a partially transformed AABB. HUD/catalog framing must transform all AABB corners, otherwise rotated previews can drift even when the underlying model placement is correct.

## Entry Points

- `scripts/App/Main.cs`
- `scripts/Runtime/Loading/LevelLoader.cs`
- `scripts/Runtime/Loading/LevelLoader.TextureCache.cs`
- `scripts/Runtime/Loading/LevelLoader.WadSubdirectoryLoader.cs`
- `scripts/Runtime/Loading/LevelLoader.MeshAnimationBinding.cs`

## References

- [Level loading](level-loading.md)
- [Animation system](animation-system.md)
- [Sign rendering](sign-rendering.md)
- [Archived animation notes](../archive/animation_pipeline.md)
