# Source Notes

`docs/` is canonical. Use this file to route work inside `source/`.

## Project Map

- `OpenTP.Files/` is the shared parser library. See `docs/projects/open-tp-files.md`.
- `OpenTP.FileTools/` is the active desktop viewer. See `docs/projects/filetools.md`.
- `Archive/OpenTWI.ModKit/` is historical only.

## Parser Placement

- Put new parsers under `OpenTP.Files/Formats/<Domain>/`.
- Keep `OpenTP.Files/Public/` as the stable outward-facing wrapper layer.
- Reflect support changes in `docs/reference/supported-formats.md`.

## Build

```bash
dotnet build source/OpenTP.sln
dotnet build source/OpenTP.Files/OpenTP.Files.csproj
dotnet build source/OpenTP.FileTools/OpenTP.FileTools.csproj
```

## Gotchas

- `ExpandedMemoryStream.ReadInt16()` reads 4 bytes; use `BinaryReader.ReadInt16()` for true 2-byte reads.
- `SdtArchive` exposes `soundFiles` as a field.
- Some namespaces remain `OpenTP.*` in inherited/common code. Do not churn them without a reason.
