# TPI SAM File Reference

SAM files are plain-text key-value config files used by Theme Park Inc to define every placeable game object (rides, shops, facilities, features, obstacles, sideshows, upgrades) as well as level-wide settings and mission objectives.

**Parser:** `source/OpenTPW.Files/Formats/String/SAMParser.cs` → `SettingsFile` → `List<SettingsPair>`  
**Syntax:** `Key.SubKey   Value   # optional inline comment`  
**Arrays:** `Array[N].Property   Value`  
**Multiline blocks:** delimited by `---` on their own line (Shape, AfterShape, Hoarding)

---

## File Locations

| Path pattern | Contents |
|---|---|
| `levels/{theme}/obstacles/{Name}/{name}.sam` | Obstacle definition |
| `levels/{theme}/features/{name}/{name}.sam` | Feature/decoration definition |
| `levels/{theme}/rides/{name}/{name}.sam` | Ride definition |
| `levels/{theme}/shops/{name}/{name}.sam` | Shop definition |
| `levels/{theme}/facilities/{name}/{name}.sam` | Facility definition |
| `levels/{theme}/sideshow/{name}/{name}.sam` | Sideshow definition |
| `levels/{theme}/upgrades/{name}/{name}.sam` | Upgrade/addon definition |
| `levels/{theme}/Standard.sam` | Level geometry, fixed items, weather, challenges |
| `levels/{theme}/Online_Standard.sam` | Online-mode balance overrides |
| `levels/{theme}/global.sam` | Lobby-visible park info (tickets, gate ID) |
| `levels/{theme}/Hoardings.sam` | Hoarding click-target coordinates |
| `levels/{theme}/EndHoardings.sam` | End-of-game hoarding coordinates |
| `levels/{theme}/cem_Hoardings.sam` | Cemetery hoarding coordinates |
| `levels/Standard.sam` | Top-level global balance (all themes) |
| `missions/miss{NN}.sam` | Mission objectives and boundary definitions |

---

## Common Object Properties (`Info.*`)

All placeable objects share these keys:

| Key | Type | Description |
|---|---|---|
| `Info.Id` | int | **Unique object ID** used by RSE VM scripts to reference this object |
| `Info.Name` | string | Display name shown in UI |
| `Info.IsChoosable` | bool | Whether visitors can use / be attracted to this object |
| `Info.GenderSpecific` | int | 0=any, 1=boys only, 2=girls only |
| `Info.Shape` | grid | Multi-line footprint between `---` delimiters. Chars: `*`/`H`=solid, `X`=blocked path, `.`=empty, `-`=path, `%`=partial, `+`=addon cell, `2`=entrance, `N`=north ref, `S`=south ref |
| `Info.Hoarding` | grid | 2D map border display template (ASCII art border) |
| `Info.HasQueue` | bool | Whether this object has a visitor queue |
| `Info.WhichUIType` | int | 0=shop UI, 1=shop, 4=hidden from UI, 5=facility |
| `Info.IsCameraPath` | bool | 1: camera wad 0: not camera |
| `Info.DontApplyOffset` | bool | If 1: animation is world-relative not object-relative (fixed items like gates, bus) |
| `Info.IsObstacle` | bool | 1 = static level obstacle (lake, bridge, cliff…) |
| `Info.IsOutsideFeature` | bool | 1 = placed outside park boundary |
| `Info.IsSpecial` | bool | Marks ride as requiring special placement (e.g. go-karts with offset override) |
| `Info.IsPhotoBooth` | bool | Object is a photo booth upgrade |
| `Info.IsUsable` | bool | Can be entered/used by visitors |
| `Info.IsFoodAndDrinkShop` | bool | Shop sells food/drink (affects hunger/thirst systems) |
| `Info.OverwritePriority` | int | 0=not overwritable, >0=can be overwritten by higher-priority item |
| `Info.GotoExitMode` | bool | Object immediately enters exit mode when placed (shops) |
| `Info.CreateParticleEffect` | int | Particle effect ID played on placement |
| `Info.DestroyParticleEffect` | int | Particle effect ID played on removal |
| `Info.EngineMapOffsetOverrideX/Y` | int | Tile grid placement offset override |
| `Info.EngineFootprintWidthOverride` | int | Footprint width override in tiles |
| `Info.EngineFootprintHeightOverride` | int | Footprint height override in tiles |
| `Info.MapOffsetX/Y` | int | Additional map placement offset |
| `Info.ExpectedPrice` | int | Baseline ticket price in game currency |
| `Info.AttractionValue` | int | Base attraction score added to park rating |
| `Info.WorkingLife` | int | Wear threshold before breakdown (arbitrary units) |
| `Info.RunsContinuously` | bool | Ride keeps running between user sessions (bouncy castle, water ride) |
| `Info.RideTypeStringIndex` | int | Index into ride-type string table (localisation) |
| `Info.DurationUnit` | int | Duration unit: 0=default, 1=ticks, 2=seconds, 3=minutes |
| `Info.PreviewAnimNum` | int | Animation number in preview mode (0=no animation) |

---

## Upgrade Levels (`Upgrades[N].*`)

Objects have 1–3 upgrade levels (index 0=base, 1=first upgrade, 2=second upgrade):

| Key | Type | Description |
|---|---|---|
| `Upgrades[N].CostOfUpgrade` | int | Cost to build/upgrade to this level |
| `Upgrades[N].CostOfResearch` | int | Cost to research this upgrade level |
| `Upgrades[N].InitCapacity` | int | Starting visitor capacity at this upgrade level |
| `Upgrades[N].RedLineCapacity` | int | Maximum capacity before efficiency drops |
| `Upgrades[N].QueueWaitTimeConstant` | int | Seconds per visitor in queue simulation |
| `Upgrades[N].WearRate` | int | How fast this object wears out per tick |
| `Upgrades[N].RunningCost` | int | Per-tick running cost in game currency |
| `Upgrades[N].InitDuration` | int | Starting ride duration (in DurationUnit units) |
| `Upgrades[N].RedLineDuration` | int | Maximum ride duration |

---

## Research (`Research.*`)

| Key | Type | Description |
|---|---|---|
| `Research.Group` | int | Research tree group (0=general, 1=security, 2=water, 3=nature, 5=entertainment, 6=rides) |
| `Research.Type` | int | Specific research type ID within the group |
| `Research.Category` | int | Broad category (0=feature, 7=food, 8=novelty, 9=sideshow, 10=racing) |

---

## Usage Info (`UsageInfo.*`)

Governs how visitors interact with the object:

| Key | Type | Description |
|---|---|---|
| `UsageInfo.InitPricePerUse` | int | Default price per visit |
| `UsageInfo.InitCostOfGoods` | int | Cost of goods (shops) — profit = price − costOfGoods |
| `UsageInfo.MinCapacity` | int | Minimum visitors needed to run |
| `UsageInfo.MaxCapacity` | int | Hard cap on simultaneous visitors |
| `UsageInfo.MinDuration` | int | Minimum ride/session duration |
| `UsageInfo.MaxDuration` | int | Maximum ride/session duration |
| `UsageInfo.ExcitementLevel` | int | 0–100, affects happiness gain and visitor decisions |
| `UsageInfo.EntryCellStandPosX/Y` | float | Tile-relative position where visitor stands on entry (0.0–1.0) |
| `UsageInfo.ExitCellAppearPosX/Y` | float | Tile-relative position where visitor appears on exit |
| `UsageInfo.RideHandlesSprite` | bool | 1 = RSE script controls the visitor sprite (not engine) |
| `UsageInfo.RequiresTeleport` | bool | Visitor teleports to entry position (fast rides) |
| `UsageInfo.ISIndoors` | bool | Object is indoors — more attractive during rain/snow |
| `UsageInfo.ConstrainCamera` | bool | Camera locked when viewing this object |
| `UsageInfo.NumSimultAnims` | int | Number of simultaneous animation sequences allowed |
| `UsageInfo.GoldenTicketCost` | int | Golden tickets required to use |
| `UsageInfo.RequiresWatering` | bool | Staff must water this object (plants) |
| `UsageInfo.SingleInstance` | bool | Only one allowed in park (e.g. research room) |
| `UsageInfo.ThinkingSpace` | bool | Provides staff research bonus |
| `UsageInfo.ChillsYouOut` | bool | Staff rest here to recover morale (staff room) |
| `UsageInfo.ProvidesRelief` | bool | Toilet — reduces visitor toilet need |
| `UsageInfo.HoldsLitter` | bool | Litter bin — reduces ground litter |
| `UsageInfo.ProvidesSecurity` | bool | Camera/guard — reduces vandalism |
| `UsageInfo.IsInfoDesk` | bool | Provides map/info to visitors |
| `UsageInfo.ShopType` | int | 0=info, 1=gift, 2=food, 4=drinks, 6=balloon, 7=photo |

### Shop effects on visitor stats:

| Key | Type | Description |
|---|---|---|
| `UsageInfo.ThirstEffect` | int | Thirst reduction per visit (0–100) |
| `UsageInfo.HungerEffect` | int | Hunger reduction per visit |
| `UsageInfo.VomitEffect` | int | Nausea increase per visit (junk food) |
| `UsageInfo.HappinessEffect` | int | Happiness increase per visit |
| `UsageInfo.LitterEffect` | int | Litter generated per visit |
| `UsageInfo.ToiletEffect` | int | Toilet urgency increase per visit |
| `UsageInfo.AppearanceEffect` | int | Visual change to visitor (e.g. balloon = 1 gives kid a balloon) |
| `UsageInfo.SpecialIngredient` | int | 0=none, 2=salt (chips), 3=ice (drinks) |

### Sideshow-specific:

| Key | Type | Description |
|---|---|---|
| `UsageInfo.InitChanceOfLoosing` | int | % chance visitor loses the game (90=rigged) |
| `UsageInfo.RipOffOK` | int | Threshold happiness penalty before complaints |

---

## Visitor Generation Modifiers (`GenerationModifier.*`)

Weights how attractive this object is to each visitor demographic:

| Key | Type | Description |
|---|---|---|
| `GenerationModifier.KidScorePercentage` | int | Attraction weight for kids (100=normal, 200=double, 0=ignored) |
| `GenerationModifier.ParentScorePercentage` | int | Attraction weight for parents |
| `GenerationModifier.GrandparentScorePercentage` | int | Attraction weight for grandparents |

---

## Weather Modifiers (`WeatherModifier.*`)

Scales object's attraction score during different weather:

| Key | Type | Description |
|---|---|---|
| `WeatherModifier.RainPercentage` | int | 100=normal, 150=more attractive, 50=less |
| `WeatherModifier.SnowPercentage` | int | Attraction during snow |
| `WeatherModifier.StormPercentage` | int | Attraction during storm |
| `WeatherModifier.HeatWavePercentage` | int | Attraction during heat wave |
| `WeatherModifier.ClosedDuringRain` | bool | Object closes when raining |
| `WeatherModifier.ClosedDuringSnow` | bool | Object closes when snowing |

---

## Attraction Bonuses (`Attraction[N].*`)

Per-upgrade-level excitement bonus added to park attraction score:

| Key | Type | Description |
|---|---|---|
| `Attraction[N].NewBonus` | int | Attraction bonus at upgrade level N |

---

## Track/Bumper Info (`Bumper.*`)

For rides with vehicle tracks (go-karts, water rides):

| Key | Type | Description |
|---|---|---|
| `Bumper.WhichTrackType` | int | 0=no track, 1=car track, 2=water track |
| `Bumper.BumperType` | int | Vehicle type ID (negative = engine-defined constant) |
| `Bumper.{Dir}XAdjust/YAdjust` | int | Per-direction tile offset to align track sections (Dir=North/East/South/West) |

---

## Supplemental Meshes (`SupplementalMeshes[N].*`)

Additional MD2 files loaded alongside the main mesh:

| Key | Type | Description |
|---|---|---|
| `SupplementalMeshes[N].FileName` | string | Filename of additional mesh (e.g. `"gk_red.md2"`) |

---

## Required Staff (`RStaff[N].*`)

Staff automatically assigned to this object:

| Key | Type | Description |
|---|---|---|
| `RStaff[N].SType` | int | Staff type: 1=gardener, 3=mechanic, 5=guard |
| `RStaff[N].SA` | int | Required staff ability level |

---

## Obstacle Properties (`Obstacle.*`, `Info.IsObstacle=1`)

Static level obstacles (lake, bridge, cliff…):

| Key | Type | Description |
|---|---|---|
| `Obstacle.AfterShape` | grid | Footprint after obstacle removed. `@`=walkable, `,`=open ground, `.`=empty, `X`=impassable remains |
| `Obstacle.ShapeOffsetX/Y` | int | World tile offset of AfterShape |
| `Obstacle.EntranceX/Y` | int | Tile position of new path entrance after removal |
| `Obstacle.DeleteAfterUse` | bool | Obstacle is removed after being cleared (cliff, rock) |

---

## Upgrade/Addon Properties (`AddOn.*`)

Objects that attach to existing rides as upgrades:

| Key | Type | Description |
|---|---|---|
| `AddOn.UpgradesId` | int | Object ID of the ride this addon upgrades (0=any) |
| `AddOn.UpgradesAnyRide` | bool | Can attach to any compatible ride |
| `AddOn.UpgradeType` | int | 1=track section addon, 2=standalone addon |
| `AddOn.UpgradeDistance` | int | Max tile distance from main ride |

---

## Level Standard.sam Properties

### Map Info

| Key | Type | Description |
|---|---|---|
| `MapInfo.HeightfieldXStart/YStart` | int | Heightfield grid origin tile |
| `MapInfo.HeightfieldWidth/Height` | int | Heightfield size in tiles (e.g. 96×85 for science) |
| `MapInfo.FixedItemOriginX/Y` | int | Origin tile for fixed-item coordinate system |

### Fixed Items (ticket booths, bus stops, gates)

| Key | Type | Description |
|---|---|---|
| `FixedItemInfo.NumTicketBooths` | int | Number of ticket booths |
| `TicketBooth[N].PosX/Y` | int | Tile position |
| `TicketBooth[N].Angle` | int | Rotation (0–1024) |
| `FixedItemInfo.BusStop{A/B/C}PosX/Y` | int | Bus stop tile positions |
| `FixedItemInfo.Crossing{BSSide/ParkSide}{A/B}PosX/Y` | int | Road crossing tile positions |
| `FixedItemInfo.Entrance{A/B}PosX/Y` | int | Park entrance tile positions |
| `FixedItemInfo.StrikeAreaStart{X/Y}` | int | Strike zone origin tile |
| `FixedItemInfo.StrikeAreaSize{X/Y}` | int | Strike zone dimensions in tiles |

### Staff Pool

| Key | Type | Description |
|---|---|---|
| `StaffPoolInfo.AvgGradeOf{Handymen/Mechanics/Entertainers/Guards/Researchers}` | int | Average starting grade 0–4 |

### Seasons & Weather

| Key | Type | Description |
|---|---|---|
| `Seasons[N].PercentageChanceFor{Heatwave/Rain/Storm/Snow}` | int | % chance per tick this weather occurs in season N |
| `Weather.SpeedOfChange` | int | Rate of weather effect transitions |
| `WeatherEffects.QualityFor{Normal/HeatWave/Snow/Rain/Lightning}{Low/High}` | int | Visual quality thresholds |

### Theme Engine (renderer hints)

| Key | Type | Description |
|---|---|---|
| `ThemeEngine.FogColour` | int | Packed ARGB fog colour |
| `ThemeEngine.AmbientLightLevel` | int | Packed ambient light colour |
| `ThemeEngine.DirectionalLightLevel` | int | Packed directional light colour |
| `ThemeEngine.ProceduralTexturingXOffset/YOffset` | int | Procedural texture tiling offsets |
| `LightNormal.X/Y/Z` | float | Sun direction vector |
| `WaterStartPos.X/Y/Z` | float | Initial water plane world position |

### Challenges & Loans

| Key | Type | Description |
|---|---|---|
| `ChallengesInThisLevel[N].ChallengeType` | int | Challenge type ID available in this level |
| `LoanInfo[N].Lendername` | int | Bank/lender reference ID for loan option N |

---

## global.sam Properties

| Key | Type | Description |
|---|---|---|
| `Tickets.CanEarnTicketsInTheme` | bool | Players earn golden tickets in this theme |
| `Tickets.CanSpendTicketsInTheme` | bool | Golden tickets can be spent here |
| `ParkInfo.AvailableFromStart` | bool | 0 = locked until unlocked via mission |
| `ParkName.GateObjectId` | int | Object ID of the park gate feature |

---

## Mission SAM Properties (`missions/miss{NN}.sam`)

| Key | Type | Description |
|---|---|---|
| `Info.Number` | int | Mission index (0–17) |
| `Info.NoResearch` | bool | Research disabled in this mission |
| `TechLevel.NewMaxGroup` | int | Research group tier unlocked on mission start |
| `TechLevel.Theme` | int | Theme to unlock: 0=arabian, 1=science, 2=water |
| `Completion.ObstacleOpened` | int | Obstacle ID that gets opened on completion |
| `Completion.LoadNewHoardings` | bool | New park boundary loaded on completion |
| `Completion.EndingTheme` | int | Theme where ending cutscene plays |
| `Completion.EndOfGame` | bool | This is the final mission |
| `ExitStatistic[N].Type` | int | Win condition type: 0=none, 2=balance, 6=awards, 7=shares, 8=visitors_in_park |
| `ExitStatistic[N].InTheme` | int | Theme to measure: 0=arabian, 1=science, 2=water, 4=global |
| `ExitStatistic[N].TargetValue` | int | Required value to satisfy this condition |
| `ExitStatistic[N].TargetTime` | int | Time limit in ticks (0=unlimited) |
| `Obstacle.Type` | int | Obstacle ID blocking progress |
| `Obstacle.InTheme` | int | Theme containing the obstacle |
| `Obstacle.ResearchEffort` | int | Research effort units to clear |
| `Obstacle.GoldenTickets` | int | Golden tickets needed |
| `ObstacleStaff[N].Ability` | int | Staff ability required (index into skill table) |
| `ObstacleStaff[N].StaffType` | int | Staff type required |
| `ObstacleStaff[N].Number` | int | Number of staff of this type needed |
| `BoundaryClicks[N].X/Y` | int | Polygon vertex for new park boundary (512,512 = end sentinel) |

---

## Parser Gotchas

### Shape block line-count parity bug (fixed)

`SAMParser.ParsePair` originally called `ConsumeWhitespace()` (which includes `\n`) between key and value. This caused multi-line shape blocks to be parsed as a stream of garbage key-value pairs.

The critical side-effect: the **opening `---`** was consumed as the *value* of `Info.Shape`, leaving the shape content lines to be paired up. If the shape block contained an **even number of content lines**, the **closing `---`** became a *key*, and the parser consumed the *next real key* (e.g. `Info.IsObstacle`) as its value — with `1` silently discarded as trailing noise on that "line". The property was then effectively invisible.

**Affected examples:**
- `falltree.sam` — 12 shape lines (even) → `Info.IsObstacle 1` was lost
- `gatesobstacle.sam` — 4 shape lines (even) → `Info.IsObstacle 1` was lost

**Fix** (`source/OpenTWI.Files/Formats/String/SAMParser.cs`): changed `ConsumeWhitespace()` to `ConsumeWhile(c => c == ' ' || c == '\t')` so the parser never crosses a line boundary when seeking a value. Each key-value pair now stays on its own line as intended. Shape block lines and `---` delimiters produce pairs with an empty value and are filtered out harmlessly.

**Rule of thumb:** any key that appears in a SAM *after* a `---` block with an even number of content lines was silently dropped by the old parser. If a flag seems to have no effect, count the shape lines.

---

## Shape Grid Character Reference

Used in `Info.Shape`, `Obstacle.AfterShape`:

| Char | Meaning |
|---|---|
| `*` | Solid occupied tile |
| `H` | Solid occupied tile (variant) |
| `X` | Impassable tile (blocked path) |
| `.` | Empty / open tile |
| `-` | Pathable tile |
| `%` | Partial tile (edge/corner) |
| `+` | Addon attachment tile (upgrade objects) |
| `2` | Entrance/exit cell reference point |
| `N` | North orientation reference |
| `S` | South orientation reference |
| `@` | Cleared walkable area (AfterShape only) |
| `,` | Cleared open ground (AfterShape only) |
