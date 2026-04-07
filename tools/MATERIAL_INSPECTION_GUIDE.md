# MD2 Material Inspection Results for tvsim.MD2

## Summary

**File:** `/home/bazzite/Documents/repos/OpenTPI/extracted/Data/levels/science/rides/tvsim/tvsim.MD2`

**Total Meshes:** 19  
**Total Materials:** ~78 (spread across meshes)

## Key Findings

### 1. Material Names Are Actual Texture Names, NOT "tv00", "tv01" Format

The material names are **texture filenames without extension**. They are parsed by `ModelFile.cs` at line ~280:

```csharp
reader.BaseStream.Seek(frame.FrameNameOff, SeekOrigin.Begin);
var texName = Encoding.ASCII.GetString(reader.ReadBytes(20)).TrimEnd('\0').Trim();
var texture = Path.GetFileNameWithoutExtension(texName);
material.Name = texture;  // e.g., "tv00", "groundplate", "bulbbase1"
```

### 2. Material Names Found in tvsim.MD2

| Material | Found In Meshes | Notes |
|----------|-----------------|-------|
| `groundplate` | base | Ground support structure |
| `ns_cnr03`, `ns_side01` | base | Structural corners/sides |
| `signstand`, `track01` | ramp, and others | Support structures |
| `subred` | tesla1, tesla2 | Tesla coil substrate (red) |
| `tvglob` | tesla1, tesla2 | Tesla coil globe (shows animated electricity) |
| `lightning01` | zap, zap01, spark | Lightning/spark effects |
| `coil` | rcoil1-3, lcoil1-3 | Left/right Tesla coil windings |
| `bulb02`, `bulbbase1`, `bulbbase2`, `bulbits`, `bulbits2`, `wire` | leftbulb, rightbulb | Light bulb components |
| `goldplate`, `holes_for_kids`, `redpanel`, `toplate` | seat | Seating components |
| `chest`, `frontpanelred`, `tv00` | screen | **TV screen display (tv00 is the animated screen texture)** |
| `sign1`, `sign2`, `signspark` | sign | Signage |
| `bolt1` | spark01 | Bolt effect |

### 3. First 5 Material Names (In Load Order)

1. `groundplate`
2. `groundplate`
3. `groundplate`
4. `groundplate`
5. `ns_cnr03`

## Material Vertex Ranges (StartIndex / EndIndex)

Each material specifies which **triangle vertices** it covers:

```
MESH 15 "screen" (the TV display)
├── Material 0: chest        → vertices [0..31]      (32 verts)
├── Material 1: frontpanelred→ vertices [56..59]     (4 verts)
├── Material 2: toplate      → vertices [40..55]     (16 verts)
└── Material 3: tv00         → vertices [32..39]     (8 verts)
```

The `tv00` material references vertices 32-39, which are the active display mesh. This would be the target for texture-swapping in an animation sequence (e.g., `tvsimm1.MD2`, `tvsimm2.MD2` have the actual frame geometry).

## How to Use the Inspection Tool

### Build:
```bash
cd /home/bazzite/Documents/repos/OpenTPI/tools
dotnet build InspectMd2Materials.csproj -c Release
```

### Run:
```bash
# Default (inspectstvsim.MD2):
dotnet run --project InspectMd2Materials.csproj -c Release

# Custom file:
dotnet run --project InspectMd2Materials.csproj -c Release -- /path/to/file.MD2
```

### Example Commands:
```bash
# Inspect all TV Sim meshes
dotnet run --project InspectMd2Materials.csproj -c Release -- ../extracted/Data/levels/science/rides/tvsim/tvsimm1.MD2
dotnet run --project InspectMd2Materials.csproj -c Release -- ../extracted/Data/levels/science/rides/tvsim/tvsimm2.MD2

# Inspect science level terrain
dotnet run --project InspectMd2Materials.csproj -c Release -- ../extracted/Data/levels/science/terrain.wad/base.MD2
```

## Files Created

- `/home/bazzite/Documents/repos/OpenTPI/tools/InspectMd2Materials.cs` — Source code
- `/home/bazzite/Documents/repos/OpenTPI/tools/InspectMd2Materials.csproj` — Project file
- `/home/bazzite/Documents/repos/OpenTPI/tools/bin/Release/net8.0/InspectMd2Materials.exe` — Compiled executable

The tool is **standalone** and can be run from any directory with the path argument.

## Important Notes

1. **Material names** are derived from frame names in the texture table, NOT a hardcoded mapping
2. **StartIndex / EndIndex** are vertex indices within each mesh (not global)
3. **Material count** can be large (e.g., mesh "base" has 16 materials)
4. The tool uses `OpenTPW.ModelFile` parser from OpenTWI.Files library
5. To understand what texture each material references, you'd need to cross-check with the WAD texture loader

## Next Steps

To extend this tool or integrate into FileTools:

1. **Add texture filename resolution** — integrate with `TextureFile` (FSH parser) to show actual texture dimensions
2. **Add vertex position dump** — extract first 3 vertices per material to visualize mesh layout
3. **Add mesh hierarchy output** — show parent-child relationships (ParentIndex field)
4. **GUI preview** — integrate into MainWindow.MeshPreview.cs in FileTools to show materials in 3D viewport
