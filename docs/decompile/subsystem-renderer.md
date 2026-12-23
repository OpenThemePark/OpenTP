---
title: Renderer Transparency
summary: How Game.exe picks blending, alpha test, depth write and draw order for model surfaces, and how the Godot renderer reproduces it.
kind: reference
status: active
audience: both
last_verified: 2026-12-22
source_paths:
  - OGData/Game.exe
  - scripts/Runtime/Rendering/SurfaceMaterials.cs
  - source/OpenTP.Files/Formats/Image/TextureAlpha.cs
related:
  - index.md
  - ../concepts/rendering-order.md
  - ../formats/fsh-fshpi-textures.md
  - ../formats/md2-models.md
---

# Renderer Transparency — Game.exe

Addresses refer to `Game.exe` (Direct3D 6). Names are working descriptions; no
Ghidra symbol was renamed.

## The texture decides

The transparency of a model surface comes from its texture, not from its material
or mesh.

### Loading

| Address | Role |
|---|---|
| `006d9040` | Reads a texture: tries the name with an `FSH` extension, then the TGA file. |
| `006c0a50` | Opens the FSH and calls `006b73a0`. |
| `006b73a0` | Palette test. A 24-bit palette (record type `0x24`) is opaque. Otherwise any entry with alpha below `0xF0` makes the texture translucent. |
| `006d96d0` | True-colour test. A 32-bit image is a cut-out, or translucent when at least 5% (`0093f8d8` = 0.05) of its texels have `0 < alpha < 0xF0`. |
| `006d9de0` | Builds the texture flag word (`texture+0x1c`): cut-out `0x100`, translucent `0x200`, both (additive) `0x300`. |
| `006ea7c0` | Forces the three weather textures to translucent. |

### State word

`00706630` turns the texture flags into the batch state word.

| Texture | State | Blend | Alpha test | Reference |
|---|---|---|---|---|
| opaque | `0x1256` | off | off | — |
| cut-out (`0x100`) | `0x2756` | `SRCALPHA/INVSRCALPHA` | on | `0xF0` |
| translucent (`0x200`) | `0x556` | `SRCALPHA/INVSRCALPHA` | on | `0x10` |
| additive (`0x300`) | `0x200552` | `SRCALPHA/ONE` | on | `0x10` |

`006c49d0` applies the word: bit `0x400` enables the alpha test, bit `0x200`
selects the reference (`0093f4c4`/`0093f4c8`, indexed by a capability tier;
`0x10`/`0xF0` for tier 2), bit `0x800` turns depth write off. `006c5240` enables
blending from bit `0x100`; `006c51c0` reads the blend factors from the low byte.
`006c3860` initialises the alpha function to `GREATEREQUAL`.

`006efc10` adds the mesh bits: mesh node flag `0x2` turns depth write off.
Material flag `0x800` forces an opaque state; no shipped model sets it.

### Material and batch flags

`006daaf0` reads the material flags: `0x10`/`0x20` wrap the texture (clamped
otherwise; of 20,332 unflagged batches in the shipped models, all but two keep
their UVs inside 0..1); `0x1000`, `0x2000` and `0x4000` request luminance, environment and
additive variants, none of which occurs in the shipped models. Material flag
`0x2` is not read by the renderer. Bit 0 of the last word of a mesh material
batch gives the batch one uniform colour instead of per-vertex colours
(`006ee050`); beams, glows, water and flames carry it.

## Draw order

`006f04b0` builds one batch per mesh material. `006c1da0` and `006c21a0` draw a
batch at once when its state word matches the immediate mask (`0x3000`, or
`0x1000` on limited devices), which covers opaque and cut-out surfaces. The
other batches (translucent, additive) are sorted at the end of the frame by
`006f1900` on the float at `batch+0x30` (`006f16a0` ascending, `006f17d0`
descending) and drawn last. Depth write stays on for them.

## Godot reproduction

`SurfaceMaterials` picks one of three shaders from `TextureAlpha.Classify`:

| Class | Shader | Godot pass |
|---|---|---|
| Opaque | `surface_opaque.gdshader` | opaque |
| Cut-out | `surface_cutout.gdshader` (alpha scissor) | opaque |
| Translucent | `surface_blend.gdshader` (`depth_prepass_alpha`) | transparent |

Differences from the game:

- Godot sorts whole objects, not batches. The depth prepass keeps opaque texels
  correct whatever the order.
- A palette texture whose alpha is only 0 or opaque is drawn with the alpha
  scissor. The image is the same.
- Textures are clamped unless the material wraps or the surface scrolls.
  Repeating an unwrapped texture draws a line along its border.

## Back faces

The game tests each triangle's screen winding and drops back faces
(`006ee050` calls `006ef310`). The Godot surface shaders draw both sides.

## Open questions

- `wIntro` table: `BeamMain` and `BeamBot` form an opaque blue funnel, and
  `BeamTop` above them fades from alpha 16 at its top to 255 at its foot. The
  gold walls behind `BeamTop` show less in Godot than in footage of the game;
  the cause is not identified.
- The meaning of the sort key at `batch+0x30` is not verified.
