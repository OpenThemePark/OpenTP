# Camera Subsystem — Theme Park Inc / Game.exe

Fully decompiled 2026-04-22. See also `subsystem-gamescreen.md` §Camera_PathFollow for pipeline context.

---

## Overview

The camera subsystem manages four concerns per frame:

1. **Position lerp + SetCamera** — handled before Camera_PathFollow (see subsystem-gamescreen.md §Render Pipeline).
2. **Path/ride follow** — `Camera_PathFollow` (`0x00488230`) applies target clamping and ride-board logic.
3. **Input + free movement** — `Camera_Update` (`0x00467930`) handles arrow keys, yaw, bounds.
4. **ATM / attract camera** — idle animation that tours attractions (see subsystem-gamescreen.md §ATM).

This document covers the path-follow system exclusively.

---

## 1. Camera_PathFollow — Full Algorithm

**Address:** `0x00488230`  
**Called from:** `GameLoop_Update` (`0x006a4fd0`) once per frame, after `Music_Update`.  
**No parameters, no return value.**

### Pseudocode (per-frame)

```
Camera_PathFollow():
  if camera_obj == null or camera_obj[0x40] == 0:
    return                        // no active path entity

  // Compute current yaw
  if ride_entity == null:
    yaw = DAT_00a145dc            // camera yaw global
  else:
    yaw = DAT_00a145dc - ride_entity[0xe0]  // subtract ride heading

  // --- Constrain X/Z targets (requires at least one mode bit and one axis bit) ---
  if (flags & 0x3f) != 0 AND (flags & 0x1e00) != 0:

    // Delta from current camera tile position to target
    dX = (target_X - cam_tileX) * scale_X       // DAT_00a25548, DAT_00a14688, DAT_00a25a7c
    dZ = (target_Z - cam_tileZ) * scale_Z       // DAT_00a2554c, DAT_00a1468c, DAT_00a256ac
    local_c = dX
    local_8 = dZ

    // Optional: rotate delta by yaw (bit 0x2000 = rotation-enabled mode)
    if flags & 0x2000:
      // sine-table rotation:
      //   angle_idx = ROUND(scale * yaw)
      //   angle_cos = SineTable[mask & ROUND((yaw + HALF_PI_OFFSET) * scale)]
      //   angle_sin = SineTable[mask & angle_idx]
      //   local_c = angle_cos*dX - angle_sin*dZ
      //   local_8 = angle_sin*dX + angle_cos*dZ

    // --- Z-axis constrain (bit 0x1400 active + Z has changed) ---
    if (flags & 0x1400) AND (local_8 != prev_Z OR (flags&0x1400 AND local_c != prev_X)):
      if flags & 0x400:   // linear Z clamp mode
        candidate = base_Z_angle + local_8
        clamp candidate to [DAT_00a257dc .. DAT_00a25660]
        DAT_00a25a8c[0] = clamped_value
        if NOT rotation mode:
          target_Z = (clamped - base_Z_angle) / scale_Z + cam_tileZ
        // Also update secondary Z pointer DAT_00a25a88 if non-null
      elif flags & 0x1000:  // rotation-matrix Z mode
        atan2(pfVar5) → local_10 = angle
        apply 3 Euler rotation steps to DAT_00a25a8c[0..2] via sine table
        update secondary pointer DAT_00a25a88 symmetrically
      dirty = true
      prev_Z = local_8      // DAT_00a25500

    // --- X-axis constrain (bit 0xa00 active + X has changed) ---
    if (flags & 0xa00) AND (local_c != prev_X OR ...):
      if flags & 0x200:   // linear X clamp mode
        candidate = base_X_angle + local_c
        clamp candidate to [DAT_00a25504 .. DAT_00a25638]
        DAT_00a254f0[0] = clamped_value
        if NOT rotation mode:
          target_X = (clamped - base_X_angle) / scale_X + cam_tileX
        // Update secondary X pointer DAT_00a254ec if non-null
      elif flags & 0x800:  // rotation-matrix X mode
        apply Euler rotation to DAT_00a254f0[0..2] via sine table
      dirty = true
      prev_X = local_c      // DAT_00a2565c

  // --- Ride / path node selection (bit 0x13f) ---
  if (flags & 0x13f) == 0: goto skip_ride

  iVar6 = ftol(...)       // tile X from float
  iVar7 = ftol(...)       // tile Z from float
  DAT_00a25610 = iVar7
  DAT_00a2562c = iVar6

  if flags & 0x180:       // bits 7 or 8 — ride-follow active
    if (flags & 0x80) AND ride_entity != prev_ride:
      // Ride-boarding path: resolve which path nodes span the ride
      // Chooses puVar12 (near node), puVar13 (far node) based on node chain flags:
      //   node[2] & 0x40/0x80 = directional flags
      //   node[0x1a] = forward-link ptr, node[0x19] = backward-link ptr
      // Then: Camera_PathNode_ClearHighlight(), DAT_00a25514 = puVar12
      //       Camera_PathNode_SetHighlight(puVar13, 1)
    else:  // flags & 0x100 = ride-follow mode
      // Check if camera tile has moved from previous (DAT_00a257bc, DAT_00a256a4)
      if node at (iVar6,iVar7) differs from ride's current node:
        new_node = PathNode_FindAtTile(0,0,0)
        Entity_SetDirtyFlag(camera_obj, 0)
        if new_node valid:
          // Validate node path capacity (new_node[0x30] < ride_capacity[0xcc])
          Camera_MoveToTile(camera_obj, ride_entity, new_node, iVar6, iVar7, ...)
          Camera_ComputeAudioDelta(ride_entity, ..., iVar6, iVar7)
          result = Camera_TryMoveTo(iVar6, iVar7, 0,0,0,0,0)
          // Set/clear bit 0x4000 on ride_entity[8] and linked entity[8]
      if DAT_00a03c94 == 0:
        Audio_AddTime(DAT_00a2568c)   // update global audio time accumulator

  DAT_00a256b0 = ride_entity   // store as "prev ride" for next frame

skip_ride:
  // --- Post-move camera update ---
  if dirty AND ride_entity != null:
    Camera_FinalizeRideMount(flags, ride_entity, camera_obj, 0, 0)

  // --- Sound distance update ---
  if (flags & 0x3f) AND ride_entity valid AND NOT dead AND DAT_00a03c94==0:
    dist = Camera_CalcSoundDist(camera_obj, 0, ride_entity, 0,0,0,0)
    iVar7 = RoundUp(dist) - ftol(...)
    Audio_AddTime(iVar7)

  // --- Entity dirty flag ---
  if DAT_00a2550c & 1:
    Entity_SetDirtyFlag(camera_obj, 0)
```

### Key observations

- **No spline / bezier interpolation inside this function.** The actual world-position camera lerp happens *before* `Camera_PathFollow` in the render pipeline (see `Camera_Update` + `SetCamera`). `Camera_PathFollow` only manages the *target tile* position and the *constraint angles*.
- **Axis constraints are linear clamp + optional rotation**, not spline. The rotation variant uses the sine lookup table for a 2D Euler rotation of a 3-element vector (stored at `DAT_00a25a8c[0..2]` / `DAT_00a254f0[0..2]`).
- **Ride boarding** uses path node linked lists (`node[0x19]` = prev, `node[0x1a]` = next).

---

## 2. Global State — Full Table

### Camera path flags word `DAT_00a25634`

| Bit(s) | Hex | Meaning |
|--------|-----|---------|
| 0 | `0x001` | Mode 1 active — ride Z-follow (CamMode1_RideFollow_Init) |
| 1 | `0x002` | Mode 2 active — X-constrain (CamMode2_ConstrainX_Init) |
| 2 | `0x004` | Mode 4 active — XZ-constrain or heading-follow |
| 3 | `0x008` | Mode 8 active — ride boarding |
| 4 | `0x010` | Mode 0x10 active — staff camera |
| 5 | `0x020` | Mode 0x20 active — free camera |
| 6 | `0x040` | Scroll-lock flag (set when ride has heading bit 0x80) |
| 7 | `0x080` | Ride-path follow active; triggers node selection logic |
| 8 | `0x100` | Ride-entity follow active (DAT_00a256a8 valid) |
| 9 | `0x200` | X-axis linear clamp active |
| 10 | `0x400` | Z-axis linear clamp active |
| 11 | `0x800` | X-axis rotation-matrix mode |
| 12 | `0x1000` | Z-axis rotation-matrix mode |
| 13 | `0x2000` | Apply yaw rotation to X/Z deltas |
| 14 | `0x4000` | Scroll-lock override flag |

**Axis-enable guard:** execution of the constraint code requires `(flags & 0x3f) != 0` (a mode bit set) AND `(flags & 0x1e00) != 0` (at least one axis enabled).

### All camera-related globals

| Address | Type | Role |
|---------|------|------|
| `00a14c34` | ptr | Camera/view object base (entity) |
| `00a14688` | float | Camera current tile X |
| `00a1468c` | float | Camera current tile Z |
| `00a145dc` | float | Camera yaw (radians) |
| `00a14480` | float | Camera world X (ATM/write target) |
| `00a14484` | float | Camera world Y |
| `00a14488` | float | Camera world Z |
| `00a25634` | uint | Camera path flags (see table above) |
| `00a25548` | float | Camera path target X (world tile units) |
| `00a2554c` | float | Camera path target Z |
| `00a25500` | float | Previous constrain-Z delta (change-detect) |
| `00a2565c` | float | Previous constrain-X delta (change-detect) |
| `00a25610` | int | Tile Z (integer, last frame) |
| `00a2562c` | int | Tile X (integer, last frame) |
| `00a255b0` | ptr | Active ride/path entity (for constrain modes 1/2/4) |
| `00a256a8` | ptr | Active ride entity (for ride-follow mode 0x100) |
| `00a2550c` | uint | Camera mode word (low 10 bits = mode; bit0=walking, bit1=ride-follow) |
| `00a25594` | uint | Pending mode bitmask (accumulated by Camera_SetMode calls) |
| `00a257c4` | uint | Previous pending mode |
| `00a257bc` | int | Previous ride tile X (change-detect for ride-follow) |
| `00a256a4` | int | Previous ride tile Z |
| `00a256b0` | ptr | Previous frame ride entity (stored at end of Camera_PathFollow) |
| `00a2563c` | ptr | Saved path node ptr when ride-follow initiated |
| `00a25684` | float | Initial ride angle at ride-follow start |
| `00a25688` | float | Audio distance to current ride entity |
| `00a25614` | float | Audio distance to next path node |
| `00a2568c` | int | Audio delta value (written to Audio_AddTime) |
| `00a2560c` | int | Camera sub-mode |
| `00a25640` | int | Scroll-lock sub-state |
| `00a25510` | ptr | Path node chain head (highlight range start) |
| `00a25514` | ptr | Path node chain tail (highlight range end) |
| `00a19428` | int | Path node count in highlight chain |
| `00a257c0` | ptr | Target path node |
| `00a25a7c` | float | X-constrain scale factor |
| `00a256ac` | float | Z-constrain scale factor |
| `00a25a80` | float | X-constrain base angle |
| `00a257a0` | float | Z-constrain base angle |
| `00a254f0` | ptr | X-constrain angle param ptr (→ ride entity field) |
| `00a254ec` | ptr | X-constrain secondary angle param ptr |
| `00a25a8c` | ptr | Z-constrain angle param ptr (→ ride entity field) |
| `00a25a88` | ptr | Z-constrain secondary angle param ptr |
| `00a25504` | float | X-constrain min |
| `00a25638` | float | X-constrain max |
| `00a257dc` | float | Z-constrain min |
| `00a25660` | float | Z-constrain max |
| `00a25a84` | float | Secondary Z-constrain base |
| `00a25a30` | float | Secondary Z-constrain min |
| `00a25664` | float | Secondary Z-constrain max |
| `00a25508` | float | Secondary X-constrain min |
| `00a25630` | float | Secondary X-constrain max |
| `00a256e8/ec/f0` | float[3] | Z-rotation primary vector (written during rot-matrix Z mode) |
| `00a256f8/fc/00` | float[3] | Z-rotation secondary vector |
| `00a25678/7c/80` | float[3] | X-rotation primary vector |
| `00a25668/6c/70` | float[3] | X-rotation secondary vector |
| `00a03c94` | int | AI/debug flag (disables audio updates when nonzero) |
| `00a2d0fc` | ptr | Current ride entity for comparison |
| `00b1a2e4` | int | Global audio time accumulator |
| `0093aa8c` | float | Half-π offset for sine-table cosine lookup |
| `00a4390c` | float[] | Sine table (4096 entries) |
| `00a43908` | uint | Sine table index mask |
| `00a43904` | float | Sine table angle-to-index scale |

---

## 3. Camera Object Fields (`DAT_00a14c34`)

The camera object is an entity struct. Fields read/written by Camera_PathFollow and its callees:

| Offset | Type | Role |
|--------|------|------|
| `+0x00` | uint | Flags word (bit 0x2000 = dirty; bit 0x4 = "grabbed"; bit 0x1000 = set dirty deep) |
| `+0x04` | ptr | Class/type pointer (byte at +0 of this = type flags) |
| `+0x08` | uint | Entity flags byte (bit 0x40 = riding, bit 0x80 = heading-locked) |
| `+0x3c` | uint | Camera mode flags (bit 0 = walk mode, bit 1 = coaster mode, bit 2 = ?) |
| `+0x40` | ptr | Current path node pointer (the node the camera is standing on) |
| `+0x44` | int | Path node entry count (decremented on dismount) |
| `+0x4c` | ptr | Entity slot list head |
| `+0x54` | ptr | Previous node (camera came from here) |
| `+0x58` | ptr | Next node (camera is heading to here) |
| `+0x5c` | ptr | Filtered next node (skips non-non-ride nodes) |
| `+0x60` | ptr | Alternate direction node |
| `+0x68` | ptr | Linked/chained entity ptr |
| `+0x70` | int | Entity type index into DAT_00a327a4 |
| `+0x100` | ptr | Path data struct ptr (node info, capacity etc.) |
| `+0x118` | float | Current sound attenuation / height |
| `+0x144` | ptr | Linked scene object |
| `+0x0f*4` | uint | Orientation flags (bit 0 = coaster-on-path; bit 1 = inverted coaster) |
| `+0x16*4` | ptr | Forward vehicle/node entity |
| `+0x18*4` | ptr | Rear vehicle/node entity |
| `+0x1c*4` | int | Entity class index |
| `+0x46*4` | float | Current speed / sound scale |

---

## 4. Path Node Struct

Path nodes are accessed via `entity[0x40]` → node ptr. The node is the ParkMap section-B entry (stride 0x28, as documented in subsystem-parkmap.md). Fields confirmed used by the camera subsystem:

| Offset | Type | Role |
|--------|------|------|
| `+0x00` | uint | Node sequence number / distance counter (used for ordering: lower = "earlier" on path) |
| `+0x02` | ushort | Current car/seat index within ride |
| `+0x04` | byte | State flags (bit 0 = deleted/inactive, bit 2 = transitional, bit 4 = start-of-section) |
| `+0x08` | int | Flat tile index = `world_width * row + col` |
| `+0x0c` | int | Tile X (column) |
| `+0x10` | int | Tile Z (row) |
| `+0x14` | ptr | Owner entity ptr (camera or peep that "owns" this slot) |
| `+0x18` | ptr | Path section descriptor ptr (capacity at `+0xcc`, height at `+0x6c/0x68`) |
| `+0x1c` | float | World X position |
| `+0x1c` (alt) | ptr | Tile/section struct ptr (with world coords at `+0x1c`, `+0x24`) |
| `+0x24` | float | World Z position |
| `+0x28` | ptr | Next node in entity slot list |
| `+0x2c` | int | Section index within ride (for speed table lookup) |
| `+0x30` | uint | Section capacity / occupancy count |
| `+0x34` | ptr | Array of ride entity pointers occupying this node |
| `+0x40` | ptr | Path node data ptr (type/flags at `+4`: bit1=dead, bit2=?) |
| `+0x68` | ptr | Forward-linked entity (next on path segment) |
| `+0x6c` | float | World Y height |
| `+0x70` | int | Entity type index |
| `+0x80` | ptr | Path section descriptor (type flags at `+0`, `+4`) |
| `+0x19*4` | ptr | Previous node (backward link in path segment) |
| `+0x1a*4` | ptr | Next node (forward link in path segment) |
| `+0x1b*4` | uint | Float-cast sequence number |
| `+0x1c*4` | int | Class index |
| `+0x40*4` | ptr | Type data block (contains capacity at `+0xcc`, height range at `+0x68/6c`) |
| `+0x47*4` | uint | Current speed for ride entity |

**Node chain bit flags** (at `node[2]`, used by Camera_PathFollow for direction selection):

| Bit | Meaning |
|-----|---------|
| `0x40` | Node is on a multi-direction section |
| `0x80` | Node is on the "high" direction |
| `0x1000000` | Highlighted (camera path segment highlight) |
| `0x4000` | ATM "in queue" flag |
| `0x8000` | Path animation flag |
| `0x10000` | Ride-type flag (entity is a ride, not plain path) |
| `0x20000` | Inverted-ride flag |
| `0x50000` | Forward-direction mark |
| `0xa0000` | Backward-direction mark |

---

## 5. Camera Mode State Machine

`DAT_00a2550c` holds the current camera **mode word**. `DAT_00a25634` holds the current **constraint flags**.

### Mode word `DAT_00a2550c` values

| Value (low 10 bits) | Set by | Meaning |
|---------------------|--------|---------|
| `0` | Camera_SetMode(any) + cleanup | Idle — no active mode |
| `1` | Camera_SetMode(1 or 2 or 8 or 0x400) | Walk/free camera mode |
| `2` | Camera_SetMode(4) | Ride-follow mode (player on ride) |
| `4` | Camera_SetMode(8) | Ride-only scroll |
| `8` | Camera_SetMode(0x10) | Ride scroll |
| `0x10` | Camera_SetMode(0x20) + SetConstrainMode | Constrain mode |
| `0x20` | Camera_SetMode(0x40) + SetConstrainMode | Constrain mode |
| `0x40` | Camera_SetMode(0x80) + SetConstrainMode | Constrain mode |
| `0x80` | Camera_SetMode(0x100) + SetConstrainMode | Constrain mode |
| `0x100` | Camera_SetMode(0x800) + SetConstrainMode | Constrain mode |
| `0x200` | Camera_SetMode(0x1000) | Mode 0x200 |

### State transitions

```
RSE script → Camera_RSE_ModeHandler (0x0048c0a0)
           → sets DAT_00a255b0 = ride entity (via Camera_FindRideEntityForType)
           → calls Camera_SetMode (0x0048ab40) with bitmask

Camera_SetMode:
  param = 1:  DAT_00a2550c = 1
  param = 2:  DAT_00a2550c = 1, then → CamMode1_RideFollow_Init (0x00485d00)
              → sets flags |= 0x400, initialises Z-constrain range
  param = 4:  DAT_00a2550c = 2       (ride scroll mode)
  param = 8:  DAT_00a2550c = 4
  param = 0x10: DAT_00a2550c = 8
  param = 0x20/0x40/0x80/0x100/0x800 → Camera_SetConstrainMode (0x00489940)
                which dispatches on flags & 0x3f to re-run the appropriate Init fn

Camera_StartRideFollow (0x0048c640):  [called when player boards a ride]
  DAT_00a256a8 = ride entity
  DAT_00a25634 |= 0x100             (ride-entity-follow active)
  initialises node highlight chain
  stores DAT_00a257bc/a4 = current tile X/Z

Camera_PathFollow (per-frame):
  reads DAT_00a256a8, DAT_00a25634
  if node has moved: calls Camera_TryMoveTo, Camera_MoveToTile
  at end: DAT_00a256b0 = current ride entity

Ride completed / player dismounts:
  Camera_MoveToTile (0x00487c60) or FUN_0048b780 clears DAT_00a256a8 = 0
  clears flags & ~0x100
  DAT_00a2550c reset to 0 in some paths
```

### Start/stop guards inside Camera_PathFollow

| Condition | Effect |
|-----------|--------|
| `camera_obj == null` | Early return (no camera) |
| `camera_obj[0x40] == 0` | Early return (no path node) |
| `flags & 0x3f == 0` | Skip constraint code |
| `flags & 0x1e00 == 0` | Skip constraint code |
| `flags & 0x13f == 0` | Skip ride-node selection |
| `DAT_00a2550c & 1 == 0` | Skip final Entity_SetDirtyFlag |

---

## 6. RSE EVENT 2 Mapping

### RSE opcode lookup

The RSE script system uses a name→handler table at `0x009d89f0` (pairs of string ptr + handler ptr). The opcode strings include `EVENT` (`009d91cc`) and `EVENT_EXT` (`009d91c0`).

`Camera_RSE_ModeHandler` (`0x0048c0a0`) is the camera event handler. It is dispatched when the RSE camera-event opcode fires.

### How EVENT 2 is consumed

```
RSE EVENT 2, N, dur
```

**In the RSE camera system, `N` is not a "path node index" and `dur` is not a "duration" written to a single global.** Instead:

- The first operand to the camera handler is a **camera mode bitmask** (matching the `param_1` of `Camera_RSE_ModeHandler`).
- The `DAT_00a2550c` **mode word** encodes which camera type is active.
- `Camera_RSE_ModeHandler` with `param_1 = 2` (i.e., `Event 2`) does:

```c
case 2:  // mode-word 2 = ride-follow
  if param_2 != 0 AND DAT_00a2d0a4 == 0:
    DAT_00a255b0 = Camera_FindRideEntityForType(current_scene_object_type)
    Camera_StartRideFollow(DAT_00a255b0)   // → sets DAT_00a256a8, flags |= 0x100
    return
```

So **`EVENT 2` means "start ride-follow for the current ride scene object."**

The N operand in the RSE opcode selects the **camera mode bitmask** (1=walk, 2=ride-follow, 4=free, 8=ride-only, etc.). There is **no separate duration field written to a global** — the duration is implicit (ride-follow continues until the player dismounts or another EVENT fires).

### Globals written by EVENT 2 (ride-follow path)

| Global | Value set | Role |
|--------|-----------|------|
| `DAT_00a255b0` | ride entity ptr | Active ride entity for constrain modes |
| `DAT_00a256a8` | ride entity ptr | Active ride entity for ride-follow mode |
| `DAT_00a25634` | OR `0x100` | Enables ride-entity-follow tick in Camera_PathFollow |
| `DAT_00a257bc` | current tile X | Change-detect reference for ride position |
| `DAT_00a256a4` | current tile Z | Change-detect reference |
| `DAT_00a2563c` | current path node ptr | Saved start node |
| `DAT_00a25684` | current ride angle | Initial angle for audio calc |
| `DAT_00a25688` | audio dist to ride | Initialised by CalcSoundDist |
| `DAT_00a25614` | audio dist to next node | Initialised by CalcSoundDist |
| `DAT_00a19428` | 3 | Node count init |
| `DAT_00a25514` | forward node ptr | Highlight chain tail |
| `DAT_00a25510` | param_1 node | Highlight chain head |

### Ride-follow to stop

`EVENT 2` with `param_2 = 0` (exit) calls cleanup code that:
- Clears `DAT_00a256a8 = 0`
- Clears `DAT_00a25634 & ~0x100`
- Resets `DAT_00a2550c = 0`
- Calls `Camera_PathNode_ClearHighlight` to clear segment highlight

---

## 7. Sine Table Usage (rotation mode)

When bit `0x2000` of `DAT_00a25634` is set, the X/Z deltas are rotated by the camera yaw before clamping. The rotation uses the pre-computed sine table:

```
// Cosine: index = ROUND((angle + HALF_PI_OFFSET) * scale) & mask
// Sine:   index = ROUND(angle * scale) & mask

cos_val = SineTable[(ROUND((angle + DAT_0093aa8c) * DAT_00a43904)) & DAT_00a43908]
sin_val = SineTable[(ROUND(angle * DAT_00a43904)) & DAT_00a43908]

rotated_X = cos_val * dX - sin_val * dZ
rotated_Z = sin_val * dX + cos_val * dZ
```

- `DAT_0093aa8c` = half-π offset (approx 1.5708)
- `DAT_00a43904` = scale = `4096 / (2π)` ≈ 651.9
- `DAT_00a43908` = 0x0FFF (4095 mask)
- Table at `DAT_00a4390c`: 4096 × float, sinusoids in radians

---

## 8. Function Table

| Address | Name | Confidence | Role |
|---------|------|------------|------|
| `0x00488230` | `Camera_PathFollow` | confirmed | Per-frame ride/path camera constraint update |
| `0x00488f80` | `Camera_ComputeAudioDelta` | likely | Computes audio timing delta for ride proximity |
| `0x004890b0` | `Camera_FinalizeRideMount` | likely | Post-mount finalization; updates sound, entity links |
| `0x004894f0` | `Camera_PathNode_ClearHighlight` | confirmed | Clears 0x1000000 bits on path segment nodes |
| `0x00489560` | `Camera_PathNode_SetHighlight` | confirmed | Sets 0x1000000 bits on path segment nodes, marks camera dirty |
| `0x004732d0` | `PathNode_FindAtTile` | confirmed | Finds path node entity at given tile (col, row) via entity slot list |
| `0x00473c20` | `Entity_SetDirtyFlag` | confirmed | Sets bit 0x1 (and optionally 0x1000) on entity flags word |
| `0x00473d60` | `Camera_TryMoveTo` | likely | Validates and attempts camera movement to tile; range checks, capacity check |
| `0x004857d0` | `Camera_FindRideEntityForType` | confirmed | Finds ride entity in camera's slot list matching a given type/scene ptr |
| `0x00487c60` | `Camera_MoveToTile` | likely | Moves camera entity to new tile: unlinks old node, links new, updates world pos |
| `0x0048d2f0` | `Camera_CalcSoundDist` | confirmed | Weighted euclidean + angular sound distance camera↔ride |
| `0x004da4b0` | `Math_Atan2_XZ` | confirmed | `fpatan(vec[0], vec[2])` — atan2 of X/Z components |
| `0x006748d0` | `Audio_AddTime` | confirmed | `DAT_00b1a2e4 += param` — accumulates audio time |
| `0x00480cb0` | `Math_RoundUp` | likely | Ceiling-round float to int |
| `0x00485d00` | `CamMode1_RideFollow_Init` | confirmed | Initialises mode-1 Z-constrain; sets targets, ranges, scale |
| `0x00486280` | `CamMode2_ConstrainX_Init` | confirmed | Initialises mode-2 X-constrain; sets targets, ranges, scale |
| `0x00486480` | `CamMode4_ConstrainXZ_Init` | confirmed | Initialises mode-4 XZ-constrain or heading; conditional on node flags |
| `0x00486060` | `CamMode4_HeadingFollow_Init` | likely | Variant of mode-4 for heading-follow (bit 0x200 in node flags) |
| `0x00486970` | `CamMode8_RideBoard_Init` | likely | Mode-8: ride boarding — walks through car slots |
| `0x00489940` | `Camera_SetConstrainMode` | confirmed | Dispatcher: reads flags & 0x3f, calls appropriate Init fn, resets dirty bits |
| `0x0048ab40` | `Camera_SetMode` | confirmed | Top-level mode setter; maps bitmask → mode word + calls SetConstrainMode |
| `0x0048c0a0` | `Camera_RSE_ModeHandler` | confirmed | RSE script camera event handler; resolves ride entity + calls mode inits |
| `0x0048c640` | `Camera_StartRideFollow` | confirmed | Begins ride-follow: sets DAT_00a256a8, flags 0x100, highlight chain |
| `0x004748c0` | `Camera_UpdateViewBounds` | confirmed | Recomputes camera view min/max tile bounds (DAT_00a183e4 etc.) |
| `0x0048b780` | `Camera_RideFollow_Tick` | likely | Per-move tile update for ride-follow; clears ride ptr on dismount |
| `0x0048e270` | `Camera_PathChange_Dispatch` | likely | Handles path cell change: re-dispatches mode init, updates path grid |
| `0x0048a480` | `Camera_Entity_Unlink` | likely | Removes entity from camera's path chain; updates prev/next links |
| `0x0048a790` | `Camera_FollowEntity_Step` | likely | Advances entity-follow state; fires CameraSetMode bits when node flags match |
| `0x00487270` | `Camera_Ride_Dismount` | likely | Full dismount: clears ride flags, reassigns node chain, calls SetMode |
| `0x0048bd40` | `Camera_RideFollow_Abort` | likely | Aborts ride-follow (flag 0x100): reverts position, clears DAT_00a256a8 |
| `0x0048c910` | `Camera_Mode_Reset` | likely | Full mode reset; clears all flags and mode word |
| `0x00489e60` | `Camera_Mode_ReCycle` | likely | Swaps active modes: clears current, applies next from pending mask |
| `0x0048b330` | `Camera_AutoMode_Select` | likely | Auto-selects mode 1 or 2 based on entity heading bit 0x80 |

---

## 9. Implementing RSE EVENT 2 in Godot C#

Based on the full decompilation, here is the precise mapping:

### What EVENT 2 does

`EVENT 2` in an RSE script means **"attach camera to the ride entity currently executing the script, in ride-follow mode."** The N value of 2 is the **mode bitmask** passed to `Camera_SetMode`. It is **not** a node index.

No duration global exists. The ride-follow runs until:
- A subsequent `EVENT` opcode fires with `param_2 = 0` (exit / leave mode)
- The player tile changes and `Camera_TryMoveTo` fails
- The ride entity is removed (`Camera_RideFollow_Abort`)

### Godot C# implementation outline

```csharp
// Called when RSE script fires: EVENT 2, rideEntityRef
void OnRSE_Event2_RideFollow(RideEntity ride)
{
    // 1. Store ride reference
    _pathFollowRide = ride;                   // DAT_00a256a8
    _cameraPathFlags |= 0x100;               // ride-follow active
    _prevRideTileX = CurrentTileX;           // DAT_00a257bc
    _prevRideTileZ = CurrentTileZ;           // DAT_00a256a4
    _savedPathNode = ride.CurrentPathNode;   // DAT_00a2563c
    _pathFollowAngle0 = ComputeRideAngle();  // DAT_00a25684

    // Initialise constraint depending on ride node flags:
    // If ride.NodeFlags & 0x20 => mode-1 Z-follow (CamMode1_RideFollow_Init)
    //   sets target Z to ride entity +0x74 angle field
    //   sets Z range [ride_angle - segment_length .. ride_angle + segment_length]
    //   sets DAT_00a25634 |= 0x400
    // If ride.NodeFlags & 0x40 => mode-2 X-follow
    //   sets target X to ride entity +0x70 angle field
    //   sets X range from tile occupancy extent
    //   sets DAT_00a25634 |= 0x200
    // If ride.NodeFlags & 0x100 or 0x80 => mode-4 XZ or heading follow
    //   sets DAT_00a25634 |= 0x200 | 0x400
}

// Per-frame update (Camera_PathFollow equivalent)
void Update(float dt)
{
    if (_cameraObject == null) return;
    if (_cameraObject.PathNode == null) return;

    // Compute current yaw delta
    float yaw = _cameraYaw;
    if (_pathFollowRide != null)
        yaw -= _pathFollowRide.Heading;       // ride_entity[0xe0]

    // X/Z constrain (if mode bits and axis bits set)
    if ((_flags & 0x3f) != 0 && (_flags & 0x1e00) != 0)
    {
        float dX = (_targetX - _camTileX) * _scaleX;
        float dZ = (_targetZ - _camTileZ) * _scaleZ;

        // Optionally rotate by yaw
        if ((_flags & 0x2000) != 0)
        {
            // Use precomputed sin/cos (or Mathf.Sin/Cos directly in C#)
            float s = Mathf.Sin(yaw), c = Mathf.Cos(yaw);
            (dX, dZ) = (c * dX - s * dZ, s * dX + c * dZ);
        }

        // Z-clamp (bit 0x400)
        if ((_flags & 0x400) != 0 && dZ != _prevConstrainZ)
        {
            float candidate = _baseZAngle + dZ;
            candidate = Mathf.Clamp(candidate, _minZ, _maxZ);
            _constrainZPtr = candidate;
            if ((_flags & 0x2000) == 0)
                _targetZ = (candidate - _baseZAngle) / _scaleZ + _camTileZ;
        }

        // X-clamp (bit 0x200)
        if ((_flags & 0x200) != 0 && dX != _prevConstrainX)
        {
            float candidate = _baseXAngle + dX;
            candidate = Mathf.Clamp(candidate, _minX, _maxX);
            _constrainXPtr = candidate;
            if ((_flags & 0x2000) == 0)
                _targetX = (candidate - _baseXAngle) / _scaleX + _camTileX;
        }
    }

    // Ride-follow node update (bit 0x100)
    if ((_flags & 0x100) != 0 && _pathFollowRide != null)
    {
        int tileX = Mathf.FloorToInt(_camTileX);
        int tileZ = Mathf.FloorToInt(_camTileZ);

        if (tileX != _prevRideTileX || tileZ != _prevRideTileZ)
        {
            // Camera tile changed: try to advance to ride's current node
            // Camera_TryMoveTo validates range and capacity
            // Camera_MoveToTile updates path chain
        }
    }

    _prevRideTileX = _prevRideTileX; // store for next frame
}
```

### Key implementation notes

1. **No spline in Camera_PathFollow itself.** The world-space position lerp is computed elsewhere (`Camera_Update` + `SetCamera`). `Camera_PathFollow` only manages the 2D tile-space target position and the angle-constraint values.

2. **Scale factors:** `_scaleX` (at `DAT_00a25a7c`) is typically `0x3ca3d70a` = 0.02f. `_scaleZ` (at `DAT_00a256ac`) is `0x3ba3d70a` ≈ 0.005f in mode-1 and `0x3ca3d70a` in mode-2. These scale screen-space deltas into angle space.

3. **Rotation mode (bit 0x2000):** when set, the delta vector is rotated by camera yaw before clamping. The clamped result is written to the constraint pointer but `_targetX`/`_targetZ` are NOT updated (the position is expressed in rotated frame).

4. **Node chain direction:** nodes are doubly linked (`node[0x19]` = prev, `node[0x1a]` = next). Node[2] bits `0x40`/`0x80` indicate directional segments; the ride-boarding code picks the appropriate adjacent node pair to highlight.

5. **Audio:** `Audio_AddTime(DAT_00a2568c)` accumulates frame-level audio timing; in C# this maps to your audio distance update call.
