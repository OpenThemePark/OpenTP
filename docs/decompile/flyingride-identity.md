---
title: TOUR attraction identity and separate lobby visuals
summary: Shipped scripts, supplemental models and localization identify tour attractions, not visitor-arrival aircraft or floating gameplay islands.
kind: reference
status: active
audience: both
last_verified: 2026-11-07
source_paths:
  - OGData/Game.exe
  - OGData/Data/levels/science/rides/tourride.wad
  - OGData/Data/levels/water/rides/TourRide.wad
  - OGData/Data/levels/arabian/rides/tourride.wad
  - OGData/Data/Language/English/OBJECT_NAMES.str
  - OGData/Data/lobby.wad
related:
  - subsystem-flyingride.md
  - flyingride-rea-movement.md
  - flyingride-rea-lifecycle.md
---

# What TOUR actually controls

The historical analyst labels `FlyingRide` and `IslandSim` do not mean that
floating islands are park attractions. Two previously conflated systems are
now separated by shipped source records and executable call chains:

1. **TOUR opcode 53** creates the 0x122c-byte tour-flight simulation.
2. **ISLAND/FLYINGMESH text directives** create 0x74-byte visual entities and
   0x5c-byte meshes for the lobby scenes, including butterflies and bats.

## Proven current English fallback identities

| Theme | Ride ID | English fallback name | Supplemental logical ID / model |
|---|---:|---|---|
| science | 1170 | High Flyer | 1171 / plane.MD2 |
| water | 2170 | Pelican Airways | 2171 / bird.MD2 |
| arabian | 3170 | Flight Of The Phoenix | 3171 / bird.MD2 |

Each package contains its SAM, `TourRide.RSE`, and the explicitly referenced
supplemental model. All three create with `TOUR 1,0`. SAM names and RSE debug
strings are not reliable UI names: science's SAM says `Meka Bird`, while the
executable's localization indices select `High` and `Flyer`.

### Source-to-runtime chain

- `005de610` builds the RSE path and `006aec50` binds its ride context.
- VM `006a73a0` dispatches opcode 53 through `006a741f`, table cell
  `006ab6c4`, and block `006a9464`.
- `006a9548 → 0040941c → 006b1f40` creates the simulation; `006a9550`
  stores its table index at context `+0x9c`.
- The SAM `SupplementalMeshes[0].FileName` is stored at config `+0x34c`.
  `0043d890 → 004c2e20` loads it, assigns logical ID `rideID+1`, and stores
  its dynamic template index at config `+0x610`.
- `006b2080 → 0043c700 → config+0x610 → 004c3710` instantiates that model.
  This is not a same-WAD filename coincidence.
- `0043c8a0 → 0043e6b0` resolves English fallback names using 16-byte records
  at `009a9118` and `OBJECT_NAMES` table 1022. Specific records:
  `009a9168=[1170,12,13,0]`, `009a9728=[2170,164,165,24]`,
  `009a9fc8=[3170,407,408,45]`. Custom-name overrides can supersede them.

Logical asset IDs, dynamic template indices, ride entity slots and simulation
table indices are separate identifiers.

## Corpus coverage and limits

The format-aware scan indexed **630 readable WADs / 26,862 records**, decoded
**618 RSE programs**, and found **7 TOUR-bearing programs / 133 TOUR instructions**.
All seven creators use variant zero. Four additional legacy theme packages have
TOUR assets; their presence does not establish seven playable Inc attractions,
and current executable localization IDs must not be applied to those old themes.

The **24 visitor-transport scripts**, including **5 seaplane scripts**, contain
**zero TOUR instructions**. This separates the proven TOUR creator scripts from
visitor-arrival scripts; it does not deny that a user's session shows only
arrival aircraft. No original save/session replay establishes which attractions
are unlocked or visible there. This investigation proves Inc shipped-artifact
identity, not Theme Park World runtime behavior.

## Durable evidence

The full identity investigation was copied out of scratch storage, with the
compact ledger read back and hash-verified:

`/home/bazzite/Documents/repos/OpenTPI-rea-identity-20261107/`

It contains `REPORT.md`, `identity-evidence.json`, archive records and decoded
scripts, localization/schema records, original-PE corroboration, scan scripts,
and 49 REA Evidence references with supporting dossiers/bundles.

Ledger SHA-256:
`682ab768780663ab191183ee44fd0957b7c4346dc2a4cbd7b98afb5be571f0c4`.
Original PE SHA-256:
`6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7`.

REA's existing project omitted the VM interior dispatch block and some tiny
getters; precise PE disassembly and REA-read table bytes cover those documented
gaps. The canonical executable and Ghidra project were not modified.
