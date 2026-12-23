# Theme Park World: Hoardings And Land Buying

Notes from reverse-engineering `tp.exe` in Ghidra.

## High-level split

- `tp.exe` contains `HoardingClicks`, `hoardings.sam`, and `endhoardings.sam`.
- `tp.exe` does not contain `BoundaryClicks`.
- `tp.exe` does not contain `hoardings.map`.

This matches the expected `Theme Park World` model:

- no `Theme Park Inc` mission-boundary system
- no `hoardings.map` fallback path
- hoardings are managed directly through runtime state plus `Hoardings.sam` / `EndHoardings.sam`

## Hoarding-specific findings

- `FUN_00522e40`
  - uses the string `%s\\hoarding`
  - builds a themed hoarding asset path
  - loads hoarding models from that path

- `FUN_004d0b30`
  - serializes a hoarding runtime object
  - fields include:
    - `mNeighbours`
    - `mTileData`
    - `mHoardingNeighbours`
  - this shows TPW hoardings are live runtime objects, not just passive outlines

- `FUN_0050c200`
  - extends the `FUN_004d0b30` hoarding serializer
  - adds `mSegmentNumber`
  - this strongly suggests hoardings are tracked as ordered boundary segments in runtime/save data

- `FUN_004d8dd0`
  - also extends the `FUN_004d0b30` base serializer
  - adds more state such as litter/pylon/status data
  - this suggests hoarding-edge objects participate in broader park-edge simulation, not just rendering

- `FUN_004d7ea0`
  - is the big map-cell save/load walker for `0x4000` cells
  - writes a one-byte status flag per cell, then conditionally serializes one of three cell/object payloads
  - status bit `0x02` routes to `FUN_0050c200`, the hoarding-segment serializer
  - this is very strong evidence that TPW hoardings are stored as per-cell runtime boundary objects, not reconstructed only from a global polygon at load time

Save-chain context:

- `FUN_00516c80`
  - save path that writes high-level world state, then calls `FUN_004d7ea0`
  - the order is roughly:
    - world vars
    - control manager
    - macro AI
    - map block via `FUN_004d7ea0`
    - later thing/object array

- `FUN_005179c0`
  - matching load path
  - calls `FUN_004d7ea0` in the same dedicated "map" phase before loading the main thing/object array

Interpretation:

- the per-cell hoarding segment data is not some optional cache
- it is a first-class serialized map section in TPW saves

## Land-buying findings

- `FUN_0048e610`
  - `mb_buy` is real UI, not dead text
  - several tool/action states are assigned here:
    - `0x209`
    - `0x20a`
    - `0x20b`
    - `0x20c`
    - `0x20d`
    - `0x20e`
    - `0x20f`
    - `0x210`
    - `0x211`

This strongly suggests TPW has a dedicated family of buy-land related modes.

## Parcel / boundary structure

- `FUN_00540bd0`
  - initializes a `0x260`-byte structure
  - clears a block of side/edge state around offsets `0x20e..0x21d`
  - resets counters at `0x20c` and `0x21e`

- `FUN_00540d90`
  - loads/fills that same structure from serialized data
  - reads side bytes around `0x20e..0x21d`
  - recomputes `0x20c` by counting a subset of those edge flags

Interpretation:

- this looks like owned-edge / parcel-boundary state
- it does not look like mission completion logic

## Loader relationship

- `FUN_00541310`
  - builds a list of records
  - repeatedly allocates `0x260`-byte objects
  - initializes each with `FUN_00540bd0`
  - loads each with `FUN_00540d90`

This is the strongest evidence so far that TPW land/boundary state is kept in a dedicated parcel-style structure.

## Click pipeline

Main Windows message path:

- `FUN_0046b600`
  - `WM_LBUTTONDOWN` / similar path calls `FUN_00658af1`
  - button-up path calls `FUN_00658b5b`
  - `WM_MOUSEWHEEL` calls `FUN_00658bcb`

Engine event conversion:

- `FUN_00658af1`
  - queues engine message `0x10005` for button down

- `FUN_00658b5b`
  - queues engine message `0x10004` for button up

- `FUN_00658bcb`
  - forwards mouse-wheel style input as engine message `0x1000d`

Message queueing:

- `FUN_00658ccc`
  - gatekeeper / router
  - forwards accepted messages into `FUN_006697e3`

- `FUN_006697e3`
  - queues the message into an internal ring buffer

Queued click consumer found so far:

- `FUN_0066d001`
  - handles `0x10005` and `0x10004`
  - on button `0`:
    - button down -> `FUN_0066cf17(1, coords)`
    - button up -> `FUN_0066cf17(0, 0)`

- `FUN_0066cf17`
  - stores press/release state and click coordinates
  - on press calls `FUN_0065e549`
  - on release calls `FUN_0065e56e`

- `FUN_0065e549`
  - captures the active pressed controller

- `FUN_0065e56e`
  - clears the pressed controller
  - then calls `FUN_006589f9`

- `FUN_006589f9`
  - refreshes the active hovered/target object after release
  - this appears to be focus/hover maintenance, not the buy transaction itself

Additional click-state detail:

- `FUN_0066cf17`
  - on press:
    - stores click coordinates at `+0x160/+0x162`
    - sets pressed flag at `+0x164`
    - calls `FUN_0065e549`
  - on release:
    - clears pressed flag at `+0x164`
    - calls `FUN_0065e56e`

- `FUN_0065e549`
  - captures the active pressed controller in `DAT_00faa5e8`

- `FUN_0065e56e`
  - clears the active pressed controller
  - then calls `FUN_006589f9`

## Stronger land-buy candidate

The most useful function found so far is:

- `FUN_00528a70`
  - takes map position / orientation / mode-like inputs
  - inspects nearby grid contents with `FUN_004d8300`
  - branches on local tile/object kinds such as:
    - `0x0b`
    - `0x10`
    - `0x17`
  - creates engine commands through `FUN_00532fc0(...)`

Important command ids emitted there:

- `0x20b`
  - emitted from case `0x0b` when `param_6 != 0`
- `0x210`
  - emitted from case `0x10` when `param_6 != 0`

Other nearby command ids used in the same area:

- `0x104`
- `0x10b`
- `0x110`
- `0x118`
- `0x201`
- `0x204`

Why this matters:

- these command ids sit in the same numeric family as the `mb_buy` tool states (`0x209..0x211`)
- `FUN_00528a70` is not generic UI code, it is grid-aware and edge-aware
- this is currently the strongest candidate for the buy-land action generator or pre-commit validation layer

Related note:

- `FUN_005286a0` is called recursively from `FUN_00528a70`
  - validates a `2x2` block of map cells around the candidate edge
  - if `FUN_0052faf0()` reports mode `1`, it emits `0x10b` in preview mode and `0x20b` in commit mode
  - if `FUN_0052faf0()` reports mode `2`, it emits `0x110` in preview mode and `0x210` in commit mode
  - this confirms the helper is not generic plumbing: it is part of the concrete land-edge / boundary action generator

Caller context:

- `FUN_005234d0`
  - calls `FUN_00528a70(...)` from an active tool/controller path
  - this is part of live gameplay interaction, not just load/save code

- `FUN_00524960`
  - also calls `FUN_00528a70(...)`
  - in its larger path it repeatedly refreshes edge visuals / adjacency style commands such as `0x81`, `0x83`, `0x85`, and `0x86`
  - this strengthens the idea that TPW updates hoarding-like boundary presentation from runtime edge state

## Current interpretation

Most likely TPW model:

- land buying is real and uses dedicated buy-tool modes
- parcel ownership / edge state is stored separately from hoarding polygon data
- hoardings are still first-class runtime objects and likely respond to parcel state

So the likely relationship is:

- parcel / edge ownership decides where the park boundary is
- hoarding runtime objects and `Hoardings.sam` describe or support the visible boundary system
- TPW does not use the TPI mission-boundary flow

## Likely OpenTPI mismatch

Current OpenTPI behavior:

- `SamLoader.ParseHoardings(...)`
  - reads `HoardingClicks` with an axis swap
- `LevelLoader.TileFloor.BuildLockedTileMask(...)`
  - treats `Hoardings.sam` as a filled inside/outside polygon
- `LevelLoader.TryLoadHoardingsWithLayout(...)`
  - converts polygon points into simple step anchors
  - infers only three archetypes:
    - end
    - corner
    - straight

Why this is probably wrong:

- original TPW appears to maintain hoarding runtime objects with:
  - neighbours
  - hoarding-neighbour flags
  - tile data
  - segment numbers
- that is richer than a simple polygon fill plus naive corner detection

Most likely error in OpenTPI:

- we use `Hoardings.sam` as the authoritative park mask
- then we reconstruct visible hoardings from polygon geometry alone
- the original game likely derives displayed hoardings from parcel-edge state plus ordered hoarding segments and neighbour metadata

More concrete mismatch against current code:

- `LevelLoader.TileFloor.BuildLockedTileMask(...)`
  - assumes hoarding is fundamentally a filled inside/outside area

- `LevelLoader.TryLoadHoardingsWithLayout(...)`
  - samples the click polygon every two tiles
  - reduces the result to only:
    - end
    - corner
    - straight

- original TPW evidence now points to:
  - per-cell boundary objects
  - neighbour flags
  - hoarding-neighbour flags
  - tile data
  - explicit segment numbering

So the most likely visual bug is not just "wrong polygon points". It is that OpenTPI currently skips the original runtime boundary graph and instead synthesizes the displayed hoarding from a much poorer polygon-only approximation.

## Current save-parser gap in OpenTPI

OpenTPI save support today:

- `TpwsSaveFile`
  - decompresses the save payload
  - heuristically locates the object pool
  - extracts path tiles from the command stream
  - exposes a small editable primary state block

- `GmsFile`
  - currently exposes only markers, ASCII strings, and front record tables

What is missing relative to the TPW findings above:

- no parser for the dedicated map-cell save section
- no decoding of the per-cell status byte that selects the hoarding-segment payload
- no decoding of hoarding runtime fields such as:
  - `mNeighbours`
  - `mTileData`
  - `mHoardingNeighbours`
  - `mSegmentNumber`

Practical implication:

- if we want to reproduce TPW hoarding display accurately, a strong next route is to extend `TpwsSaveFile` with a parser for the serialized map-cell block rather than trying to infer everything from `Hoardings.sam`

Practical consequence:

- our locked/open region may be wrong
- our segment ordering may be wrong
- our choice of end/corner/straight pieces may be wrong
- corners and joins can look plausible while still not matching the original runtime layout

## Still unresolved

Not yet identified:

- the exact buy-land commit function for tool states `0x209..0x211`
- the precise place where parcel ownership changes trigger hoarding regeneration or hoarding-neighbour updates

Best next step:

- trace `FUN_005286a0` and then follow the command ids `0x20b` / `0x210` from `FUN_00532fc0(...)` to locate the actual land-purchase commit path
- trace callers/usages of the `mSegmentNumber`-bearing hoarding object and any functions that read `mHoardingNeighbours`, because those are the best leads for the original display/layout calculation

## Fence display

The piece chooser and placer are now read: see "Theme Park World park fence" in `docs/decompile/subsystem-parkmap.md`.
