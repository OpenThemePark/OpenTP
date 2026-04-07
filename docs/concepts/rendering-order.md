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
- Static mesh-basis cleanup is now narrower: the "already upright" basis sanitizer only applies to meshes whose visible transform came through collapsed helper parents, which avoids rotating ordinary structural meshes such as `trckentr`.
- Supplemental meshes now resolve through a full attachment transform: the loader matches an anchor mesh in the primary model, finds the supplemental model's own attachment root, and applies the delta between them instead of snapping position only.
- Animation binding happens during or immediately after mesh spawning rather than as a separate scene pass.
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
