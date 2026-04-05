# OpenTWI .NET Solution

## Project Map

| Project | Role |
|---------|------|
| `OpenTWI.Files/` | All parsers: WAD, FSH, MD2, SAM, BFST, MP2, SDT, `SoundCatBankFile`, `SoundCatSfxFile`, `BFMUReader`, `TPCFile`, `FPCFile`, `ESPFile`, plus base classes |
| `OpenTWI.FileTools/` | Avalonia 11 file browser — see `OpenTWI.FileTools/CLAUDE.md` |
| `OpenTWI/` | Legacy game executable stub (not used by Godot build) |

### OpenTWI.Files directory layout
```
OpenTWI.Files/
├── Common/            ← base classes (merged from OpenTPW.Common)
│   ├── Client/        — Screen.cs, Window.cs
│   ├── Files/         — IArchive, ArchiveFile, BaseFileSystem, etc.
│   └── Utils/         — ExpandedMemoryStream, Vector*, Color, etc.
├── Formats/           ← parsers (merged from OpenTPW.Files)
│   ├── Archive/       — WadArchive, SDTArchive
│   ├── Compression/   — LZSS, Refpack
│   ├── Image/         — TextureFile (FSH/SHPI)
│   ├── Model/         — ModelFile (MD2)
│   ├── Save/          — SaveReader
│   ├── Sound/         — MP2File, SoundCatBankFile, SoundCatSfxFile
│   ├── String/        — SAMParser, BFSTReader, BFMUReader
│   └── Sprite/        — TPCFile, FPCFile, ESPFile (TPI-specific)
├── Public/            ← public API wrappers
└── VM/                ← RSE VM (TPI-specific)
```

## Parser Pattern

All parsers follow this pattern:
```csharp
public sealed class FooFile : BaseFormat
{
    public FooFile( Stream stream ) { ReadFromStream( stream ); }

    protected override void ReadFromStream( Stream stream )
    {
        using var br = new BinaryReader( stream, Encoding.ASCII, leaveOpen: true );
        // read fields...
    }
}
```

`ExpandedMemoryStream` provides `ReadString(n)`, `ReadInt32()`, `ReadUInt32()`, `ReadBytes(n)` helpers — prefer it over `BinaryReader` when the existing code around you uses it.

## Adding a New Parser

1. Create `OpenTWI.Files/Formats/{Category}/{Name}File.cs`
2. Extend `BaseFormat`, accept `Stream` constructor
3. Register a viewer in `OpenTWI.FileTools/MainWindow.axaml.cs` (see FileTools CLAUDE.md)
4. Add a row to the formats table in the root `CLAUDE.md`

## Build

```bash
export PATH="/home/linuxbrew/.linuxbrew/opt/dotnet@8/bin:$PATH"
export DOTNET_ROOT="/home/linuxbrew/.linuxbrew/opt/dotnet@8/libexec"
dotnet build OpenTWI.sln        # full solution
dotnet build OpenTWI.Files/     # parser library only (faster)
```

## Key Gotchas

- `ExpandedMemoryStream.ReadInt16()` reads **4 bytes** (bug inherited from OpenTPW — body is `BitConverter.ToInt16(ReadBytes(4), 0)`). Use `BinaryReader.ReadInt16()` for actual 2-byte reads.
- `SdtArchive` populates `soundFiles` (public field, not property).
- Namespace is `OpenTPW.Common` / `OpenTPW.Files` in the Common and Formats files (kept as-is), `OpenTWI` in TPI-specific files.
