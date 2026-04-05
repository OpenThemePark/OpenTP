# OpenTWI FileTools

Avalonia 11 desktop file browser with format-aware preview panel.

## Architecture

```
MainWindow.axaml.cs
  TreeNodeVM          — file/WAD tree node (lazy-loads children)
  ShowPreview()       — dispatches by extension or magic bytes
    ↓ switch(ext)
    Show*Preview()    — format-specific viewer builders
    ↓
    PreviewArea.Content = <any Avalonia Control>
```

## Adding a Viewer

**Step 1** — add case in `ShowPreview()` switch (or detect magic in an existing handler):

```csharp
case ".ext":
    ShowFooPreview( data );
    break;
```

**Step 2** — implement the method:

```csharp
private void ShowFooPreview( byte[] data )
{
    try
    {
        var foo = new FooFile( new MemoryStream( data ) );
        var sb  = new StringBuilder();
        // ... format sb ...
        SetTextPreview( sb.ToString() );          // text output
        // or:
        PreviewArea.Content = someAvaloniaControl; // custom control
    }
    catch ( Exception ex )
    {
        SetTextPreview( $"[Foo parse error: {ex.Message}]\n\n" + BuildHexDump( data ) );
    }
}
```

**Step 3** — add color in `FileColor()` switch:

```csharp
".ext" => new SolidColorBrush( Color.Parse( "#RRGGBB" ) ),
```

## Magic Detection in ShowMapPreview

`.map` files are dispatched to `ShowMapPreview()`, which inspects magic before falling through to the grid renderer:

| Magic bytes [0..3] | Format |
|--------------------|--------|
| `01 2C 61 E9` | BANK.map → `ShowSoundCatBankPreview()` |
| `00 2C 61 E9` | SFX.map  → `ShowSoundCatSfxPreview()` |
| `54 50 32 4D` (`TP2M`) | Tile attribute map → grid renderer |
| (length == 16384) | Raw 128×128 byte grid |

## Available Helper Methods

| Method | Use |
|--------|-----|
| `SetTextPreview(string)` | Monospace scrollable text panel |
| `BuildHexDump(byte[])` | First 512 bytes in hex+ASCII (returns string) |
| `PreviewArea.Content = x` | Set any Avalonia control as preview |
| `ShowFshPreview(data, name)` | FSH/SHPI texture image |
| `ShowMeshPreview(data, node, wad)` | MD2 mesh with OpenGL viewer |

## Current Viewer Registry

| Extension / trigger | Viewer method |
|---------------------|---------------|
| `.md2` | `ShowMeshPreview` |
| `.fsh`, `.wct` | `ShowFshPreview` |
| `.tga` | `ShowTgaPreview` |
| `.png/.jpg/.jpeg/.bmp` | `ShowRawImagePreview` |
| `.str` | `ShowStringFilePreview` |
| `.map` (TP2M / raw 128²) | `ShowMapPreview` grid renderer |
| `.map` (BANK magic `01 2C 61 E9`) | `ShowSoundCatBankPreview` |
| `.map` (SFX magic `00 2C 61 E9`) | `ShowSoundCatSfxPreview` |
| `.sdt` | `ShowSdtPreview` — track list + ▶ Play + ↓ Export buttons |
| `.dat` (BFMU magic) | `ShowBfmuPreview` |
| `.txt/.rss/.sam` | `SetTextPreview` (raw UTF-8) |
| other (no nulls) | `SetTextPreview` heuristic |
| other (has nulls) | `BuildHexDump` |

## Thumbnail Panel

Populated by `LoadThumbnailsAsync(node)` when a folder/archive/WAD-folder is selected.  
- Each tile: 108×148 `Button` with 96×96 type-badge `Border` + filename + ext label  
- Clicking a tile calls `ShowPreview(node)` on the right panel  
- Async `LoadThumbnailImageAsync` replaces badges with real images for `.fsh/.tga/.png/.jpg/.bmp/.wct`  
- `btn.Name = "thumb_{hash:X8}"` is used as correlation key for async bitmap injection

## Sound Export

`SdtPlayTrack(MP2File)` — writes `SoundData` to `%TEMP%/{name}.mp2` (or `.wav`), then `xdg-open` (Linux).  
`SdtExportTrack(MP2File)` — `StorageProvider.SaveFilePickerAsync` → write file.  
`SdtExportAllTracks(SdtArchive)` — `OpenFolderPickerAsync` → write all tracks.
