---
title: Supported Formats
summary: Canonical support matrix for file formats, parser coverage, runtime usage, and FileTools preview support.
kind: reference
status: active
audience: both
last_verified: 2026-12-23
source_paths:
  - source/OpenTP.Files
  - source/OpenTP.FileTools
  - scripts/Runtime
related:
  - ../formats/wad-archives.md
  - ../formats/fsh-fshpi-textures.md
  - ../formats/md2-models.md
  - ../formats/hmp-animation.md
  - ../formats/rse-scripts.md
  - ../formats/particle-assets.md
  - ../formats/sam.md
  - ../formats/sound-assets.md
  - ../formats/sign-definition.md
  - ../formats/sprite-terrain-save.md
---

# Supported Formats

TTF/OTF font preview: implemented in `MainWindow.FontPreview.cs` using SkiaSharp, routed for disk files and WAD entries. Alphabet, digits, accents and sample text at multiple sizes, family/glyph metadata, zoom and PNG export. TTF verified against every font in shipped `fonts.wad`; OTF route uses the same decoder but has no shipped-fixture verification. No gameplay font integration is implied.

Status labels:

- `Implemented` means parser support exists and is actively wired to at least one consumer.
- `Partial` means some parsing or runtime/viewer integration exists, but coverage is incomplete.
- `Not started` means there is no maintained parser in this repo yet.

| Extension / Magic | Family | Parser Location | Runtime Usage | FileTools Support | Status | Verification Source | Open Gaps |
|---|---|---|---|---|---|---|---|
| `.wad` / `DWFB` | Archive | `source/OpenTP.Files/Formats/Archive/WadArchive.cs` | Godot loader and FileTools navigation | Tree browsing | Implemented | code + active loader usage | None called out in active docs |
| `.fsh` / `SHPI` | Image / texture | `source/OpenTP.Files/Formats/Image/TextureFile.cs` | Godot materials and FileTools previews | Image preview | Implemented | code + FileTools routing | Alpha classes drive runtime transparency. A mod can replace a decoded picture with a WebP or PNG ([texture packs](../projects/godot-runtime.md)). Some texture families still need higher-level semantic docs |
| `.wct` | Image / terrain texture | `TextureFile.cs` | Not wired into current terrain recreation | Image preview | Partial | code + archive notes | Original terrain usage not fully reconstructed |
| `.md2` | Model | `source/OpenTP.Files/Formats/Model/ModelFile.cs` | Main mesh loading path | Mesh preview | Implemented | code + runtime usage | Material wrap flags honoured; back faces are drawn, unlike the game. Compact-animation behavior is documented separately |
| compact `.MD2` companion | Animation companion | `ModelFile.CompactAnimation.cs` | Compact terrain/object animation binding | Indirect via mesh and animation previews | Partial | code + `LevelLoader` partials | Includes node visibility keys, Bezier route tracks; full coverage across all asset variants is not claimed |
| `.hmp` | Animation state data or native byte cache (magic-dependent) | `source/OpenTP.Files/Formats/VM/HmpFile.cs`, `Formats/Model/NativeTerrainSampleData.cs` | `HmpAnimator`; native cache extraction remains disconnected from live terrain binding | Animation text or native-cache dimensions, raw bytes, histograms, offsets and SHA-256 | Partial | code + original loader/relocation probes + isolated FileTools GUI verification | Cache dimensions are inspected header values, not verified live resource requests; regeneration and runtime owner/placement mapping remain unresolved |
| `.rse` | Ride script bytecode | `source/OpenTP.Files/Formats/VM/RseFile.cs`, `RseProgram.cs`, `RseMachine.cs` | `GodotRideVM`; native absolute clock/map RNG primitives are opt-in | Native-mode text preview with raw words/tags, offsets, SHA-256 and limited-coverage evidence descriptions | Partial | original handler probes + shared VM tests + isolated FileTools GUI verification | Proven fixed native arities cover GETTIME/RAND/SETTIMER/GETTIMER only; remaining decoding/VM behaviors are not claimed faithful, and previewing never executes scripts |
| `.sam` | Settings / object definition | `source/OpenTP.Files/Formats/String/SAMParser.cs` plus `scripts/Runtime/Data/SamLoader.cs` | Loader input for objects, levels, missions | Tree/Text plus source-aware links to literal same-package mesh/script/cache references and separately labeled RSE/HMP companions | Partial | code + isolated browser click/Back verification on science, Arabian and loose-file cases | Missing/ambiguous references remain unresolved; sibling-only resolution does not establish runtime binding or activation; water GUI coverage not claimed |
| `.str` / `BFST` | Localized strings | `source/OpenTP.Files/Formats/String/BFSTReader.cs` | Utility / viewer use | Text preview | Implemented | code | Runtime localization integration is not a headline path yet |
| `.sdt` | Sound archive | `source/OpenTP.Files/Formats/Archive/SDTArchive.cs` | `MusicPlayer`: park music by intensity group (`MusicTracks`), lobby and menu tracks in order | Track list/export and in-process Play/Stop/progress using SDL2 + mpg123 on verified Linux AMD64 | Partial | native dummy playback of shipped PCM16 and MP2 mono/stereo + isolated GUI Play/replay/Stop/preview-change tests | Audible hardware output unverified; playback recovers compact 40-byte entry metadata from preserved raw data while legacy reader/export behavior remains unchanged; ADPCM unsupported |
| `*BANK.map` / `01 2C 61 E9` | Sound category mapping | `source/OpenTP.Files/Formats/Sound/SoundCatBankFile.cs` | Not yet active in runtime | Text preview | Implemented | code + FileTools routing | Higher-level sound system integration is still thin |
| `*SFX.map` / `00 2C 61 E9` | Sound category mapping | `source/OpenTP.Files/Formats/Sound/SoundCatSfxFile.cs`, `MusicSequence.cs` (music groups) | `cat_musicSFX.map` drives park music ([rule](../decompile/subsystem-music.md)) | Text preview | Implemented | code + FileTools routing | Spatial/runtime linkage remains limited |
| `MBToUni.dat` / `BFMU` | Encoding table | `source/OpenTP.Files/Formats/String/BFMUReader.cs` | Utility / viewer use | Text preview | Implemented | code + FileTools routing | Full localization pipeline usage is not documented as complete |
| `.tpc` | Sprite / peep frames | `source/OpenTP.Files/Formats/Sprite/TPCFile.cs` | `TpiLoader.LoadTpcFrame()` and `TpiSpriteNode` now decode and render runtime sprite frames | Sprite preview with decoded sheet rendering | Implemented | code + gardener asset verification + `OpenTP.Files.Tests` | Some higher-level animation semantics in `.esp` still need more reverse engineering |
| `.fpc` | Sprite / peep eye level frames | `source/OpenTP.Files/Formats/Sprite/FPCFile.cs` | Replaces the matching `.tpc` frames in the camcorder view; also the staff portraits | Indirect through sprite preview / matching `.tpc` workflows | Implemented | code + gardener asset verification + `OpenTP.Files.Tests` | That it is the first person view is established from the art, not traced in the executable |
| `.esp` / `ESP_FILE2.00` | Sprite / animation | `source/OpenTP.Files/Formats/Sprite/ESPFile.cs` | Visitor stand, walk and run animations and thought bubbles (`ParkVisitors`) | Animation table listed with the sprite preview | Implemented | records of `{u16 first frame, u8 frames, u8 directions}` from `0x10E`, one per animation id, cover the sheet exactly on every character sheet of `esprites.wad` | Meaning of animation ids above 2 and the header bytes before `0x10E` |
| `.sgn` / `0x65` | Sign definition | `source/OpenTP.Files/Formats/Sign/SgnFile.cs` | `LevelLoader.SignLoader` and `SignTextRenderer` | Text preview | Partial | code + runtime usage | Painted boards decoded and shown; full lettering parity is not finished |
| `.tpws`, `.tpwi`, `.lays` | Save data | `source/OpenTP.Files/Formats/Save/TpwsSaveFile.cs`, `TpwsParkReader.cs` | Chunk-aware read path, FileTools preview, and runtime park restore (paths, objects, queues, account, staff, date); writing uses OpenTP's own `.otpsave` | Structured preview | Implemented | code + FileTools routing + `OpenTP.Files.Tests/SaveFileTests.cs`, `TpwsParkReaderTests.cs`, `tools/test_save_load.gd` | Parser validates the fixed sync-marker order and exposes confirmed World/Clock/Camera chunk views; old guessed gameplay-state fields were removed |
| `.cos` | Coaster design | `source/OpenTP.Files/Formats/Save/CosFile.cs` | None | None | Partial | code + `OpenTP.Files.Tests/CosFileTests.cs` | Name, ride id, footprint grid, pylon cells and records; the four pylon floats are unnamed |
| `.gms` | Global/profile save data | `source/OpenTP.Files/Formats/Save/GmsFile.cs` | Fixed-section inspection path in FileTools with confirmed `DTOT` player-share decoding plus raw `RAHS` exposure | Structured inspection preview | Partial | code + sample save comparisons + `OpenTP.Files.Tests/SaveFileTests.cs` | STAT/AMTA/MEHT/DTOT/RAHS/MAPS section order is explicit; player-facing share fields now come from `DTOT`, while `RAHS` remains raw until its structure is confirmed |
| `base.map` / `TP2M` | Tile map | `scripts/Runtime/Data/TileGrid.cs` | Floor classification and bounds | Map preview | Implemented | code + runtime usage | Semantic coverage of every byte value is still evolving |
| `.lnd` | Terrain generation | No dedicated maintained parser beyond limited handling | Placeholder terrain color only | None | Partial | archive notes + runtime comments | Full decode and procedural ground recreation missing |
| `.bf4` / `F4FB` | Bullfrog font | None | Required for full sign/font parity | None | Not started | archive notes only | Parser and integration missing |
| `.cos` | Coaster data | None | None | None | Not started | archive notes only | Parser missing |
| `.tgq` | Video | None | None | None | Not started | archive notes only | Conversion or playback tooling missing |
| `.plb` | Particle library | `source/OpenTP.Files/Formats/Particle/PlbFile.cs` | None | Structured particle inspector | Implemented | code + `Tp2.plb` validation | Scalar/control field semantics still largely unnamed; runtime particle playback missing |
| `.mtr` | Material | None | None | None | Not started | archive notes only | Format still unknown |
| `.omp` / `OBJ_` | Park ambient sounds and particles | `ScapeFile` | Rivers, waterfall, sea, splash particles | None | Supported | [scape-ambient.md](../formats/scape-ambient.md) | Attenuation and area tracking are adaptations |
| `hoardings.map` | Theme-specific map | None | None | None | Not started | archive notes only | Byte semantics unknown |

## Implemented

- The active parser/viewer/runtime path is strongest around archives, textures, models, text configs, sound archives, saves, and the current Godot level-loading pipeline.

## Missing

- Some parsed formats still have no FileTools viewer or no runtime consumer.
- Some runtime consumers still rely on placeholder rendering or partial reverse-engineering knowledge.

## References

- [WAD archives](../formats/wad-archives.md)
- [FSH and FSHPI textures](../formats/fsh-fshpi-textures.md)
- [MD2 models](../formats/md2-models.md)
- [HMP animation state data](../formats/hmp-animation.md)
- [RSE scripts](../formats/rse-scripts.md)
- [Particle assets](../formats/particle-assets.md)
- [Sound assets](../formats/sound-assets.md)
- [Sign definition](../formats/sign-definition.md)
- [Sprite, terrain, and save formats](../formats/sprite-terrain-save.md)
