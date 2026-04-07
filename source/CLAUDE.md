# Source Notes

`docs/` is canonical. Use this file to route work inside `source/`.

## Project Map

- `OpenTWI.Files/` is the shared parser library. See `docs/projects/open-twi-files.md`.
- `OpenTWI.FileTools/` is the active desktop viewer. See `docs/projects/filetools.md`.
- `OpenTWI/` is legacy runtime/reference code. See `docs/projects/open-twi-legacy.md`.
- `Archive/OpenTWI.ModKit/` is historical only.

## Parser Placement

- Put new parsers under `OpenTWI.Files/Formats/<Domain>/`.
- Keep `OpenTWI.Files/Public/` as the stable outward-facing wrapper layer.
- Reflect support changes in `docs/reference/supported-formats.md`.

## Build

```bash
dotnet build source/OpenTWI.sln
dotnet build source/OpenTWI.Files/OpenTWI.Files.csproj
dotnet build source/OpenTWI.FileTools/OpenTWI.FileTools.csproj
```

## Gotchas

- `ExpandedMemoryStream.ReadInt16()` reads 4 bytes; use `BinaryReader.ReadInt16()` for true 2-byte reads.
- `SdtArchive` exposes `soundFiles` as a field.
- Some namespaces remain `OpenTPW.*` in inherited/common code. Do not churn them without a reason.
