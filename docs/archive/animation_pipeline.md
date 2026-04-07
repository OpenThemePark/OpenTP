# TPI Animation Pipeline

How M-suffix files, HMP, and RSE interact to animate obstacles, features, and rides.

---

## Dependency graph

```mermaid
graph TD
    WAD["WAD archive\n(e.g. water.wad)"]
    BASE["Base mesh\nwater.MD2\n(regular geometry)"]
    MFILE["M-file\nwaterm.MD2 / WW2ANGatem.MD2\n(meshPtrProbe == 0)"]
    HMP["HMP file\n*.hmp\n(frame boundaries + bone keyframes)"]
    RSE["RSE script\n*.RSE\n(state machine bytecode)"]
    SAM["SAM config\n*.sam\n(placement, footprint, flags)"]

    WAD --> BASE
    WAD --> MFILE
    WAD --> HMP
    WAD --> RSE
    WAD --> SAM

    BASE -->|"SpawnModel()\n→ ArrayMesh"| MESH["MeshInstance3D\nin scene"]
    MFILE -->|"TryReadCompactAnimation()"| ANIM_PARSE{"Animation\nparse result"}

    ANIM_PARSE -->|"CompactAnimation != null\n(morph or transform)"| BIND_COMPACT["TryBindCompactTerrainAnimation()\n→ CompactTerrainAnimationState"]
    ANIM_PARSE -->|"TextureAnimationTiming != null\n(all tracks kfCount==0)"| BIND_TEXSWAP["TryBindTextureSwapAnimation()\n→ TextureSwapAnimator node"]
    ANIM_PARSE -->|"both null\n(parse failed completely)"| SPAWN_MFILE["SpawnModel() fallback\n(M-file as static mesh —\nnot currently done)"]

    BIND_COMPACT --> ANIM_STATE["CompactTerrainAnimationState\n• morph blend shape / CPU rebuild\n• transform rotation keyframes\nAdvanceCompactTerrainAnimations()"]
    BIND_TEXSWAP --> TEXSWAP["TextureSwapAnimator._Process()\ncycles watr01→02→…→06\nor lake01→02"]

    HMP -->|"per-frame state table\n(IdleTable / TransitionTable / HeldTable)"| HMP_ANIM["HmpAnimator\nGodot Node\ncycles idle → triggers open/close"]
    RSE  -->|"state machine bytecode"| RSE_VM["GodotRideVM\nGodot Node\n(ENDSLICE = yield per tick)"]
    RSE_VM -->|"TRIGANIM → TriggerOpen/Close"| HMP_ANIM
    HMP_ANIM -->|"SeekAnimation(metaNode, fraction)"| ANIM_STATE

    MESH --> TEXSWAP
    MESH --> ANIM_STATE
```

---

## M-file naming conventions

M-files are companion MD2 files that carry animation data for a base mesh.  
Two naming schemes coexist:

### Old convention — single `m` suffix
```
<base>.MD2       → geometry
<base>m.MD2      → animation companion (morph, transform, or texture-swap)
<base>m2.MD2     → second companion (digits after m are allowed)
```
Examples: `waterm.MD2`, `chipshopme.MD2`, `WW2ANGatem.MD2`

### New convention — state-letter suffix
Used by rides with multi-state HMP animations.  
Each letter = one **HMP/RSE ride state**:

| Suffix | State | Meaning |
|--------|-------|---------|
| `c` | Closed / idle | Ride at rest, attract loop texture |
| `e` | Enter | Transition-in — peeps boarding |
| `i` | In use / running | Active ride texture |
| `s` | Stopped / exit | Returning to idle, peeps leaving |
| `b` | Boarding? | Variant — seen in some rides |
| `r` | Running variant | Alternate running skin |

Examples: `tvsimc.MD2`, `tvsime.MD2`, `tvsimi.MD2`, `tvsims.MD2`

The letters map to `HmpFile.IdleTable / TransitionTable / HeldTable` states via  
the RSE `TRIGANIM channel` opcode (exact channel→suffix mapping still TBD).

### Detection logic (`LevelLoader.MeshAnimationBinding.cs`)
- `TryGetCompactAnimationBaseStem` — recognises the old `m[digits]` pattern (strips trailing digits then `m`)
- `FindTextureSwapBaseStem` — recognises the new letter-suffix pattern by trying to strip 1–4 trailing characters and checking if the result is a known spawned mesh stem

### Texture-swap gating
Texture-swap animation is **only enabled** when the WAD contains an RSE file (`texAnimEnabled = hasRse`).  
This prevents sequential textures that are path-tile variants (`ns_path01..07`) from being  
misread as animation frames — those WADs have no RSE, so the scanner never runs.  
Frame count is additionally capped at `timing.FrameCount` from the TEXSWAP M-file itself.

---

## M-file parse paths in detail

| Condition | Path | Animation type |
|-----------|------|----------------|
| `CompactAnimation != null` AND `Playback != null` | `TryBindCompactTerrainAnimation` | **Morph** — vertex positions lerp between base and target via blend shape |
| `CompactAnimation != null` AND `TransformPlayback != null` | `TryBindCompactTerrainAnimation` | **Transform** — rotation keyframes applied per sub-mesh |
| `TextureAnimationTiming != null` (transform tracks all have `kfCount == 0`) | `TryBindTextureSwapAnimation` | **Texture-swap** — cycles textures on sequential-named surfaces |
| Both null (parse exception or invalid offsets) | nothing spawned | **Static** — M-file ignored |

### How the parse chooses between transform and texture-swap

`TryReadTransformCompactAnimation` fails (returns false) when all tracks have `kfCount == 0`. Both `waterm.MD2` and `WW2ANGatem.MD2` exhibit this — their "tracks" hold no rotation keyframes. This leaves `TextureAnimationTiming` set, routing them to texture-swap.

The bone keyframe data for these objects is in the **HMP file**, not in the M-file itself.

---

## HMP role

The HMP file (`*.hmp`) is a **per-frame state lookup table** for each moving part.

| Field | Meaning |
|-------|---------|
| `NumObjects` | Total mesh count (base + all M-files) |
| `TotalFrames` | Animation scale — 100 in all known files |
| `NumMovingParts` | Number of animated parts (may exceed M-file count) |
| `SectionOffsets[0]` | 48 always (= 0x30 = header end, constant) |
| `SectionOffsets[1]` | File offset to transition section start |
| `SectionOffsets[2]` | File offset to held section start |
| `IdleTable` | `IdleStepCount × NumMovingParts` bytes — idle loop |
| `TransitionTable` | `TransitionStepCount × NumMovingParts` bytes — opening |
| `HeldTable` | `HeldStepCount × NumMovingParts` bytes — open-held |

**Per-frame table layout** (row-major):
```
table[stepIndex * NumMovingParts + partIndex]
```
Value = MD2 animation frame for that part at that step.  
Normalised fraction = `value / TotalFrames` (used to seek the compact animation).

**State machine sections:**
```
File bytes [SectionOffsets[0]..SectionOffsets[1])  → idle table
File bytes [SectionOffsets[1]..SectionOffsets[2])  → transition table
File bytes [SectionOffsets[2]..fileEnd)            → held table
```

**Typical values (Gates.hmp):**
- Idle: steps 0..74, mostly 0 (gate open/rest), part 7 briefly at 0.83–0.94 (guard motion)
- Transition: all parts → 0.98 (3 steps — gate closing)
- Held: all parts → 0–0.01 (3 steps — gate resets to open/rest position)

---

## RSE role

The RSE script (`*.RSE`) is a bytecode state machine (VM source in `.rss` files).
It fires state transitions: closed → opening → open-held → closing → closed.

**Key opcodes (Gates.RSE disassembly):**
```
NAME "Gates"        ; set script name
ENDSLICE            ; yield for one game tick
CMP VAR[0] 0        ; if VAR_COMMAND == 0 → go to close path
CMP VAR[0] 2        ; if VAR_COMMAND == 2 → go to special path
TEST VAR[1]         ; if VAR_STATUS != 0 → already triggered, loop
TRIGANIM 5 1 0      ; trigger animation channel 5, segment 1 (transition)
WAIT 500            ; wait 500 ms
WAIT4ANIM           ; wait until animation completes
COPY VAR[1] 0       ; reset VAR_STATUS
```

`VAR_COMMAND` is set externally (`GodotRideVM.SetVar(0, 1)` from `ObstacleController`).

**`GodotRideVM` (scripts/GodotRideVM.cs):** Godot-native RSE interpreter.
- One instruction per `_Process` tick (unless ENDSLICE suspends execution)
- `TRIGANIM segment` → `HmpAnimator.TriggerOpen()` or `TriggerClose()`
- `WAITANIM / WAIT4ANIM` → stall until `HmpAnimator.CurrentState == Idle`
- `WAIT ms` → real-time delay
- `CMP / TEST / BRANCH / BRANCH_Z / BRANCH_NZ` → control flow
- `EVENT / ADDOBJ / SPAWNSOUND` → stubbed (no-op; sound/particles not yet implemented)

---

## What is implemented vs missing

| Component | Status | Notes |
|-----------|--------|-------|
| Morph compact animation | ✅ Done | Blend shape (GPU) or CPU vertex lerp |
| Transform compact animation | ✅ Done | Per-mesh rotation keyframe slerp |
| Texture-swap animation | ✅ Done | `TextureSwapAnimator` + inspector support |
| HMP frame boundary parse | ✅ Done | Logged at load time |
| HMP per-frame state table | ✅ Done | `HmpFile.IdleTable/TransitionTable/HeldTable`; 1 byte/part/step |
| `HmpAnimator` Godot node | ✅ Done | Loops idle, triggers transition/held; calls `SeekAnimation()` |
| RSE VM → Godot (`GodotRideVM`) | ✅ Done | `ENDSLICE` = yield per tick; `TRIGANIM` fires HmpAnimator |
| `GodotRideVM` full opcode coverage | ⚠ Partial | Key opcodes implemented; `EVENT`, sound, particles stubbed |
| M-file static geometry fallback | ❌ Not started | Files that fail all parse paths are silently dropped |

---

## Concrete examples

### `water.wad` (feature, science/water/arabian levels)

```
water.MD2      → regular mesh (meshPtrProbe != 0)
                 surfaces: lake01, lake01_alpha, water02_alph, watr01
waterm.MD2     → M-file  (meshPtrProbe == 0)
                 transform tracks all kfCount=0 → TextureAnimationTiming set
                 → TryBindTextureSwapAnimation on water.MD2
                 → lake  surfaces: lake01 → lake02  (2 frames × 1425ms)
                 → watr  surfaces: watr01 → watr06  (6 frames × 475ms)
water.RSE      → has RSE, but _compactTerrainAnimations count == 0
                 → no ObstacleController attached (texture-swap is auto-play)
water.hmp      → parsed but not driving animation (no HMP bone decode yet)
```

### `WW2ANgate.wad` (obstacle, water level)

```
WW2ANGate.MD2  → regular mesh (meshPtrProbe != 0), meshCount=1
WW2ANGatem.MD2 → M-file (meshPtrProbe == 0)
                 1 track, kfCount=0 → TextureAnimationTiming {1 frame, 200ms}
                 → TryBindTextureSwapAnimation on WW2ANGate.MD2
                 → surfaces: ansign1 → ansign2  (2 frames, sign texture cycle)
                 → gate MOVEMENT not animated (needs HMP bone decode)
WW2ANgate.RSE  → RSE present → compact animations would be RSE-controlled
                 (none bound here since only texture-swap)
WW2ANgate.hmp  → NumMovingParts=3, TotalFrames=100
                 boundaries=[48, 198, 204]
                 → gate has 3 moving parts, 3 animation segments
                 → BLOCKED: HMP per-frame bone data not decoded
```

---

## Catalog Preview Animation Control

The ParkBuildHud catalog UI respects the `Info.PreviewAnimNum` setting from SAM files to control animation playback in item previews:

| PreviewAnimNum | Behavior |
|---|---|
| `0` | **Static preview** — all `HmpAnimator` and `TextureSwapAnimator` nodes disabled; mesh frozen in current frame |
| `> 0` | **Animated preview** — animators run normally; animations cycle (rides, attractions, features) |

**Implementation:** When a catalog preview is displayed, `ParkBuildHud.ShowEntryPreview()` checks `entry.Object.PreviewAnimNum`. If zero, `DisableAnimationsInPreview()` traverses the preview node tree and disables all animator nodes via `ProcessMode = Node.ProcessModeEnum.Disabled`.

**Examples:**
- mToilet.sam: `Info.PreviewAnimNum 0` → toilet previewed static (no motion)
- Standard rides/attractions: `Info.PreviewAnimNum 1` → previewed animated (normal cycling)

---

## Next steps

1. **Tune HMP part-index ↔ M-file mapping** — `GodotRideVM.TRIGANIM channel` specifies
   which M-file to animate. Currently the channel number (e.g. 5 in Gates.RSE) doesn't
   map cleanly to qickload.txt order. Needs investigation to bind the right M-file per channel.

2. **Refine TRIGANIM semantics** — currently `segment 1 + direction 0 = TriggerOpen`.
   Verify by running in Godot and watching whether the gate opens or closes.

3. **M-file static geometry fallback** — when an M-file fails all parse paths, attempt to
   extract frame-0 geometry so at least the open/closed mesh part is visible.

4. **EVENT opcode** — implement sound/particle playback (needs SDT + SFX.map + NLayer wired).
