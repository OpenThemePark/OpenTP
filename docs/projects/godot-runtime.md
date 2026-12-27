---
title: Godot Runtime
summary: Overview of the primary implementation path built on Godot 4 and C# at the repository root.
kind: project
status: active
audience: both
last_verified: 2026-12-25
source_paths:
  - OpenTP.csproj
  - scripts/App
  - scripts/Runtime
  - scenes/main.tscn
related:
  - ../concepts/rendering-order.md
  - ../concepts/level-loading.md
  - simulation-core.md
---

# Godot Runtime

## Purpose

`OpenTP.csproj` is the primary runtime for this repo. It is the preferred place for rendering, level loading, runtime animation, sign work, and gameplay-facing implementation.

## Responsibilities

- Bootstrap the original game data through `TpiLoader`.
- Load theme levels and spawn scene geometry.
- Bind animations, signs, camera limits, skybox, and UI overlays.
- Expose stable runtime module contracts so post-load systems do not depend on the full loader type.
- Route load-time category/WAD installation and post-load interactor binding through dedicated helper services.
- Consume `OpenTP.Files` parsers without duplicating format logic.
- Connect player actions to `OpenTP.Simulation` only after their original executable call chains have parity tests.

## Entry Points

- `scripts/App/Main.cs`
- `scripts/Runtime/Loading/LevelLoader.cs`
- `scripts/Runtime/Loading/Installers`
- `scripts/Runtime/Modules/LevelRuntimeContracts.cs`
- `scenes/main.tscn`

## Dependencies

- `source/OpenTP.Files/OpenTP.Files.csproj`
- `source/OpenTP.Simulation/OpenTP.Simulation.csproj`
- the player's own installs of Theme Park Inc and/or Theme Park World (see Game Data)

## Game Data

The runtime reads the original files from the install folders, never writes to them.

- Folders are chosen in `DataSetupWizard` (first start, or Options > Game) and saved in `user://opentp_options.cfg` under `[data]` (`inc_path`, `world_path`). `OPENTPI_INC` and `OPENTPI_WORLD` override them.
- `GameFolders` (`source/OpenTP.Files`) validates a folder, resolves names without regard to case and maps a level to its game: `lobby`, `jungle`, `hallow`, `fantasy`, `space` are World; the rest are Inc.
- `GameData` mounts mods, then the level's game, then the other one. `LevelLoader` remounts in place on each level load.
- A file missing from the first game is read from the other one. A folder listing comes from one game only, so same-named assets of both games are never mixed.
- Always read from Inc, in every park: `ui.wad`, `Language/` bitmap fonts and UITEXT (the interface is Inc's).
- From the park's game: advisor model, voice and lips (`sp_101` in World, `SP_0101` in Inc), object names (`ObjectSignNames` holds one table per executable), staff names.
- World wording is mapped onto Inc UITEXT indices only for the lines listed in `UiText.WorldIndices`.
- `levels/Standard.sam`: World values win, Inc fills the keys World lacks (staff, wages, visitor matching).
- Theme Park Inc is required, World is optional. World alone waits for a custom interface that does not need Inc's.
- Mods live in `mods/` at the project root (beside the executable once exported), or `OPENTPI_MODS`.
- Reverse-engineering tools and unit tests still use the pinned copy under `OGData/`.

Check: `godot4 --path . --script res://tools/test_game_data.gd -- <out dir> menu,science,jungle 101`

## Park HUD

One bar along the bottom (`IncHudOverlay`): a round dock bottom left (select, path, demolish, first person) with the happiness gauge, money and date, the six category buttons (`IncBottomBar`), and a separate upper-right game menu (`IncCameraCluster`). Controller hints sit above the strip or its active popup. The postcard tool is no longer offered. Settings (`OptionsMenuDialog`) are a light sheet with picture tabs; with a pad: L1/R1 change tab, square applies, triangle restores defaults.

## Dual screen

`scripts/App/SecondScreen.cs` (autoload) drives the lower screen of a handheld through the
[AynThor plugin](https://github.com/flametime/Godot-Android-DS-plugin), built from source into
`addons/AynThor`. Android export then needs the Gradle build (JDK 17) and arm64.

- Setting "Second screen": Automatic, Single screen, Preview (lower screen in a corner).
- Below: live park map (tap or drag moves the camera), tool dock, category buttons, game menu,
  pause buttons. Above: park, money, date, windows and the yellow PAUSE.
- Interface pieces move with `SecondScreen.Dock`; the pad reaches both screens.
- Tested on an AYN Thor only. A screen plugged in during play is not detected.

Lower layout: large categories along the top beside the menu button, map in the middle, large tools along the bottom; category menus open downwards. A held object is centred on the cursor (`CentredAnchor`).

Park windows open on the lower screen and take all of it (`SecondScreen.DockDialog`), above the toolbar and shortcuts. Docked pieces go home while their CanvasLayer is hidden, so the title screen keeps a blank lower screen.

## Shading closed land

`LevelLoader.ParkShade.cs` writes one light value per map tile into the global texture `park_shade`, and the surface, sign and lake shaders read it at each pixel's world position. Ground, water, walls, obstacles, rides and paths on closed or unbought land therefore share one shade, 0.53 of the lit colour as measured on a capture of the original, fading over two tiles. Only cameras that leave render layer 20 out (`LevelLoader.ParkViewLayer`: the park camera and the camcorder) are shaded, so the interface's model views are not. A script camera that must see the shade clears that layer too. `ParkShadeAt(tile)` reads the value.

The mission contours are a fit and overshoot by a tile or two, so a patch of one expansion cut off from its main ground goes to the expansion it borders most (`RejoinStrays`); without it the Science top expansion opened a strip inside the lake's closed pocket.

The World park-fence rule applies to World parks only; Inc parks take their closed land from `hoardings.map`.

## Node visibility

`Game.exe` keeps one hidden bit (flag `0x10`) per node, not inherited by its children ([native rule](../decompile/native-animation-model-binding.md#node-visibility)). `LevelLoader.CompactVisibility.cs` follows it: a clip that starts hides the nodes of its own list, visibility tracks show and hide per tick, and the clip that replaces it shows that list and every node it animated. The balloon shop's balloon is on the construction clip's list and has no track, so it appears when the idle clip takes over; the World advisors' tickets are on every introduction clip's list. The advisor's switchable pieces (costume and each park's headgear) are left to its cue.

Two rules remain OpenTPI's own: `Box18` of the Water tunnel, a wreck piece its clips only lower, is hidden when the clip ends, and the tunnel's inside is shaded to 0.65 (`LevelLoader.TunnelShade.cs`).

## Fixed special rides

The special rides and shops of a layout are centred on their engine offset, moved half a tile where a side has an odd number of tiles, set at the height of their footprint with their base and the floor shaped like a placed object's, and walled in with the "Closed" picture until their script has `VAR_SPECIAL` set. The wall stands from the start, without its rising clip, and darkens with closed land (`shaders/hoarding.gdshader`). On closed land the menu's Open is disabled. They carry `special_footprint`, not `footprint`, so visitors and finance do not count them (`LevelLoader.SpecialRides.cs`).

## Hiring window

`IncHireStaffDialog` follows the original as played: figure, ability gauge and four money lines on the left, names and monthly wages on the right. The money lines are OpenTPI's own count of the last closed month (`ParkFinance.MonthFigures`), not saved with the park.

## Clicking park objects

With the selection tool, hovering brightens an object (`ObjectInteractor`, factor 2.0, OpenTPI's own figure). A left click opens its window: the Park Gates window on the entrance, the ride window on a ride, shop or side show; an unfinished queue under the pointer goes on instead. Ctrl+click on an object the catalogue sells picks up another one, turned as it stands. The right click keeps its context menu. Picking is by mesh bounding box, nearest first.

## World park introductions

`LevelLoader.PresentPark` (called by `Main.StartLevelIntro`) shows each World park's own presenter: the model of `levels/<park>/advisor.wad` (costume), the park's only clip `levels/<park>/speech` `sp_001` and its lips. Motion M16 lasts as long as that clip in all four parks (860, 795, 680, 710 display frames at 30/s), which is the evidence for playing it; the M14 entrance and M15 exit around it follow the global advisor's sequences and are not proven for this case. Escape dismisses the presenter.

In-park music is read from `levels/<park>/Music/MusicHD.sdt` and `cat_musicSFX.map` and follows the [original's rule](../decompile/subsystem-music.md). A World install can lack these folders while having lobby music: the setup checked here did, and copying the four folders from a full copy of the data restored it (jungle loads 129 tracks). Whether the original setup leaves them on the disc is unverified.

## Theme Park Inc missions

- `ParkMissions` walks `missions/miss00..17.sam` in order, each in the park of its `Completion.EndingTheme`; progress in `user://missions.cfg`. Rules: `source/OpenTP.Simulation/Missions/MissionRules.cs`.
- `IncMissionDialog` (Park menu > Objectives, and on arrival): `OPERATION`, `MISSION_DESC` / `OBJECTIVE_COMPLETE` with the mission's numbers inserted, and every condition.
- A completed mission opens its land (`LevelLoader.MissionPreview.cs`, rebuilt from `BoundaryClicks`: [mission land](../decompile/subsystem-parkmap.md#theme-park-inc-mission-land)); `tools/test_land_expansion.gd`.
- A mission whose obstacle takes staff plays its script in two parts (`LevelLoader.MissionObstacle.cs`): the works site (`VAR_ATV` 1) once researched, the clearing (`VAR_ATV` 2) when the mission is met. A reload restores either state unseen. The site goes up once the obstacle is researched (`005f0f50` case 0x24), at once when there is nothing to research. `tools/test_obstacle_work.gd`.
- Native requirement check (`0055a620`): the park is the mission's, the obstacle is researched, 20 staff slots are each empty (type 7) or filled, and the golden tickets suffice. Staff are not sent: qualified employees fill the requirement on their own and are named under Details (UITEXT 89, 985), and the mail then offers to clear the obstacle instead of passing the mission by itself. `00628180` has a "walking to obstacle" state (6) whose trigger was not traced; it is not ported.
- Missions without an obstacle ask for `Promotion.Number`, `RequiredChallenges` and golden tickets (`005f0600`). Winning a challenge with `PromoGiven` raises the level (14: manager, 20: senior manager, 28: 4, 21: 5), which also unlocks hiring agencies. Challenges 14 (worst state of repair of any ride) and 20 (satisfaction of ride 1110) run, as do 28 (ride 3109's excitement, with the dirty thought out of the three commonest) and 21 (ride 1180's excitement and satisfaction). 28 and 21 have not been played in a park. `tools/test_promotion.gd`.
- A new player of the personnel file starts the campaign at mission 0; the previous `missions.cfg` is kept as `.bak`. Progress is not kept per player yet. `tools/test_new_campaign.gd`.
- Shares: 1000 held at the start (`ShareInfo.InitialSharesOwned`) plus the `SharePrize` of won challenges, out of 30000. All the prizes add up to exactly 15300, the 51 % of mission 17. Passing the `EndOfGame` mission ends the game. `tools/test_last_mission.gd`.
- Share challenges 24 (happy thought among the three commonest), 23 and 27 (repair with riders or excitement) and 25 (riders as a share of visitors) run. `tools/test_challenge_rides.gd` shows that several challenge rides still take no visitors (1110, 1170, 1180, 3180; their scripts use opcodes not ported), so those challenges cannot be won yet.
- Park awards (`00606be0`, each type once): 0 coaster height (`005b7210`), 1 coaster speed (`005b7380`), 2 hygiene (unlittered path cells >= `ParkAward.Hygiene`, with `HygieneMinParkSize` object cells), 3 decoration (feature cells / object cells), 4 security (camera coverage + guard patrol coverage), 5 training (>= 50 % of at least 10 employees trained, `005b3460`/`005b2f40`), 6 go-kart and 7 water length. Only training is ported. Mission 17 needs six, and 6 and 7 cannot be built here yet.
- A met objective waits for the player: the advisor says so (`SP_0907`; the native check is `0054d660`), sparkles mark the Park button and the window's Proceed button, and Proceed completes the mission. The objective and its conditions also show top right (`IncObjectiveTracker`), an OpenTPI addition that folds and can be turned off in the game options.
- On Proceed the obstacle or park fence the mission opens is filmed first; its land lights up when the shot ends. `tools/test_first_mission.gd`.
- A park first visited opens straight on its arrival flight. `tools/test_arrival_cut.gd`.
- Entering a park from the intro room turns the miniature to it (science 0, water 120, arabian 240 degrees), then fades (`LevelLoader.TableTravel.cs`). The room is lit softly without cast shadows, with screen space bounce light and a filmic curve (`ParkLighting`). Both are OpenTPI choices.
- A passed mission leads to the next once its shot has played; only the first mission opens its mail on its own. The window's Start button stays greyed until the objective is met, L1/R1 switch its tabs and the right stick scrolls the mail.
- Once researched, the lab and research conditions leave the list; the tracker shows the research percentage while a team is on the obstacle. A works site leaves the floor and tiles under the obstacle as they were.
- A works site keeps the last picture of its raising: the script's waiting loop is not applied while it goes up, because the clip playback drops the barriers in it. Training needs 10 % experience (`00639b20`); `MinExperienceForTraining` only serves the drop on the training room (`00629b20`, not ported). Pad bindings: [pad controls](../concepts/pad-controls.md).
- Voices: `SP_1000 + mission` for the briefing and `SP_0907` on completion. The first is inferred (eighteen consecutive "mission" clips for eighteen missions), not traced in `Game.exe`; clip lengths do not follow the written briefings, so it is a short announcement at most.
- Measured: visitors, bank balance less loans, hired staff. Not simulated yet, so shown as such and never met: research, staff training, golden tickets, opening obstacles, awards, shares. Debug builds have a button that passes the mission.
- `ParkLand` boundaries (`BoundaryClicks`) and ending cutscenes are not applied.

The park's windows (mission, build catalogue, attraction list, hiring, research, awards) share
`IncWindowSkin`: a wavy backdrop (blue in Inc parks, green in World parks), plain folder tabs on
a plain content sheet, and drawn help and close buttons, with one close per window. The mission
window follows the original "Current Objective" mail. The mail head shows the sender's portrait (`ui.wad/mugshot.MD2`),
and the picture beside it comes from `ui.wad/objectim.MD2`. Challenges are read from
`Challenges.sam` and `CHALLENGE_*.str`, filtered by campaign progress and park; they are shown,
not played. Two choices are read off the pictures and data, not traced in `Game.exe`: which
picture each mission and challenge uses, and `Sender` 1-6 giving portraits 0-5.

The Challenges tab is a Title / Status list beside the mail; every status reads n/a. The build
catalogue follows "Buy Ride": name over the preview, figures and `OBJECT_DESC` text (indexed by
`RideTypeStringIndex`, inferred), weather marks, and a check on objects already in the park. The
ride window (`RideDialog`) has the model, figures, speed / capacity / cycles sliders with red
lines, door, ride list and previous / next. Entry price is read-only; users and satisfaction are
not simulated; speed changes wear, not excitement.

In these mail tables byte `0x0C` separates words; only a doubled one starts a paragraph.

## Park mechanics

Needs, shops, litter and employees run in `OpenTP.Simulation`
(`NativeVisitors.Needs.cs`, `NativeVisitors.Staff.cs`); the rules and what is inferred are in
[arrival and walking](../decompile/subsystem-visitor-arrival.md#needs-shops-and-litter).
`ParkVisitors` makes a shop, side show or toilet a one tile queue on the path in front of its
entrance, moves the employees' sprites, marks litter with a flat square (stand-in) and closes
each attraction's month. A shop whose script takes nobody serves one person at a time out of
sight. Prices are set in the attraction's window and are not saved. `tools/test_park_life.gd --
science` builds shops, hires employees and waits for a sale.

## Management windows

Every entry of the bottom bar opens a window (`Runtime/UI/Inc/Windows`), built on
`IncParkWindow`: backdrop, title, help, one close button, folder tabs, content rebuilt on
opening and values refreshed four times a second. Titles, columns and messages are the
UITEXT, `STAFF_TYPES`, `STAFFSTATES`, `ABILITIES`, `LOANNAMES` and `KIDSTATES` strings.
The layouts are OpenTPI's, not ports of the native widget files. A figure the runtime does
not keep reads `n/a`.

| Window | Works | Not yet |
|---|---|---|
| List All Staff | roster by role, employee file, fire (wages stop), follow, patrol area (two clicks, native `+0x24c..+0x258` rectangle) | energy, happiness, motivation, time employed, rename, move; patrol areas are not saved; employees take work inside them (`ParkStaff.PatrolOf`) |
| Training Room | roster, abilities list, detects a built `train_rm` | training |
| Staff Finance Controls | wages per role | adjusting them |
| Research Lab | says what is missing (lab, scientists) | projects, work rate |
| Financial Statistics | balance, yearly profit, loans owed, running costs and wages paid | park value, income and takings |
| Loans | take and repay the initially offered loans (amount below 10001) with the ported finance object | later loan unlocks (they need the park value) |
| Share Portfolio | | everything |
| Attraction Finance Controls | placed attractions with price and running cost | takings, price changes |
| Park Gates (also "Edit entrance" and "Close Park") | ticket price, open or close the gate | |
| Park Statistics | visitors in the park, park score, balance | arrival rate, totals |
| Visitor list, card and statistics (click a visitor for the card) | number, kind, satisfaction, thought, counts, preferred excitement, status, follow, averages | happiness bands, visitors to date |
| Park Map (Inc) | ATM miniature and fifteen campaign destinations. Available zones can be selected to move the camera or travel to another park, with a checkpoint written on departure. | the exact native arrival camera coordinates |
| Park Map (World), Overview Map | local map with staff, visitors and filters; the overview renders the park from above and a click moves the camera | complete terrain classification |

"Locate Staff" and "Locate Visitors" open the local map. A visitor's status line is the
`KIDSTATES` entry of the native state number: every ported state matches its wording.
Check: `tools/test_park_windows.gd -- <park> <shots>`.

The first time the campaign reaches a park its `Camera Path` object flies (kept in
`user://missions.cfg`); the briefing waits for it. Completing the last mission before a new park
opens the gate object whose `Info.GateTo` names it (1 science, 2 water, 3 arabian). A gate clip
has no camera, so its framing is OpenTPI's. A gate shown once stands open on later loads: its
script runs to the end unseen (`GodotRideVM.ShowOpened`). A gate to another park ships no SGN;
its blank boards are lettered with the park's `features/Gates.wad/gates.sgn` and the name of the
destination's entrance, which is OpenTPI's choice (the `iwsign` art beside them is shipped).
`tools/test_cinematics.gd` covers these.

The mission window reads its mail aloud without the advisor, who is not the sender:
briefing `SP_1000 + mission`, `SP_0907` when met, and for a challenge the director's offer clip
when it comes on screen: the base cue of its offer message (list of 30 at `Game.exe:009cd144`,
indexed by `ScriptIndex`) plus 120; a result plays the sender's won or lost line (table at
`009cd000`, three variants) on the debug buttons, cues 902-987 being the clips `SP_1022`-`SP_1107` of
`content/inc-speech-map.csv`.

Debug builds show "Test: pass" and "Test: fail" in the mission window. On a challenge they set
its status (kept in `user://missions.cfg`, a first win pays the cash prize); a failed mission
ends the park with the manager dismissed.

An obstacle with `Obstacle.ReplaceWithID` (science `lake`, replaced by `dlake`) shows one of
the two models: the replacement only once a completed mission has opened it.

The Research Lab window puts a team on the mission obstacle or a locked object; the build
catalogue hides what is not researched. The Training Room sends an employee with 10 %
experience to a built `train_rm`. Neither is saved. A mission obstacle that costs no golden
tickets opens once its research and trained staff are there (stand-in).

## Android

First version, for handhelds such as the AYN Thor (one screen).

```bash
DOTNET_ROOT=$HOME/.dotnet PATH=$HOME/.dotnet:$PATH godot4 --headless --path . --export-debug Android build/OpenTPI.apk
```

- Needs the Android SDK (`~/Android/Sdk`, platform 35), the Godot mono export templates and the .NET 9 SDK.
- Copy the game folders to the device (`/storage/emulated/0/Theme Park Inc`, `.../Theme Park World`) and allow "all files access"; the wizard suggests these paths.
- Mods: `/storage/emulated/0/OpenTPI/mods/<mod folder>`.
- Touch: tap clicks; two fingers pan, pinch zooms, twist turns. Pad (`GamepadControls`): D-pad steps a tile, left stick pans and snaps to a tile on release, right stick rotates (a quarter turn per push in the default 90° rotation mode, continuously in smooth mode) and tilts, triggers zoom. Tap Triangle for the toolbar or hold it for 350 ms over an object for the radial menu. Square duplicates or toggles repeat placement. Shoulders rotate a pending object. Cross confirms, Circle cancels, Share toggles the park map, Start toggles the pause menu and L3+R3 toggles debug. In menus the D-pad and left stick select controls, shoulders change tabs. Right-click uses the classic menu by default or the same wheel via Options → Game.
- Touch: tap clicks; two fingers pan, pinch zooms, twist turns. Pad (`GamepadControls`): D-pad steps a tile, left stick pans and snaps to a tile on release, right stick rotates (a quarter turn per push in the default 90° rotation mode, continuously in smooth mode) and tilts, triggers zoom. L1/R1 turn the view in the park; while placing, a tap of Circle turns the object and holding it cancels. A queue joins a path only when its stroke ends on that path. Settings `[pad]`: button pictures (Type 1 PlayStation, 2 Xbox, 3 Nintendo) and swaps of the X/Y or A/B pairs, on a Controller page that replaces the Keyboard page on Android. Tap Triangle for the toolbar or hold it for 350 ms over an object for the radial menu. Square duplicates or toggles repeat placement. Shoulders rotate a pending object. Cross confirms, Circle cancels, Share toggles the park map, Start toggles the pause menu and L3+R3 toggles debug. In menus the D-pad and left stick select controls, shoulders change tabs. Right-click uses the classic menu by default or the same wheel via Options → Game.
- Sound: the clips are MPEG audio (mostly layer I), decoded by NLayer (`Mp2Audio`) on every platform; no `ffmpeg` needed.

## Build / Test

```bash
dotnet build OpenTP.csproj
dotnet test source/OpenTP.Simulation.Tests/OpenTP.Simulation.Tests.csproj
```

## UI SubViewport / MD2 Rendering Rules

All UI dialogs that embed 3D MD2 assets use `UiViewportHelper` (in `scripts/Runtime/UI/General/`). These rules apply everywhere, not just in the debug builder.

### FrameToMeshBounds — must always reset position first

`FrameToMeshBounds` resets `backdropNode.Position = Vector3.Zero` before computing bounds. Removing this breaks repeated calls: `TryGetMergedMeshBounds` applies `root.Transform.AffineInverse()` which includes the position set by the previous call, doubling the offset each time and pushing the mesh off-screen.

### SyncViewportToControl — must be called deferred

Call via `Callable.From(Sync).CallDeferred()` in `_Ready()`. Godot does not propagate layout synchronously; calling `SyncViewportToControl` before layout runs gives `control.Size = (0,0)` and a 1×1 viewport with a broken camera.

### Aspect ratio lock for MD2 items

`FrameToMeshBounds` returns the natural W/H aspect ratio of the mesh. Store it and enforce it during item resize (dominant-axis-drives-other). Free resize distorts 3D meshes.

### b_ button MD2s — 6-state filmstrip

`b_okay.MD2` (and all `b_*.MD2`) store 6 state meshes as a parent chain, offset ~166–170 game units apart in X:

| Index | Mesh name | Texture suffix | State |
|-------|-----------|----------------|-------|
| 0 | `b_okay` | (none) | normal |
| 1 | `disabled` | `g` | disabled |
| 2 | `hilite` | `h` | hover |
| 3 | `hidown` | `d` | pressed while hovering |
| 4 | `helddown` | `d` | held |
| 5 | `down` | `d` | toggled down |

The game's fixed UI camera shows only the state currently in frame. The runtime loader bakes all 6 into one combined `MeshInstance3D` with 6 surfaces. Use `LevelLoader.BuildUiButtonPreviewNode(stem)` to show only the normal state (surface named `b_{stem}`). Do not use `BuildUiMd2PreviewNode` for `b_` buttons.

## Surface materials and placed objects

- `SurfaceMaterials` creates every model, floor and path material. Change a surface's texture with `SurfaceMaterials.SetTexture` so the shader follows the alpha class ([Renderer Transparency](../decompile/subsystem-renderer.md)).
- A placed object's script binds only to the clips of the placed instance, not to the template built on first use ([Animation System](../concepts/animation-system.md)).
- A command-line run loads the last built assembly: run `dotnet build OpenTP.csproj` first.
- An exported value saved as `null` in `scenes/main.tscn` becomes zero and can disable camera input.

## Lighting prototype

F6 opens a panel (`ParkLighting`): enhanced lighting, ambient occlusion and its distance, sun shadows. It is on by default in the parks (not in the menu, lobby or intro) and not saved; off is the authored unshaded look. This is an OpenTPI addition, not native behaviour.

- On rewrites the shared surface shaders to lit ones (`SurfaceMaterials.SetLit`); water, lake and sky stay unshaded. It needs the Forward+ renderer (SSAO).
- Locked and locked-area surfaces stay dark, because their dimming is part of the surface colour.
- The lit shaders turn each normal toward the viewer: floors and several models are wound or store normals the other way and would stay unlit.
- Ambient and sun are calibrated so flat open ground matches the original pixels; only shadows, side faces and ambient occlusion darken.
- Visitors and staff are flat pictures that cast no sun shadow, so each gets a soft blob at the feet (`ParkLighting.CreateBlobShadow`), shown with enhanced lighting and sun shadows.
- "Varied ground" (on by default, independent of the lighting) hides the repeating floor tile: `surface_color` in `shaders/surface.gdshaderinc` reads the park floor textures at world positions, with a slowly changing shift, every other reading turned a quarter, and wide brightness patches. Terrain models keep their own UVs.
- Anti-aliasing defaults are MSAA 4x with no image filter (Options still offers FXAA and SMAA; a saved choice wins).
- `tools/capture_lighting.gd` captures the same park views off and on, plus one hovered ride.

## Texture packs

Every directory under `<data>/mods/` overlays the game data. Two replacements work:

- By path: use the same virtual path and stem with a `.webp` or `.png` extension to replace one copy. For example, `levels/water/rides/snowtrac.wad/stexture/icewall1.webp` overrides that picture.
- By content: `mods/<pack>/textures/**/<name>_<hash>.webp` or the equivalent `.png` replaces the picture wherever it is used, including the `stexture`, `sgtextur` and `spathtex` copies. `<hash>` comes from the original's size and pixels (`TexturePack.Key`).

Within a pack, WebP takes priority over PNG for the same key. Keep original names and hashes when converting. Use lossless WebP with exact transparent RGB values (`cwebp -lossless -exact`) to preserve all channels. The exported reference images remain PNG.

`tools/export_texture_pack.gd -- [pack]` writes every original picture under its pack name to `extracted/texture-pack-originals/`, with `index.html` to search by name, park or object. Given a pack name, it also moves that pack's by-path WebP and PNG files into `textures/` and keeps the old files in `_old/`.

## Park scape

Loading a park plays its terrain idle clips and spawns [scape.omp](../formats/scape-ambient.md): river, waterfall and sea sounds and the waterfall splashes. `tools/test_scape.gd -- <park>` checks that clips run, every sound with a sample starts and every particle emitter draws.

## Visitors

`ParkVisitors` runs the ported visitor simulation on the park turn and draws it as billboards. The park starts closed: open the entrance gate from its menu to let visitors in, and set the ticket price from "Edit entrance". Visitors also queue for and ride attractions that have a queue, an exit on a path and a `BOUNCE` script. `tools/test_visitors.gd -- <park>` checks the loop and `tools/test_ride_visitors.gd -- science` a whole ride on a virtual display. See [arrival and walking](../decompile/subsystem-visitor-arrival.md).

The **Visitors** tab of the debug menu skips the wait: it puts people at the bus stop, puts paid
visitors in the middle of the view (refused off the park), or calls the bus, helicopter or
monorail with a chosen load (`ParkVisitors.Debug.cs`, `tools/test_debug_visitors.gd`).

## Object voices

`ParkSoundEmitter` follows its object root. Some park features bake their placement into the MD2 vertices and keep the root at the origin (Science `install1`, `instal2`, `water`): on its first cue the emitter then moves to the centre of the object's meshes and widens its range by their half diagonal. Until native anchors are identified this is an approximation.

## Frame budget

The target is 60 frames per second. `tools/test_fps.gd -- <park|intro> <seconds>` prints the frame rate and every frame over 50 ms; `tools/test_catalog_preview.gd -- <park>` selects entries in the build menu and reports the longest frame. Both need rendering: run them on a virtual display (`gamescope --backend headless ... -- godot --display-driver x11 ...`), and `godot --headless` costs are not representative.

- Animated meshes (`LevelLoader.MeshUpload.cs`): a pose rewrites only the surfaces that moved, in place. The mesh is rebuilt when its triangles change or the pose leaves its built bounds. The headless renderer drops region updates, so headless runs always rebuild.
- Build menu preview: WAD reads stay on the main thread, textures and MD2 parsing run on workers, meshes spawn a few per frame (`PrepareCatalogPreviewAsync`); the preview stays black meanwhile. Cloning the finished template and reading back a new sign can still take 30-80 ms on the heaviest rides.
- Signs (`SignTextRenderer`): the longest side is capped at 2048 pixels, finishing runs on a worker and the result is shared by every instance with the same content.
- Music: the next track is converted by `ffmpeg` on a worker, in a per-process temporary directory.

## Park sky

`Rendering/ParkSky.cs` feeds `shaders/sky.gdshader` with the level's `sky/` pictures:
`sky_rgb.tga` (dome seen from below), `sky_cyl.tga` (band on the horizon, fading upward
through its alpha) and `sky.tga` (clouds, density in alpha). The way they are layered,
the cloud drift, the dimming at night and in storms are OpenTPI choices; the native park
sky draw has not been decompiled.

Moons and planets follow `SkyObjects[n]` in the level's `Standard.sam`: `X Y Z` position,
`Size`, `FrontFlag` (1 over the clouds, 0 behind them) and `Filename`. Reading `Y` as up,
`Z` reversed in Godot and half of `Size` as the width at that distance is an interpretation;
the native draw is not decompiled. Water's moon has no alpha: its black surround is cut out
from the edges, and clouds are thinned over a moon behind them so that it shows.

## First person view and free camera

- The camcorder walks the real geometry: on entry `CamcorderCamera` bakes every visible
  mesh into one static body on its own physics layer, and horizontal rays at knee and
  chest height stop and slide the walker. Ground, floors and water are walked over.
  A click on an attraction starts on the nearest free tile.
- Walls, lakes and rivers stop the walker (`LevelLoader.Walk.cs`): base.map `0x01`
  (walls, and the water park's river), `0x10` (lake) and the shipped `0x03` cells
  (science and jungle's rivers). An opened bridge obstacle is crossed on the `,` cells
  of its `Obstacle.AfterShape`.
- Escape leaves the camcorder without opening the pause menu.
- Leaving the camcorder or the free camera (C) returns to the selection tool.
- `tools/test_camcorder.gd` checks walls, the bridge (closed, then opened), Escape and the
  tool reset.

## Title screen

`scenes/main.tscn` starts on the level `menu` (`Runtime/Menu/MainMenu.cs`). It is
OpenTPI's own screen, not a port of a native menu. It loads the lobby islands and
draws them through one `SubViewport` per tile; the main 3D view is off meanwhile.

- Campaign: Theme Park World (the [lobby](../decompile/lobby-rendering.md)) or
  Theme Park Inc (starts `wIntro` directly; its intro also plays after a level change, `Main.StartLevelIntro`). Neither saves progress yet.
- wIntro ends on the tabletop: the camera holds its last pose and nothing opens by itself. Skip turns into the continue arrow (`b_play`, control `0x1b199`, `009ba228`, hidden at creation by `0052d5a0`); clicking it opens the personnel files and the UI, as Skip and Escape do (`0052d418`). The camera stays there until the level changes, and the miniature (meshes under node 155) turns on the table, also behind the UI, one turn in 20 s (rate not traced: cameram.MD2 has no rotation track for it). Which native event sends the `0x401` show message was not traced: the arrow appears after the last line.
- Free play: any of the seven parks, no keys.
- Multiplayer: disabled. Its tile shows the online lobby's globe
  (`lobby.wad/globe/globe.MD2`, without the plane and pins), turning slowly.
- Round buttons top right: Mods, Settings, Quit, and Back on sub pages.

The pause menu and the lobby's back button return to it. `tools/launch_park.gd`
(`--level <park|lobby|menu>`) still skips it. `tools/test_menu.gd` covers it.

## Options

`Runtime/UI/OptionsMenuDialog.cs` is shared by the title screen and the pause menu.
Its rows edit a draft applied by Apply; a new display mode, monitor or window size
reverts after 15 s unless kept. Values live in `user://opentp_options.cfg`
(`App/GameOptions.cs`).

Graphics: windowed, borderless or exclusive fullscreen; monitor; window size (16:9
only, windowed only: Godot does not change the monitor's video mode); VSync; frame
cap and readout; 3D render scale (50-200 %) with bilinear, FSR 1 or FSR 2.2; MSAA;
FXAA or SMAA; texture filtering (pixels, bilinear, anisotropic 2-16x). Filtering
rewrites the sampler hint of the surface shaders (`SurfaceMaterials.SetSampling`).
An older file's `fullscreen` and `vsync` are still read; `quality_percent`, which
never had an effect, is dropped.

## Mods

Each folder of `mods/` may carry a `mod.json`, all fields optional:

```json
{ "name": "...", "description": "...", "version": "1.0", "icon": "icon.png" }
```

The icon defaults to the folder's `icon.png`, else a question mark is drawn. The
Mods page switches folders on or off from the next start. There is no online
workshop.

## Current State

- Folder layout is subsystem-first under `scripts/App` and `scripts/Runtime`.
- `LevelLoader` remains the orchestration hub for one-shot level assembly.
- Install-time WAD/category logic and interactor binding are now explicit top-level helpers instead of private loader-only recursion.
- Post-load runtime behavior now routes through explicit clock, animation, and terrain module contracts.
- Exact gameplay cores are intentionally disconnected from Godot while their callers remain incomplete; the runtime does not substitute generic ledger, staff, payroll, or advisor rules.
- This is the implementation path canonical docs should optimize around.

## Save and load window

The pause menu's Save and Load open `IncSaveDialog`, laid out after the original's
"Sauvegarder partie" window: a name and date list, a name field, the bomb, OK and
cancel. Two tabs split free play (`user://saves/_free/<park>/`) from campaign
(`user://saves/<player>/<park>/`). Saving writes into the running park's own tab
(the other one is read-and-delete only); replacing or deleting asks first. A park
is campaign when it was reached through the lobby or the personnel file
(`LevelLoader.Campaign`). Loading works from any park. In `wIntro`, Load still
opens the personnel file. Original `.TPWS` parks are loaded from the personnel
file, not listed here. The tabs are OpenTPI's own, not the original's.
Test: `tools/test_save_window.gd`.
