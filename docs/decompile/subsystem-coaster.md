---
title: Roller Coaster System
summary: Coaster struct layout, track/pylon/cross-section hierarchy, car list, and save/load structure.
kind: reference
status: active
audience: both
last_verified: 2026-12-24
source_paths:
  - OGData/Game.exe
related:
  - index.md
  - subsystem-ride.md
  - subsystem-peep.md
  - subsystem-parkmap.md
---

# Roller Coaster System

## Overview

Roller coasters are the most structurally complex objects in the game. Each coaster instance is a
node in the linked list at `DAT_00a14c28`. A coaster has three nested sub-structures:

1. **Cars/trains** — the ride vehicles, linked through the coaster's `[0x15]` car list.
2. **Pylons** — flat array at `coaster[0x4a]`, each defining one support structure with geometry.
3. **Cross-sections** — per-pylon geometry records that hold the spline float arrays for rail shape.

Track segments are defined per-car via a short array at `car + 0xb4`. The pylon/cross-section
geometry feeds `thunk_FUN_004cbd10` (spline creation).

---

## Globals

| Global | Role |
|--------|------|
| `DAT_00a14c28` | Coaster linked-list head (next = `[0x06]`) |
| `DAT_00a14c2c` | Current coaster's segment array ptr (`coaster + 0x0f`; set during load) |
| `DAT_00a14c34` | Current coaster ptr (temporary; cleared after load loop) |
| `DAT_00a183e0` | Coaster being simulated this frame (set/cleared by `Coaster_SimTick`) |
| `DAT_00a14744` | Coaster edit mode active flag (1 = editing, 0 = normal) |
| `DAT_00a14748` | Coaster count total |
| `DAT_00a1474c` | Coaster ID counter / next-id |
| `DAT_00a17ea8` | Coaster global state flag |
| `DAT_00a14818` | Arg passed to spline-creation call (route table?) |

---

## Coaster Object Layout

Accessed via `DAT_00a14c28` linked list; next at `[0x06]`.

| DWORD index | Byte offset | Type | Role |
|-------------|-------------|------|------|
| `[0x00]` | +0x00 | DWORD | **Flags** (see bit table below) |
| `[0x01]` | +0x04 | DWORD* | Metadata ptr (at `+0x2e8` = total pylon count; `+0x4` = cross-sect count) |
| `[0x02]` | +0x08 | DWORD | Active car/segment count (decremented by `Coaster_AdvanceCarSegment`) |
| `[0x03]` | +0x0c | USHORT | ? |
| `[0x04]` | +0x10 | DWORD | **Ride asset ID** (index into `DAT_00a327a4` asset table) |
| `[0x05]` | +0x14 | DWORD | Spline handle (returned by `thunk_FUN_004cbd10`) |
| `[0x06]` | +0x18 | DWORD* | **Next coaster ptr** |
| `[0x07]` | +0x1c | DWORD* | First active segment ptr (updated by `Coaster_AdvanceCarSegment`) |
| `[0x08]` | +0x20 | DWORD | ? |
| `[0x09]` | +0x24 | DWORD* | Current/tail segment ptr (advanced each sim tick) |
| `[0x0b]` | +0x2c | DWORD | Composite field (CONCAT of two USHORTs) |
| `[0x0f]` | +0x3c | USHORT | State flags: bit 0 = has-leader-car, bit 1 = is-animated |
| `[0x13]` | +0x4c | DWORD* | Track segment list head (next at segment `+0x28`) |
| `[0x15]` | +0x54 | DWORD* | **Car/train list head** (next at car `[0x19]`) |
| `[0x16]` | +0x58 | DWORD* | ? |
| `[0x18]` | +0x60 | DWORD* | Front car ptr (set when `flag[0x9c] & 2`) |
| `[0x19]` | +0x64 | DWORD* | Rear car ptr |
| `[0x1a]` | +0x68 | DWORD* | Dispatch queue slot ptr (sub-obj: `[1]` byte flags, `[0xb]` = next ptr; managed by sim tick) |
| `[0x1b]` | +0x6c | DWORD* | Active car ptr (car currently being simulated; passed to `Coaster_AdvanceCarSegment`) |
| `[0x3c]` | +0xf0 | USHORT | ? |
| `[0x3d]` | +0xf4 | USHORT | ? |
| `[0x49]` | +0x124 | DWORD* | End/rear pylon ptr (used by `Coaster_GetLeadCarFrame` when non-zero) |
| `[0x4a]` | +0x128 | DWORD* | **Pylon array base** (flat array; count from `[0x01]+0x2e8`) |
| `[0x50]` | +0x140 | DWORD | Composite field (CONCAT of two USHORTs) |

### Coaster flags at `[0x00]`

| Bit | Meaning |
|-----|---------|
| `0x001` | Active/exists |
| `0x002` | Track built (set after load) |
| `0x020` | State flag A (from save `local_9c & 4`) |
| `0x040` | State flag B (from save `local_9c & 8`) |
| `0x080` | State flag C |
| `0x100` | State flag D |
| `0x200` | State flag E |
| `0x400` | State flag F |
| `0x800` | State flag G |
| `0x1000` | ? |
| `0x1001` | Activated + some sub-flag |
| `0x4000` | Set after load to mark coaster found |

---

## Car / Train Subobject

Accessed via `coaster[0x15]` linked list; next = `[0x19]`.

Segment array starts at byte offset `+0xb4` (`[0x2d]`) within the car struct.

| DWORD index | Byte offset | Type | Role |
|-------------|-------------|------|------|
| `[0x00]` | +0x00 | INT | **Type**: 2 = segment car (has segment short array) |
| `[0x01]` | +0x04 | BYTE | Car type index (used to look up asset frame from `DAT_00a327a4`) |
| `[0x02]` | +0x08 | DWORD | **Car flags** (see bit table below) |
| `[0x19]` | +0x64 | DWORD* | Previous car ptr (bidirectional coaster car chain) |
| `[0x1a]` | +0x68 | DWORD* | Next car ptr (bidirectional coaster car chain) |
| `[0x2c]` | +0xb0 | DWORD | Segment count (max 0xff) |
| `[0x2d+N]` | +0xb4… | USHORT[N] | Segment short array (one entry per segment) |
| `[0x36]` | +0xd8 | DWORD | ? |
| `[0x37]` | +0xdc | DWORD | ? |
| `[0x38]` | +0xe0 | DWORD | ? |
| `[0x3a]` | +0xe8 | DWORD | ? |
| `[0x3e]` | +0xf8 | DWORD | ? |
| `[0x40]` | +0x100 | `CoasterRideState*` | Per-dispatch ride-state object; consumed by `Coaster_SimTick` (`004765e0`) and its visual/controller path, not a static asset descriptor |

### CoasterRideState (`car + 0x100`, observed span 0x48)

`004716f0` allocates this 0x48-byte object through `004b6df0` (`GlobalAlloc` with fixed/zero-init).
Its third argument is stored unchanged at `state+0x04`. With bit `0x04` clear, it appends the state
to the owning coaster's normal list at `coaster+0x4c/+0x50`; with bit `0x04` set, it instead writes
`coaster+0x68=state` without linking or checking/releasing a prior cache value. Of the six direct
thunk callers, only `00477035` supplies `0x07` (`0x04|0x02|0x01`); no creation caller supplies
`0x08`. `00473420` allocates each 0x104-byte car, links it into the coaster chain, then `00472e20`
attaches the active dispatch association at `car+0x100` and appends it to the state's five-car group.
`state+0x18` is borrowed configuration from coaster metadata, not state-owned.

`004765e0` consumes only the active association: it refreshes/rebuilds the group and clears
`car+0x100`; it frees neither car nor state. State teardown `00481a70` walks only the normal chain
from `coaster+0x4c` via `state+0x28` (head/tail/count: `+0x4c/+0x50/+0x40`). Every state first
calls coordinate/slot release `004a8a80(state+0x0c,state+0x10)`, then `GlobalFree(state)`. If
`state+4 & 1`, it instead calls `00471fb0` for first-car subordinate resources and does not free a
car. Otherwise, controller must be non-null; if its byte 0 bit 4 is set, `00481aa0` destroys every
entry in `state+0x34[0..+0x30)` through `00473a70` (no five-entry or null guard); if clear, it frees
the state while leaving grouped cars and their `car+0x100` association intact. Selected/all-coaster teardown
calls this path via `00477460`/`00477660`; individual runtime removal `0048a480` unlinks a car before
calling `00473a70`; `state+0x18` is not released as owned state memory. Cached state nodes initially
live at `coaster+0x68`, outside this teardown walk. `00475cf0` later
sets cached `state+0x04 |= 0x08`, fills state fields `+0x08/+0x0c/+0x10/+0x1c/+0x20/+0x24`, and
links that same cached pointer as normal-list tail without clearing `coaster+0x68`
(`00475f91..00476006`). `004765e0` conditionally performs the inverse operation, not promotion:
when the current coaster has bit `0x04` and `DAT_00a14c1c==0`, it unlinks the cached tail,
clears state links/index and flag `0x08`, decrements count, and retains `coaster+0x68`. If
`DAT_00a14c1c!=0`, no such unlink occurs. Thus a linked cache node can remain list-owned across
ticks, while a later normal teardown can leave `coaster+0x68` stale. The normal creator route
`00476be0 → 00476e10` invokes cached construction once on a freshly zeroed coaster: it has a single
caller and `00476e10` skips its setup entirely when `coaster+0x40!=0`. `Coasters_LoadSave`
(`004782e0 → 0047864c`) finds an **existing** coaster by saved asset ID, replaces its array pointers,
and calls `00476e10` without freeing its state-list/cache fields. `004782e0` itself never writes either
field; `004819f0` separately zeros `coaster+0x38..+0x54` (including count `+0x40`) but preserves
`+0x68`. In `00476e10`, normal list creation depends on `0049a3d0(asset,0x400000,key)`: it linearly
scans `asset[8][4]+0x7c` (stride `0x14`) for matching key and mask bit, returning −1 otherwise.
This is a per-instance 0xb8-byte clone of the template model header, built by
`004c3710 → 004ac0e0 → 004aafb0`; its `+0x48` is the record count and `+0x7c` the record pointer.
The underlying on-disk representation is an `.md2` blob loaded verbatim by `004d6f20` on the
`004c2080` template path. File offset `0x48` is the `u16` record count, while file offset `0x7c`
is relocated in place to the record-array pointer; `004d70c5..004d70f9` relocates non-zero record
`+0x0c/+0x10` offsets across `count` records of stride `0x14`. Thus `0049a3d0` reads record flags
at `+0x00` and key at `+0x04` from the loaded `.md2` data. The meanings of `+0x08/+0x0c/+0x10` and
record flag bits are unresolved.
Keys are 1/2/3 if asset flag `0x20` is set and 2/3 otherwise; the cache creation is unconditional
afterward. Therefore a zero-hit setup demonstrably leaves `+0x40==0` while creating `+0x68`, making
the load-time overwrite condition structurally reachable. The setup path is created only through
`004c3710` when arg-2 bit `0x200` is set and `00476a80` finds template bit `0x40000`; it calls
`00476be0(templateId, assetId)`, which stores the asset ID at `coaster+0x10`. The load path matches
that saved ID against existing `coaster+0x10` values, so it cannot introduce an uncreated asset.
The matching `DAT_00a14750` table is separate from the coaster list: `0046df10` appends a `0x35c`
object and copies its arg-1 template ID to object `+0x04`; `00476be0` resolves that field against
its requested template ID. Its caller `0046db70` marks `DAT_00a3c87c[templateId]+0x04 |= 0x40000`.
The apparent second writer at `0046ef3a` is only a teardown cursor; it frees sub-allocations, clears
table slots and zeroes the count. `0043d890` creates the template ID in `obj+0x5e4` through
`004c2e20`, then passes it as arg-1 to `0046db70` only when `obj+0x14c==3`. Its source descriptor
provides a name at `+0x0c` plus two string-object members (`+0x18`, `+0x2c`), rather than a
proven inline path string. `0043d580` builds it by querying children of the BSS pointer
`DAT_00a0658c`, using named `Rides` and `Features` nodes and a static `"*"` string object
(`DAT_00a0b128`, initialized at `00439a70`). The previously noted `0043cab0 → 0043d580` notation is
not a proven call edge: inspection of `0043cab0` shows reads of `DAT_00a0658c` and calls to the
find-child helper, but no call to `0043d580`; a complete direct/indirect caller chain is unresolved.
Likewise, all identified code references to `DAT_00a0658c` read it through that helper; its producer
is not established. The Arabian WAD contains the byte strings `arcade.hmp` and `arcade.MD2`, but
this alone does not connect any `Rides`/`Features` node to `sideshow/arcade`. Runtime dispatch target,
selected node and source/config identity need capture together to establish that link. At the later
category-3 gate, `0043d890` obtains a string through a virtual call using static `"coaster"`
(`DAT_00a0ae70`, initialized at `00439040`) and formats it with `%s\\%s`. The virtual-property
semantics and the other path argument remain unresolved. The two shipped `qickload.txt` files are
only MD2 name lists and are not this descriptor source. The `0x660` runtime object's constructor
`0043c210` does not set category `+0x14c`; it is populated earlier by the schema-driven text parser
`00419c00/00419cd0` into subobject `+0x04` (so object `+0x14c == subobject+0x148`). Precisely, it
is the type-6, range-checked `Bumper.WhichTrackType` schema field (index 92): decimal values 0–3 are
accepted and `3` reaches the coaster gate unchanged; 4+ is rejected. The semantic meaning of 3 is
not established by the parser. `004c2e20` constructs the `.md2`
path through `004c1740/004c2080`; on success it appends the returned object to
`DAT_00a3c87c[++DAT_00a32504]` and returns that one-based template ID (or zero on failure). It does
no name deduplication. In the shipped corpus, 32 of 662 WAD-contained `.sam` files set
`Bumper.WhichTrackType 3` (the remaining values are 0:78, 1:7, 2:7; absent:538). Their template-name
to-MD2 mapping and thus their lookup-record hit counts remain unmeasured at runtime; the `.sam` files live
within WAD archives, not as loose files. At the separate corpus level, their 32 WADs contain 552 MD2
entries: 96 have at least one `0x400000` record for keys 1–3 (224 matching records: 96 key-1, 64 key-2,
64 key-3), while 456 have no such readable hit. This does not establish which MD2 `004c2e20` loads or
whether any runtime setup takes the zero-hit path. The descriptor's on-disk source and prefix construction remain unresolved.

| Offset | Type | Role |
|--------|------|------|
| `+0x00..+0x17` | 24 B | Copied dispatch/control header (`00472a70`); semantics not fully recovered |
| `+0x18` | pointer | Controller/configuration object passed to `00471a40`; it is **not** a scalar ride ID. Its `+0x00` bit 0x08 selects pose/link targets, `+0x18` is an asset-table record selector, `+0x1c..+0x28` are flag-gated asset-relative indices, and `+0x68/+0xbc/+0xc0/+0xc4` control placement/interpolation. |
| `+0x20` | DWORD | Primary value used in lead-car visual setup |
| `+0x30` | DWORD | Current number of car pointers |
| `+0x34..+0x44` | `CoasterCar*[5]` | Rebuilt by `00472a70`; `00471a40` iterates exactly `[0, +0x30)` |

`Coaster_SimTick` treats a one-car state as terminal (clear the entry and decrement the count). For a
multi-car state it calls `00472a70` to replace the first 0x48 bytes and rebuild this five-entry list,
then calls `00471a40(controller, state, 0, 0)`. `00471a40` is confirmed to consume the controller and
cars for visual/animation setup; the name `Coaster_StartRide` remains only likely.

### Car flags at `[0x02]`

| Bit | Meaning |
|-----|---------|
| `0x001` | ? |
| `0x002` | ? |
| `0x004` | ? |
| `0x040` | ? |
| `0x080` | ? |
| `0x100` | Non-rear status (cleared on rear car) |
| `0x8000` | Ready-to-advance (car has completed current segment; triggers `Coaster_AdvanceCarSegment`) |
| `0x10000` | Front car of train |
| `0x20000` | Rear car of train |
| `0x40000` | Advance-in-progress (cleared during advance) |
| `0x50000` | Front-car-advancing (set on front car during advance) |
| `0x80000` | ? |
| `0xa0000` | Rear-car-state (set on rear car during advance) |
| `0x200000` | Segment-updated (set on car and linked car at `+0x68`) |
| `0x400000` | ? |

---

## Pylon Subobject

Flat array at `coaster[0x4a]`; stride 0x20 DWORDs (0x80 bytes).
Count from `coaster[0x01] + 0x2e8`.

| DWORD index | Byte offset | Type | Role |
|-------------|-------------|------|------|
| `[0x00]` | +0x00 | DWORD | Pylon ID / flags |
| `[0x01]` | +0x04 | DWORD* | Metadata ptr (`+0x4` = cross-sect count, `+0x2e8` = total pylon count) |
| `[0x03]` | +0x0c | BYTE | ? |
| `[0x04]` | +0x10 | USHORT | ? |
| `[0x0a]` | +0x28 | DWORD* | Cross-section array ptr (stride 0x18 DWORDs = 0x60 bytes) |
| `[0x0e]` | +0x38 | DWORD | ? |
| `[0x19]` | +0x64 | DWORD | ? |
| `[0x1a]` | +0x68 | DWORD | ? |
| `[0x1d]` | +0x74 | DWORD | ? |
| `[0x1e]` | +0x78 | DWORD | ? |

---

## Cross-Section Subobject

Per-pylon array at `pylon[0x0a]`; stride 0x18 DWORDs (0x60 bytes).
Count from `pylon[0x01] + 0x04`.

| DWORD index | Byte offset | Type | Role |
|-------------|-------------|------|------|
| `[0x00]` | +0x00 | DWORD | Flags (bit 0 = inactive) |
| `[0x01]` | +0x04 | DWORD* | Material/asset ptr (`+0x18` byte flags; `+0x0c/0x30/0x44` = frame ptrs) |
| `[0x03]` | +0x0c | DWORD | Animation/asset handle (`thunk_FUN_004c44a0` loads sprite) |
| `[0x0a]` | +0x28 | DWORD* | Float array A ptr (count = `[0x0c]`; geometry spline points) |
| `[0x0b]` | +0x2c | DWORD* | Float array B ptr (count = `[0x0d]`; geometry spline points) |
| `[0x0c]` | +0x30 | DWORD | Float array A count |
| `[0x0d]` | +0x34 | DWORD | Float array B count |
| `[0x11]` | +0x44 | BYTE | ? |

Cross-sections with `flags & 1 == 0` are visible/active; they participate in sub-segment visibility
determination based on the cross-section's position within the train's segment array.

---

## Named Functions

| Address | Name | Confidence | Role |
|---------|------|------------|------|
| `00477870` | `Coasters_LoadSave` (write) | confirmed | Write coaster state to save stream |
| `004782e0` | `Coasters_LoadSave` (load) | confirmed | Read coaster state; rebuild pylons, cars, spline |
| `004765e0` | `Coaster_SimTick` | confirmed | Per-frame sim: iterate list, advance car segments, manage dispatch queue, trigger ride events. Called from `GameLoop_Update` + `Screen_ATMLoop` |
| `004769e0` | `Coaster_AdvanceCarSegment` | confirmed | Advance active car to next segment; update front/tail ptrs; decrement active count; call `thunk_FUN_00489dd0` on new segment |
| `004a0a70` | `CoasterEditor_EntityUpdate` | confirmed | Per-frame coaster editor entity update (render loop, arg 2) |
| `004cbd10` | `Coaster_BuildSpline` | suspected | Creates spline from pylon/section data; returns handle stored at `coaster[0x05]` |
| `00477120` | `Coaster_InitCar` | suspected | Init car/train for a coaster instance |
| `00476e10` | `Coaster_SetupTrack` | suspected | Setup track from asset data |
| `00475090` | `Coaster_ApplyOpen` | suspected | Apply "is open" state to coaster |
| `00481b10` | `Coaster_Activate` | suspected | Activate coaster; set flags 0x1001 |
| `00471a40` | `Coaster_StartRide` | suspected | Start a specific segment's ride animation |
| `0047d500` | `Coaster_PostLoad` | suspected | Post-load fixup: rebuild geometry, update segment pointers |
| `00486cd0` | `Coaster_RebuildTrack` | suspected | Rebuild track after load |
| `00485690` | `Coaster_SetRunning` | suspected | Set coaster running state (param = run mode) |
| `004733a0` | `Coaster_FindSegmentAtPos` | likely | Find segment matching a terrain-grid position (world X + row×terrain_width); walk all coasters |
| `004761d0` | `Coaster_FindSegmentByTile` | likely | Find segment matching tile position; return segment ptr (variant of above) |
| `0047c330` | `Coaster_GetSplineByTag` | likely | Walk list; find coaster by tag at `[0x09]` (+0x24); return spline handle `[0x05]` |
| `00476ae0` | `Coaster_FindByAssetID` | likely | Walk list; find coaster by asset ID at `[0x04]` (+0x10); return coaster ptr |
| `00476b10` | `Coaster_GetLeadCarFrame` | likely | Find coaster by asset ID; if flag `0x800`, return frame from end/first pylon sub-obj |

---

## Save/Load Notes

- `Coasters_LoadSave` (write) iterates `DAT_00a14c28` linked list and writes nested chunks. It does
  **not** write raw `CoasterRideState`, its five car pointers, `state+0x18`, or `car+0x100`.
- `Coasters_LoadSave` (load) reads the same chunks and calls placement/spline APIs to reconstruct
  coaster geometry and dispatch state rather than restoring raw pointers.
- The load path calls `FUN_00477120` + `FUN_00476e10` + `thunk_FUN_004cbd10` to rebuild each
  coaster's car, track, and spline from saved asset ID + pylon data; `00474b60` reaches
  `004716f0`/`00473420`, so group arrays and active associations are rebuilt by `00472e20`.
- It saves two 16-bit state position values (`state+0x0c/+0x10`) inside each saved car record;
  pointer-bearing/group fields are excluded. Cars with `state+4 & 0x10` are omitted from the
  ordinary car loop (eligibility meaning not fully resolved).
- Segment IDs are read then fixed up through `00481120(coaster+0x3c, saved_id)` after car/state
  reconstruction. Cross-section resource field `+0x0c` is recreated through `004c44a0`; geometry
  float pointers `+0x28/+0x2c` come from new allocations and receive only serialized payloads.

---

## Port status and order

Nothing of this runs in OpenTPI yet (checked 2026-12-24).

Found in the data:

- 51 prebuilt layouts in the pinned copy, `Data/my coasters/*.cos` and `Data/My Coasters/*.cos` (two
  folders that differ only by case); the checked Inc install has none. Parsed by
  `OpenTP.Files` `CosFile`.
- `Game.exe` names pylon fields `Level`, `Loft`, `Rotate`, `Wobble`, `Pitch`, `IsSpecial`,
  `IsFirstSpecial` (strings at `009ae640`), and editor actions `ACTION_COASTER_*` (55–68).
- `CoasterEditExtents` in the settings bounds the editor.

Order of work, each step visible in game:

1. Parse `.cos`: done; the four pylon values are not yet named.
2. Draw a prebuilt layout: preview done (`LevelLoader.CoasterPreview.cs`, debug menu, Attractions tab)
   with the coaster's own pylon and track models and a stand-in curve; the spline (`004cbd10`) is not
   traced and special pylons are drawn as standard ones. Five cars (`car.MD2`) run along it at a
   stand-in speed (`CoasterTrain.cs`).
3. Run a train on it (`004765e0`), then board visitors through the existing queue.
4. Track rides without free height (go-karts, water rides): placement with the two track arrows and the
   queue/exit pair noted in [progress](../summary/progress.md).
5. The editor: place, move, loft, rotate, wobble, stack, close the loop, costs.
6. Save and load.

## `.cos` design file

Writer `0048f110` (called by `00493440`), little-endian, no compression. All 51 files parse to their
last byte.

| Part | Content |
|---|---|
| version | u32 `2` |
| name | 33 pairs of UTF-16 characters: line 1 and line 2 interleaved |
| header | five i32: unknown (0), ride `Info.Id`, cost (likely), origin x, origin y |
| size | i32 width, i32 depth |
| footprint | 40 x 40 cells of 8 bytes: i32 value, u8 flag, 3 padding |
| pylons | i32 count, then count x (i32 x, i32 y, u8 flag bit 6, u8 flag bit 7) |
| records | count x (i32 flags, i32 kind, f32 `+0xe0`, f32 `+0xe8`, f32 `+0xd8`, f32 `+0xdc`, i32 n, n x i32 segments) |

The reader (`0048ff00`) stacks each pylon `kind` times (its level) and adds the placement rotation to
`+0xe0` (so `+0xe0` is `Rotate`). File order is track order. Which of `Loft`, `Wobble`, `Pitch` the
other three floats are stays open.

## Pylon and track models

In each coaster archive (read from `levels/arabian/rides/apcoast.wad`):

- `stdpylon.MD2`: `base` tile quad (10 units), `cc_pylon` whose `TrackDummyCentre` is at height 8.73,
  and `cc_stack` whose `StackHeightNode` gives 18.88 per level.
- `track.MD2`: one straight piece, 10 units long; not used to draw the rail.
- `looppylon*.MD2`: loop parts, not used yet.

## Buying and building

A design's ride id is the `Info.Id` of the ride it is built from. In the build window such a ride
lists its designs on lines under its name; a design is drawn around the placed station and goes with
it. The file's footprint grid holds the station at its origin and the pylon cells, which confirms
the anchor tile. The file's cost is paid with the ride (its meaning as a price is inferred).

Buying the ride's own line gives the station its pylons and an open track (`CoasterBuilder.cs`):
the shape's `<` and `>` cells and the start pylon four cells beyond (`CoasterPlacementShape` `I`).
Yellow cells show where the next pylon may go, a blue ghost follows the mouse, and a click on the
start pylon links the loop.

The builder's left panel uses the original models `ui.wad/cb_*.MD2`: build, raise, turn (45°),
move, insert, remove a support, set a prefabricated loop and remove the track work; the single loop,
swap and incline are grey. The tools
act on the player's supports before the loop is linked; a linked track cannot be reopened.

Visitors ride a closed track: the script's `COAST` is not ported, so the train answers the boarding
variables (`ParkVisitors.Coasters.cs`): load, one lap, unload. Riders are not drawn.

A support may break a path, never an attraction, a queue or the gate's path. An OpenTP save keeps
each ride's pylons and whether the loop is linked (`SavedTrack`); the coaster chunks of original
saves are not read.

A loop is a pair of pylons whose record flags carry bit `0x40`, the first also bit `0x80` (in "The
King", six pairs in a row make its corkscrews); the builder's prefabricated loop sets such a pair
three cells apart, at the rates of `asPylonControls[1]`. The loop's shape drawn between the pair is
OpenTPI's: the original's loop spline is not traced.

Not done: the single loop tool, other special pylons, loft and wobble, editing a closed track, refund
on demolition.

Each ride's archive names its pieces differently (`stdpylon`/`pylon`/`pole`, `car`/`cart`); the log
and boat rides have no `track.MD2` and get a plain strip.

## Pylon and track geometry

- Height (`00473bf0`): `fMinHeight + (fMaxHeight - fMinHeight) * loft`, from `coaster.sam`. In a
  `.cos` record the floats are yaw (`+0xe0`), loft (`+0xe8`), bank (`+0xd8`) and pitch (`+0xdc`); the
  second integer is the brace's rank on its pylon, not a height level. Braces stacked on one pylon add
  their heights; the gap the game adds between them is not traced.
- Yaw is `atan2(dx, dz)` in the design's cells (799 of the shipped pylons agree). A positive pitch goes
  down and the bank has the sign of the turn (both read off the designs).
- The track passes along the pylon model's X axis (`TrackDummyIn`, `TrackDummyOut`).
- The rail is `coaster.sam`'s `asCrossSectionPoints1` / `asCrossSectionEdges1` swept along the curve
  with `asTextureData`. The curve is a Bezier with controls a third of the way along each pylon's
  direction; the game's own tangent lengths are not reproduced.

## Placement, price, curve and speed

Defaults of the game's coaster type, which no shipped `coaster.sam` overrides unless said:

- Reach: squared distance 9 to 64 cells (loop pylons 9 to 81). Angle at the last pylon at least 80 to
  50 degrees over that reach, 140 to 110 out of the station.
- Price of a design: the ride's price plus, per pylon, `fCostPerUnit` + `fCostPer2DLength` x cells to
  the next + `fCostPerHeight` x height / 10 (within a few percent on the 51 designs).
- Curve: Bezier controls a third of a tangent from each pylon; tangent `1.25` x gap, and on a loop's
  pylons straight up then straight down, 2.1 gaps towards the other loop pylon and 1.7 away.
- Train: each step `v += fAccelerationPerHeight (1.5) x height lost`, kept between `fMinSpeed` and the
  speed setting's limit; `sTrainType.uiMaxCars` cars. Units are taken as world units a second.

- Banking (`GetBankAtBrace`): a hand-built pylon leans by its turn x the speed there /
  `fAutoBankDivisor` / the two gaps beside it, unless `bNoAutoBanking`.
- Lift: where the speed carried from the station falls to the floor on a climb, the rail takes
  `asCrossSectionEdges2` and its chain texture scrolls at `fScrollRate`.

Not reproduced: the loft, rotate, incline and bank animations of the pylon models, the gap between
stacked braces, the loop, swap and incline tools, editing a closed track, several trains, riders drawn, excitement from
the track, the coaster chunks of original saves.
