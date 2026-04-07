# SGN File Format Reference - Sign Definition Files

## Overview

**SGN** (Sign Definition) files store font configuration and cached rendering data for interactive text signs in Theme Park Inc. They are found in ride, feature, shop, and facility directories and work in conjunction with MD2 models to display dynamic text on signs.

**Key Properties:**
- **Extension:** `.sgn`
- **Magic:** `0x65` (101 decimal)
- **File Size:** Always 17337 bytes (0x43B9)
- **Text Encoding:** ASCII (null-terminated strings)
- **Associated Files:** `.MD2` (model), `.RSE` (animation), `.HMP` (morph data), `.SAM` (config)

## Purpose

In Theme Park Inc, many objects display player-editable text:
- Ride names (e.g., "Roller Coaster")
- Shop signs (e.g., "Ice Cream Parlour")
- Facility names (e.g., "Info Booth")
- Gate labels

The original engine uses **procedural texture generation** to render text onto sign surfaces using:
1. **Font metrics** (stored in SGN)
2. **Text string** (from player naming)
3. **TrueType font** (referenced by filename)
4. **Texture cache** (rendered output in SGN)

The SGN file contains pre-rendered texture data that serves as a fallback or template for this system.

## Binary Structure

### File Layout

```
Offset  Size    Description
0x00    4       Magic/Version (0x65)
0x04    4       Reserved (0x00)
0x08    4       Width (typically 256)
0x0C    4       Height (typically 256)
0x10    64      Font Name (null-terminated ASCII)
0x50    64      Font Filename (null-terminated ASCII)
0x90    197     Padding (all zeros)
0x155   16996   Data Section (repeating records, texture data)
```

### Header (0x00-0x8F, 144 bytes)

```cpp
struct SgnHeader {
    uint32_t    magic;              // [0x00] = 0x65 (magic constant)
    uint32_t    reserved;           // [0x04] = 0x00 (unused)
    uint32_t    width;              // [0x08] typically 256
    uint32_t    height;             // [0x0C] typically 256
    char        font_name[64];      // [0x10] e.g., "Arial", "AtmosphereITC TT"
    char        font_filename[64];  // [0x50] e.g., "ARIAL.TTF", "ATMOI___.TTF"
    // Total: 0x90 bytes
};
```

**Field Details:**

#### Magic (0x00)
- **Value:** `0x65` (101 in decimal)
- **Purpose:** File type identifier
- **Status:** Constant across all SGN files

#### Width/Height (0x08, 0x0C)
- **Typical Values:** 256 × 256
- **Purpose:** Texture/sign bitmap dimensions
- **Usage:** Not strictly necessary for parsing; represents the logical canvas size for text rendering

#### Font Name (0x10, 64 bytes)
- **Content:** Null-terminated ASCII string (max 63 chars visible)
- **Examples:** `"Arial"`, `"AtmosphereITC TT"`, `"Times New Roman"`
- **Padding:** Filled with zeros after null terminator
- **Purpose:** Human-readable font specification; used by the engine to locate TrueType font

#### Font Filename (0x50, 64 bytes)
- **Content:** Null-terminated ASCII uppercase filename (max 63 chars)
- **Examples:** `"ARIAL.TTF"`, `"ATMOI___.TTF"`, `"TIMES.TTF"`
- **Padding:** Same as font name
- **Purpose:** Actual filename to load font from disk; typically in `Data\Fonts\` or embedded in WAD archives

### Data Section (0x155-0x43B9, 16996 bytes)

The data section contains **repeating 360-byte records** (0x168 bytes each):

```cpp
struct SgnRecord {
    int32_t     width;              // [+0x00] Sign width in pixels (e.g., 100)
    int32_t     offset_x;           // [+0x04] X offset (can be negative, e.g., -10)
    int32_t     offset_y;           // [+0x08] Y offset (can be negative, e.g., -167)
    int32_t     offset_z;           // [+0x0C] Z offset or param (e.g., 48)
    
    // [+0x10 to +0x168] Mixed data:
    //  - Font metrics and parameters
    //  - Font name (repeated, null-terminated)
    //  - Font filename (repeated, null-terminated)
    //  - Texture/bitmap cache data
    //  - Padding
};
```

**Record Arrangement:**
- **Count:** `(fileLength - 0x155) / 0x168` ≈ 47 records per file
- **Each record is exactly 360 bytes**
- **Repeating pattern within each record:**
  - Position/size parameters (offsets 0-15, 16 bytes)
  - Font metrics block (48 bytes, offset ~0x10)
  - Font name (64 bytes, offset ~0x1C)
  - Font filename (64 bytes, offset ~0x50)
  - Texture bitmap or cached glyph data (~150 bytes remaining)
  - Padding (zeros)

### Data Section - Internal Structure

Within each 360-byte record:

```
Offset  Size    Description
+0x00   4       Width (int32, often 100)
+0x04   4       Offset X (int32, often negative)
+0x08   4       Offset Y (int32)
+0x0C   4       Offset Z (int32)
+0x10   48      Font metrics block (font size, kerning, ascent, descent, etc.)
+0x3C   1       Marker byte (0x11 or similar)
+0x3D   64      Font name (null-terminated ASCII, same as header)
+0x7D   64      Font filename (null-terminated ASCII, same as header)
+0xBD   ~187    Texture/glyph cache data
        ~49     Padding (zeros)
```

**Actual positions vary** based on how the game encodes data. The structure should be extracted by:
1. Reading 16 bytes as position/size (width, x, y, z offsets)
2. Searching for recognizable ASCII text (font names often start with uppercase letter)
3. Extracting 64-byte font name and filename buffers
4. Treating remainder as texture data

### Key Observations

1. **Font Information Redundancy**
   - Font name and filename are stored in:
     - Header (0x10-0x4F, 0x50-0x8F)
     - Each record (~0x3D onwards, 64 bytes each)
   - Values usually match between header and all records

2. **Texture/Bitmap Data**
   - Final ~150-190 bytes per record contain rendered/cached texture
   - Likely format options:
     - **128×128 L8 (grayscale):** 16,384 bytes (too large for per-record)
     - **Compressed texture:** Using zlib or proprietary compression
     - **Glyph cache:** Pre-rendered character bitmaps for the font
   - Pattern at end: `FF 00 2B FE` repeated (RGB color + alpha, or encoded format?)

3. **Record Spacing**
   - Exact 360-byte (0x168) boundaries ensure fixed memory layout
   - All 47-48 records have identical structure
   - Allows fast lookup: `record_offset = 0x155 + (record_index * 0x168)`

4. **Padding**
   - Large padding block 0x90-0x154 is all zeros
   - Likely reserved for future expansion or alignment

## Usage in Game Engine

### Rendering Pipeline

```mermaid
graph LR
    SGN["SGN File<br/>(Font + Cache)"]
    MD2["MD2 Model<br/>(Geometry)"]
    RSE["RSE Animation<br/>(Control)"]
    PROC["Procedural<br/>Texture Gen"]
    TEX["Rendered<br/>Texture"]
    RENDER["3D Render<br/>(sign1/sign2)"]
    
    SGN --> PROC
    MD2 --> RENDER
    RSE --> RENDER
    PROC --> TEX
    TEX --> RENDER
```

### Steps

1. **Load SGN file**
   - Extract font name and filename
   - Locate TrueType font in `Data\Fonts\` or WAD archive

2. **At runtime when sign is created/named**
   - Get player's text input (e.g., ride name)
   - Use font metrics from SGN to calculate layout
   - Render text using TrueType font to texture

3. **Texture Swapping Animation**
   - RSE animation cycles `ansign1` → `ansign2` surfaces
   - `sign1` texture: fallback/default (from cache)
   - `sign2` texture: updated text (newly rendered)
   - MD2 model has hardcoded material references: `ansign1`, `ansign2`

4. **Display**
   - 3D mesh (MD2) + animated texture swap (RSE) + text mapping = dynamic signage

### File References

**Associated files in same directory:**

| File | Purpose |
|------|---------|
| `.MD2` | 3D sign mesh (base and control variants like `smrdsgnc.MD2`) |
| `.hmp` | Morph/animation data for 3D deformation |
| `.RSE` | Animation rules (texture swap timing, keyframes) |
| `.sam` | Configuration (name, cost, footprint, research group) |
| `qickload.txt` | Load order for MD2 files |

**Example from `smrdsgn/`:**
```
smrdsgn.sgn       ← you are here
smrdsgn.MD2       ← main sign mesh
smrdsgnc.MD2      ← control/morphing variant
smrdsgn.hmp       ← morph animation keyframes
smrdsgn.RSE       ← animation sequencer
smrdsgn.sam       ← object config ("Small Road Sign")
qickload.txt      ← load list
```

## Examples

### Example 1: Small Road Sign (Water Level)

**File:** `levels/water/features/smrdsgn/smrdsgn.sgn`

```
Magic:        0x65
Width × Height: 256 × 256
Font Name:    "AtmosphereITC TT"
Font File:    "ATMOI___.TTF"

Records: 47
  Record 0:
    Position:    (-10, -167, 48)
    Width:       100 px
    Font:        "AtmosphereITC TT"
    Texture:     Cache data...
```

**Purpose:** Text overlay for road signage. Allows player to name the attraction.

### Example 2: Gate Sign (All Levels)

**File:** `levels/{level}/features/Gates/gates.sgn`

```
Magic:        0x65
Width × Height: 256 × 256
Font Name:    "Arial"
Font File:    "ARIAL.TTF"

Records: 47
  Record 0:
    Position:    (-10, -167, 48)
    Width:       100 px
    Font:        "Arial"
    Texture:     Cache data...
```

**Purpose:** Gate entry/exit label. Shows park name or custom text.

### Example 3: Ride Sign (Water Level - "Splash" Ride)

**File:** `levels/water/rides/wspout/wspout.sgn`

```
Magic:        0x65
Width × Height: 256 × 256
Font Name:    "Arial"
Font File:    "ARIAL.TTF"

Records: 47
  Record 0:
    Position:    (varies)
    Width:       100 px
    Font:        "Arial"
    Texture:     Cache data...
```

**Purpose:** Ride entrance/exit sign. Shows ride name and queue status.

## Integration with Godot

### Current Implementation

In **OpenTPI**, SGN support is **not yet fully implemented**. Current workarounds:

1. **Placeholder sign textures** (MeshViewControl.cs)
   - Hardcoded exclusion: `{ "sign1", "sign2" }` (skipped in mesh preview)
   - Reason: No dynamic text rendering yet

2. **Texture swap animation**
   - Handled by `TextureSwapAnimator.cs`
   - Cycles between two texture frames
   - Timing defined by RSE animation

### Implementation Plan

```csharp
// 1. Parse SGN file
var sgnFile = SgnFile.Parse(File.OpenRead("wspout.sgn"));
string fontName = sgnFile.Header.FontName;
string fontPath = FindFontInWADs(sgnFile.Header.FontFilename);

// 2. Load TrueType font
using var fontStream = File.OpenRead(fontPath);
var fontData = new FontFile(fontStream);

// 3. Render text to texture
var textRenderer = new ProcedureTextureRenderer(fontData);
var textTexture = textRenderer.RenderText("WATER SPLASH!", 100);

// 4. Create material with sign textures
var material = new StandardMaterial3D();
material.AlbedoTexture = textTexture;  // sign1 (default)

// 5. Swap on animation
hmpAnimator.OnTextureSwap += (from, to) => {
    if (to == "ansign2") {
        material.AlbedoTexture = newTextTexture;
    }
};
```

### Required Components

1. **FontFile.cs** — Parse BF4 (Bullfrog Font) format
2. **ProcedureTextureRenderer.cs** — Render text to texture
3. **SgnFile.cs** — Already created ✅
4. **Integration with LevelLoader.cs** — Use SGN when loading rides/features

## Decompilation Notes (from TPI_Debug.exe)

### Ghidra Findings

**Procedural Texture Generator** (`tb_hfield_proctexture.cpp`):
- Error msg: `"Procedural textures not allowed..."`
- Indicates optional feature (can be disabled)
- Bakes terrain/ride textures at level load time

**Ride Procedural Textures** (`TPRide.cpp`, `TPRide2.cpp`):
- Texture path: `"%s\GTexture"` (ride WAD directory)
- Requires exporter flag: `"has procedural base selected"`
- Used for sign rendering

**Texture Cache** (`tb_texturecache_*.cpp`):
- Log: `"Using procedural textures: %d"` (count of surfaces)
- Caches textures in VRAM
- Fallback: Uses pre-rendered cache in SGN

### String References in Game.exe

```
"Attempting to initialize procedural textures"
"Procedural textures not allowed, refer to enginedebug.txt"
"Using procedural textures: %d"
"Ride %s has not been exported with 'has procedural base' selected"
"Ridename texture generator: Could not find local path"
```

Indicates that SGN is a **fallback cache** for when procedural generation is disabled or fails.

## Known Issues & Limitations

1. **Unknown Texture Format**
   - Exact bitmap encoding in data section not fully decoded
   - Likely: L8 (grayscale), compressed, or glyph cache

2. **Font Integration**
   - SGN references font by name/filename
   - BF4 font parser not yet implemented
   - TrueType fonts must be found externally

3. **Text Rendering**
   - No live text rendering yet in Godot
   - Placeholder fallback: static sign1/sign2 textures

4. **Record Structure**
   - Each record's internal layout partially understood
   - Position/size parameters clear; padding/cache data unclear

## Future Work

### Priority 1: Font Support
- [ ] Implement BF4 (Bullfrog Font) parser
- [ ] Extract from `fonts.wad`
- [ ] Build font glyph cache

### Priority 2: Text Rendering
- [ ] Implement procedural texture generator
- [ ] Render text to 256×256 texture
- [ ] Support font styles (bold, italic)
- [ ] Kerning and layout

### Priority 3: Dynamic Signs
- [ ] Wire LevelLoader to use SGN data
- [ ] Create TextureSwapAnimator for sign animation
- [ ] Display player-entered text on signs

### Priority 4: Data Recovery
- [ ] Reverse-engineer texture bitmap format
- [ ] Decode frame data in SGN records
- [ ] Identify all cached vs. dynamic fields

## References

- **CLAUDE.md** — Project overview and conventions
- **animation_pipeline.md** — Sign animation (ansign1/ansign2 textures)
- **uncompile.md** — Game.exe decompilation notes
- **file_formats_reference.md** — Related formats (BF4, RSE, MD2)
- **sam_reference.md** — SAM configuration format

---

**Last Updated:** 2026-04-06  
**Status:** SGN parser implemented; texture format TBD  
**Parser Location:** `source/OpenTWI.Files/SgnFile.cs`
