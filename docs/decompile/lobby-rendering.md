---
title: Lobby islands, camera and park entry
summary: TXT-authored island placement, native lobby camera states and key-locked park entry.
kind: reference
status: active
audience: both
last_verified: 2026-12-23
source_paths:
  - OGData/Data/lobby.wad
  - scripts/Runtime/Loading/LevelLoader.Lobby.cs
  - scripts/Runtime/Rendering/LobbySkyPreview.cs
  - scripts/Runtime/Lobby/LobbyController.cs
  - scripts/Runtime/UI/World/WorldLobbyHud.cs
  - tools/test_world_lobby_ui.gd
  - scripts/Runtime/Lobby/LobbyFlyers.cs
  - scripts/Runtime/Lobby/LobbyAtmosphere.cs
  - scripts/Runtime/Rendering/Weather/PrecipitationEffect.cs
  - scripts/Runtime/Rendering/Weather/LightningEffect.cs
  - tools/test_lobby.gd
  - tools/runtime_lobby_load_test.py
related:
  - subsystem-flyingride.md
  - flyingride-identity.md
---

# Lobby islands, camera and park entry

The level `lobby` (debug Level selector, `--level lobby`) loads `lobby.wad`, never
`levels/lobby/terrain.wad`. No park tile floor, saved park, catalog or RSE script
is fabricated.

## Shipped layout

`lobby.wad/lobby.txt` contains ten ISLANDCAMERAPOSITION entries. The four island
TXT records select IDs 0–3. Positions below are the original X/Z coordinates:

| Entry | ID | X/Z | Island / gate models | Heading | Focus height | SKYCOLOUR |
|---|---:|---|---|---:|---:|---|
| jungle.txt | 0 | 400,400 | jun_isle / jun_gate | 90 | 12.5 | 243,203,191 |
| fantasy.txt | 1 | 600,400 | fan_isle / fan_gate | 270 | 17.5 | 5,170,255 |
| hallow.txt | 2 | 600,600 | hal_isle / hal_gate | 180 | 38 | 4,44,12 |
| space.txt | 3 | 400,600 | spa_isle / spa_gate | 0 | 35 | 125,8,8 |

Each ISLAND record names `data\lobby\terrain` as its model directory. Geometry
and material images are read through the shared renderer from `lobby.wad/terrain`
and its `textures` directory. `terrain/qickload.txt` identifies Base.MD2 plus the
island/gate and animation assets. The scene loads Base.MD2, the eight TXT-named
island and gate meshes, and their compact clips: island idle M1/M2, gate M1
(open) and M2 (close). Collect the island and gate clips before loading flyers,
whose independent clips also enter the shared animation list. Otherwise an island
can select a butterfly or bat that its own controller keeps restarting.

Both Fan_isleM1/M2 files have a UV-only record at 0x24c8 (flag 0x10000)
with 0xffffffff at +8. Read the rotation start only for rotation keys. The UV
descriptors carry their own ticks 0 and 100, including Ripples01 on node 2.
`tools/test_lobby_islands.gd` samples the four Ripple surfaces and Jungle's
dinosaur vertices over three cycles.

## Native evidence for interpretation

Retained REA parents and assembly: `tools/rea/lobby-render-20261219-r1-evidence/`
(config parser, island constructor, scene init), `-r2-evidence/` (mesh creation,
heading setter), `-r4-evidence/` (camera/sky consumer), `-r5-evidence/` (heading
axis selector). The r3 attempt stopped on an absent Ghidra function; r4 exports
its successful parents. No original executable or canonical Ghidra project edits.

- `007a8090` parses ISLANDCAMERAPOSITION and stores its two floats to
  receiver `+0x1c+id*4` and `+0x44+id*4`, rejecting indices outside 0..9.
- `007a8700`, with the existing parser-stack regression, reads those fields into
  the first/third components of the constructor vector. The final ISLAND float
  supplies the middle component, not a scale.
- `007a3e10` copies the vector to entity `+0x3c/+0x40/+0x44`. At `007a3ed1`
  it explicitly zeroes the local copy's middle component before placement at
  `007a3f38`. Thus island **root Y is zero**; 12.5/17.5/38/35 are not island elevation.
- `007a3f0c..007a3f2b` converts the first float to radians and calls the heading
  setter `00797420`. That calls `004dab70` with axis-table index 2; original PE
  table `009af908+8` points at `009ae65c`, the string `Y`.
- Original `004da8f0..004da967` mixes X/Z as `X'=X*cos+Z*sin`,
  `Z'=Z*cos-X*sin`. The existing renderer's `(X,Y,-Z)` conversion consequently
  requires **negative Godot Y rotation**, not positive. Rendering uses Godot
  trigonometry, not a claim of native lookup-table numerical parity.
- `007a4cd0` selects a nearest island by distance to its retained focus triple;
  its tail copies that island's sky channels to renderer `+0x50/+0x54/+0x58`.
  The SKYCOLOUR parser stores channels as 16.16. Godot uses RGB / 255.

## Native lobby logic

Read from `Game.exe` with the headless Ghidra project. TPI's own theme screen
(`007a6620`) creates one hard-coded island; the four-island screen below (vtable
`0x940f88`) is the Theme Park World one. No direct code path that activates it in
TPI was found.

| Address | Behaviour | Confidence |
|---|---|---|
| `007a93b0`, `007a95c0` | lobby manager `0xc0a7ec` and its screens | confirmed |
| `007a6150` | islands kept sorted by island id | confirmed |
| `007a4320`, `007a4cd0` | base screen: Left/Right arrows change island, Enter enters | confirmed |
| `007a62c0`, `007a63e0` | next and previous, only while orbiting, wrapping | confirmed |
| `007a7260`, `0059c100` | HUD shows the island name and `id + 1` | confirmed |
| `007a4cd0` state 0 | angle += dt * SPINSPEED; radius SPINRADIUS, height VERTICALOFFSET | confirmed |
| `007a4cd0` state 1 | turn the short way to heading + π, step dt * 0.05 (`0x93ab38`), then play gate clip 0 | confirmed |
| `007a4cd0` state 2 | radius -= dt*radius*0.07, height -= dt*height*0.6, fade to black, load at radius 8 | confirmed |
| `007a7300` | cancel: back to orbit; during the dive the gate closes (clip 1) | confirmed |
| `007a3e10` | an island plays one of its two clips at random when idle | likely |
| `007a4cd0` tail | sky colour of the selected island | confirmed |

### Free camera, flyers and weather

| Address | Behaviour | Confidence |
|---|---|---|
| `007a4320` | free camera box: centre (500,75,500), size (400,50,400), speed 1, look speed 2 | confirmed |
| `007a4cd0` free branch | used while no saved game is chosen: heading eases by `dt*0.1` towards a random point of the box, a new one within 10 units; the look point accelerates to the nearest island | confirmed |
| `007999a0`, `00799cd0` | FLYINGMESH(dir, model, count, box x, y, z, speed): box centred 50 above the island | confirmed |
| `00799230`, `00799650` | one flyer: clip 0 looped, same easing as the camera, new goal within sqrt(500) units | confirmed |
| `007a4cd0` | LIGHTNING(m): each frame, `(rand & m) == 1` strikes from height 500, ±50 around the chosen island, ±10 at the ground, with global lobby sound 1 (thunder) | confirmed |
| `007a4cd0` | RAINY: density `1e17 / d^4` from the mean horizontal distance² `d` to rainy islands, none below 20, at most 400 | confirmed |
| `007a62c0`, `007a63e0` | the chosen island plays two loops: lobby music event 1 and lobby effects event 2 | likely |
| `007a4cd0` | each frame 1 chance in 16 of lobby effects event 3, 4 or 5 | confirmed |

Events are in `levels/<park>/Sound/cat_locallobby{sfx,music}{SFX,BANK}.map`,
thunder in `global/sound/cat_globallobbysfx*`.

`lobby.txt`: ISLANDFOV 100, SPINSPEED 0.02, SPINRADIUS 70, VERTICALOFFSET 20.

`Keys.CostToEnter` in `levels/*/global.sam` is 1 (jungle), 1 (hallow), 3 (fantasy)
and 5 (space). TPI's `Game.exe` does not read it. The French World `tp.exe`
(SHA-256 `d0399acfc1bcbdcbe5836814b19e386486bfa06f057646ae7821bc25e9927ac9`)
reads the cost at `005b11a0`. The entry branch at `005e1de0..005e1df7`
allows the action when the cost is at most the owned count. Entering
leaves the count unchanged. The HUD uses the same comparison at `004b9587`.

`005af680` counts four global flags, six flags per valid theme and two
secret flags. It divides their sum by three and adds the profile bonus
at +20h. The unspent ticket count at `005af5d0` subtracts the purchases
at +1ch instead. A successful new unlock increments that expense at
`005af740`. Spending a ticket preserves progress toward the next key.

## OpenTPI lobby

`LobbyController.cs` ports the three camera states, island cycling, the gate and
the key lock, then calls `LevelLoader.Reload(park)`.

### Theme Park World island interface

World's French `tp.exe` uses the island window at VA `00757f60` (file offset
`00356360`). This is distinct from the city screen at `00356190`. The MD2
names in the World archive can differ from the hashed mesh names. For example,
`islandlobby.MD2` contains `islandlob` and `f_lobbutbg.MD2` contains `lobbutbg`.
`WorldLobbyHud` reads that game's own ui.wad without touching Inc's VFS pin.

- `004b8b70` dispatches 1e0e8 (enter), 1e0e9 (online), 1e0f0 and 1e0f1
  (previous and next). World UIHELPTEXT 343–346 supplies the mouse hints.
  Online remains disabled. Escape is handled by LobbyController.
- `004b8ce4..004b8e67` selects gkey state 3 and sets the title colour.
  `004b9206..004b92dd` selects s_key 0 and s_X1 cost minus one, or
  s_key 1 and s_X1 cost plus four when the park is locked.
  `004b97cc` uses the owned-key format at `00758194`.
- Godot draws the original MD2 states and WCT materials in an orthographic
  viewport. The 2048 × 1536 positions extend to the edges on wide screens.
  Big Limbo lettering, black masking on ipan, material filtering and depth
  are presentation choices. Exact original type metrics and effects remain
  unverified. Mixed installations without World's UI retain the older HUD.

Choices that are not proven:

- the native time unit `dt` (`DAT_00c064ec+8`) was not traced; 100 ms is used
  for the camera and the flyers, chosen against the pace of the original;
- the writer of the orbit position was not located, so the arrival from the sky
  (6 s), the travel between islands (2.2 s) and the way back after a cancel
  (1.5 s) are eased OpenTPI paths, not the native ones;
- frame-based dice (calls, lightning) are rolled 30 times a second;
- the orbit camera looks at `(island X, focus height, island Z)` from radius and
  height; the native position writer was not located;
- in Godot coordinates the gate side is `-heading`, measured on the shipped models;
- ISLANDFOV is used as the horizontal field of view;
- the music is the selected park's `Sound/LobbyMusicHD.sdt`;
- the fallback HUD draws a procedural key only when World UI assets are unavailable;
- back and Escape while orbiting return to OpenTPI's title screen;
- the existing starting key remains the initial profile bonus. The debug
  override stays local. The World profile stores earned flags and purchases.
  Five checks cover gate admissions, population, happiness, annual profit
  and recent admissions. The last compares against a saved month-end sample
  and tests elapsed 30-day periods separately (004d4dc6 to 004d4e18).
  Research and construction completion still needs a complete inventory
  including upgrades before its award can be enabled.

Butterflies, bats, lightning with thunder, rain and the island sounds follow the
table above. Rain and bolts are OpenTPI's own effects (`PrecipitationEffect`,
`LightningEffect`), not the native renderer's. Not ported: the park naming dialog
shown on Enter (`005a5690`) and the online globe.

Island models keep their authored turns. The static-basis clean-up used for park
objects laid a jungle palm trunk (`Box69`) and both Hallow gate leaves flat.

`tools/test_lobby.gd` covers cycling, the lock, cancel, the dive, both directions
between lobby and park, and building after arrival.

## Godot adaptation and boundaries

The four island frames are `(X,0,-Z)`, with negative authored heading.

Camera setup (`007a5ea0`, `007a73c0`) uses ambient `0x444444`, directional
`0xeeeeee` and a fog of colour `0x44ddff` from 50 to 250 (confirmed).
`Data/Sky/skytop.tga` is a cloud texture registered under `data\Sky`.

The level-owned `LobbySkyPreview` draws its own sky: that cloud texture scrolling
over a horizon of the fog colour, tinted by the selected island's `SKYCOLOUR` and
darkened in a storm, with depth fog from 50 to 250 so the sea fades into it. The
cloud layout, the tint weights and the storm darkening are OpenTPI choices. The
park camera switches fog off, so the lobby switches it on and restores the
previous background, fog and sky-box visibility when unloaded.

GTicket and the separate globe directory have no admitted placement in this
four-island layout.

## Verification

`python3 -B tools/runtime_lobby_load_test.py --choices`, default repeated-load
mode, `--ui` (actual pointer click; leaves lobby visible), and `--layout` (four
positions/headings plus SKYCOLOUR). Requires a running rebuilt Godot on local MCP
9090; avoid concurrent camera input during the camera-frustum assertion. Initial
negative runs found demo/no lobby choice, zero lobby models, missing TXT roots
and black sky. After implementation: four authored frames, 9 meshes and 151
texture-bound surfaces, no generated park floor. One source material in Spa_isle
has an unresolved frame offset (existing parser diagnostic); texture binding
counts include the shared renderer's fallback and are not an all-texel fidelity claim.

`dotnet build OpenTP.csproj --no-restore -v minimal`: zero errors, the three
inherited nullable warnings. Existing Files and Simulation suites passed 1832 and
946 respectively, including final reruns after the TXT extension. The native parser
static regression passed 2/2. All four live SKYCOLOUR values and park environment
restoration passed `tools/runtime_lobby_sky_test.py`; the Water reload interaction
regression also passed. `tools/validate_docs.py` reports seven unrelated inherited
page errors; this page is not among them.
The original registry parser is also covered by `tools/test_island_parser_dataflow.py`.

### World key effects

World tp.exe 004b8ee0..004b8fa5 manages the affordable price sparkle (97).
005e1e37 calls 004b8fd0, which emits 98 at 004b90a3 and cues event 4 at
004b90b9. Both use X = 50000 and the vertical midpoint of the price.
World Particle/par_lib.h and Tp2.plb identify KeySparkle and KeyPuff.
WorldKeyParticles reads sequences 12 and 15 from Generic/Particles/SPR_PA
in World's esprites.wad. ParticleSprite supplies its fixed-step emitter.
The orthographic projection, sprite scale and half-second MD2 turn toward
the centre are presentation choices. Exact camera-space motion is unverified.
This effect changes no saved key balance.
