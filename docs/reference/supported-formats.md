---
title: Supported Formats
summary: Canonical support matrix for file formats, parser coverage, runtime usage, and FileTools preview support.
kind: reference
status: active
audience: both
last_verified: 2026-04-08
source_paths:
  - source/OpenTWI.Files
  - source/OpenTWI.FileTools
  - scripts/Runtime
related:
  - ../formats/render-assets.md
  - ../formats/particle-assets.md
  - ../formats/sam.md
  - ../formats/sound-assets.md
  - ../formats/sign-definition.md
  - ../formats/sprite-terrain-save.md
---

# Supported Formats

Status labels:

- `Implemented` means parser support exists and is actively wired to at least one consumer.
- `Partial` means some parsing or runtime/viewer integration exists, but coverage is incomplete.
- `Not started` means there is no maintained parser in this repo yet.

| Extension / Magic | Family | Parser Location | Runtime Usage | FileTools Support | Status | Verification Source | Open Gaps |
|---|---|---|---|---|---|---|---|
| `.wad` / `DWFB` | Archive | `source/OpenTWI.Files/Formats/Archive/WadArchive.cs` | Godot loader and FileTools navigation | Tree browsing | Implemented | code + active loader usage | None called out in active docs |
| `.fsh` / `SHPI` | Image / texture | `source/OpenTWI.Files/Formats/Image/TextureFile.cs` | Godot materials and FileTools previews | Image preview | Implemented | code + FileTools routing | Some texture families still need higher-level semantic docs |
| `.wct` | Image / terrain texture | `TextureFile.cs` | Not wired into current terrain recreation | Image preview | Partial | code + archive notes | Original terrain usage not fully reconstructed |
| `.md2` | Model | `source/OpenTWI.Files/Formats/Model/ModelFile.cs` | Main mesh loading path | Mesh preview | Implemented | code + runtime usage | Compact-animation behavior is documented separately |
| compact `.MD2` companion | Animation companion | `ModelFile.CompactAnimation.cs` | Compact terrain/object animation binding | Indirect via mesh and animation previews | Partial | code + `LevelLoader` partials | Full coverage across all asset variants is not claimed |
| `.hmp` | Animation state data | `source/OpenTWI.Files/Formats/VM/HmpFile.cs` | `HmpAnimator` | Text preview | Implemented | code + FileTools routing | Full authoring/editing flow is absent |
| `.rse` | Ride script bytecode | `source/OpenTWI.Files/Formats/VM/RseFile.cs` | `GodotRideVM` | Text preview | Implemented | code + runtime wiring | Opcode coverage still depends on reverse-engineering knowledge |
| `.sam` | Settings / object definition | `source/OpenTWI.Files/Formats/String/SAMParser.cs` plus `scripts/Runtime/Data/SamLoader.cs` | Loader input for objects, levels, missions | Raw text preview | Implemented | code + loader usage | Canonical key catalog still incomplete for unknown keys |
| `.str` / `BFST` | Localized strings | `source/OpenTWI.Files/Formats/String/BFSTReader.cs` | Utility / viewer use | Text preview | Implemented | code | Runtime localization integration is not a headline path yet |
| `.sdt` | Sound archive | `source/OpenTWI.Files/Formats/Archive/SDTArchive.cs` | `MusicPlayer` for sequential level music playback | Track list and export | Implemented | code + MusicPlayer runtime wiring | Music progression tied to player movement not yet implemented; currently plays by alphabetical track order |
| `*BANK.map` / `01 2C 61 E9` | Sound category mapping | `source/OpenTWI.Files/Formats/Sound/SoundCatBankFile.cs` | Not yet active in runtime | Text preview | Implemented | code + FileTools routing | Higher-level sound system integration is still thin |
| `*SFX.map` / `00 2C 61 E9` | Sound category mapping | `source/OpenTWI.Files/Formats/Sound/SoundCatSfxFile.cs` | Not yet active in runtime | Text preview | Implemented | code + FileTools routing | Spatial/runtime linkage remains limited |
| `MBToUni.dat` / `BFMU` | Encoding table | `source/OpenTWI.Files/Formats/String/BFMUReader.cs` | Utility / viewer use | Text preview | Implemented | code + FileTools routing | Full localization pipeline usage is not documented as complete |
| `.tpc` | Sprite / peep frames | `source/OpenTWI.Files/Formats/Sprite/TPCFile.cs` | Not active in Godot runtime | No dedicated FileTools viewer yet | Implemented | parser exists | FileTools and runtime rendering are still missing |
| `.fpc` | Sprite / floor frames | `source/OpenTWI.Files/Formats/Sprite/FPCFile.cs` | Not active in Godot runtime | No dedicated FileTools viewer yet | Implemented | parser exists | FileTools and runtime rendering are still missing |
| `.esp` / `ESP_FILE2.00` | Sprite / animation | `source/OpenTWI.Files/Formats/Sprite/ESPFile.cs` | Not active in runtime | No dedicated FileTools viewer yet | Partial | parser exists + archive notes | Animation table and full semantics remain incomplete |
| `.sgn` / `0x65` | Sign definition | `source/OpenTWI.Files/Formats/Sign/SgnFile.cs` | `LevelLoader.SignLoader` and `SignTextRenderer` | Text preview | Partial | code + runtime usage | Full sign text parity is not finished |
| `.tpws`, `.tpwi`, `.lays` | Save data | `source/OpenTWI.Files/Formats/Save/TpwsSaveFile.cs` | Utility loading; save editing candidate fields in FileTools | Structured preview | Implemented | code + FileTools routing | Save coverage is structured but not claimed complete |
| `.gms` | Global/profile save data | `source/OpenTWI.Files/Formats/Save/GmsFile.cs` | Reverse-engineering support only | Structured inspection preview | Partial | code + sample save comparisons | Field semantics are still mostly unknown; current parser exposes markers, ASCII strings, and the front record table |
| `base.map` / `TP2M` | Tile map | `scripts/Runtime/Data/TileGrid.cs` | Floor classification and bounds | Map preview | Implemented | code + runtime usage | Semantic coverage of every byte value is still evolving |
| `.lnd` | Terrain generation | No dedicated maintained parser beyond limited handling | Placeholder terrain color only | None | Partial | archive notes + runtime comments | Full decode and procedural ground recreation missing |
| `.bf4` / `F4FB` | Bullfrog font | None | Required for full sign/font parity | None | Not started | archive notes only | Parser and integration missing |
| `.cos` | Coaster data | None | None | None | Not started | archive notes only | Parser missing |
| `.tgq` | Video | None | None | None | Not started | archive notes only | Conversion or playback tooling missing |
| `.plb` | Particle library | `source/OpenTWI.Files/Formats/Particle/PlbFile.cs` | None | Text preview | Implemented | code + `Tp2.plb` validation | Scalar/control field semantics still largely unnamed; runtime particle playback missing |
| `.mtr` | Material | None | None | None | Not started | archive notes only | Format still unknown |
| `.omp` / `OBJ_` | Placement / ambient | No canonical parser yet | None | None | Partial | archive notes only | Structure and runtime purpose incomplete |
| `hoardings.map` | Theme-specific map | None | None | None | Not started | archive notes only | Byte semantics unknown |

## Implemented

- The active parser/viewer/runtime path is strongest around archives, textures, models, text configs, sound archives, saves, and the current Godot level-loading pipeline.

## Missing

- Some parsed formats still have no FileTools viewer or no runtime consumer.
- Some runtime consumers still rely on placeholder rendering or partial reverse-engineering knowledge.

## References

- [Render assets](../formats/render-assets.md)
- [Particle assets](../formats/particle-assets.md)
- [Sound assets](../formats/sound-assets.md)
- [Sign definition](../formats/sign-definition.md)
- [Sprite, terrain, and save formats](../formats/sprite-terrain-save.md)
