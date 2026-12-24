---
title: Game Screen UI Families
summary: Executable-backed UI constructors, screen families, layout grammar, and per-screen reconstruction notes for Game.exe.
kind: reference
status: active
audience: both
last_verified: 2026-04-26
source_paths:
  - OGData/Game.exe
related:
  - subsystem-gamescreen.md
  - subsystem-gamescreen-runtime.md
  - subsystem-gamescreen-cinematics.md
  - index.md
---

# Game Screen UI Families

## Overview

The screen system is a state machine with 14+ registered screen objects. Each screen has an
update function pointer stored in a global dispatch table. `GameLoop_Tick` calls the active
function pointer every frame.

Two global registers control the active screen:

| Global | Role |
|--------|------|
| `DAT_00b8b91c` | Current screen ID (integer label, not a table index) |
| `DAT_00b8ac34` | Active screen update function pointer |

## How Screens Are Described

Current executable-backed conclusion:

- **Screens themselves are described in code**, not by a discovered standalone layout file format.
- The executable registers screen objects through explicit constructors in `GameScreens_Register`
  and switches them through the dispatch table at `DAT_00b8bc30`.
- Dialog/gameplay variants have distinct vtables (`Screen4_Ctor`, `Screen9_Ctor`) and dynamic
  dialog screens are allocated at runtime by `GameScreens_RegisterDynamic`.

What remains uncertain:

- `OGData/Game.exe` does contain the strings `dialog.tcf`, `[[[[ Starting layout replay ]]]]`,
  `[[[[ Finished layout replay ]]]]`, and `Couldn't open minimenu because mouse context did not
  agree with UI selection`.
- Those strings suggest some dialog/startup/minimenu path may use a compact replay/config helper,
  but they do **not** currently outweigh the stronger constructor/dispatch evidence above.
- No extracted `dialog.tcf` file is present in this repo snapshot.

Negative evidence from the available `.tcf` file:

- The only extracted `.tcf` file currently present is `OGData/save/Config.tcf`.
- It is a **32-byte binary blob** with no printable strings, consisting of eight 32-bit values.
- This strongly suggests at least one `.tcf` family member is a compact settings/config block,
  not a declarative screen layout description.

Strict interpretation:

- Treat code constructors + dispatch-table registration as the source of truth for screen
  description.
- Treat `dialog.tcf` / `layout replay` as an unresolved auxiliary path until a matching loader or
  file body is traced.

## Executable-only UI Screen Constructor Trail

This section stays strictly on the `Game.exe` side: entry thunks, constructor functions, widget
builders, and attached MD2/TGA-backed assets.

### Confirmed entry thunks into higher-level UI constructors

The executable contains direct jump thunks that route into several higher-level screen/dialog
 constructors:

| Entry thunk | Target constructor | Notes |
|-------------|--------------------|-------|
| `0x0040c55e` | `0x00519d70` | List/detail style screen with five sub-pages |
| `0x00404ff2` | `0x0051b090` | Closely related list/detail style screen with five sub-pages |
| `0x0040191f` | `0x0051ff90` | Status/options-style screen with `happygrad.tga` / `ridestatbar.tga` assets |
| `0x0040cbad` | `0x00554cb0` | Minimenus / contextual pop-up builder path |

These are stronger than the earlier generic “screens are code-built” conclusion because they tie
real exported/dispatch-reachable entry points to concrete UI constructor bodies.

### Confirmed constructor pattern

The recovered screen constructors follow a repeatable pattern:

1. create or reuse a root dialog/widget object
2. call `0x8554e0` with two function pointers:
   - a child-widget/page builder
   - a deeper content builder
3. toggle page availability with repeated `0x8551be` calls
4. resolve/attach a primitive through `0x851fbf` then `0x8549ce`
5. populate child slots with repeated `0x84b8e6` lookups and text/image attachment calls

This is the clearest executable-backed answer so far to “where are screen definitions?”:
the screen definition lives in these constructor bodies and their helper callbacks, not in a
recovered external layout file.

### Constructor family: `0x00519d70` -> `0x0051a420` / `0x0051a6b0`

Confirmed:

- `0x00519d70` seeds a screen object, stores it at `[esi+0xc]`, then calls:
  - `0x8554e0(..., 0x0051a420, 0x0051a6b0)`
- It enables five page indices with `0x8551be` for IDs `1..5`.
- It resolves a primitive from `0x009b1ad4` via `0x851fbf`; the data at that address begins with
  the ASCII stem `hilight`.
- Its page/body code uses text IDs `0x15b`, `0x15c`, `0x15d`, `0x15e`, plus `0x00ac`.
- The child-page callback family at `0x0051a120` / `0x0051a550` reads through `0x00aa18b0`,
  the same peep/person table already seen elsewhere in executable analysis.
- Decoding `OGData/Data/Language/English/UITEXT.str` with the repo's `BFST` reader resolves those
  UI text IDs to:
  - `0x15b` → `Name`
  - `0x15c` → `Users Last Month`
  - `0x15d` → `Excitement`
  - `0x15e` → `State Of Repair`
  - `0x00ac` → `Profit Last Month`

Inference:

- The column set now makes this look much more like a **ride-oriented browser/list screen** than a
  peep-only detail screen.
- The peep-table coupling still suggests guest/person data is involved somewhere in the callback
  path, but the visible list headings themselves are ride-facing.

### Constructor family: `0x0051b090` -> `0x0051b3e0` / `0x0051b510`

Confirmed:

- `0x0051b090` has the same overall scaffold as `0x00519d70`, but stores a different mode value
  (`[esi+0x10] = 2`) before building the screen.
- It calls `0x8554e0(..., 0x0051b3e0, 0x0051b510)`.
- It enables the same five page indices, but the later body builder uses a different text-ID set:
  `0x164`, `0x165`, `0x166`, `0x169`, plus `0x0089` and `0x00ac`.
- The top-level five-button scaffold is not identical to `0x519d70`; page 4 / 5 are configured
  with different argument patterns.
- Decoding `UITEXT.str` resolves those IDs to:
  - `0x164` → `Name`
  - `0x165` → `Customers Last Month`
  - `0x166` → `Excitement`
  - `0x169` → `Customer Satisfaction`
  - `0x0089` → `Winners last month`
  - `0x00ac` → `Profit Last Month`

Inference:

- This is a sibling list/detail screen built from the same framework as `0x519d70`, but for a
  different **business/entity** family.
- The headings make it a strong candidate for a **shops / stalls / customer-service-facing**
  browser rather than staff or peeps.

### Constructor family: `0x0051ff90`

Confirmed:

- `0x0051ff90` is entered through thunk `0x0040191f`.
- It creates a root object via `0x84dea0(..., 0x009b33f4, 0x00403896)` and then a major child at
  slot `0x753c`.
- It calls `0x8554e0(..., 0x00520b90, 0x00520d00)` and then enables multiple page/option indices.
- Its content builder reads from:
  - `0x009b33e4`, whose backing bytes begin with `happygrad.tga`
  - `0x009b2ff4`, whose backing bytes begin with `ridestatbar.tga`
- It builds several labeled child slots (`0xea`, `0xeb`, `0x2b9`, `0x2ba`, `0xc2`, `0xed`) and
  then checks feature/state bitmasks `2`, `4`, `8`, `0x10`, `0x20`, `0x10000` to choose an active
  option.
- Decoding `UITEXT.str` resolves the visible labels in this family to:
  - `0x00ea` → `Name`
  - `0x00eb` → `Monthly Wage`
  - `0x00ed` → `Happiness`
  - `0x02b9` → `Ability`
  - `0x02ba` → `Experience`
- Its outer page builder at `0x00520b90` is not a pure fixed-layout clone of the peep/staff
  families:
  - it reads `0x009b380c`
  - asks an object returned by `0x401997` for a dimension/value
  - scales that value against `WORD PTR [0x00c5ce06]`
  - stores the resulting count in `0x00a59ca0`
  - then creates the top-level child widgets using that computed count
- The deeper body builder at `0x00520d00` allocates several nested panels in sequence, repeatedly
  attaches `ridestatbar.tga` and `happygrad.tga`, and wires a group of mutually exclusive state
  choices before caching the selected mode in `0x00a59c9c`.

Inference:

- This is still a status/statistics-style screen rather than a simple list/detail entity browser.
- But the resolved captions now make it look much more like a **staff/employee detail or
  evaluation screen** than a ride-status page.
- `ridestatbar.tga` and `happygrad.tga` appear to be generic stat-bar art reused for staff metrics
  such as happiness, ability, and experience, not necessarily ride-only visuals.

### Relationship between the recovered families

Confirmed:

- `0x00519d70` and `0x0051b090` are sibling constructors that share the same general dialog/list
  scaffold:
  - same `0x8554e0`-driven two-stage build pattern
  - same five-page enable loop
  - same highlight primitive attachment path
  - same child-widget creation style
- `0x0051ff90` differs materially:
  - different entry thunk family
  - different asset payload (`happygrad.tga`, `ridestatbar.tga`)
  - dynamic page/count computation in `0x00520b90`
  - state-bit probing and selected-mode caching in `0x00520d00`
- `0x00519d70` and `0x0051b090` are also selected side-by-side by a higher-level five-way branch
  at `0x00519a87`:
  - jump table at `0x00519b28`
  - branch targets use IDs `0x9480..0x9484`
  - one branch calls `0x404ff2 -> 0x0051b090`
  - another branch calls `0x40c55e -> 0x00519d70`
- A second selector at `0x0051d786` repeats that sibling relationship:
  - jump table at `0x0051d988`
  - one branch calls `0x40c55e -> 0x00519d70`
  - another branch calls `0x404ff2 -> 0x0051b090`
  - nearby handlers cache per-branch state into `[esi+0x14]`, `[esi+0x18]`, `[esi+0x1c]`,
    `[esi+0x20]`, and `[esi+0x24]`
- `0x0051ff90` is reachable from a different, wider dispatcher at `0x0054f4f0`:
  - jump tables at `0x0054f898` and `0x0054f8b0`
  - branch `0x0054f52b` calls `0x0040191f -> 0x0051ff90`

Additional executable clue:

- One neighboring branch in that wider dispatcher (`0x0054f543`) walks the peep/person table at
  `0x00aa18b0`, filters entries using bit `0x400` in `WORD PTR [entry+0x42]`, follows the linked
  chain via `WORD PTR [entry+0x14]`, and passes the chosen entry into another subsystem at
  `0x00a6c128`.
- That does not identify `0x0051ff90` by name, but it does show the broader dispatcher is
  operating in a people/entity-selection neighborhood rather than being a random unrelated menu.

Inference:

- The executable appears to contain at least two broad in-game UI construction families:
  - entity/list-detail screens, including at least one ride-facing and one
    shop/customer-satisfaction-facing branch
  - status/options/statistics screens, including at least one staff-facing metrics/detail branch
- That split is better supported now than earlier guesses about any one exact screen name.
- The two list/detail constructors are very likely sibling categories inside one common browser or
  selection flow, rather than standalone top-level screens.

### BFST caption evidence

The repo includes a working `BFST` string parser in `source/OpenTP.Files`, which allows direct
decoding of `OGData/Data/Language/English/UITEXT.str`. Using that parser on the UI text IDs
embedded in the recovered constructors materially improves identification confidence:

- `0x00519d70` exposes ride-facing headings:
  `Name`, `Users Last Month`, `Excitement`, `State Of Repair`, `Profit Last Month`
- `0x0051b090` exposes customer-facing business headings:
  `Name`, `Customers Last Month`, `Excitement`, `Customer Satisfaction`, `Winners last month`,
  `Profit Last Month`
- `0x0051ff90` exposes staff-facing metric labels:
  `Name`, `Monthly Wage`, `Happiness`, `Ability`, `Experience`

This is stronger evidence than pure asset-family matching because the headings are coming straight
from executable-referenced text IDs rather than from current OpenTP UI code or high-level
interpretation.

### BFST neighborhood evidence

Looking at the surrounding `UITEXT.str` entries around those constructor IDs gives a stronger
screen-family map than isolated labels alone:

- `0x0156..0x015a` decode to:
  - `All Rides`
  - `All Shops`
  - `All Sideshows`
  - `All Features`
  - `All Facilities`
- Those five contiguous category strings line up strikingly well with the recovered five-page
  enable loop and the two sibling list/detail constructors chosen by the same higher-level
  selector tables.
- Immediately after them, `0x015b..0x0169` break into several list-heading groups:
  - `0x015b..0x015e`:
    `Name`, `Users Last Month`, `Excitement`, `State Of Repair`
  - `0x015f..0x0163`:
    `Name`, `Customers Last Month`, `Profit Last Month`, `Total Profit To Date`,
    `Customer Satisfaction`
  - `0x0164..0x0169`:
    `Name`, `Customers Last Month`, `Excitement`, `Profit Last Month`,
    `Total Profit To Date`, `Customer Satisfaction`
- `0x016d..0x0170` decode to visitor-facing headings:
  `All Visitors`, `Visitor Number`, `Cash Remaining`, `Time In Park`
- `0x016a..0x016c` form another short heading block:
  `Name`, `Number Owned`, `Health`
- `0x0171..0x0181` continue that visitor-facing cluster with:
  `Rides Ridden`, `Current Thought`, `Happiness`, `Type`, `Child`, `Adult`,
  `Senior Citizen`, `Visitor Statistics`, `Average Visitor Happiness`,
  `Average Number Of Purchases`, `Average Cash Spent`, `Average Rides Ridden`,
  `Average Sideshows Played`, `Most Dominant Thoughts`, `Visitors Currently In Park`,
  `Total Visitors To Date`, `Ratio of unhappy / indifferent / happy visitors`
- `0x00e2..0x0105` decode to staff/training and staff-happiness captions:
  `Training Room`, `Monthly Wage`, `Skill`, `Happiness`, per-staff-type happiness entries, and
  `All Cleaners`
- `0x00f5..0x00fa` specifically decode the staff subtype aggregate filters:
  `All Cleaners`, `All Guards`, `All Entertainers`, `All Gardeners`,
  `All Scientists`, `All Engineers`
- `0x00fb..0x0105` decode to a wage-negotiation / staff-financial-control block:
  `Wage Demand`, `Your Offer`, strike/raise-response text, `Accept the demand`,
  `Let them leave`, `Financial Controls For Staff`, `Adjustment Type`
- `0x02b7..0x02c5` decode to employee-detail / assignment / training captions:
  `Select An Employee`, `Ability`, `Experience`, `Happiness`, `Current Status`,
  `Assign Staff: New Items Research`, `Assign Staff: Objectives/Upgrades Research`,
  `Select Ability To Learn`, and several “no special abilities available” strings

Inference:

- The two sibling five-page list constructors (`0x00519d70`, `0x0051b090`) now look even more like
  an **attraction/business browser family** spanning rides, shops, sideshows, features, and
  facilities.
- The staff-facing `0x0051ff90` family now sits in a much broader executable-backed staff UI text
  neighborhood that includes training and research-assignment flows.
- Visitor headings are clearly present in the same caption neighborhood, and they break into both
  **individual visitor detail** and **visitor statistics** wording, which makes a dedicated
  peep/visitor constructor family very likely even though its exact builder has not been isolated
  yet.
- The attraction/business neighborhood now appears to contain **at least four distinct heading
  schemas**, not just the two already matched to recovered constructors:
  - `0x015b..0x015e` → ride usage / repair
  - `0x015f..0x0163` → customer count / profit / total profit / satisfaction
  - `0x0164..0x0169` → customer count / excitement / profit / total profit / satisfaction
  - `0x016a..0x016c` → number owned / health
- That strongly suggests there are still additional unresolved sibling constructors in the same
  higher-level five-way attraction/business selector at `0x00519a87` / `0x0051d786`.

### BFST action-block evidence

The higher-level navigation/action labels also form a tight contiguous block in `UITEXT.str`,
which is useful because it separates **hub actions** from the lower-level heading schemas above:

- `0x033a..0x0356` decode to:
  - `Staff`
  - `Hire Staff`
  - `Train Staff`
  - `List All Staff`
  - `Locate Staff`
  - `Staff Finance Controls`
  - `Attractions`
  - `Build Attraction`
  - `Research Lab`
  - `List All Attractions`
  - `Attraction Finance Controls`
  - `Visitors`
  - `List All Visitors`
  - `Locate Visitors`
  - `Visitor Statistics`
  - `Finance`
  - `Financial Statistics`
  - `Loans`
  - `Share Portfolio`
  - `Park`
  - `Park Statistics`
  - `Park Gates`
  - `Objectives`
  - `Challenges`
  - `Park Awards`
  - `Maps`
  - `Park Map`
  - `Overview Map`
  - `Visitor Opinion`

Additional nearby evidence:

- `0x01e5` → `Visitor Opinion`
- `0x01e8` → `Visitor Info`
- `0x0178..0x018c` continues directly from visitor-detail labels into:
  `Visitor Statistics`, `Average Visitor Happiness`, `Average Number Of Purchases`,
  `Average Cash Spent`, `Average Rides Ridden`, `Average Sideshows Played`,
  `Most Dominant Thoughts`, `Visitors Currently In Park`, `Total Visitors To Date`,
  `Ratio of unhappy / indifferent / happy visitors`, then immediately into
  `Financial Statistics`, `Bank Balance`, `Park Value`, `Total Income`, `Gate Takings`,
  `Ride Takings`, `Shop Takings`, `Sideshow Takings`, `Facility Takings`,
  `Total Expenditure`, and `New Attractions Costs`.

Inference:

- `0x033a..0x0356` looks much more like a **top-level hub or radial/menu action vocabulary**
  than a random distribution of unrelated captions.
- The contiguous `0x0178..0x018c` run strengthens the idea that **visitor statistics** and at
  least part of **finance statistics** may share a common stat-page shell or adjacent page family,
  even if they are reached from different top-level gizmos.
- `Visitor Opinion` and `Visitor Info` are split across two caption neighborhoods, which suggests
  the visitor branch likely includes both:
  - a dedicated visitor-side action entry (`0x0356`)
  - a reusable detail-mode/page label near other entity-detail captions (`0x01e5`, `0x01e8`)

### Ghidra follow-up: wider dispatcher branch resolutions

Using a separately analyzed `Game.exe` image in GhidraMCP headless mode, the wider dispatcher at
`0x0054f4f0` can now be tied to several concrete UI constructor families instead of only caption
 neighborhoods.

Confirmed jump-table-backed branches:

- `0x0054f52b` calls thunk `0x0040191f -> 0x0051ff90`
  - this is the already recovered **staff detail / employee metrics** family
- `0x0054f543` walks the person table at `0x00aa18b0`, filters entries using bit `0x400` at
  `entry+0x42`, then passes the selected entry into thunk `0x0040164f -> 0x00593ec0`
  - this resolves to the **Training Room / select employee for training** family
- `0x0054f626` calls thunk `0x004078e2 -> 0x0058c6c0`
  - this appears to be a **training/ability-selection helper** nested under the same staff
    training flow
- `0x0054f63e` calls thunk `0x0040b505 -> 0x0058aa40`
  - this resolves to **Financial Controls For Staff**
- `0x0054f689` calls thunk `0x0040c257 -> 0x005194d0`
  - this is the already recovered **attraction/business list hub** with
    `All Rides / Shops / Sideshows / Features / Facilities`
- `0x0054f69f` calls thunk `0x00407c7a -> 0x00575570`
  - this resolves to **Research Lab**
- `0x0054f6b5` calls thunk `0x0040a259 -> 0x00522fa0`
  - this resolves to **Park Gates**
- `0x0054f784` calls thunk `0x00401d16 -> 0x0053a990`
  - this resolves to **Visitor Info**
- `0x0054f795` calls thunk `0x00407fa4 -> 0x00562500`
  - this resolves to **Park Awards**
- `0x0054f7a6` calls thunk `0x00409ea8 -> 0x00563bb0`
  - this resolves to **Park Statistics**
- `0x0054f7d2` calls thunk `0x00406ad2 -> 0x00529960`
  - this resolves to an **Objectives / Challenges** family

Additional resolved constructor:

- `0x0054f66b` calls thunk `0x00405f0b -> 0x0057ac20`
  - `0x0057ac20` directly uses text IDs `0x10f..0x113`
    (`Buy Ride`, `Buy Shop`, `Buy Sideshow`, `Buy Feature`, `Buy Facility`)
  - its column labels include `0x114..0x118`
    (`Item`, `Price`, `.`, `Number Already Owned`, `Excitement rating`)
  - this resolves a concrete **buy-attraction catalog** family rather than just a generic
    attraction browser

Inference:

- The once “wider dispatcher” around `0x0054f4f0` is not random glue code; it is a genuine
  **mid-level in-game UI branch switch** covering staff, visitor, park, research, finance-adjacent,
  and attraction-buy flows.
- Several previously unresolved “likely” families now have executable-backed constructor addresses,
  not just caption/asset evidence.

### Minimenus: `0x00554cb0`

Confirmed:

- `0x00554cb0` is reached through thunk `0x0040cbad`.
- It emits the string:
  `Couldn't open minimenu because mouse context did not agree with UI selection`
- It lazily creates a persistent popup container, iterates available mini-menu entries, and
  instantiates per-entry widgets through repeated `0x84b8e6`, `0x84b544`, and `0x84ad1a` calls.
- The supporting strings at `0x009be3b0` / `0x009be3e4` include:
  - `Error: hidden option!`
  - `Error: hidden title!`

This is now the clearest confirmed executable path for context-sensitive in-game popup menus.

## Provisional Executable-backed UI Screen Inventory

This section stays executable-first and groups the current evidence by likely user-facing screen or
screen family. Some entries below are backed by recovered constructor addresses, while others are
backed by stronger `UITEXT.str` + asset-manifest clustering than by a named builder function.

### Attraction / business browser family

Confirmed evidence:

- `UITEXT.str` contains a contiguous five-category block:
  - `All Rides`
  - `All Shops`
  - `All Sideshows`
  - `All Features`
  - `All Facilities`
- The recovered higher-level selectors at `0x00519a87` and `0x0051d786` are both five-way branch
  families.
- Recovered sibling constructors already sit inside that selector neighborhood:
  - `0x00519d70`
  - `0x0051b090`
- The heading schemas immediately following the five-category block include:
  - ride usage / repair
  - customer count / profit / total profit / satisfaction
  - customer count / excitement / profit / total profit / satisfaction
  - number owned / health
- Asset families exist for the matching attraction tabs:
  - `tab_arides`
  - `tab_ashops`
  - `tab_asshows`
  - `tab_afeatures`
  - `tab_afacility`

Current mapping:

- `0x00519d70` is the strongest recovered **ride-oriented** browser candidate.
- `0x0051b090` is the strongest recovered **shop / sideshow / customer-facing business** browser
  candidate.
- `0x0057ac20` is now a recovered **buy-attraction catalog** constructor family selected from the
  wider dispatcher rather than from the five-tab browser itself.
- At least one or two sibling builders in the same five-way family are still unresolved.

### Visitor / peep family

Confirmed evidence:

- `UITEXT.str` contains explicit visitor actions and screens:
  - `List All Visitors`
  - `Locate Visitors`
  - `Visitor Statistics`
  - `Visitor Opinion`
  - `Visitor Info`
- Visitor detail/stat headings are present:
  - `Visitor Number`
  - `Cash Remaining`
  - `Time In Park`
  - `Rides Ridden`
  - `Current Thought`
  - `Happiness`
  - `Type`
  - `Child`
  - `Adult`
  - `Senior Citizen`
  - `Average Visitor Happiness`
  - `Average Number Of Purchases`
  - `Average Cash Spent`
  - `Average Rides Ridden`
  - `Average Sideshows Played`
  - `Most Dominant Thoughts`
  - `Visitors Currently In Park`
  - `Total Visitors To Date`
- `Game.exe` contains `allpeeps` and `peeploc`.
- Asset families exist for visitor filters and detail widgets:
  - `tab_vall`
  - `tab_vadult`
  - `tab_vchild`
  - `tab_vsenior`
  - `b_vboy`, `b_vgirl`, `b_vfather`, `b_vmother`, `b_vgfather`, `b_vgmother`
  - `thoughbox1`, `thoughbox3`, `thoughts`, `happyguage`
- `ui.wad` string inventory confirms those visitor assets as concrete MD2/FSH-backed runtime
  resources, including:
  - `giz_visitors.MD2`
  - `tab_vall.MD2`, `tab_vadult.MD2`, `tab_vchild.MD2`, `tab_vsenior.MD2`
  - `b_vboy.MD2`, `b_vgirl.MD2`, `b_vfather.MD2`, `b_vmother.MD2`,
    `b_vgfather.MD2`, `b_vgmother.MD2`
  - `thoughbox1.MD2`, `thoughbox3.MD2`, `thoughts.MD2`, `happyguage.MD2`
- `UITEXT.str` contains both the action block:
  - `Visitors`, `List All Visitors`, `Locate Visitors`, `Visitor Statistics`, `Visitor Opinion`
  and the lower-level data block:
  - `All Visitors`, `Visitor Number`, `Cash Remaining`, `Time In Park`, `Rides Ridden`,
    `Current Thought`, `Happiness`, `Type`, `Child`, `Adult`, `Senior Citizen`

Current mapping:

- The executable almost certainly has a dedicated **visitor hub** with at least:
  - list/locate visitors
  - per-visitor detail/info/opinion
  - visitor statistics
- `0x0053a990` is now a recovered **Visitor Info** constructor:
  - title text ID `0x01e8` → `Visitor Info`
  - it reads the currently selected visitor from the person table and builds a focused detail card
- The action-vs-detail caption split now suggests a more specific flow:
  - top-level visitor hub action(s)
  - subtype/demographic filter layer
  - record/detail view for a selected visitor
  - separate statistics page using shared thought/happiness widgets
- The exact constructor set for that branch is still unresolved.

### Staff / employee family

Confirmed evidence:

- `UITEXT.str` contains explicit staff actions and screens:
  - `Hire Staff`
  - `Train Staff`
  - `List All Staff`
  - `Locate Staff`
  - `Staff Finance Controls`
  - `Financial Controls For Staff`
  - `Select An Employee`
- Staff detail/training/wage/research captions are present:
  - `Monthly Wage`
  - `Skill`
  - `Happiness`
  - `Ability`
  - `Experience`
  - `Current Status`
  - `Wage Demand`
  - `Your Offer`
  - `Assign Staff: New Items Research`
  - `Assign Staff: Objectives/Upgrades Research`
  - `Select Ability To Learn`
- Staff subtype filters and wages are explicit:
  - `All Cleaners`
  - `All Guards`
  - `All Entertainers`
  - `All Gardeners`
  - `All Scientists`
  - `All Engineers`
  - per-type wage entries
- `Game.exe` contains `allstaff`.
- Asset families exist for subtype tabs, staff widgets, and staff controls:
  - `tab_scleaner`, `tab_sengnr`, `tab_sentertnr`, `tab_sgardenr`, `tab_sguard`, `tab_sscientst`
  - `b_allstaff`
  - `b_train`, `b_fire`, `b_goto`
  - `mugshot`, `playerbox`, `staffass`, `staffinlay`, `effort`, `effortslid`, `researchbulb`

Current mapping:

- `0x0051ff90` is currently the strongest recovered **staff detail / wage / happiness /
  ability / experience** screen candidate.
- `0x00593ec0` is now a recovered **Training Room / select employee for training** constructor:
  - title text ID `0x00e2` → `Training Room`
  - supporting text includes `0x02c2` → `Ability`
- `0x0058aa40` is now a recovered **Staff Finance Controls** constructor:
  - title text ID `0x0104` → `Financial Controls For Staff`
  - it builds per-staff-type wage rows including `0x010e` → `Scientists' Wage`
- The broader staff branch almost certainly also includes:
  - hire-staff selection
  - train-staff selection / ability-assignment helpers
  - staff list/locate screens
  - research staff assignment

### Park family

Confirmed evidence:

- `UITEXT.str` contains explicit park screens:
  - `Park`
  - `Park Statistics`
  - `Park Gates`
  - `Park Awards`
  - `Objectives`
- Supporting park-stat captions include:
  - `Park Value`
  - `Total Income`
  - `Park Rating`
  - `Visitors Currently In Park`
  - `Current Objective`
  - `All Objectives Complete`
- `Game.exe` contains `Objectives` and park-award-related strings.
- `UITEXT.str` includes a contiguous top-level park action block:
  - `Park`
  - `Park Statistics`
  - `Park Gates`
  - `Objectives`
  - `Challenges`
  - `Park Awards`
- Top-level asset family includes `giz_park`.

Current mapping:

- The executable clearly has a **park hub** with at least statistics, gates, awards, and
  objectives branches.
- Those sub-branches are now partially resolved:
  - `0x00522fa0` → **Park Gates**
  - `0x00562500` → **Park Awards**
  - `0x00563bb0` → **Park Statistics**
  - `0x00529960` → **Objectives / Challenges**

### Finance family

Confirmed evidence:

- `UITEXT.str` contains:
  - `Finance`
  - `Attraction Finance Controls`
  - `Staff Finance Controls`
  - `Financial Statistics`
  - `Loans`
  - `Share Portfolio`
- Profit/takings/value strings are spread throughout the attraction/business and park-stat
  neighborhoods:
  - `Profit Last Month`
  - `Total Profit To Date`
  - `Ride Takings`
  - `Shop Takings`
  - `Sideshow Takings`
  - `Facility Takings`
  - `Park Value`
  - `Total Income`
- Top-level asset family includes `giz_finance`.
- The `0x0178..0x018c` caption run places `Financial Statistics` immediately after the visitor
  statistics block, followed by:
  - `Bank Balance`
  - `Park Value`
  - `Total Income`
  - `Gate Takings`
  - `Ride Takings`
  - `Shop Takings`
  - `Sideshow Takings`
  - `Facility Takings`
  - `Total Expenditure`
  - `New Attractions Costs`

Current mapping:

- The executable clearly exposes both a **finance hub** and **finance-control dialogs** for
  attractions and staff.
- The stat captions suggest the finance side includes at least one **summary/statistics page**
  distinct from the attraction/staff control dialogs.
- The wider dispatcher also contains a finance-adjacent constructor family at `0x00581a90`
  (`0x0040173a` thunk) whose visible labels include loan durations
  `0x0368/0x0369/0x036a` → `1 Year`, `3 Years`, `12 Years`, making a **loans/term-selection**
  screen very likely.

### Map family

Confirmed evidence:

- `UITEXT.str` contains:
  - `Maps`
  - `Park Map`
  - `Overview Map`
- `Game.exe` contains:
  - `2DMap`
  - `data\\2DMap`
  - `data\\2DMap.wad`
- `OGData/Data/2dmap/qickload.txt` includes map-specific art:
  - `map_ride.tga`
  - `map_shop.tga`
  - `map_sshow.tga`
  - `map_feature.tga`
  - `map_facility.tga`
  - star/upgradelayer sprites
- Top-level asset family includes `giz_maps`.

Current mapping:

- The executable clearly has a **maps hub** with at least park-map and overview-map branches.
- The `2DMap` asset pack strongly suggests category overlays for rides, shops, sideshows,
  features, and facilities.

### Message / advisor family

Confirmed evidence:

- `UITEXT.str` contains:
  - `Message Centre`
  - `No Messages`
  - `Advisor`
  - `Turn advisor on`
  - `Turn advisor off`
- `Game.exe` contains:
  - `Message centre load failed horribly`
  - `Message centre save failed horribly`
  - `Advisor`
  - `Advisor.wad`
  - `GlobalAdvisor`
  - `LocalAdvisor`
- `OGData/Data/global/Advisor/qickload.txt` contains the advisor mesh family:
  - `advisor.MD2`
  - `advisorm1..advisorm15.MD2`
- Top-level asset family includes `giz_message`.

Current mapping:

- The executable clearly has both a **message centre** and a separate **advisor** presentation
  system, even if they interact closely.

### Research / training room family

Confirmed evidence:

- `UITEXT.str` contains:
  - `Research Lab`
  - `Training Room`
  - `Choose a project to research`
  - `Click the 'New Project' button to set up a new research project`
  - `Select an employee for training`
  - `Send for training`
- Research assignment text is directly staff-linked:
  - `Scientists available to this project`
  - `Scientists assigned to this project`
  - `Assign Staff: New Items Research`
  - `Assign Staff: Objectives/Upgrades Research`
- `Game.exe` contains research/advisor strings and the staff branch includes `researchbulb`.

Current mapping:

- The executable clearly has dedicated **research-lab** and **training-room** UI flows, probably
  adjacent to but not identical with the general staff hub.

### Supporting overlays / non-screen UI packs

Confirmed evidence:

- `OGData/Data/generic/weather/qickload.txt` and `.../sweather/qickload.txt` only list
  `lightning.tga`, `Raindrop.tga`, and `snow.tga`.
- This looks like an effects/overlay asset family, not a standalone navigable screen.
- Likewise, minimenus (`0x00554cb0`) are popup/context UI rather than a top-level screen family.

## Layout Evidence And Construction Grammar

This section is narrower than the screen inventory above. It focuses on what the executable-backed
evidence says about **layout composition**: not exact pixel rectangles yet, but which visual and
interactive zones each screen family appears to be built from.

### Confirmed generic layout grammar

Confirmed from recovered constructor behavior and primitive/widget evidence:

1. a small screen/dialog object is allocated in code
2. a root widget or dialog shell is created
3. a two-stage builder (`0x8554e0`) populates page selectors and deeper content
4. one or more primitives are resolved by stem and attached as the visible shell/layers
5. child widgets are looked up/filled by slot through repeated helper calls

Confirmed primitive families used for that composition:

- root/shell:
  - `!window`
  - `!window_s`
  - `!frame`
- page selector / tabs:
  - `!tablist`
  - `tab_a*`
  - `tab_s*`
  - `tab_v*`
- list/content containers:
  - `!list`
  - `!listnarrow`
  - `!listshort`
- controls:
  - `!cbut`
  - `!slider`
  - `!optionbox`
  - `checkbox`
  - `checkbox2`
- overlays/details:
  - `!tooltip`
  - `hilight`
  - `mugshot`
  - `playerbox`
  - `staffinlay`
  - `thoughbox*`
  - `thoughts`
  - `ridestatbar`
  - `happygrad`

Strict conclusion:

- The original UI is laid out as a **widget tree with attached MD2/TGA primitives**, not as a
  single flat backdrop.
- Each screen family is assembled from reusable zones: shell, selector strip, list/detail region,
  control cluster, and optional portrait/stat/thought overlays.

### Confirmed: UI_LoadLayoutBlob / UI_ParseWidgetTree opcode format

`UI_LoadLayoutBlob` (`0x0084dea0`) is the general entry point for deserializing a binary widget
tree blob into a live window object. It calls `UI_ParseWidgetTree` (`0x0084deea`) and then
`UI_Window_SetEventHandler` (`0x0084c63f`).

`UI_ParseWidgetTree` reads an opcode byte stream and dispatches on a switch (opcodes 0–0x13):

| Opcode | Widget type arg to `FUN_0084be91` | Notes |
|--------|----------------------------------|-------|
| 0 | 1 (root panel) | reads type+id, bbox, recurses |
| 1 | — | destroys widget (FUN_0084b186) |
| 2 | — | destroys widget (FUN_0084b2de) |
| 3 | — | resize callback (FUN_00850f0c); conditionally calls FUN_0084aa8f |
| 4.1 | rect/panel | FUN_00850ea3(bbox) |
| 4.2 | text entry | FUN_0085e884 |
| 4.3 | scroll widget | FUN_0085e9d6 |
| 4.4 | polyline | array of 2D points |
| 5 | — | end-of-stream, exits loop |
| 6 | 2, subtype 0x21, variant 1 | panel variant, recurses |
| 7 | 2, subtype 0x21, variant 2 | panel variant, recurses |
| 8 | 2, subtype 1, variant 3 | panel + FUN_0084c63f(FUN_0085e3c0), recurses |
| 9 | 3, subtype 0x10, variant 1 | conditional on screen mode (4 or 7) + FUN_0084b8e6(1)==0 |
| 0xa | — | conditional image placement (FUN_0085314e / FUN_00856f6c) |
| 0xb | — | point list; FUN_00855060 + FUN_0085516e |
| 0xc | 2, subtype 1, variant id+0x10 | panel, recurses |
| 0xd | — | viewport/camera (FUN_0085f363) |
| 0xe | 2, subtype 0x21, variant 1 | panel variant, recurses |
| 0xf | 2, subtype 0x21, variant 2 | panel variant, recurses |
| 0x10 | **6 (image widget)** | reads 2-byte asset_id; flags = `asset_id\|0x11100000`; recurses |
| 0x11 | — | FUN_0084fb60 (bind/attach) |
| 0x12 | — | FUN_0084fb80 (bind/attach) |
| 0x13 | **5 (3D model widget)** | subtype 0x101, variant 3; FUN_0085d1a8 (no recurse) |

Key: opcode 0x10 = image widget (type 6); opcode 0x13 = 3D model widget (type 5).
The Park Awards constructor blob uses opcode 0x10 for icon slots (0x36b3–0x36ba) — 2D images only.
No opcode 0x13 (3D model) entries appear in `DAT_009c0140` for this window.

`UI_Window_SetEventHandler` (`0x0084c63f`): stores `event_jump_table_ptr` at `window_obj+0x114`.

### Confirmed selector-strip pattern

Confirmed:

- The attraction/business family uses a five-way selector neighborhood in both text and control
  flow.
- The recovered constructors `0x00519d70` and `0x0051b090` both enable page indices `1..5`.
- The corresponding caption block is:
  `All Rides`, `All Shops`, `All Sideshows`, `All Features`, `All Facilities`.
- The extracted UI family contains matching tab assets:
  `tab_arides`, `tab_ashops`, `tab_asshows`, `tab_afeatures`, `tab_afacility`.

Inference:

- This strongly suggests a **single top tab strip or page strip** at the top or upper edge of the
  attraction/business browser family, with one tab per category.

Confirmed for staff and visitors:

- staff subtype filters exist as matched tab families:
  `tab_scleaner`, `tab_sengnr`, `tab_sentertnr`, `tab_sgardenr`, `tab_sguard`, `tab_sscientst`
- visitor subtype filters exist as matched tab families:
  `tab_vall`, `tab_vadult`, `tab_vchild`, `tab_vsenior`

Inference:

- Staff and visitor screens also likely use a **top or side subtype filter strip**, not just a
  plain list.

### Confirmed list/detail layout pattern

Confirmed from decoded heading groups:

- attraction/business browser headings are columnar:
  - `Name`, `Users Last Month`, `Excitement`, `State Of Repair`
  - `Name`, `Customers Last Month`, `Profit Last Month`, `Total Profit To Date`,
    `Customer Satisfaction`
  - `Name`, `Customers Last Month`, `Excitement`, `Profit Last Month`,
    `Total Profit To Date`, `Customer Satisfaction`
  - `Name`, `Number Owned`, `Health`
- visitor detail headings are record/detail oriented:
  - `Visitor Number`, `Cash Remaining`, `Time In Park`, `Rides Ridden`,
    `Current Thought`, `Happiness`, `Type`
- staff detail headings are record/detail oriented:
  - `Name`, `Monthly Wage`, `Skill`, `Happiness`, `Ability`, `Experience`, `Current Status`

Strict conclusion:

- Attraction/business screens definitely contain at least one **multi-column list/table region**.
- Visitor and staff screens definitely contain at least one **detail/record region** rather than
  just a pure grid.

Inference:

- The most likely family layout is:
  - a selector strip
  - a main list/table pane
  - a secondary detail pane or subordinate controls area
- That is much better supported than any alternative “single full-window infographic” hypothesis.

### Confirmed portrait / thought / stat widgets

Confirmed staff-side visuals:

- `mugshot`
- `playerbox`
- `staffass`
- `staffinlay`
- `effort`
- `effortslid`
- `researchbulb`
- `b_train`
- `b_fire`
- `b_goto`

Confirmed visitor-side visuals:

- `thoughbox1`
- `thoughbox3`
- `thoughts`
- `happyguage`
- `b_vboy`
- `b_vgirl`
- `b_vfather`
- `b_vmother`
- `b_vgfather`
- `b_vgmother`

Confirmed staff/visitor caption neighborhoods:

- staff:
  `Select An Employee`, `Ability`, `Experience`, `Happiness`, `Current Status`
- visitor:
  `Visitor Opinion`, `Visitor Info`, `Current Thought`, `Most Dominant Thoughts`,
  `Average Visitor Happiness`

Strict conclusion:

- Staff and visitor branches both have **specialized detail widgets** beyond simple text columns.
- Staff screens almost certainly include a portrait/employee card zone and ability/progress
  sub-widgets.
- Visitor screens almost certainly include thought/opinion and happiness presentation zones.

### Confirmed finance/stat-panel pattern

Confirmed:

- `0x0051ff90` attaches `ridestatbar.tga` and `happygrad.tga` repeatedly.
- Its labels include `Monthly Wage`, `Happiness`, `Ability`, `Experience`.
- `UITEXT.str` also exposes:
  - `Staff Wages`
  - `Financial Controls For Staff`
  - per-staff-type wage entries
  - `Park Statistics`
  - `Park Value`
  - `Total Income`

Inference:

- Some branches use **stacked stat bars / gauges / finance rows** rather than only lists.
- `ridestatbar` appears to be a reusable generic stat-row visual, not a ride-only special case.

### Confirmed map-screen layout ingredients

Confirmed:

- `UITEXT.str` contains `Maps`, `Park Map`, and `Overview Map`.
- `Game.exe` references `2DMap` / `data\\2DMap.wad`.
- `OGData/Data/2dmap/qickload.txt` contains:
  - `map_ride.tga`
  - `map_shop.tga`
  - `map_sshow.tga`
  - `map_feature.tga`
  - `map_facility.tga`
  - star/upgradelayer sprites

Strict conclusion:

- The map branch has a dedicated **2D map canvas/content region** with category overlays.

Inference:

- The map UI likely combines:
  - one large central map view
  - a category toggle or legend region
  - overlay badges/stars/upgrades layered over the map

### Confirmed top-level hub buttons/gizmos

Confirmed asset families:

- `giz_attract`
- `giz_finance`
- `giz_maps`
- `giz_message`
- `giz_park`
- `giz_staff`
- `giz_visitors`

Confirmed text families:

- `Park`
- `Finance`
- `Maps`
- `Message Centre`
- `Staff`
- `Visitor Statistics` / visitor-related hubs

Inference:

- The main in-game UI almost certainly exposes a **persistent hub strip** or **gizmo bar** for
  switching between the major screen families.
- This is likely distinct from the inner tab strips used inside attraction/staff/visitor branches.

### What is still missing for exact layout

Not yet confirmed:

- exact X/Y margins
- exact width/height of panes
- precise child-slot coordinates
- precise anchor rules
- exact left-vs-right placement of list panes and detail panes
- exact ordering of bottom buttons or side controls

To recover those, the next executable-only task is:

1. trace one constructor family at child-call granularity
2. capture each child-creation helper call and nearby numeric arguments
3. map those arguments to widget rectangles or slot IDs
4. reconstruct a screen tree for one concrete target such as rides, staff, or visitors

### Concrete archetype: options dialog

The options dialog is the strongest current example of a recoverable original layout archetype,
because the decomp index already identifies both its top-level build function and its page-specific
builders.

Confirmed from the executable/decomp index:

- `0x005615b0` → `OptionsDialog_Build`
  - creates a tab host
  - builds three option pages
  - wires tab buttons `0x17363/64/65`
- `0x0055f2c0` → `Options_PageABuild`
  - builds page-A controls around IDs `0x1732d..1742`
- `0x0055fdd0` → `Options_PageBBuild`
  - builds page-B audio/volume-style controls around IDs `0x1731c..2b`
- `0x00560720` → `Options_PageCBuild`
  - builds gameplay-page controls around IDs `0x17344..61`
- `0x0055e4d0` → `Options_TabsHandleSelection`
  - switches the active tab content root
- `0x0055ea10` → `Options_PageBUpdateSliders`
  - updates four percentage-style sliders
- `0x0055f0e0` → `Options_PageCHandleEvent`
  - handles checkbox/radio controls plus a bounded `10..400` slider
- `0x0050b520` → `UI_CreateCenteredDialogShell`
  - measures content block
  - centers the dialog
  - applies themed shell/title resources

Strict conclusion:

- The original options screen is not a loose pile of controls; it is a **centered modal dialog**
  with:
  - one root shell
  - one tab host
  - three mutually switched page roots
  - clustered page-local controls

Inference:

- This gives us a concrete original layout archetype we can reuse mentally for other branches:
  - centered shell dialogs for options/modal flows
  - selector strip at the top
  - content area swapped per page
  - each page populated by a control cluster rather than by free-floating widgets

### Concrete archetype: tooltip and popup placement

Confirmed:

- `0x00517400` computes tooltip box dimensions/placement from screen height
  (`DAT_00c5ce06`) before resolving `!tooltip`.
- `0x0053ee30` is identified as `UI_ShowLocalizedModalDialog` and is described as:
  - destroy previous modal
  - size/center content
  - create `0x1a8` dialog skin
  - present localized popup content
- `0x0050b520` is identified as `UI_CreateCenteredDialogShell`.
- `0x00554cb0` is the minimenu/context-popup builder path.

Strict conclusion:

- The executable definitely contains multiple placement strategies, not one universal layout mode:
  - centered shell dialogs
  - screen-relative tooltips
  - context-sensitive minimenu/popups

Inference:

- Major screens likely live in anchored hub/dialog regions, while helper UI is positioned
  dynamically from cursor or content metrics.

## Full-picture Synthesis

This section is the current best executable-backed mental model of the original in-game UI as a
whole. It is intentionally higher-level than the constructor notes, and lower-level than vague
"there are screens" summaries.

### 1. Persistent top-level hub

Confirmed evidence:

- extracted UI manifest includes seven major gizmo assets:
  - `giz_attract`
  - `giz_finance`
  - `giz_maps`
  - `giz_message`
  - `giz_park`
  - `giz_staff`
  - `giz_visitors`
- `UITEXT.str` exposes matching major destinations:
  - attraction/business families
  - `Finance`
  - `Maps`
  - `Message Centre`
  - `Park`
  - `Staff`
  - visitor-facing screens/statistics

Strict conclusion:

- The original in-game UI almost certainly exposes a **persistent top-level navigation hub** for
  the major gameplay screen families.

### 2. Each major hub opens a branch-specific workspace

Confirmed branch-specific workspaces:

- attraction/business:
  - five category tabs
  - multiple table-heading schemas
  - buy/promote/delete/finance strings
- staff:
  - hire/train/list/locate/finance flows
  - subtype tabs
  - wage/training/research strings
  - portrait/ability widgets
- visitors:
  - list/locate/statistics/info/opinion flows
  - subtype tabs
  - demographic buttons
  - thought/happiness widgets
- park:
  - statistics
  - gates
  - awards
  - objectives
- maps:
  - park map
  - overview map
  - category overlay art pack
- message/advisor:
  - message centre
  - advisor on/off
  - advisor asset pack and speech/animation strings

Strict conclusion:

- The major gizmos are not just decorative buttons. Each one appears to switch into a distinct
  **workspace family** with its own internal controls, tabs, widgets, and text clusters.

### 3. Two main interior layout styles exist

Confirmed style A: browser/list workspace

- five-way selector families
- multi-column headings
- list primitives (`!list`, `!listnarrow`, `!listshort`)
- highlight primitive

Likely occupants:

- rides
- shops
- sideshows
- features
- facilities
- probably list-all staff / list-all visitors style branches

Confirmed style B: focused detail/stat/control workspace

- staff detail/wage/ability/experience labels
- visitor opinion/info/statistics labels
- stat-bar art (`ridestatbar`, `happygrad`)
- portrait/thought/specialized widgets

Likely occupants:

- employee detail / training / wage panels
- visitor info / opinion / stats
- park statistics / awards / objective-related views
- finance-control dialogs

Strict conclusion:

- The original UI is not one monolithic screen type. It alternates between:
  - **browser/list workspaces**
  - **focused detail/stat/control workspaces**

### 4. Modal/helper layers sit on top of the branch workspaces

Confirmed helper layers:

- centered modal dialog shell (`UI_CreateCenteredDialogShell`)
- localized modal popup flow (`UI_ShowLocalizedModalDialog`)
- screen-relative tooltip placement (`UI_SetupTooltipWidget`)
- minimenu/context popup builder (`0x00554cb0`)

Strict conclusion:

- The full UI stack is layered:
  - persistent hub
  - active branch workspace
  - modal/helper overlays on top

### 5. Original assets imply reusable screen parts, not bespoke one-off art

Confirmed reusable parts:

- shell primitives:
  `!window`, `!window_s`, `!frame`
- list primitives:
  `!list`, `!listnarrow`, `!listshort`
- selector primitives:
  `!tablist`, `tab_*`
- standard controls:
  `!cbut`, `!slider`, `!optionbox`, `checkbox*`
- repeated specialist parts:
  `mugshot`, `playerbox`, `staffinlay`, `thoughts`, `happyguage`, `ridestatbar`

Strict conclusion:

- The executable-side UI system is a **component library**. Screens are assembled from recurring
  parts rather than authored as standalone fixed art scenes.

### 6. Best current screen tree model

The best current executable-backed tree is:

1. Gameplay root / persistent hub
2. Major hub family selected by `giz_*`
3. Branch-local selector strip or menu
4. Main content region
5. Detail/stat/action subregion
6. Contextual helper layer:
   tooltips, minimenus, centered dialogs, prompts

Where evidence is strongest:

- hub family set
- attraction/staff/visitor branch-local selectors
- list-vs-detail split
- modal/helper layering

Where evidence is still weak:

- exact branch-to-constructor mapping for every family
- exact pane geometry
- exact anchoring margins

### 7. Remaining blind spots

Even with the fuller picture above, these important pieces are still unresolved:

- which exact constructor implements visitor list vs visitor stats vs visitor opinion
- which exact constructor implements park gates vs park awards vs park stats vs objectives
- which exact constructor implements finance hub vs attraction finance controls vs staff finance
  controls
- whether some branches share a common shell but swap only content builders
- the exact slot/rectangle system used under the child-widget helper calls

### 8. Best next reverse-engineering targets

To move from "full picture" to true reconstruction fidelity, the most valuable next tasks are:

1. isolate one concrete branch family from constructor to child-slot calls
2. recover widget-slot meaning for `0x84b8e6` lookup patterns
3. trace numeric arguments around child creation to recover rectangles
4. identify additional siblings in the five-way attraction/business selector
5. isolate the visitor constructor family, since that branch now has the richest unresolved text
   neighborhood

## Provisional Player-facing Navigation Model

This is the current best executable-backed guess for how a player moved through the original
in-game UI. It is based on decoded `UITEXT.str` action labels plus the major gizmo/tab asset
families.

### Attract / business branch

Likely entry:

- top-level hub via `giz_attract`

Confirmed inner actions/categories:

- `All Rides`
- `All Shops`
- `All Sideshows`
- `All Features`
- `All Facilities`
- `Buy Ride`
- `Buy Shop`
- `Buy Sideshow`
- `Buy Feature`
- `Buy Facility`
- `Select Ride to promote`
- `Select Shop to promote`
- `Select Sideshow to promote`
- per-type apply/settings strings for shops and sideshows
- delete flows for ride/shop/sideshow
- `Attraction Finance Controls`

Best current flow model:

1. open attract hub
2. select one business category tab
3. browse a list/table
4. open detail / finance / promotion / delete / buy actions for the selected item

### Staff branch

Likely entry:

- top-level hub via `giz_staff`

Confirmed inner actions:

- `Hire Staff`
- `Train Staff`
- `List All Staff`
- `Locate Staff`
- `Staff Finance Controls`
- `Select An Employee`
- `Assign Staff: New Items Research`
- `Assign Staff: Objectives/Upgrades Research`

Confirmed subtype groupings:

- cleaners
- engineers
- guards
- entertainers
- scientists
- gardeners

Best current flow model:

1. open staff hub
2. choose a mode:
   hire, train, list, locate, finance, or assignment
3. optionally filter by subtype via `tab_s*` or `b_allstaff`
4. open employee detail / wage / ability / status controls

### Visitors branch

Likely entry:

- top-level hub via `giz_visitors`

Confirmed inner actions:

- `List All Visitors`
- `Locate Visitors`
- `Visitor Statistics`
- `Visitor Opinion`
- `Visitor Info`

Confirmed subtype/demographic filters:

- `tab_vall`
- `tab_vadult`
- `tab_vchild`
- `tab_vsenior`
- demographic buttons/icons:
  `b_vboy`, `b_vgirl`, `b_vfather`, `b_vmother`, `b_vgfather`, `b_vgmother`

Best current flow model:

1. open visitors hub
2. choose list / locate / stats / opinion / info mode
3. optionally filter by visitor category or demographic
4. inspect detail widgets for thought/happiness/opinion

### Park branch

Likely entry:

- top-level hub via `giz_park`

Confirmed inner actions/screens:

- `Park Statistics`
- `Park Gates`
- `Park Awards`
- `Objectives`
- `Edit park name`
- `Open park`
- `Close park`
- `View objectives screen`

Best current flow model:

1. open park hub
2. choose statistics / gates / awards / objectives
3. optionally perform park-management actions like renaming or opening/closing the park

### Maps branch

Likely entry:

- top-level hub via `giz_maps`

Confirmed inner actions/screens:

- `Maps`
- `Park Map`
- `Overview Map`

Confirmed overlay categories from `2dmap` assets:

- ride
- shop
- sideshow
- feature
- facility

Best current flow model:

1. open maps hub
2. choose park map or overview map
3. view category overlays and star/upgrade markers on the map canvas

### Finance branch

Likely entry:

- top-level hub via `giz_finance`

Confirmed inner actions/screens:

- `Finance`
- `Attraction Finance Controls`
- `Staff Finance Controls`
- supporting metrics such as:
  `Park Value`, `Total Income`, per-category takings, wages

Best current flow model:

1. open finance hub
2. move between park-wide finance, attraction finance, and staff finance
3. inspect or adjust the relevant value/control set

### Message / advisor branch

Likely entry:

- top-level hub via `giz_message`

Confirmed inner actions/screens:

- `Message Centre`
- `No Messages`
- `Advisor`
- `Turn advisor on`
- `Turn advisor off`

Best current flow model:

1. open message hub
2. read messages in the message centre
3. access or toggle advisor behavior/presentation

### Research / training side-flows

These do not currently look like top-level gizmo branches of their own.

Confirmed side-flow screens:

- `Research Lab`
- `Training Room`
- `Choose a project to research`
- `Click the 'New Project' button to set up a new research project`
- `Select an employee for training`

Best current flow model:

- research likely branches from staff/park/objectives context
- training likely branches from staff context

## Per-screen Reconstruction Matrix

This section reformats the current findings into an implementation-oriented checklist:

- what data the screen appears to expose
- which components/assets it appears to use
- what layout zones it appears to contain

Where possible, each line below stays anchored to executable-referenced text IDs, recovered
constructor families, or extracted original asset families. Anything beyond that is marked as
inference.

### Attraction / rides screen family

Confirmed data:

- category selector includes `All Rides`
- headings include:
  - `Name`
  - `Users Last Month`
  - `Excitement`
  - `State Of Repair`
  - `Profit Last Month`
- related actions/text:
  - `Buy Ride`
  - `Select Ride to promote`
  - `View ride details`
  - `Ride Entry Price`
  - `Ride Takings`
  - delete/activate/upgrade strings

Confirmed components:

- generic shell primitives:
  - `!window` / `!window_s` / `!frame`
- selector primitives:
  - `!tablist`
  - `tab_arides`
- list primitives:
  - `!list` / `!listnarrow` / `!listshort`
- generic controls:
  - `!cbut`
  - `highlight`
- likely related action buttons from shared UI set:
  - `b_play`
  - `b_okay`
  - `b_cancel`
  - `b_close`

Likely layout:

- top category tab strip
- main multi-column list/table region
- subordinate detail/action region for selected ride
- button cluster for buy/promote/detail/delete/activate flows

Confidence:

- data: high
- components: medium-high
- layout: medium

### Shops / sideshows / business screen family

Confirmed data:

- category selectors include:
  - `All Shops`
  - `All Sideshows`
  - `All Features`
  - `All Facilities`
- heading groups include:
  - `Name`
  - `Customers Last Month`
  - `Profit Last Month`
  - `Total Profit To Date`
  - `Customer Satisfaction`
- alternate business heading group includes:
  - `Name`
  - `Customers Last Month`
  - `Excitement`
  - `Profit Last Month`
  - `Total Profit To Date`
  - `Customer Satisfaction`
- compact heading group includes:
  - `Name`
  - `Number Owned`
  - `Health`
- related actions/text:
  - `Buy Shop`
  - `Buy Sideshow`
  - `Buy Feature`
  - `Buy Facility`
  - `Select Shop to promote`
  - `Select Sideshow to promote`
  - `Apply settings to all shops of this type`
  - `Apply settings to all sideshows of this type`
  - `Attraction Finance Controls`

Confirmed components:

- generic shell/list primitives as above
- selector primitives:
  - `tab_ashops`
  - `tab_asshows`
  - `tab_afeatures`
  - `tab_afacility`
- generic controls:
  - `!cbut`
  - `highlight`

Likely layout:

- same outer shell as rides branch
- same top tab strip with non-ride categories
- central multi-column business list
- right/bottom detail/action area for pricing, promotion, delete, and finance actions

Confidence:

- data: high
- components: high
- layout: medium

### Staff list / locate / detail family

Confirmed data:

- top-level actions:
  - `Hire Staff`
  - `Train Staff`
  - `List All Staff`
  - `Locate Staff`
  - `Staff Finance Controls`
- subtype filters:
  - `All Cleaners`
  - `All Guards`
  - `All Entertainers`
  - `All Gardeners`
  - `All Scientists`
  - `All Engineers`
- employee detail fields:
  - `Name`
  - `Monthly Wage`
  - `Skill`
  - `Happiness`
  - `Ability`
  - `Experience`
  - `Current Status`
- staffing/research fields:
  - `Select An Employee`
  - `Assign Staff: New Items Research`
  - `Assign Staff: Objectives/Upgrades Research`

Confirmed components:

- selector primitives:
  - `tab_scleaner`
  - `tab_sengnr`
  - `tab_sentertnr`
  - `tab_sgardenr`
  - `tab_sguard`
  - `tab_sscientst`
- additional staff control:
  - `b_allstaff`
- employee/detail widgets:
  - `mugshot`
  - `playerbox`
  - `staffass`
  - `staffinlay`
  - `effort`
  - `effortslid`
  - `researchbulb`
- action buttons:
  - `b_train`
  - `b_fire`
  - `b_goto`

Likely layout:

- subtype selector strip or row
- main employee list or roster pane
- employee detail card/panel
- portrait/status/ability subsection inside the detail panel
- action button cluster for train/fire/goto/assign

Confidence:

- data: high
- components: high
- layout: medium-high

### Staff finance / wage control family

Confirmed data:

- `Financial Controls For Staff`
- `Staff Wages`
- per-type wage entries:
  - `Engineers' Wage`
  - `Cleaners' Wage`
  - `Gardeners' Wage`
  - `Guards' Wage`
  - `Entertainers' Wage`
  - `Scientists' Wage`
- wage negotiation strings:
  - `Wage Demand`
  - `Your Offer`
  - `Wage Negotiation Results`

Confirmed components:

- generic dialog shell
- sliders / option-style controls are directly evidenced elsewhere in the UI system:
  - `!slider`
  - `!optionbox`
- stat visuals likely reused:
  - `ridestatbar`
  - `happygrad`

Likely layout:

- centered or focused control dialog/workspace
- stacked per-staff-type value rows
- slider/adjustment region
- confirmation/action buttons

Confidence:

- data: high
- components: medium
- layout: medium

### Training room family

Confirmed data:

- `Training Room`
- `There are currently no staff in the training room.`
- `This employee is not yet experienced enough to be trained.`
- `You need to build a Training Room before you can train anybody!`
- `Select an employee for training`
- `Send for training`
- `Select Ability To Learn`
- training restriction strings for scientists/entertainers

Confirmed components:

- staff detail widgets likely reused:
  - `mugshot`
  - `playerbox`
  - `staffinlay`
  - `effort`
  - `effortslid`
- action buttons:
  - `b_train`
  - `b_select`
  - generic `!cbut`

Likely layout:

- employee selection list
- selected employee detail pane
- ability-selection subpanel
- action buttons for commit/cancel training

Confidence:

- data: high
- components: medium
- layout: medium

### Research lab / assignment family

Confirmed data:

- `Research Lab`
- `Click the 'New Project' button to set up a new research project`
- `Choose a project to research`
- `Scientists available to this project`
- `Scientists assigned to this project`
- `Assign Staff: New Items Research`
- `Assign Staff: Objectives/Upgrades Research`

Confirmed components:

- staff/research visuals:
  - `researchbulb`
- generic shell/list/button primitives

Likely layout:

- project list or project selector pane
- assignment pane with available vs assigned scientist groups
- button cluster for add/remove/confirm project staffing

Confidence:

- data: high
- components: medium
- layout: medium

### Visitor list / locate family

Confirmed data:

- `List All Visitors`
- `Locate Visitors`
- visitor list/detail fields:
  - `Visitor Number`
  - `Cash Remaining`
  - `Time In Park`
  - `Rides Ridden`
  - `Current Thought`
  - `Happiness`
  - `Type`
  - `Child`
  - `Adult`
  - `Senior Citizen`

Confirmed components:

- selector/filter primitives:
  - `tab_vall`
  - `tab_vadult`
  - `tab_vchild`
  - `tab_vsenior`
- demographic controls:
  - `b_vboy`
  - `b_vgirl`
  - `b_vfather`
  - `b_vmother`
  - `b_vgfather`
  - `b_vgmother`
- thought/happiness widgets:
  - `thoughbox1`
  - `thoughbox3`
  - `thoughts`
  - `happyguage`

Likely layout:

- visitor filter strip
- visitor list/locator pane
- visitor detail pane
- thought/opinion/happiness subregion

Confidence:

- data: high
- components: high
- layout: medium-high

### Visitor statistics family

Confirmed data:

- `Visitor Statistics`
- `Average Visitor Happiness`
- `Average Number Of Purchases`
- `Average Cash Spent`
- `Average Rides Ridden`
- `Average Sideshows Played`
- `Most Dominant Thoughts`
- `Visitors Currently In Park`
- `Total Visitors To Date`
- `Ratio of unhappy / indifferent / happy visitors`

Confirmed components:

- thought/happiness widgets likely reused:
  - `thoughts`
  - `happyguage`
- generic stat/list/dialog primitives

Likely layout:

- stat-summary panel
- list or stacked metric rows
- dominant-thoughts subsection
- visitor-type breakdown subsection

Confidence:

- data: high
- components: medium
- layout: medium

### Visitor opinion / info family

Confirmed data:

- `Visitor Opinion`
- `Visitor Info`
- `Current Thought`
- `Happiness`

Confirmed components:

- `thoughbox1`
- `thoughbox3`
- `thoughts`
- `happyguage`
- visitor demographic buttons likely reused

Likely layout:

- focused detail card rather than broad list
- opinion/thought panel
- happiness/status panel

Confidence:

- data: medium-high
- components: high
- layout: medium

### Park statistics family

Confirmed data:

- `Park Statistics`
- `Park Value`
- `Total Income`
- `Visitors Currently In Park`
- `Park Rating`

Confirmed components:

- generic shell/dialog/stat-row primitives
- likely stat visuals reused:
  - `ridestatbar`
  - `happygrad`
- supporting dashboard/stat visuals from the shared UI pack:
  - `graphlight`
  - `stopwatch`
  - `season`
  - `datebox`
  - `cashbox`

Likely layout:

- focused stat workspace
- stacked metric rows / bars
- possibly grouped sections for finance, visitors, rating, and time/date/season context

Confidence:

- data: high
- components: medium
- layout: medium

### Park gates family

Confirmed data:

- `Park Gates`
- `Park Entry Price`
- park open/close strings:
  - `Open park`
  - `Close park`

Confirmed components:

- generic shell/button primitives
- gate-related gameplay strings exist in `Game.exe`
- likely supporting control/action buttons from the shared set:
  - `b_door`
  - `b_okay`
  - `b_cancel`

Likely layout:

- small management/control workspace
- gate status/entry-price row
- action buttons for open/close / gate management

Confidence:

- data: medium-high
- components: low-medium
- layout: low-medium

### Park awards family

Confirmed data:

- `Park Awards`
- `Park Awards -`
- `Cleanest Park`
- `You have %d total Park Awards`

Confirmed components:

- award visuals:
  - `award`
  - `awardglow`
- generic shell/list/stat primitives
- likely supporting title/highlight/dashboard visuals:
  - `graphlight`
  - `highlight`

Likely layout:

- award list or award display region
- highlight/medal display subregion
- summary totals section

Confidence:

- data: high
- components: high
- layout: medium

### Objectives family

Confirmed data:

- `Objectives`
- `Current Objective`
- `OBJECTIVE STATUS:`
- `REQUIREMENTS FOR THIS OBJECTIVE:`
- `All Objectives Complete`
- `View objectives screen`

Confirmed components:

- generic shell/list/dialog primitives
- possibly research/staff assignment widgets reused when objectives require scientists/abilities
- likely shared emphasis/title visuals:
  - `highlight`
  - `graphlight`

Likely layout:

- current-objective header area
- requirements/status block
- supporting text/details pane
- possible action button or navigation control

Confidence:

- data: high
- components: medium
- layout: medium

### Maps family

Confirmed data:

- `Maps`
- `Park Map`
- `Overview Map`

Confirmed components:

- 2D map asset pack:
  - `map_ride.tga`
  - `map_shop.tga`
  - `map_sshow.tga`
  - `map_feature.tga`
  - `map_facility.tga`
  - star/upgradelayer sprites
- hub/map visuals from main UI pack:
  - `mapgizmo`
  - `mappad`
  - `atmapgizmo`
  - `atmaplogo`
  - `locator`
  - `comp`
  - `comp_rotatel`
  - `comp_rotater`
  - `comp_zoomin`
  - `comp_zoomout`
  - `compgiz`
  - `compgizn`
  - `compgizn2`

Likely layout:

- large central map canvas
- overlay/legend/toggle region
- optional category or map-mode selector controls
- navigation/control pad region for map movement and zoom

Confidence:

- data: high
- components: high
- layout: medium-high

### Finance family

Confirmed data:

- `Finance`
- `Attraction Finance Controls`
- `Staff Finance Controls`
- supporting values:
  - `Ride Takings`
  - `Shop Takings`
  - `Sideshow Takings`
  - `Facility Takings`
  - `Park Value`
  - `Total Income`
  - staff wage totals/controls

Confirmed components:

- generic shell/list/control primitives
- slider/option controls likely reused for editable finance controls
- finance/dashboard visuals strongly suggested by shared asset pack:
  - `cashbox`
  - `graphlight`
  - `i_dollar`
  - `stopwatch`

Likely layout:

- finance root with subchoice between attraction/staff/park-wide views
- rows or grouped panels for values and controls
- dashboard-style value summaries and finance icons

Confidence:

- data: high
- components: medium
- layout: medium

### Message centre family

Confirmed data:

- `Message Centre`
- `No Messages`
- message compose placeholders:
  - `Type your message title here`
  - `Type your message text here`

Confirmed components:

- generic shell/list/text-entry/button primitives
- message-related glow/support visuals:
  - `messglow`
- likely list/detail and message-action helpers from shared set:
  - `b_addressbk`
  - `b_adresadd`
  - `b_adresdel`
  - `b_adresedit`
  - `filebox`
  - `filepage`
  - `filetab`

Likely layout:

- message list pane
- selected message detail pane or text area
- empty-state / compose controls depending on mode

Confidence:

- data: medium-high
- components: medium
- layout: medium

### Advisor family

Confirmed data:

- `Advisor`
- `Turn advisor on`
- `Turn advisor off`
- extensive `Game.exe` advisor strings for load/save/animation/audio/response handling

Confirmed components:

- advisor asset pack:
  - `advisor.MD2`
  - `advisorm1..advisorm15.MD2`
- likely supporting character/presentation widgets from shared UI pack:
  - `face`
  - `logo`
  - `hplogo`

Likely layout:

- advisor is likely a presentation/widget region rather than a deep list screen
- may appear as a dedicated panel or embedded presentation inside the message branch
- likely includes an animated character/presentation area rather than only text rows

### Shared HUD / always-on overlay family

Confirmed components:

- major hub gizmos:
  - `giz_attract`
  - `giz_finance`
  - `giz_maps`
  - `giz_message`
  - `giz_park`
  - `giz_staff`
  - `giz_visitors`
- tool/pointer family:
  - `tb_pointer`
  - `tb_path`
  - `tb_delete`
  - `tb_camera`
  - `tb_postcard`
- status/context visuals:
  - `season`
  - `stopwatch`
  - `datebox`
  - `clim_rain`
  - `clim_snow`
  - `clim_storm`
  - `clim_sun`
  - `comp`
  - `viewfinder`
  - `firstperson`

Likely layout:

- persistent hub bar for major screen switching
- persistent tool strip for interaction mode switching
- compact status overlay for date/season/weather/time or camera context

Confidence:

- components: high
- layout: medium

### Coaster / track editing toolbox family

Confirmed data:

- decoded UI text/actions:
  - `Insert a track support`
  - `View ride details`
  - `Build/Edit track`
  - `Delete a section of track`
  - `Camera Rotation`
  - `Camera Scrolling`
  - `Camera Mode`
- executable strings reference setup for:
  - pylon controls
  - track
  - pylon link levels
  - swap/rotate/track animation companions

Confirmed components:

- explicit coaster/track tool controls:
  - `cb_delpylon`
  - `cb_deltrack`
  - `cb_incline`
  - `cb_loft`
  - `cb_loop`
  - `cb_move`
  - `cb_prefabloop`
  - `cb_pylon`
  - `cb_rotate`
  - `cb_swapdown`
  - `cb_swapup`
  - `cb_track`
- toolbox/container widgets:
  - `toolbox`
  - `toolbox2`
  - `grid`
  - `chev`
- camera/control helpers:
  - `comp`
  - `comp_rotatel`
  - `comp_rotater`
  - `comp_zoomin`
  - `comp_zoomout`
  - `viewfinder`

Likely layout:

- compact editing toolbox or palette
- grouped track-construction button cluster
- camera/control cluster adjacent to editing tools
- optional ride-detail button embedded in the same workspace

Confidence:

- data: high
- components: high
- layout: medium-high

### Patrol / staff-area overlay family

Confirmed data:

- executable strings:
  - `Selected lobby area is %i...`
  - `*** I'm inside my patrol area but can't get anywhere else within it! ***`
  - `Could not find or reach a destination in the patrol area`
- many per-staff-type call/dispatch texts:
  - `Call cleaner`
  - `Call engineer`
  - `Call guard for first aid`
  - `Call guard for discipline`
  - `Call gardener`

Confirmed components:

- area/locator visuals:
  - `patrolarea`
  - `locator`
- guard/selection helpers likely reused:
  - `highlight`
  - `gizmojoin`

Likely layout:

- this appears more like an in-world overlay/editor mode than a centered screen
- likely a temporary selection/paint overlay for defining patrol or service areas
- may be paired with a compact action/control panel rather than a full dialog

Confidence:

- data: medium-high
- components: medium-high
- layout: medium

### Shared object-preview / thumbnail widget family

Confirmed components:

- `objectim`
  with multiple texture variants `objectim1..5`
- `varibox`
- `slideboxh`
- `slideboxh2`
- `slideboxh3`
- `i_boxtick`
- `gtick`
- `tab_text`
- `LOLIGHT`

Inference:

- These look like reusable presentation widgets for:
  - object thumbnails/previews
  - boxed status or selection states
  - slide-style value containers
  - labeled tab headers or row headers

Likely usage:

- attraction/business item detail panes
- research/training/objective utility dialogs
- utility/file dialogs needing boxed selection or preview rows

Confidence:

- components: high
- usage mapping: low-medium

### Shared utility widget taxonomy

This section captures several recurring UI widget families that appear across the extracted
manifest but do not belong cleanly to just one top-level screen. They are still useful for
reconstruction because they constrain what kinds of subpanels the original game likely built.

#### Toggle / confirmation / action button family

Confirmed components:

- standard action buttons:
  - `b_okay`
  - `b_cancel`
  - `b_close`
  - `b_delete`
  - `b_delall`
  - `b_play`
  - `b_help`
  - `b_pick`
  - `b_select`
  - `b_skip`
  - `b_fire`
  - `b_goto`
  - `b_train`
- alternate/secondary actions:
  - `b_options`
  - `b_options2`
  - `b_replay`
  - `mb_cancel`
- toggle families:
  - `b_toggle*`
  - `checkbox`
  - `checkbox2`
  - `i_boxtick`
  - `gtick`

Inference:

- The original UI clearly distinguishes between:
  - primary action buttons
  - modal/secondary confirmation buttons
  - persistent toggle controls
- These button families are likely reused across options, file dialogs, finance controls, and
  many focused management subpanels.

#### Increment / scroller / combo control family

Confirmed components:

- increment/decrement controls:
  - `b_plus`
  - `b_minus`
  - `b_updown`
- arrows / scrollers:
  - `b_ardown`
  - `b_arleft`
  - `b_arright`
  - `b_arup`
  - `b_hscroller`
  - `b_vscrollup`
  - `b_vscrolldn`
  - `b_vscroller`
- combo/dropdown family:
  - `b_combo`
  - `b_combo2`
  - `b_combos`
- backing primitives:
  - `!slider`
  - `!optionbox`
  - `slideboxh`
  - `slideboxh2`
  - `slideboxh3`

Inference:

- These components likely form the basis for:
  - options/settings controls
  - finance/wage adjustments
  - list navigation and scrollers
  - compact numeric steppers or mode selectors

#### File / page / tab utility family

Confirmed components:

- `filebox`
- `filebut`
- `filebutok`
- `filepage`
- `filetab`
- `tab_text`

Confirmed UI-text support:

- save/load/new-save/player-selection strings
- postcard/address-book strings
- `TPi Personnel File`

Inference:

- This family likely underpins:
  - save/load dialogs
  - player/profile selection
  - email/postcard utilities
  - any page-like utility dialog that needs titled file-style rows/tabs

#### Decorative frame / lowlight / emphasis family

Confirmed components:

- `!frame`
- `!f_plain`
- `!window`
- `!window_s`
- `LOLIGHT`
- `highlight`
- `graphlight`
- `chev`
- `varibox`

Confirmed runtime helpers:

- `UI_CreateLoLightPanel`
- `UI_CreateRandomLoLightRoot`
- `UIWidget_SetLoLightVisual`

Inference:

- The original UI likely uses several layers of decorative emphasis:
  - main shell frame
  - lowlight/secondary framed labels
  - highlight strips or focused-row emphasis
  - compact boxed-value/readout containers

#### Map / navigation control family

Confirmed components:

- `mapgizmo`
- `mappad`
- `atmapgizmo`
- `atmaplogo`
- `locator`
- `comp`
- `comp_rotatel`
- `comp_rotater`
- `comp_zoomin`
- `comp_zoomout`
- `compgiz`
- `compgizn`
- `compgizn2`

Inference:

- This family likely serves more than one branch:
  - 2D map navigation
  - attract/ATM map presentation
  - camera/postcard capture controls
- It is probably a reusable navigation/control cluster rather than a single dedicated screen.

### Weather / climate overlay family

Confirmed components:

- weather icons/primitives:
  - `clim_rain`
  - `clim_snow`
  - `clim_storm`
  - `clim_sun`
- supporting textures:
  - `clim_rainm/p`
  - `clim_snowm/p`
  - `clim_stormm/p`
  - `clim_sunm/p`
- additional environment/status visual:
  - `heatwave`

Confirmed evidence:

- `Game.exe` includes weather-related strings and generic weather asset packs.
- `OGData/Data/generic/weather/qickload.txt` and `.../sweather/qickload.txt` contain
  precipitation/lightning assets, confirming a parallel effects-side weather system.

Likely layout:

- compact always-on HUD/status element rather than a standalone full screen
- may appear near date/season/time widgets

Confidence:

- components: high
- layout: medium

### ATM / attract-mode family

Confirmed data / flow:

- decompiled screen handlers:
  - `Screen_ATMInit`
  - `Screen_ATMLoop`
  - `Screen_ATMExit`
- supporting executable/runtime names:
  - `ATM_Init`
  - `ATM_Update`
  - `ATM_IsActive`
  - `ATM_Cleanup`
- related camera/idle-tour notes already referenced elsewhere in the doc

Confirmed components:

- attract/map presentation assets strongly suggest reuse here:
  - `atmapgizmo`
  - `atmaplogo`
  - `mappad`
  - `viewfinder`
  - `comp*`

Likely layout:

- not a normal management dialog
- likely an attract/idle presentation mode with minimal UI chrome
- camera-tour presentation plus optional compact overlay widgets

Confidence:

- data: high
- components: medium
- layout: medium

### Intro / movie screen family

Confirmed data / flow:

- decompiled screen handlers:
  - `Screen_IntroMovieStart`
  - `Screen_IntroMovieWait`
  - `Screen_ParkMovieStart`
  - `Screen_ParkMovieWait`
- movie helpers:
  - `Movie_PlayIntro`
  - `Movie_PlayParkTheme`
  - `Movie_StopCurrent`

Strict conclusion:

- These are real screen states in the executable, even if they are not "UI dialogs" in the same
  sense as park/staff/visitor screens.

Likely layout:

- fullscreen video/movie presentation
- little or no standard widget composition
- transition-only overlays at most

Confidence:

- data: high
- layout: high

### Online / postcard gating family

Confirmed data:

- executable strings:
  - `online.sam`
  - `onlineoverride.sam`
  - `ONLINELIST: Getting park in world by player name`
- UI text:
  - `You need to go online to send postcards. Would you like to go online now?`
  - `Go Online`
- screen-state note from dispatch/global documentation:
  - screen `0xb` is an online-error branch in the broader screen table

Confirmed components:

- localized modal prompt helpers:
  - `UI_ShowPromptDialogA`
  - `UI_ShowPromptDialogB`
  - `UI_ShowLocalizedModalDialog`
- postcard/message utility widgets likely reused

Likely layout:

- centered modal prompts and transition/error screens
- online/send gating layered over postcard or broader session flows

Confidence:

- data: medium-high
- components: medium
- layout: medium

### Localized advisor variant family

Confirmed data:

- executable strings:
  - `advisor_wat.md2`
  - `advisor_ara.md2`
  - `advisor_sci.md2`
  - `GlobalAdvisor`
  - `LocalAdvisor`

Confirmed components:

- advisor mesh family:
  - `advisor`
  - `advisorm1..advisorm15`
- likely shared presentation helpers:
  - `face`
  - `logo`
  - `hplogo`

Inference:

- The advisor is not a single static actor; the executable appears to support
  scenario/theme-specific advisor variants.

Likely layout:

- same overall advisor presentation region
- alternate model/animation set per world/theme/context

Confidence:

- data: high
- components: high
- layout: medium

Confidence:

- data: high
- components: high
- layout: low-medium

### Email postcard / outbox family

Confirmed data:

- `Send Email Postcard`
- `You need to go online to send postcards. Would you like to go online now?`
- `A postcard from Theme Park Inc!`
- `Unsent Email Postcards`
- `Sending email postcards, please wait...`
- `SENDING POSTCARDS`
- `You have postcards in your outbox, waiting to be sent.`
- `Go Online`

Confirmed components:

- postcard-related executable/data assets:
  - `Data\\postcard`
  - `postcard.jpg`
  - `blankpostcard.jpg`
  - `hpcameratext.tga`
  - `legal.tga`
  - `frank.tga`
  - `stamp.tga`
  - `tpwlogo.tga`
  - `hplogo.tga`
- shared UI components likely involved:
  - `filebox`
  - `filepage`
  - `filetab`
  - `b_okay`
  - `b_cancel`
  - `b_play`

Likely layout:

- postcard preview or compose region
- recipient/message metadata region
- outbox/list region for unsent postcards
- action row for send / cancel / go online

Confidence:

- data: high
- components: medium-high
- layout: medium

### Email address book family

Confirmed data:

- `Type the email address(es) here`
- `Email Address Book`
- `Stored Addresses`
- `Add New Email Address`
- `Email address :`
- `Edit Email Address`
- `Invalid email address(es) in the recipients field`

Confirmed components:

- address-book specific buttons:
  - `b_addressbk`
  - `b_adresadd`
  - `b_adresdel`
  - `b_adresedit`
- generic utility widgets:
  - `filebox`
  - `filepage`
  - `filetab`
  - `!list` / `!listnarrow`
  - `!cbut`

Likely layout:

- recipient-entry field region
- stored-address list pane
- add/edit/delete action button cluster
- address-book modal or nested utility page

Confidence:

- data: high
- components: high
- layout: medium-high

### Save / load / file-dialog family

Confirmed data:

- `Load A Game`
- `Load Game`
- `Save Game`
- `Save name`
- `New Save`
- `Delete Savegame`
- `Are you sure you want to delete this savegame?`
- `FILE ALREADY EXISTS`
- `SELECT A NEW PLAYER`
- `TPi Personnel File`

Confirmed components:

- file/dialog widgets:
  - `filebox`
  - `filebut`
  - `filebutok`
  - `filepage`
  - `filetab`
- generic modal/dialog controls:
  - `b_okay`
  - `b_cancel`
  - `b_close`
  - `b_delete`
  - `b_delall`

Likely layout:

- saved-file list pane
- filename/details entry region
- confirm/delete/new-save button row
- centered modal shell or utility dialog shell

Confidence:

- data: high
- components: high
- layout: medium-high

### Camera / postcard capture settings family

Confirmed data:

- `Camera Rotation`
- `Camera Scrolling`
- `Camera Mode`

Confirmed components:

- camera/view widgets:
  - `viewfinder`
  - `firstperson`
  - `comp`
  - `comp_rotatel`
  - `comp_rotater`
  - `comp_zoomin`
  - `comp_zoomout`
- postcard/camera support assets from executable strings:
  - `postcard`
  - `camera`

Likely layout:

- focused control panel or overlay
- camera mode/toggle rows
- directional/zoom control cluster
- optional capture/preview viewport context

Confidence:

- data: medium
- components: high
- layout: medium

### Options / configuration family

Confirmed data:

- executable-side builder family:
  - `OptionsDialog_Build`
  - `Options_PageABuild`
  - `Options_PageBBuild`
  - `Options_PageCBuild`
  - `Options_TabsHandleSelection`
- confirmed behavior notes from decomp index:
  - page-A uses radio/slider-backed display controls
  - page-B uses four percentage-style sliders
  - page-C uses gameplay controls and a bounded `10..400` slider
- related localized/system strings in `UITEXT` neighborhood:
  - `Theme Park Inc. has automatically selected your secondary video card.`
  - `Theme Park Inc. must now alter its configuration files. Please wait...`
  - `You need to quit and restart Theme Park Inc. for your changes to be effective.`

Confirmed components:

- centered dialog shell helpers:
  - `UI_CreateCenteredDialogShell`
  - `UI_ShowLocalizedModalDialog`
- generic control primitives:
  - `!tablist`
  - `!slider`
  - `!optionbox`
  - `checkbox`
  - `checkbox2`
  - `!cbut`

Likely layout:

- centered modal shell
- top tab strip with three pages
- one swapped content area per page
- grouped controls within each page
- apply/restart/info prompt overlay when needed

Confidence:

- data: high
- components: high
- layout: high

### Player / profile switch family

Confirmed data:

- `SELECT A NEW PLAYER`
- `Are you sure you want to quit this game and select a new player?`
- `TPi Personnel File`

Confirmed components:

- utility/file widgets likely reused:
  - `filebox`
  - `filepage`
  - `filetab`
- generic dialog controls:
  - `b_okay`
  - `b_cancel`
  - `b_close`

Likely layout:

- centered utility dialog or selector screen
- current player/profile list or file region
- confirm/cancel action row

Confidence:

- data: medium-high
- components: medium
- layout: medium

### Generic modal prompt / warning family

Confirmed data:

- decomp-indexed helpers:
  - `UI_ShowPromptDialogA`
  - `UI_ShowPromptDialogB`
  - `UI_ShowLocalizedModalDialog`
- visible prompt-style text families across `UITEXT.str` include:
  - delete confirmations
  - file exists warnings
  - restart/configuration prompts
  - online/postcard prompts

Confirmed components:

- centered modal presenter path
- `0x1a8` dialog skin object
- generic shell/button primitives:
  - `!window` / `!window_s`
  - `!cbut`
  - `mb_cancel`
  - `b_okay`
  - `b_cancel`

Likely layout:

- centered framed popup
- localized message text block
- short confirm/cancel button row

Confidence:

- data: high
- components: high
- layout: high

## Current Godot Runtime Mapping

The current OpenTP runtime does not yet mirror the original screen-state machine one-to-one, but
the in-game UI structure is now clear enough to map the implemented Godot layers against the
decompiled executable model:

| Godot runtime node | Current role | Closest original-system analogue |
|--------------------|--------------|----------------------------------|
| `Main` | Boots level/runtime systems, then instantiates the selected game UI style | startup + post-init path before the active gameplay/dialog screen takes over |
| `GameUiRoot` | Switches between `ThemeParkInc` and `ThemeParkWorld` UI trees | high-level screen-family selector |
| `IncUi` | Root coordinator for the implemented TPI in-game UI | current approximation of gameplay HUD/dialog composition |
| `IncBuildLayer` | Bottom build bar plus attract/build dialog | gameplay toolbar + build/catalog dialog layer |
| `IncHudOverlay` | Tool palette, status, compass/date overlay | always-on gameplay HUD widgets |
| `IncAttractDialog` | Tabbed build catalog with 3-D preview | dialog/menu family built from primitive-backed widgets in the original game |
| `IncParkWindow` subclasses | Staff, training, finance, park, visitor and map windows with the original strings and OpenTPI layouts ([runtime](../projects/godot-runtime.md#management-windows)) | the screen families inventoried above; their native layouts are not ported |
| `ThemeParkWorldUi` | Placeholder only; logs a stub message | no real runtime equivalent yet |

Observed current status in code:

- `scripts/Runtime/UI/General/GameUiRoot.cs` selects `ThemeParkInc` vs `ThemeParkWorld` at runtime.
- `scripts/Runtime/UI/Inc/IncUi.cs` is the only fully wired in-game UI entrypoint today.
- `scripts/Runtime/UI/World/ThemeParkWorldUi.cs` is still a placeholder and does not yet recreate
  the Theme Park World-specific UI flow.

Implication:

- OpenTP's current in-game UI work is converging on the same broad shape as the original
  executable findings: code-built UI composition with reusable art/widget assets, rather than a
  declarative external layout format.
- The biggest remaining runtime/UI gap is not primitive loading; it is recreating the missing
  screen/dialog families and the TPW-specific branch.

---

## Park Awards window — full decompile (2026-04-26)

### Proven findings

**Entry chain** (confirmed via xrefs):
```
0x0054f795 [wider dispatcher]
  -> 0x00407fa4  thunk → ParkAwards_Ctor  (0x00562500)
```

**Constructor: `ParkAwards_Ctor` (thunk at `0x00407fa4`, target `0x00562500`)**

- Singleton guarded by `DAT_00a64bac` (zero = not open; set to dialog-object on open).
- Dialog object created by `UI_LoadLayoutBlob(&DAT_009c0140, &LAB_004065f0)` (`0x0084dea0`):
  - `DAT_009c0140` = binary layout blob (slot table, see below).
  - `LAB_004065f0` = jump table whose entry 0 targets `ParkAwards_EventHandler`.
  - `UI_LoadLayoutBlob` calls `UI_ParseWidgetTree` (`0x0084deea`) to deserialize the opcode
    stream, then `UI_Window_SetEventHandler` (`0x0084c63f`) to store the jump table pointer at
    `window_obj+0x114`. **No 3D SubViewport or MD2 setup** — pure 2D widget tree.
- Programmatically creates **8 text label widgets** in slots `0x36bb`–`0x36c2`, one per award.
  Each label: size `0x1a8` bytes, white color `(0xff,0xff,0xff,0xff)`, font args `(6,3)`,
  text from `thunk_FUN_00500f60(text_id, 0)`.
- Calls `ParkAwards_RefreshRowVisibility` (`0x00562260`).
- Calls `ParkAwards_PositionHighlight` (thunk `0x00408369`, target `0x00561c10`).

**Award text IDs** (confirmed from UITEXT.str BFST decode):

| Slot    | Text ID | Award name               |
|---------|---------|--------------------------|
| 0x36bb  | 0x1c5   | Highest Coaster          |
| 0x36bc  | 0x1c6   | Fastest Coaster          |
| 0x36bd  | 0x1c7   | Cleanest Park            |
| 0x36be  | 0x1c8   | Most Decoration          |
| 0x36bf  | 0x1c9   | Best Security            |
| 0x36c0  | 0x1ca   | Best Staff Training      |
| 0x36c1  | 0x1cb   | Fastest Go-kart Track    |
| 0x36c2  | 0x1cc   | Longest Water Ride       |

Title bar prefix: text ID `0x1c4` = `"Park Awards - "` (suffix unresolved).

**Layout blob `DAT_009c0140`** — 2048×1536 virtual coordinate space (÷2 ≈ design pixels):

| Slot    | x1   | y1   | x2   | y2   | w    | h    | Role                          |
|---------|------|------|------|------|------|------|-------------------------------|
| 0x36b0  | 359  | 235  | 1979 | 1121 | 1620 | 886  | Window backdrop               |
| 0x36b1  | 1839 | 243  | 1922 | 326  | 83   | 83   | Close button                  |
| 0x36b2  | 418  | 369  | 1809 | 1065 | 1391 | 696  | Root content container        |
| 0x36b3  | 543  | 465  | 697  | 695  | 154  | 230  | Award icon, row 0 col 0       |
| 0x36b4  | 874  | 465  | 1027 | 695  | 153  | 230  | Award icon, row 0 col 1       |
| 0x36b5  | 1204 | 465  | 1357 | 695  | 153  | 230  | Award icon, row 0 col 2       |
| 0x36b6  | 1535 | 465  | 1688 | 695  | 153  | 230  | Award icon, row 0 col 3       |
| 0x36b7  | 543  | 793  | 697  | 1023 | 154  | 230  | Award icon, row 1 col 0       |
| 0x36b8  | 874  | 793  | 1027 | 1023 | 153  | 230  | Award icon, row 1 col 1       |
| 0x36b9  | 1204 | 793  | 1357 | 1023 | 153  | 230  | Award icon, row 1 col 2       |
| 0x36ba  | 1535 | 793  | 1688 | 1023 | 153  | 230  | Award icon, row 1 col 3       |
| 0x36bb  | 465  | 410  | 775  | 455  | 310  | 45   | Award name label, award 0     |
| 0x36bc  | 796  | 410  | 1106 | 455  | 310  | 45   | Award name label, award 1     |
| 0x36bd  | 1126 | 410  | 1436 | 455  | 310  | 45   | Award name label, award 2     |
| 0x36be  | 1456 | 410  | 1766 | 455  | 310  | 45   | Award name label, award 3     |
| 0x36bf  | 465  | 738  | 775  | 783  | 310  | 45   | Award name label, award 4     |
| 0x36c0  | 796  | 738  | 1106 | 783  | 310  | 45   | Award name label, award 5     |
| 0x36c1  | 1126 | 738  | 1436 | 783  | 310  | 45   | Award name label, award 6     |
| 0x36c2  | 1456 | 738  | 1766 | 783  | 310  | 45   | Award name label, award 7     |
| 0x36c3  | 458  | 247  | 1530 | 327  | 1072 | 80   | Title bar                     |
| 0x36c4  | −105 | 473  | 303  | 883  | 408  | 410  | Selection highlight (moveable)|
| 0x36c5  | 1749 | 243  | 1833 | 326  | 84   | 83   | Help button                   |
| 0xFFFE  | 1832 | 963  | 1934 | 1065 | 102  | 102  | Click→close trigger           |

Grid: **4 columns × 2 rows**. Column pitch ≈330 virt. Row pitch ≈328 virt.
Name labels sit 10 virt units above icon top (label bottom=455/783; icon top=465/793).

**Blob asset bindings** (confirmed from `FUN_0084ffb6(name, 0x2f)` hash function + `ui.wad` strings):

| Slot    | Hash         | Asset name    | Source in ui.wad                           |
|---------|-------------|---------------|--------------------------------------------|
| 0x36b0  | 0xd16beb4f  | `!window`     | window primitive (loaded via FUN_005082d0) |
| 0x36b1  | 0x5a3605ad  | unknown       | close button primitive (unresolved)        |
| 0x36b2  | 0x9b7c3c40  | `!frame`      | frame primitive (loaded via FUN_005082d0)  |
| 0x36b3–0x36ba | 0x27201fb1 | `award`  | `award.MD2` + `award01.fsh`–`award08.fsh` |
| 0x36c4  | 0xd1546b14  | `awardglow`   | `awardglow.MD2` + `awardglow1–3.fsh`      |
| 0x36c5  | 0x15dbf428  | unknown       | help button primitive (unresolved)         |
| 0xFFFE  | 0x78578961  | unknown       | close-trigger overlay (unresolved)         |

Icon slots 0x36b3–0x36ba: all bind the **same `award.MD2` model** (same hash). Per-award
differentiation comes only from the text label above each slot. All 8 texture variants
(`award01.fsh`–`award08.fsh`) are present but there is no per-slot texture-swap code in
the constructor. The awards dialog shows a generic award certificate model; the specific
award type is conveyed by text only.

Highlight slot 0x36c4: `awardglow.MD2` with `awardglow1–3.fsh` 3-frame glow cycle.

**`ParkAwards_RefreshRowVisibility` (`0x00562260`)**

For each of 8 row slots (0x36b3–0x36ba): calls `vtable+0x20(index)` to bind the award index
to the icon widget, calls `thunk_FUN_007508a0(index)` to read earned state
(`*(award_obj + 0x20 + index)`), calls `FUN_0084baf3(0 or 1)` to set visibility.

**`ParkAwards_PositionHighlight` (`0x00408369`, target `0x00561c10`)**

Reads `DAT_009c04a4` (0–7 = selected index). Maps to row slot 0x36b3+index. Gets bounding
center, moves highlight widget (0x36c4) there. Animation: 2-frame glow; frame 0 held for
3000ms then hidden. Timer via `FUN_0084c7ee` / `FUN_00850d5c`.

**`ParkAwards_EventHandler` (`0x00561e60`)** — jump-table entry 0 at `0x004065f0`

| event | behavior |
|-------|----------|
| 5     | open: set active mode |
| 0x14  | close: DAT_00a64bac=0, DAT_009c04a4=-1 |
| 0x15  | init: format title "Park Awards - [park_entity]" (text 0x1c4) → slot 0x36c3 |
| 0x1e  | frame tick: RefreshRowVisibility + highlight animation |
| 0x100 | click: slot 0xFFFE or 0x36b1 → close; slot 0x36c5 → help |

**`ParkAwards_EvaluateCriteria` (`0x00606be0`)**

Evaluates 8 award criteria each game tick. Calls `ParkAwards_NotifyAwarded(index, level)` for
newly-earned awards and prints `"You have %d total Park Awards"` (literal at `0x009cf974`).
Thresholds at `DAT_00a028bc`–`DAT_00a028e0`.

**`ParkAwards_EventHandler` (`0x00561e60`) — full event map:**

| Event | Action |
|-------|--------|
| 5 (open) | `FUN_0085049f(window, 4, 0, 0)`; `thunk_FUN_00503b40(0x1b5)` (status bar reset) |
| 0x14 (close) | `DAT_00a64bac=0`; `DAT_009c04a4=-1`; `thunk_FUN_00503b40(0x1b5)` |
| 0x15 (init) | Format title into slot 0x36c3: text ID 0x1c4 + park entity name from `(&DAT_00aa18b0)[*(ushort*)(ParkMap+0x1eab66)*5]` via `thunk_FUN_00502750` |
| 0x1e (tick) | `ParkAwards_RefreshRowVisibility()`; glow animation on 0x36c4: 3-frame ping-pong 0→1→2→1→0 at 60ms/frame (FUN_0084c7ee(0, time+0x3c)); hide after 3000ms at frame 0 |
| 0x100 (click) | `param_3==-2 or 0x36b1` → close; `param_3==0x36c5` → `thunk_FUN_00503a40(0x1b5)` (help) |

`thunk_FUN_00503b40(0x1b5)`: status bar reset to text ID `0x1b5 = "Very Poor"` (default no-tooltip state).

### Unresolved

1. **Icon assets (confirmed)**: slots 0x36b3–0x36ba, hash `0x27201fb1` = asset name `"award"`
   (hash fn `FUN_0084ffb6(name, 0x2f)` confirmed). In `ui.wad`: `award.MD2` (the model) +
   `award01.fsh`–`award08.fsh` (per-award texture swaps, index+1). All 8 slots use the same
   model; award identity conveyed by text label only. Needs MD2 SubViewport to render.
2. **Highlight glow (confirmed)**: slot 0x36c4, hash `0xd1546b14` = asset name `"awardglow"`.
   In `ui.wad`: `awardglow.MD2` + `awardglow1.fsh`–`awardglow3.fsh` (3-frame animation).
   Glow cycle (FUN_0084c7ee / FUN_00850d5c) + 3000ms timeout unimplemented.
3. **No 3D SubViewport wrapper** (confirmed): `UI_LoadLayoutBlob` (`0x0084dea0`) is the layout blob
   deserializer — no dedicated SubViewport setup call. The MD2 models are embedded directly in
   type-6 image widget slots via the standard widget tree.
3. **Title suffix**: park-entity derivation in event 0x15 unresolved.
4. **`thunk_FUN_00503ad0(0x1b5)`**: open/close side-effect unclear; text ID 0x1b5 = "Very Poor".
5. **Slot 0xFFFE**: visual role unknown (acts as close trigger only).

### Runtime implementation

`scripts/Runtime/UI/Inc/Windows/IncParkAwardsDialog.cs`:
- Grid layout, all 8 award names, row visibility toggle, selection highlight positioning
- Glow animation: 3-frame ping-pong at 60ms/frame, 3000ms timeout (ColorRect alpha stub)
- Title: "Park Awards - [parkName]" via `Init(scale, isAwardEarned, parkName)` parameter
- All button asset names resolved: b_close (0x36b1), b_help (0x36c5), b_cancel (0xFFFE)
- STUB: icon slots are empty PanelContainers pending award.MD2 SubViewport renderer
- STUB: highlight is ColorRect pending awardglow.MD2 + texture-swap SubViewport renderer
