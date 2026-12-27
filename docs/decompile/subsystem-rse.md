---
title: RSE VM — Opcode Dispatch
summary: Native RSE virtual-machine opcode dispatch, EVENT handling, and verified script semantics.
kind: reference
subsystem: rse
status: confirmed
audience: both
last_verified: 2026-12-23
source_paths:
  - OGData/Game.exe
related:
  - native-animation-request.md
  - native-animation-section.md
session: 2026-04-25
---

# RSE VM — Opcode Dispatch

## VM Execute Function

**`RSE_VM_Step` @ `006a73a0`** (confirmed)

Single-step executor for the Ride Script Engine (RSSE) VM. Called once per tick per active RSE context from `Ride_SimulationTick` (`006a6cf0`).

- `param_1` = RSE context pointer (0xf4-byte struct, same layout as ride structs)
- Reads the opcode word at `context[0x3c]` (program counter), advances PC
- Opcodes are encoded as `0x80000000 | opcode_index`; valid range 0–0x69 (105 opcodes)
- Dispatches with an indirect `JMP` through jump table at `DAT_006ab5f0` (110 entries × 4 bytes). Opcode handlers are labels within this shared executor frame, not necessarily standalone Ghidra procedures.
- Table entry 16 at `006ab630` contains `0x006a7dbf` (`TRIGANIM`).
- Opcode 13 label (EVENT) is at `006a7bbe` within the table-dispatched code

Plate comment set in Ghidra.

## EVENT Opcode Handler (opcode 13)

**Label `006a7bbe`** (within `RSE_VM_Step` body; not a standalone function)

Assembly at `006a7bbe` reads 3 inline operands from the bytecode stream:
1. `ecx` ← eventType (1–10)
2. `esi` ← param (node index)
3. `eax` ← value (sound asset index or duration)

Then calls:
```
push 0x3E8        ; sentinel = 1000 (means "no duration override")
push eax          ; value
push esi          ; param
push ecx          ; eventType
push ebp          ; RSE context ptr
call RSE_EVENT_Dispatch   ; 006ad3c0
```

## EVENT Dispatch Function

**`RSE_EVENT_Dispatch` @ `006ad3c0`** (confirmed)

Handles all 10 eventType values. All paths:
1. Call `RSE_LookupNodePosition` (`006acbd0`) to resolve 3D world position (and optionally direction) from `ride_asset[node=param]`
2. Play a positioned sound from a specific sound category bank using `value` as the sound asset index

`RSE_LookupNodePosition` uses the context's ride asset handle at `context[0xc8]` to look up spline node geometry. The `0x100` flag returns position+direction; `0x200` returns position only.

## EVENT Type Dispatch Table

| eventType | Sound category | Bank global | Func | Node flag | Confidence | Notes |
|-----------|---------------|-------------|------|-----------|------------|-------|
| 1 | Particle pool | (pool allocation) | `Particle_Spawn` (`0065bd10`) | `0x100` | confirmed | One-shot; `param=node_idx`, `value=particle_idx`. Optional duration via `1000` sentinel. |
| 2 | Particle pool | (pool allocation) | `Particle_SpawnDirected` (`0065b6e0`) | `0x100` | confirmed | With velocity/direction; `param=node_idx`, `value=particle_idx`. |
| 3 | `cat_rides` | `DAT_00ae0134` (secondary) | `Sound_PlayAtPos` (`00652860`) | `0x200` | confirmed | Plays from rides bank; `param=node_idx`, `value=sound_idx`. |
| 4 | `cat_ambient` | `DAT_00ae0130` (secondary) | `Sound_PlayAtPos` (`00652860`) | `0x200` | confirmed | Plays from ambient bank. |
| 5 | `cat_rides` | `DAT_00ae0120` (primary) | `Sound_PlayAtPos` (`00652860`) | `0x200` | confirmed | Primary rides bank. `EVENT 5, 1, 224` = play rides sound #224 at position of node 1. |
| 6 | `cat_kids` | `DAT_00ae011c` | `Sound_PlayAtPos` (`00652860`) | `0x200` | confirmed | Crowd/kid sounds. |
| 7 | `cat_staff` | `DAT_00ae0128` | `Sound_PlayAtPos` (`00652860`) | `0x200` | confirmed | Staff sounds. |
| 8 | `cat_ambient` | `DAT_00ae0118` | `Sound_PlayAtPos` (`00652860`) | `0x200` | confirmed | Primary ambient bank. |
| 9 | `cat_ui` | `DAT_00ae0124` | `Sound_PlayAtPos` (`00652860`) | `0x200` | confirmed | UI sounds. |
| 10 | Entity own bank | via peep entity table `DAT_00aa18b0` | `Sound_PlayAtPos` (`00652860`) | `0x200` | confirmed | Uses entity's personal sound bank. If `value & 0x8000`, translate index through entity+0x644. |

### Re-interpretation of Camera.RSE observations

The original observation was:
- `EVENT 5, 1, 224` — fires before speech audio plays
- `EVENT 2, 11, 60` — fires during camera sweep

**Both are sound triggers, not camera commands.** The EVENT opcode controls audio cues only. Camera movement is driven by separate RSE opcodes (e.g., path-follow or GOTO opcodes) in the same script. The timing correlation with speech/camera sweep is because the script emits sounds at the same script tick as a movement command, not because EVENT itself controls the camera or triggers speech.

- `EVENT 5, 1, 224` = play sound #224 from cat_rides bank at 3D position of ride-path node 1.
- `EVENT 2, 11, 60` = start looping sound #60 at position+direction of ride-path node 11.

## Sound Category Globals

Set by `FUN_00657550` (called from game init) and `Sound_Update` (`006576c0`):

| Global | Category | Primary/Secondary |
|--------|----------|-------------------|
| `DAT_00ae0118` | `cat_ambient` | Primary |
| `DAT_00ae011c` | `cat_kids` | Primary |
| `DAT_00ae0120` | `cat_rides` | **Primary** |
| `DAT_00ae0124` | `cat_ui` | Primary |
| `DAT_00ae0128` | `cat_staff` | Primary |
| `DAT_00ae012c` | `cat_speech` | Primary |
| `DAT_00ae0130` | `cat_ambient` | Secondary |
| `DAT_00ae0134` | `cat_rides` | Secondary |
| `DAT_00ae0138` | `cat_speech` | Secondary |
| `DAT_00ae013c` | `cat_music` | Secondary (if `DAT_00a10234==1`) |

## RSE Script Context Layout (confirmed fields)

The 0xf4-byte RSE context struct (shared with ride structs, linked via `DAT_00b8c5c8`).
All offsets are byte offsets into the struct; `[N]` notation means DWORD at byte offset N.

| Offset | Type | Description |
|--------|------|-------------|
| `+0x00` | ptr | Next in linked list |
| `+0x08` | DWORD | Ride/script ID |
| `+0x18` | ptr | Bytecode buffer ptr (word-indexed; word 0 is at +4 from base) |
| `+0x1c` | ptr | Variable array ptr (DWORD per variable) |
| `+0x20` | ptr | HOP/HUSH value buffer ptr (DWORD array) |
| `+0x24` | ptr | LIMBO slot array ptr (stride 8: group_id + abs_deadline_ms) |
| `+0x28` | ptr | BOUNCE slot array ptr (stride 16: id, base+slot, end_ms, timestamp) |
| `+0x2c` | ptr | WALKON segment array ptr (stride 0x1c) |
| `+0x30` | ptr | ADDHEAD head slot array ptr |
| `+0x3c` | int | **Program counter** (word index into bytecode; `0xffffd8f0`=error) |
| `+0x40` | int | HOP counter (checked vs +0x54) |
| `+0x44` | int | HOP/HUSH fill index (write → push at [+0x44], read → pop from [+0x44-1]) |
| `+0x48` | DWORD | **Result register** — written by GETANIM, BUMP, COAST, LIMBO, BOUNCE, HUSH, HOP, etc. |
| `+0x4c` | int | ADDHEAD slot count |
| `+0x50` | int | **Bytecode length** (word count) |
| `+0x54` | int | HOP/HUSH capacity |
| `+0x58` | int | LIMBO slot count |
| `+0x60` | int | Active LIMBO count |
| `+0x6c` | short | Active BOUNCE count |
| `+0x70` | int | BOUNCE base value (slot index offset) |
| `+0x7c` | int | WALKON segment slot count |
| `+0x9c` | int | TOUR IslandSim table index (1..99), set by `TOUR 1`; `TOUR 2` destroys the target but intentionally leaves this stale index |
| `+0xac` | ushort | **Entity / kart slot index** into `DAT_00aa18b0` entity table |
| `+0xb8` | byte | **TURBO always-update flag** — when nonzero, skips every-8-tick optimization |
| `+0xc8` | DWORD | **Ride asset handle** (into `DAT_00a327a4`; used for node position lookups) |
| `+0xe0` | ptr | **COAST coaster spline handle** (set by `COAST 8`) |
| `+0xe6` | short | BUMP cached zone state (last-written zone param; avoids redundant calls) |

## Native animation-slot suffix table (slot ↔ section binding established)

**Source: memory table at `0x0093b20c`, `FUN_004c2080`, `FUN_004df220`, the Arcade WAD, and `arcade.RSE`.**

`FUN_004c2080` iterates the 12-entry suffix table `C,D,I,L,S,M,E,U,W,B,R,O`. Its numbered-companion pass formats `<base><letter><n>.md2`, with `n` starting at 1, and records each present descriptor in that slot's 8-byte section-entry table in ascending section index. The request selector `FUN_004df220` indexes that owner-local table by the first operand (slot) and second operand (section index). The raw request layout is also documented in `native-animation-request.md`.

This path is confirmed for the shipped Arabian Arcade:

- Table slot 5 is letter `M`.
- `arcade.RSE` contains raw `TRIGANIM` operands `(5,0,0)` and `(5,1,0)`.
- The WAD contains numbered companions `arcadem1.MD2` and `arcadem2.MD2`; there is no unnumbered `arcadem.MD2`.
- Their compact descriptors each have one track with source target mesh 7, and primary `arcade.MD2` mesh index 7 is named `arm1`.
- Therefore, on the generic placed-object loader/request path, the selector pairs `(5,0)` and `(5,1)` select the two ordered M-slot descriptors sourced from `arcadem1` and `arcadem2`, respectively. Both target the same primary mesh. This proves their identity as two **section alternatives within slot M**, not two distinct simultaneous target meshes.

This does **not** establish native timing/pose interpolation and composition across successive requests, nor an animation meaning for the three columns reported by the managed `HmpFile` parser. A separate native `.hmp` path is proven: `FUN_004c2e20` gates it on object flag `0x400`, and `FUN_004a6e50` consumes the file as a terrain byte-cache with fine/coarse/mask sections. That path does not exclude a second animation consumer, but none is established here. Do not equate section indices 0/1 with HMP idle/open labels or feed those columns to compact tracks without finding that consumer. Any runtime code that merges these two same-target section descriptors concurrently needs a native parity test before it is treated as correct.

| Slot | Suffix | Nearby source evidence |
|---:|---|---|
| 0 | `C` | `ANIM_Create` symbol in `TestScript.wad/test.rss` |
| 1 | `D` | no proven label |
| 2 | `I` | no proven label |
| 3 | `L` | companion filename examples only |
| 4 | `S` | companion filename examples only |
| 5 | `M` | `ANIM_Main` symbol in `TestScript.wad/test.rss` |
| 6 | `E` | companion filename examples only |
| 7 | `U` | no proven label |
| 8 | `W` | no proven label |
| 9 | `B` | `ANIM_Break` symbol in `TestScript.wad/test.rss` |
| 10 | `R` | `ANIM_Repair` symbol in `TestScript.wad/test.rss` |
| 11 | `O` | no proven label |

## TRIGANIM operand semantics (bounded to this request path)

For this native placed-object path, operands 1 and 2 are the slot and section selectors described above. The third operand's optional duration/result behavior is described in the Arcade roadmap. This establishes the slot/section binding for the observed Arcade calls; it does not prove that the managed `HmpAnimator` state table is an equivalent native consumer or that sections 0/1 universally mean close/open/held.

`GodotRideVM` currently maps section 0 to `TriggerClose`, section 1 to `TriggerOpen`, and section 2 to `TriggerHeld`, while ignoring `animationId`. That is a managed policy; keep it separate from the native slot/section behavior until a vertical parity test ties it to the HMP columns and rendered pose.

## Opcode Semantics (decoded from jump table at `DAT_006ab5f0`)

The RSE opcode enum and all 106 names (0–105) are confirmed from `RseOpcode.cs` in the OpenTP
source. The jump table is confirmed at `DAT_006ab5f0` (110 × 4-byte pointers; entries 106–108
are out-of-range handlers). Below are the non-trivial semantics for opcodes not implemented
in `RseMachine.cs`.

### Ride-type Control Opcodes

| Opcode | ID | Handler | Semantics |
|--------|----|---------|-----------|
| `TURBO` | 51 | `006a942d` | `TURBO n` — sets context+0xb8 (always-update byte) to `n`. When nonzero, `Ride_SimulationTick` skips the every-8-tick stagger optimization. Use to force per-tick updates on fast/critical rides. |
| `TOUR` | 53 | `006a9464` | Flying/island-ride multiplexer. `1,variant` creates an IslandSim and stores its **table index** at `+0x9c`; 2 destroys it without clearing `+0x9c`; 3/4 push/pop an RSE-variable value through the active state-1 subslot queue; 5 writes control flag; 8 applies unchecked decoded-value×1000, then signed ÷64 truncated toward zero; 9 sets one of four IslandSim modes; 10/11/15 query; 12/14/16/17 write control fields; 18 queries a predicate into a tagged destination variable and `+0x48`. 6/7/13 are errors. See `subsystem-flyingride.md`. |
| `BUMP` | 54 | `006a97f0` | Sub-command multiplexer for kart/bumper car rides. Looks up kart via `context+0xac` entity slot. Sub-commands: 1=set/get-var, 2=get-var, 3=`Kart_StartBumpRide`, 4=get-count, 5=get field, 6=`Kart_CloseRide`, 7=`Kart_OpenRide`, 8/9=toggle-state, 10=reset, 0xb=`Kart_GetPeepCount`, 0xc=get-status, 0xd=set-friction(×30), 0xe=set-friction(neg), 0x10=query, 0x11=update-zone-shading. |
| `COAST` | 55 | `006a9b1e` | Sub-command multiplexer for roller coasters. Context+0xe0 holds the coaster spline handle. Sub-commands: 1=set-param1, 2/3=get-to-var, 4=set-param4, 5=set-param5, 6=set-param6, 7=NOP, 8=`Coaster_GetSplineByTag(context+0xc8)`→stores in context+0xe0 (must be called first to bind the coaster). |
| `ADDHEAD` | 56 | `006a9c7b` | `ADDHEAD n` — assigns head-slot value `n` to the ride asset's head array. Used for multi-head rides (carousels, roundabouts). Picks a random currently-null slot from `context+0x30` array, fills it, then calls `thunk_FUN_0049a700` to update the entity. |
| `DELHEAD` | 57 | `006a9d59` | Removes a head slot value from the head array (reverse of ADDHEAD). |

### Peep-queue Opcodes

| Opcode | ID | Handler | Semantics |
|--------|----|---------|-----------|
| `LIMBO` | 58 | `006a9e0a` | `LIMBO group_id, duration_sec` — places a peep group into a timed limbo (queue) state. Finds a free slot in `context+0x24` array (count at `context+0x58`). Writes group_id and absolute deadline (`now + duration*1000ms`) to slot. Increments `context+0x60` (active count). Returns 1 in result register if queued, 0 if no free slots. |
| `UNLIMBO` | 59 | `006a9ee6` | Releases a peep group from limbo by group_id. Decrements active count. |
| `FORCEUNLIMBO` | 60 | `006a9f6a` | Force-releases all active limbo slots immediately. |
| `INLIMBO` | 61 | `006a9fe1` | Queries whether a group is currently in limbo; writes bool to result register. |
| `LIMBOSPACE` | 62 | `006aa006` | Writes the number of free limbo slots into the result register. |
| `BOUNCE` | 72 | `006aa555` | `BOUNCE group_id, duration_sec` — puts a peep group into bouncing (trampoline/pad) animation state. Finds a free slot in `context+0x28` (stride 16B; count at `context+0x64`). Slot fields: id, base+slot_idx, end_ms, timestamp. Increments `context+0x6c` (short). Returns 1/0. |
| `UNBOUNCE` | 73 | `006aa654` | Releases a peep group from bounce state. |
| `FORCEUNBOUNCE` | 74 | `006aa6ea` | Force-releases all bounce slots. |
| `BOUNCING` | 75 | `006aa790` | Queries whether any/specific group is in bounce state. |

### Path / Walkway Opcodes

| Opcode | ID | Handler | Semantics |
|--------|----|---------|-----------|
| `WALKON` | 76 | `006aa7b7` | `WALKON speed, from_node, to_node, x, y, z, rot` (7 operands) — spawns a peep-walking waypoint segment. Uses `RSE_LookupNodePosition` twice to resolve 3D world positions for from/to nodes, computes heading angle, then fills a free slot in `context+0x2c` (count at `context+0x7c`). Slot: position XYZ + rotation, speed, heading, timestamps (start, end=start+speed). |
| `WALKOFF` | 77 | `006aaa9a` | Removes a WALKON segment / releases peep from the ride walk path. |
| `WALKGET` | 78 | `006aaacd` | Gets the current position of a walking peep segment into variables. |
| `WALKST_FLOAT` | 79 | `006aaae3` | Sets float-precision walk position. |
| `WALKFLOATSTAT` | 80 | `006aab37` | Gets float walk status/progress. |
| `WALKFLOATSTOP` | 81 | `006aab70` | Stops float-precision walk. |

### Child Object Opcodes

| Opcode | ID | Handler | Semantics |
|--------|----|---------|-----------|
| `SPAWNCHILD` | 63 | `006aa034` | Spawns a child ride/entity linked to this context. |
| `SPAWNSOUND` | 64 | `006aa141` | Spawns a positioned sound object as a child of the ride entity. |
| `REMOVECHILD` | 65 | `006aa1eb` | Removes a previously spawned child. |
| `SETVARINCHILD` | 66 | `006aa20a` | Set a variable in a spawned child's variable array. |
| `GETVARINCHILD` | 67 | `006aa2cd` | Get a variable from a spawned child. |
| `SETVARINPARENT` | 68 | `006aa38b` | Set a variable in the parent context's variable array. |
| `GETVARINPARENT` | 69 | `006aa435` | Get a variable from the parent context. |

The legacy Advance path supports one explicitly bound companion for
Insecticide in World. In hallow/rides/bug.wad, Bug.RSE word 20 spawns
BUGFX.RSE by byte offset 12 in the NUL-separated string pool. The door
script reads parent variable 17 at word 6. The parent polls child variable
1 at words 70, 129 and 246, and sets it at word 272. The two machines share
the model's animation host. Both instruction cursors and variable arrays
are checkpointed. On an old checkpoint waiting on a missing child, the
first read starts the original child script. No acknowledgement is forced.

The engine still schedules the child once after the parent per presentation
slice. Generic discovery, multiple children, removal and native scheduling
are outside this binding. tools/test_world_bug.gd exercises both the legacy
queue and a second load with partially completed disembarkation.

### Animation Query

| Opcode | ID | Handler | Semantics |
|--------|----|---------|-----------|
| `GETANIM` | 20 | `006a82b4` | `GETANIM [dest]` — calls `thunk_FUN_004e09a0(entity_table[context+0xc8], &result)` to read current animation frame state. If bit 2 of return is set, writes `-1` (no animation / idle). Otherwise writes the frame/state value to the optional dest variable. |
| `TRIGANIMSPEED` | 21 | `006a832a` | Triggers an animation at a specified playback speed multiplier. The runtime triggers the clip and does not apply the speed yet ([park end](park-end.md)). |
| `GETANIM_CH` | 27 | `006a8a0d` | `GETANIM_CH [dest, channel]`. Channel variant of GETANIM. All `*_CH` opcodes (22–27) take the channel as the last operand. |

### Stack / Parameter Opcodes

| Opcode | ID | Handler | Semantics |
|--------|----|---------|-----------|
| `HUSH` | 42 | `006a8f92` | `HUSH val` — pushes `val` onto the per-context HUSH/HOP FIFO buffer (`context+0x20` array, write at index `context+0x44`). Increments `context+0x44`. Bounds-checked against `context+0x54`. Also writes to result register. Think of it as a "put" into a local inter-opcode queue. |
| `HOP` | 43 | `006a9009` | `HOP [dest]` — pops from the HUSH buffer. Decrements `context+0x44`, reads `context+0x20[context+0x44-1]`, writes to result register and optionally to `dest` variable. Checked against `context+0x40` and `context+0x44 > 0`. |

### Bounce-path Setup

| Opcode | ID | Handler | Semantics |
|--------|----|---------|-----------|
| `BOUNCESETNODE` | 70 | `006aa4d4` | Sets the bounce path's node reference in the context. |
| `BOUNCESETBASE` | 71 | `006aa505` | Sets the bounce path's base index (`context+0x70`). |

### Lighting Opcodes

| Opcode | ID | Handler | Semantics |
|--------|----|---------|-----------|
| `ENABLELIGHT` | 82 | `006aabd9` | Enables a named light on the ride entity. |
| `DISABLELIGHT` | 83 | `006aac20` | Disables a named light. |
| `SETLIGHT` | 84 | `006aac67` | Sets light intensity/state. |
| `COLOURLIGHT` | 85 | `006aacd1` | Sets light colour (RGBA or index). |

### Scream / Crowd Opcodes

| Opcode | ID | Handler | Semantics |
|--------|----|---------|-----------|
| `STARTSCREAM` | 86 | `006aad7a` | Starts the crowd-scream sound loop for this ride. |
| `STOPSCREAM` | 87 | `006aae04` | Stops the scream loop. |
| `SINGLESCREAM` | 88 | `006aae28` | Plays a single scream sample. |
| `SCREAMLEVEL` | 89 | `006aaedb` | Sets the scream volume/level. |

### Remote Variable / Misc

| Opcode | ID | Handler | Semantics |
|--------|----|---------|-----------|
| `FINDSCRIPTRAND` | 90 | `006aaf15` | Finds a random script from the park and stores an ID. |
| `GETREMOTEVAR` | 91 | `006ab07d` | Gets a variable from another RSE context by ID. |
| `SETREMOTEVAR` | 92 | `006ab0fcL` | Sets a variable in another RSE context. |
| `REPAIREFFECT` | 93 | `006ab168` | Triggers a repair-state visual effect on the entity. |
| `GETCUSTPTCLCODE` | 94 | `006ab288` | Gets a custom particle-system code for scripted effects. |

### Date/Time Opcodes

| Opcode | ID | Handler | Semantics |
|--------|----|---------|-----------|
| `YEAR` | 97 | `006ab41a` | Writes current in-game year to result register. |
| `MONTH` | 98 | `006ab467` | Writes current in-game month (1–12). |
| `DAY` | 99 | `006ab4b5` | Writes current in-game day. |
| `HOUR` | 100 | `006ab502` | Writes current in-game hour. |
| `MIN` | 101 | `006ab54f` | Writes current in-game minute. |
| `SEC` | 102 | `006ab598` | Writes current in-game second. |

### Audio Effect Opcodes

| Opcode | ID | Handler | Semantics |
|--------|----|---------|-----------|
| `SETREVERB` | 103 | `006ab346` | Sets reverb / audio-space effect for the ride's sound output. |
| `DIPMUSIC` | 104 | `006ab367` | Temporarily dips (ducks) the background music volume. |
| `SPARK` | 105 | `006ab38e` | Triggers a spark particle effect at the ride entity's position. |

---

## Function Table

| Address | Name | Confidence | Role |
|---------|------|------------|------|
| `006a6c20` | `RSE_InitOpcodes` | confirmed | One-shot opcode table checksum init; guard at `DAT_00b8c5b8` |
| `006a6cf0` | `Ride_SimulationTick` | confirmed | Per-tick: walks `DAT_00b8c5c8` list, calls `RSE_VM_Step` per context |
| `006a73a0` | `RSE_VM_Step` | confirmed | Fetch-decode-dispatch loop; jump table at `DAT_006ab5f0` |
| `006a7bbe` | *(EVENT label inside RSE_VM_Step)* | confirmed | Reads 3 operands, calls `RSE_EVENT_Dispatch` |
| `006ad3c0` | `RSE_EVENT_Dispatch` | confirmed | eventType 1–10 → positioned sound playback |
| `006acbd0` | `RSE_LookupNodePosition` | confirmed | Resolves 3D pos (and optionally dir) from ride asset spline node |
| `006aec50` | `RSE_Script_Load` | confirmed | Loads .rse file, allocates 0xf4 context, links into ride list |
| `006afd90` | `Ride_LoadSave` | confirmed | Save/restore RSE state from savegame stream |
| `00657550` | `Sound_CategoryInit` | confirmed | Loads cat_rides/ambient/ui/kids/staff/speech handles |
| `006576c0` | `Sound_Update` | confirmed | Per-frame sound update; loads secondary category handles |
| `0065bd10` | `Particle_Spawn` | confirmed | Particle emitter spawn (eventType 1, scape type 2); see [particle-assets.md](../formats/particle-assets.md) |
| `0065b6e0` | `Particle_SpawnDirected` | confirmed | Directed particle emitter spawn (eventType 2) |
| `00652860` | `Sound_PlayAtPos` | confirmed | Positioned sound from category bank (eventTypes 3–10) |
| `006a942d` | `RSE_op_TURBO` | confirmed | TURBO handler: sets context+0xb8 always-update byte |
| `006a9464` | `RSE_op_TOUR` | confirmed | TOUR handler: IslandSim flying-ride control (16 sub-commands) |
| `006a97f0` | `RSE_op_BUMP` | confirmed | BUMP handler: kart/bumper-car control (17 sub-commands) |
| `006a9b1e` | `RSE_op_COAST` | confirmed | COAST handler: coaster control (8 sub-commands incl. bind via case 8) |
| `006a9c7b` | `RSE_op_ADDHEAD` | confirmed | ADDHEAD handler: assign ride-head slot to random null slot in entity |
| `006a9e0a` | `RSE_op_LIMBO` | confirmed | LIMBO handler: queue peep group for duration in context+0x24 slot array |
| `006a8f92` | `RSE_op_HUSH` | confirmed | HUSH handler: push value into per-context FIFO buffer (context+0x20) |
| `006a9009` | `RSE_op_HOP` | confirmed | HOP handler: pop value from HUSH FIFO buffer |
| `006aa7b7` | `RSE_op_WALKON` | confirmed | WALKON handler: spawn 7-param peep-walking waypoint segment |
| `006aa555` | `RSE_op_BOUNCE` | confirmed | BOUNCE handler: put peep group into bounce state for duration |
| `006a82b4` | `RSE_op_GETANIM` | confirmed | GETANIM handler: read current animation frame state from entity |
