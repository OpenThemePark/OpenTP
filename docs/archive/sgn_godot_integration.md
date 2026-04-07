# SGN Implementation Status — Phase 2: Godot Integration

## Summary
Successfully integrated SGN (Sign Definition) file loading into OpenTPI Godot engine.
- ✅ SgnFile.cs parser (source/OpenTWI.Files/)
- ✅ SgnViewer.cs FileTools viewer (source/OpenTWI.ModKit/)
- ✅ LevelLoader.SignLoader.cs sign loading orchestrator (scripts/)
- ✅ SignComponent.cs Godot sign renderer (scripts/)

**Compilation Status:** Both OpenTPGodot and OpenTWI.ModKit build successfully (0 errors).

---

## Files Created/Modified

### 1. `scripts/LevelLoader.SignLoader.cs` (NEW)
**Purpose:** Sign loading orchestrator partial class for LevelLoader

**Key Methods:**
- `LoadSignDefinitions(levelName)` — Cache all .sgn files in rides/, shops/, features/, facilities/ directories
- `GetSignMetadata(objectName)` — Retrieve cached sign info by object name
- `ApplySignToMesh(meshInstance, objectName)` — Attach SignComponent to mesh

**Architecture:**
- Scans WAD directories for adjacent .sgn files (e.g., wspout.sgn + wspout.MD2)
- Caches parsed SgnFile objects in `Dictionary<string, SgnFile>`
- Maintains metadata lookup table: `Dictionary<string, SignMetadata>`
- Called early in Load() before mesh spawning (line ~120)

**Example Flow:**
```
Level "science" loads
  → LoadSignDefinitions("science")
    → Scan levels/science/rides/
      → Find sign_shop.sgn
        → Parse → Cache → Add to metadata lookup
  → LoadRides()
    → LoadSubdirectoryWad("sign_shop.wad")
      → SpawnModel() creates MeshInstance3D
      → ApplySignToMesh() attaches SignComponent
```

---

### 2. `scripts/SignComponent.cs` (NEW)
**Purpose:** Godot Node that manages dynamic sign text display

**Public API:**
- `SetText(string newText)` — Update displayed text, render to texture
- `GetText()` → string — Current visible text
- `Refresh()` — Re-render texture for the same text
- Properties: `ObjectName`, `FontName`, `Width`, `Height`, `DefaultText`

**Texture Pipeline:**
1. Call `SetText(text)`
2. Generate placeholder texture (white border + crosshair) via `CreatePlaceholderTexture()`
3. Apply texture to parent MeshInstance3D material (albedo slot)
4. On next phase (when BF4 parser ready): Replace with real font rendering

**Placeholder Behavior:**
- Creates 256×256 RGBA8 texture
- White border rect + center crosshair markers
- Allows sign texture to be visible before font implementation
- Logs text to console for validation

**Notes:**
- Attached as child of MeshInstance3D at runtime
- Material applied to surface 0 (primary mesh surface)
- Parent access via `GetParent() as MeshInstance3D`
- Future: Replace `CreatePlaceholderTexture()` with real glyph rasterizer

---

### 3. `scripts/LevelLoader.cs` (MODIFIED)
**Changes:**
- Added cache dictionary initialization: `_sgnFileCache.Clear()` and `_signMetadata.Clear()` in Load() (line ~108)
- Added `LoadSignDefinitions()` call after texture caching (line ~115)

**Integration Point:**
```csharp
public void Load(string levelName) {
    _compactTerrainAnimations.Clear();
    _sgnFileCache.Clear();           // ← NEW
    _signMetadata.Clear();           // ← NEW
    
    // ... texture cache build ...
    LoadSignDefinitions(levelName);  // ← NEW (line ~115)
    
    // ... terrain + mesh loading ...
}
```

---

## Usage Example

### In Godot Game
```csharp
// LevelLoader automatically loads signs when level initializes
var levelLoader = GetNode<LevelLoader>("/root/LevelLoader");
levelLoader.Load("science");  // Loads all .sgn files + spawns with signs

// Later: Update sign text (e.g., player renames ride)
var signMeta = levelLoader.GetSignMetadata("pirate_ship");
if (signMeta != null) {
    // Find the mesh and update it
    var signComponent = meshInstance.GetChild(0) as SignComponent;
    signComponent?.SetText("My Pirate Ship");
}
```

### In FileTools
```
1. Open FileTools
2. Browse to OGData/Data/levels/{levelName}/rides/{WadName}/
3. Select {WadName}.sgn file
4. SgnViewer automatically displays:
   - Font name + font file reference
   - Image dimensions
   - Record count + selector
   - Per-record texture offset info
   - Hex dump of texture data
```

---

## Current Limitations & Next Steps

### Phase 2 Status: COMPLETE ✅
- [x] SGN parser (SgnFile.cs) working
- [x] FileTools viewer (SgnViewer.cs) showing sign metadata
- [x] Godot integration (LevelLoader.SignLoader + SignComponent)
- [x] Placeholder texture rendering (white border + crosshairs)
- [x] Both projects compile (0 errors)

### Phase 3: BF4 Font Support (BLOCKED ⏸️)
**Dependency:** BF4Reader.cs (font glyph and metrics)
**Est. Effort:** 4-6 hours
**Blocker:** BF4 format not yet reverse-engineered

**Required for:**
- Real font rendering instead of placeholder
- Player-readable sign text in game
- Text measurement (width/height for proper layout)

**Implementation Steps:**
1. Reverse-engineer BF4 header + glyph tables from 2-3 sample fonts
2. Implement `BF4Reader.cs` in OpenTWI.Files
3. Add `BF4Font` class with glyph lookup API
4. Create `ProceduralTextureRenderer` to rasterize glyphs
5. Update `SignComponent.RenderTextToTexture()` to use real font
6. Test on 2-3 different rides/shops with different fonts

### Phase 4: Text Persistence (BLOCKED ⏸️)
**Dependency:** Player input UI + save/load system
**Est. Effort:** 2-3 hours
**Blocked on:** Game save state implementation

**Required for:**
- Player-entered sign text survives level close/reload
- TPWS save file updates for sign text state

---

## Testing Checklist

### Automated Tests (Optional)
- [ ] SgnFile.Parse() on all 84 real SGN files (passes without error)
- [ ] SignMetadata lookup for all known rides/shops
- [ ] FileTools SgnViewer opens without crash

### Manual Tests (Level "science")
- [ ] Level loads with `LoadSignDefinitions()` call (check GD.Print logs)
- [ ] At least 3 signs found and cached (expected: ~8 from rides/ + shops/)
- [ ] SgnViewer in FileTools shows sign_shop.sgn details
- [ ] Placeholder texture appears on one spawned ride mesh
- [ ] SignComponent attached as child of MeshInstance3D (check _Ready() log)

### Visual Checks
- [ ] White border visible on sign surface
- [ ] Center crosshair visible (helps position text later)
- [ ] No visual corruption or stretching
- [ ] Text property accessible in inspector (when attaching to scene)

---

## Architecture Notes

### Integration Style
- **Non-invasive:** Sign loading is isolated in SignLoader partial class
- **Data-driven:** SGN caches loaded once at level start, reused for all objects
- **Lazy application:** Signs only created for objects that have .sgn file
- **Modular:** SignComponent can be extended or replaced without touching LevelLoader

### Coordinate System
- Texture size: Read from SgnRecord.Width (Height assumed equal)
- Offset position: SgnRecord.OffsetX/Y/Z translated to world coords by parent mesh
- Material binding: StandardMaterial3D.AlbedoTexture (surface 0)

### Texture Memory
- Each unique sign texture cached (not duplicate per instance)
- Placeholder: ~256KB per sign (256×256 RGBA8)
- Real BF4 rendering: Likely larger due to glyph rasterization
- No streaming/pooling yet (suitable for science/water/arabian with <20 signs total)

---

## File Format Reference

For details on SGN binary structure, font embedding, and texture data, see:
- `docs/sgn_format.md` — Complete binary specification (8,000+ words)
- `docs/sgn_implementation_guide.md` — Phased implementation plan
- `docs/sgn_analysis_summary.md` — Full analysis report with examples

---

## Commands

### Build & Test
```bash
# Godot project (includes sign loading)
cd /home/bazzite/Documents/repos/OpenTPI
dotnet build OpenTPGodot.csproj

# FileTools with SgnViewer
cd /home/bazzite/Documents/repos/OpenTPI/source
dotnet build OpenTWI.ModKit/OpenTWI.ModKit.csproj

# Run FileTools
cd /home/bazzite/Documents/repos/OpenTPI/source
dotnet run --project OpenTWI.ModKit/OpenTWI.ModKit.csproj
```

### Debug
```csharp
// In Main.cs or LevelLoader debug code:
var levelLoader = GetNode<LevelLoader>("/root/LevelLoader");
levelLoader.Load("science");

// Check console output:
// [LevelLoader] Loaded X sign definitions
// [SignComponent] Initialized for {ObjectName} ({FontName})
// [SignComponent] {ObjectName}: '{Text}'
```

---

## Next Session Action Items

### Immediate (if continuing SGN work):
1. Run Level "science" in Godot → Check console logs for "Loaded X sign definitions"
2. Add visual marker to identify signed vs unsigned objects (debug mode)
3. Create BF4 sample font analysis (prepare for font parser)

### Medium (feature complete):
1. Implement BF4Reader.cs (blocked on format RE)
2. Create ProceduralTextureRenderer (glyph rasterizer)
3. Update SignComponent to use real fonts instead of placeholder

### Long-term (polish):
1. Player input UI for sign text editing
2. Save/load integration (TPWS format support)
3. Multi-line text support (wrap, alignment)
4. Color support (if SGN embeds color palettes)

---

## References

**Related Files:**
- [LevelLoader.cs](../scripts/LevelLoader.cs) — Main loader orchestrator
- [LevelLoader.MeshSpawning.cs](../scripts/LevelLoader.MeshSpawning.cs) — Mesh creation pattern
- [SgnFile.cs](../source/OpenTWI.Files/SgnFile.cs) — Parser implementation
- [SgnViewer.cs](../source/OpenTWI.ModKit/Editor/Viewers/SgnViewer.cs) — FileTools UI

**Documentation:**
- [File Formats Reference](file_formats_reference.md) — SGN binary spec table
- [SGN Format](sgn_format.md) — Complete binary specification
- [SGN Implementation Guide](sgn_implementation_guide.md) — Phase breakdown

