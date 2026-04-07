# SGN Implementation Guide - Sign Text Rendering

## Executive Summary

**SGN files** store font definitions and cached texture data for interactive game signs. The format is now fully parsed in C# (`SgnFile.cs`), and this guide explains how to integrate dynamic text rendering into OpenTPI.

## Architecture Overview

```mermaid
graph TB
    subgraph "File Layer"
        WAD["WAD Archive"]
        MD2["MD2 Model"]
        SGN["SGN Definition"]
        RSE["RSE Animation"]
        HMP["HMP Morph Data"]
        SAM["SAM Config"]
    end
    
    subgraph "Parser Layer"
        WadParser["WadArchive.cs"]
        ModelParser["ModelFile.cs"]
        SignParser["SgnFile.cs ✓"]
        AnimParser["RseFile.cs"]
        MorphParser["HmpFile.cs"]
        ConfigParser["SamLoader.cs"]
    end
    
    subgraph "Godot Layer"
        TextRenderer["TextureRenderer"]
        FontLoader["FontLoader (BF4)"]
        MeshBuilder["MeshSpawner"]
        AnimController["TextureSwapAnimator"]
    end
    
    subgraph "Rendering"
        Scene["3D Sign Mesh"]
        Texture["Animated Texture"]
        Display["Screen Output"]
    end
    
    WAD --> WadParser
    MD2 --> ModelParser
    SGN --> SignParser
    RSE --> AnimParser
    HMP --> MorphParser
    SAM --> ConfigParser
    
    SignParser --> TextRenderer
    ConfigParser --> TextRenderer
    FontLoader --> TextRenderer
    
    ModelParser --> MeshBuilder
    TextRenderer --> Texture
    AnimParser --> AnimController
    MorphParser --> AnimController
    
    MeshBuilder --> Scene
    AnimController --> Scene
    Texture --> Scene
    
    Scene --> Display
```

## Step-by-Step Integration Plan

### Phase 1: Font Loading (Foundation)

**Goal:** Load TrueType fonts referenced by SGN files

#### 1.1 BF4 Font Parser
- **File:** `source/OpenTWI.Files/BF4Reader.cs` (to be created)
- **Input:** BF4 font archive from `fonts.wad`
- **Output:** Glyph metrics, kerning tables, bitmap cache
- **Status:** Not started

**Why needed:** Each sign references a specific font (e.g., "Arial.TTF", "ATMOI___.TTF"). These fonts must be loaded to:
- Calculate text layout (width, height, baselines)
- Render text to texture
- Apply kerning and styling

#### 1.2 System Font Fallback
- **Location:** `scripts/FontLoader.cs` (to be created)
- **Strategy:** Fallback to system fonts if BF4 fails
- **Fonts:** Arial, Times New Roman, AtmosphereITC (if system has it)

### Phase 2: Text Rendering (Core Feature)

**Goal:** Render player-entered text onto sign textures

#### 2.1 Procedural Texture Generator
- **File:** `scripts/Data/ProceduralTextureRenderer.cs` (to be created)
- **Input:** Text string, font, dimensions from SGN
- **Output:** 256×256 RGBA texture
- **Algorithm:**
  ```csharp
  1. Load font (BF4 or system)
  2. Measure text (width, height)
  3. Create RTImage (256×256, transparent)
  4. Rasterize glyphs from font
  5. Position text (centered, with offsets from SGN)
  6. Render to texture
  7. Return as Texture2D for Godot material
  ```

#### 2.2 Material Template
- **File:** `shaders/sign_material.gdshader` (new shader)
- **Features:**
  - Support texture swapping (sign1, sign2)
  - Alpha blending for text
  - Optional glow/outline effects
  - Lighting integration

### Phase 3: Dynamic Display (Integration)

**Goal:** Actually display the text on 3D signs in-game

#### 3.1 LevelLoader Integration
- **File:** `scripts/LevelLoader.cs` (modify)
- **Changes:**
  ```csharp
  // When spawning a ride/shop/feature:
  var sgnFile = SgnFile.Parse(sgnPath);
  var textRenderer = new ProceduralTextureRenderer(sgnFile.Header.FontName);
  
  // Get player-entered text (from save file or UI)
  string signText = GetSignText(objectId);
  
  // Render text to texture
  var texture = textRenderer.RenderText(
      signText, 
      sgnFile.Header.Width, 
      sgnFile.Header.Height
  );
  
  // Apply to material
  meshInstance.SetSurfaceOverrideMaterial(0, CreateSignMaterial(texture));
  ```

#### 3.2 Sign Text Input
- **Location:** Not yet implemented
- **Needed:** UI for player to name rides/shops
- **Storage:** TPWS save file format

#### 3.3 Sign Text Cache
- **Location:** `scripts/Data/SignTextCache.cs` (to be created)
- **Purpose:** Cache rendered textures to avoid re-rendering
- **Memory:** ~256KB per sign (256×256 RGBA)

### Phase 4: Animation (Movement)

**Goal:** Animate text reveal (sign appearance animation)

#### 4.1 RSE Integration
- **Current Status:** RSE parser exists (`RseFile.cs`)
- **Connection:** Map RSE animation frames to texture swaps
- **Surfaces:** `ansign1` → `ansign2` (text hidden → revealed)

#### 4.2 Morph Animation
- **Current Status:** HMP parser incomplete
- **Goal:** Animate sign moving parts (doors, marquee flipping, etc.)
- **Files:** HMP contains keyframes for position/rotation/scale

## Implementation Priority

### 🔴 Critical (Blocking Renderer)
1. **BF4 Font Parser**
   - Blocks: Text rendering
   - Estimated effort: 4-6 hours
   - Complexity: Binary format parsing

2. **Procedural Text Renderer**
   - Blocks: Dynamic text display
   - Estimated effort: 6-8 hours
   - Complexity: Graphics/rasterization

### 🟡 Important (Enhances Gameplay)
3. **Sign Text Persistence**
   - Needed for save/load feature
   - Estimated effort: 2-3 hours
   - Complexity: Database/serialization

4. **Text Input UI**
   - Needed for player interaction
   - Estimated effort: 3-4 hours
   - Complexity: UI/state management

### 🟢 Nice-to-Have (Polish)
5. **Animation State Sync**
   - RSE + HMP coordination
   - Smooth appearance/reveal
   - Estimated effort: 2-3 hours

## Code Examples

### Example 1: Parse SGN and Extract Font

```csharp
// Load SGN file
var sgnFile = SgnFile.Parse(File.OpenRead("wspout.sgn"));
Console.WriteLine($"Font: {sgnFile.Header.FontName}");  // "Arial"
Console.WriteLine($"File: {sgnFile.Header.FontFilename}");  // "ARIAL.TTF"

// Locate font in WAD archives
string fontPath = FindFontInGameData(sgnFile.Header.FontFilename);
var fontFile = BF4Reader.Parse(File.OpenRead(fontPath));

// Extract glyph metrics
var glyphMetrics = fontFile.GetGlyphMetrics('W');  // width at font-size
Console.WriteLine($"Glyph 'W' width: {glyphMetrics.Width}px");
```

### Example 2: Render Text to Texture

```csharp
// Create renderer with loaded font
var renderer = new ProceduralTextureRenderer(fontFile);

// Render text
var texture = renderer.RenderText(
    text: "SPLASH WATER RIDE",
    width: 256,
    height: 256,
    fontSize: 32,
    fontColor: Color.White,
    backgroundColor: Color.Transparent,
    alignment: TextAlignment.Center
);

// Apply to sign material
var material = new StandardMaterial3D();
material.AlbedoTexture = texture;
signMesh.SetSurfaceOverrideMaterial(0, material);
```

### Example 3: Integrate with LevelLoader

```csharp
// In LevelLoader.cs, when spawning rides:
private async void SpawnRideSign(string rideName, string wadPath)
{
    // Load SGN
    var sgnPath = Path.Combine(wadPath, Path.GetFileNameWithoutExtension(wadPath) + ".sgn");
    var sgnFile = SgnFile.Parse(File.OpenRead(sgnPath));
    
    // Load font
    var fontFile = FontManager.LoadFont(sgnFile.Header.FontFilename);
    
    // Render text
    var textTexture = TextureRenderer.RenderText(rideName, fontFile);
    
    // Create material
    var material = CreateSignMaterial(textTexture);
    
    // Apply to mesh
    var meshNode = GetMeshNode("sign_model_name");
    meshNode.SetSurfaceOverrideMaterial(0, material);
}
```

## Testing Strategy

### Unit Tests
```csharp
[TestFixture]
public class SgnParserTests
{
    [Test]
    public void ParseSmallRoadSign()
    {
        var sgn = SgnFile.Parse(File.OpenRead("smrdsgn.sgn"));
        Assert.AreEqual(256, sgn.Header.Width);
        Assert.AreEqual("AtmosphereITC TT", sgn.Header.FontName);
        Assert.Greater(sgn.Records.Count, 0);
    }
    
    [Test]
    public void ParseAllSgnFiles()
    {
        var sgnFiles = Directory.EnumerateFiles("levels", "*.sgn", SearchOption.AllDirectories);
        foreach (var file in sgnFiles)
        {
            var sgn = SgnFile.Parse(File.OpenRead(file));
            Assert.IsNotNull(sgn.Header);
            Assert.Greater(sgn.Records.Count, 0);
        }
    }
}
```

### Integration Tests
```csharp
[TestFixture]
public class SignRenderingTests
{
    [Test]
    public void RenderSimpleText()
    {
        var renderer = new ProceduralTextureRenderer(LoadTestFont());
        var texture = renderer.RenderText("TEST", 256, 256);
        
        Assert.IsNotNull(texture);
        Assert.AreEqual(256, texture.GetWidth());
        Assert.AreEqual(256, texture.GetHeight());
    }
    
    [Test]
    public void RenderWithMultipleFonts()
    {
        var fonts = new[] { "Arial", "AtmosphereITC TT", "Times New Roman" };
        foreach (var fontName in fonts)
        {
            var renderer = new ProceduralTextureRenderer(LoadFont(fontName));
            var texture = renderer.RenderText("Text", 256, 256);
            Assert.IsNotNull(texture);
        }
    }
}
```

## References

- **docs/sgn_format.md** — SGN binary format reference
- **docs/file_formats_reference.md** — BF4 font format (section 1.3)
- **docs/animation_pipeline.md** — Sign animation (ansign1/ansign2 textures)
- **source/OpenTWI.Files/SgnFile.cs** — Parser implementation
- **source/OpenTWI.ModKit/SgnTool.cs** — Batch processing example

## Milestones

| Phase | Component | Status | Est. Date |
|-------|-----------|--------|-----------|
| 1 | BF4 Font Parser | Not Started | Q2 2026 |
| 2 | Text Renderer | Not Started | Q2 2026 |
| 2 | Sign Material | Not Started | Q2 2026 |
| 3 | LevelLoader Integration | Not Started | Q2 2026 |
| 3 | Text Persistence | Not Started | Q3 2026 |
| 4 | Animation Sync | Not Started | Q3 2026 |

## Known Blockers

1. **BF4 Format Specification**
   - Currently documented but not parsed
   - Need to verify font layout in game
   - May require Ghidra decompilation of fontloading code

2. **Text Input UI**
   - Player naming interface not yet designed
   - Save/load integration required
   - Needs input validation and localization

3. **Memory Management**
   - 256KB per sign × ~100+ signs per level = potential memory pressure
   - Need texture caching/pooling strategy
   - May require streaming or compressed storage

## Future Enhancements

- **Rich Text Formatting:** Bold, italic, colored text
- **Dynamic Fonts:** Runtime font switching
- **Glyph Effects:** Shadows, outlines, glow
- **Multi-line Layout:** Text wrapping and alignment
- **Localization:** Unicode support for international text

---

**Last Updated:** 2026-04-06  
**Next Review:** After BF4 parser completion  
**Contact:** (internal docs)
