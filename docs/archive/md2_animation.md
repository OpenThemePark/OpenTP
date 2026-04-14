# Compact MD2 Animation Notes

Theme Park Inc / Theme Park World use two distinct `.MD2` containers:

- **Render meshes**: the larger files already parsed by `OpenTPW.ModelFile`, with mesh data at header offset `0x70`.
- **Compact animation companions**: small files such as `basem.MD2`, `lakem1.MD2`, `install1m.MD2`, `atmm1.MD2`. These keep the same outer magic/version but have `meshPtr == 0` at `0x70` and instead point to animation tables near the tail of the file.

## File-level detection

A compact animation file can be identified by:

- the normal Bullfrog MD2 header/magic
- `uint32` at `0x70` being `0`
- `uint32` at `0x98` pointing to a valid tail block

The current loader branches into two compact layouts:

1. **Morph layout**: used by files like `science/terrain/basem.MD2`
2. **Transform-track layout**: used by files like `science/features/install1/install1m.MD2`

## Layout A: vertex-morph companions

This is the layout first recovered from `science/terrain/basem.MD2`.

### Pointer chain

For `science/terrain/basem.MD2`:

- `0x98` -> `0x1160`
- `0x1160 + 0x00` = `16`
- `0x1160 + 0x08` = `100`
- `0x1160 + 0x2c` = `0x1120`
- `0x1120 + 0x2c` = `0x1108`

The parser currently interprets those values as:

- `FrameCount`
- `FrameDurationMs`
- pointer to a secondary block
- pointer from the secondary block to a descriptor block

### Descriptor layout

At the descriptor offset the code reads five `uint32` values:

1. `SegmentCount`
2. `SegmentTableOffset`
3. `TotalAffectedVertices`
4. `ScalarTableOffset`
5. `PayloadTableOffset`

Example for `basem.MD2` at `0x1108`:

- `SegmentCount = 174`
- `SegmentTableOffset = 0x00b8`
- `TotalAffectedVertices = 348`
- `ScalarTableOffset = 0x0e50`
- `PayloadTableOffset = 0x0370`

### Table shapes

`SegmentTableOffset` stores `SegmentCount` pairs of `uint16`:

- `StartVertex`
- `VertexCount`

For `basem.MD2` the first entries are:

- `(0, 2)`
- `(2, 2)`
- `(4, 2)`
- `(6, 2)`

The raw payload arrays exposed by the parser are:

- `Payload`: the float region between `PayloadTableOffset` and `ScalarTableOffset`, decoded as `Vector2[]`
- `Scalars`: the `uint16` region between `ScalarTableOffset` and the descriptor block

### Current playback assumption

This layout is **not fully decoded**, but the Godot runtime now has a first-pass visible playback path. The current assumption is:

- segment ranges expand into affected vertex indices
- each payload entry contributes an inferred target position
- scalar values are used as an inferred height component
- frame weights are currently synthesized as a looping cosine curve

This is enough to animate `basem.MD2`-style files in-engine, but it should still be treated as heuristic playback rather than a final faithful decode.

## Layout B: transform-track companions

This second layout is used by several feature/object companion files such as:

- `science/features/install1/install1m.MD2`
- `science/features/atm/atmm1.MD2`
- `science/features/tickbth/tickbthm.MD2`
- `science/features/water/waterm.MD2`

### Key difference from morph layout

These files still use:

- `0x98` -> animation block
- `animationBlock + 0x2c` -> secondary block

But for this family:

- `secondaryBlock + 0x2c == 0`

So there is no separate descriptor pointer like `basem.MD2` has.

Instead, the region between `secondaryBlockOffset` and `animationBlockOffset` is divided into fixed-size `0x40`-byte track descriptors.

### Example: `install1m.MD2`

For `science/features/install1/install1m.MD2`:

- file length = `1788`
- `0x98` -> `0x6b4`
- `0x6b4 + 0x2c` -> `0x574`
- `0x574 .. 0x6b4` spans `0x140` bytes
- `0x140 / 0x40 = 5` track descriptors

The recovered descriptors for `install1m.MD2` currently look like:

1. `(track=0, start=0x12, end=0x2d, keyframes=9, target=1, rot=0x324, aux=0x28c/0x2bc)`
2. `(track=1, start=0x00, end=0x3c, keyframes=5, target=2, rot=0x3d8, aux=0x29c/0x2e4)`
3. `(track=2, start=0x00, end=0x3c, keyframes=5, target=3, rot=0x43c, aux=0x2ac/0x304)`
4. `(track=3, start=0x00, end=0x3c, keyframes=5, target=4, rot=0x4a0)`
5. `(track=4, start=0x00, end=0x3c, keyframes=5, target=5, rot=0x504)`

### Recovered payload semantics

The strongest signal in this layout so far is the rotation stream:

- each rotation keyframe entry is currently parsed as `uint32 packedTime + quaternion (x, y, z, w)`
- the low 16 bits of `packedTime` behave like a frame or time value
- many values decode cleanly to recognizable normalized quaternions such as `0.70710677`

This strongly suggests these files are **transform clips for sub-parts**, not bulk vertex morphs.

The other per-track offsets are still not fully understood. They likely contain additional transform channels or setup data.

### Current runtime use

The Godot runtime now uses a first-pass transform playback mode for this family:

- compact tracks are bound to the matching spawned base mesh by filename stem
- source combined-surface vertices keep their original source mesh index and local position
- active quaternion tracks are sampled over time
- matching source mesh parts are rotated in local space before their base transform matrix is applied

This implementation is targeted primarily at `install1m.MD2`, where the track layout is the cleanest current example.

## Asset-specific observations

### `basem.MD2`

- clearly uses the morph layout
- `FrameCount = 16`
- `FrameDurationMs = 100`
- `174` ranges
- `348` affected vertices
- current bind trace on `science/terrain/base.MD2` resolves those vertices to:
  - `jho_fnt1`: `304`
  - `ns_oh01`: `40`
  - `ns_oh02`: `4`

The animated region targets only a small subset of the combined `base.MD2` geometry, not the full terrain shell. Based on the texture stems, this appears to be localized decorative terrain detail rather than the buildable park floor. `jho_fnt1` strongly suggests the fountain/water patch, while the tiny `ns_oh01` / `ns_oh02` remainder looks like adjacent science-terrain overlay or hoarding detail. This interpretation is still an inference from the texture names, but the surface breakdown itself is now verified from the executable-side binding path.

### `install1m.MD2`

- uses the transform-track layout
- contains `5` recovered track descriptors
- rotation streams decode to plausible quaternion clips
- current runtime support is designed around this file family

### `atmm1.MD2`, `tickbthm.MD2`, `waterm.MD2`

- also use the transform-track layout
- some are much smaller and may represent simpler clips or partial channel sets
- they no longer need to be treated as malformed `basem`-style companions
- exact per-track target mapping still needs more validation

## Current implementation status

`OpenTPW.ModelFile` now:

- detects compact animation companions automatically
- distinguishes morph-layout and transform-layout compact files
- exposes morph data as `CompactPlaybackData`
- exposes transform clips as `CompactTransformPlaybackData`

`LevelLoader` now:

- associates compact companions with the nearest base mesh by stem
- supports live in-game playback for both recovered layouts
- keeps debug metadata on the spawned mesh and compact child node
- can show temporary debug markers / amplified motion for investigation

## What is still unresolved

Several parts remain heuristic:

- the exact semantic meaning of morph payload floats and scalar tables
- the exact role of `PlaybackScale16_16`
- the meaning of the non-rotation offsets in transform-track descriptors
- the final mapping between transform tracks and source mesh parts for every asset family

So the code is now beyond metadata-only parsing, but compact MD2 playback should still be treated as active reverse-engineering rather than a finished spec.
