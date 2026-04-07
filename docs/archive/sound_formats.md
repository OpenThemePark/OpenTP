# Sound File Format Reference

All multi-byte values little-endian. Reference: https://github.com/ufdada/dk2-tools

---

## SDT — Sound Data Archive

Parser: `SDTArchive.cs` (OpenTPW.Files). FileTools: track list viewer on `.sdt` extension.

```
[0x00] uint32 file_count
[0x04] uint32[file_count] offsets   — byte offsets to each entry

Entry (at each offset):
  uint32 header_size
  uint32 data_size
  char[16] filename              — null-padded
  uint16 sample_rate             — typically 22050
  uint8  resolution              — typically 16
  uint8  sound_type:
    0  = NONE (blank slot)
    2  = WAV
    3  = WAV_OLD (pre-1.7)
    36 = MP2_MONO  (64 kbit/s)
    37 = MP2_STEREO (112 kbit/s)
  uint32 unknown
  uint32 samples
  uint32 unknown
  byte[data_size] audio_data
```

SDT archives per level:
- `Music/MusicHD.sdt` — background music tracks
- `Sound/AmbientHD.sdt` — ambient sounds
- `Sound/RideHD.sdt` — ride sounds

---

## cat_*BANK.map — Sound Category Bank Map

Magic: first 4 bytes = `01 2C 61 E9` (LE uint32 = `0xE9612C01`).  
Parser: `SoundCatBankFile.cs` (OpenTPW.Files). FileTools: shown in `.map` viewer when magic matches.

Maps a sound category to the SDT archive path. One entry per file (TPI uses one bank per cat_*.map).

```
[0x00] uint32[4] checksums:
         0xE9612C01, 0x11D231D0, 0xA00009B4, 0x03F293C9
[0x10] uint32 not_used1
[0x14] uint32 not_used2
[0x18] uint32 count

IMPORTANT — two separate arrays (NOT interleaved per entry):

Array 1 — entry headers (count × 11 bytes, packed):
  uint32 nulled         — always 0xFFFFFFFF
  uint32 unknown_1      — internal table offset
  uint16 unknown_2
  uint8  unknown_3

Array 2 — archive name records (count entries, sequential after all headers):
  int32  name_length
  char[name_length] archive_path   — null-terminated, backslash-separated
                                     e.g. "Music\Music" → load Music/Music.sdt
```

A single `cat_*BANK.map` may reference multiple SDT archives (count > 1). Examples from science:
- `Music/cat_musicBANK.map` (count=1) → `Music\Music`
- `Sound/cat_ambientBANK.map` (count=2) → `Sound\Ambient`, `Sound\Ride`
- `Sound/cat_ridesBANK.map` (count=2) → `Sound\Ride`, `Sound\xRide`

---

## cat_*SFX.map — Sound Category SFX Map

Magic: first 4 bytes = `00 2C 61 E9` (LE uint32 = `0xE9612C00`).  
Parser: `SoundCatSfxFile.cs` (OpenTPW.Files). FileTools: shown in `.map` viewer when magic matches.

Maps sound effect indices to SDT entries with spatial audio parameters.

```
[0x00] uint32[4] checksums:
         0xE9612C00, 0x11D231D0, 0xB00009B4, 0x03F293C9
[0x10] uint32 unknown_1
[0x14] uint32 unknown_2
[0x18] uint32 entry_count

Entry (28 bytes + variable EEntry data):
  uint32 ee_count      — number of EEntry (sound index) records
  uint32 unknown_1
  uint16 unknown_2
  uint16 unknown_3
  float  min_distance
  float  max_distance
  float  scale

EEntry (20 bytes each):
  uint32 sound_index   — index into the paired SDT archive
  uint32 unknown_1
  uint32 unknown_2
  uint32 unknown_3
  uint16 unknown_4
  uint16 unknown_5

Followed by additional EEEntry + Data records (format partially decoded).
```

The EEntry `sound_index` values map directly into the associated SDT archive's entry array.

---

## MBToUni.dat / UniToMB.dat — Multibyte ↔ Unicode Tables

Magic: `BFMU` (bytes `42 46 4D 55`). Located at `OGData/Data/Language/{lang}/`.  
Parser: `BFMUReader.cs` (OpenTPW.Files). FileTools: shown for `.dat` files with BFMU magic.

```
[0x00] char[4] magic = "BFMU"
[0x04] uint8[2] encoding_hint   — usually 0x00 0x00
[0x06] uint8 char_count         — number of character entries (at 0x06, 1 byte)
[0x07] uint8 padding            — 0x00
[0x08] uint16[char_count] chars — Unicode code points (UCS-2 LE)
```

`BFMUReader.CharacterArray()` returns `List<char>`. Characters are 1-indexed in game lookups (`GetCharacter(n)` returns `array[n-1]`).

Languages present: English, French, German, Dutch, Swedish.
