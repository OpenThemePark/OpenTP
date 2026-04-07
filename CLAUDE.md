# OpenTPI Session Notes

`docs/` is canonical. Use this file for repo-specific routing and working rules, not for long-form technical reference.

## Primary Docs

- Start at `docs/index.md`.
- Current status lives in `docs/summary/current-state.md`.
- Format support status lives in `docs/reference/supported-formats.md`.
- Runtime architecture lives in `docs/projects/godot-runtime.md`.
- Parser architecture lives in `docs/projects/open-twi-files.md`.
- FileTools architecture lives in `docs/projects/filetools.md`.

## Active Paths

- Primary runtime: repo-root Godot project (`OpenTPGodot.csproj`).
- Shared parser layer: `source/OpenTWI.Files`.
- Active desktop viewer: `source/OpenTWI.FileTools`.
- Legacy runtime: `source/OpenTWI`.
- Archived editor experiment: `source/Archive/OpenTWI.ModKit`.

## Data Rules

- `OGData/` is original game data. Treat it as read-only.
- `extracted/` is generated output. It can be regenerated.
- Prefer adapting equivalent logic from OpenTPW when the format already exists there.

## Build

Local SDK path for this environment:

```bash
/home/linuxbrew/.linuxbrew/opt/dotnet@8/bin/dotnet
```

Use that binary if `dotnet` is not on `PATH`.

```bash
dotnet build OpenTPGodot.csproj
dotnet build source/OpenTWI.sln
dotnet build source/OpenTWI.FileTools/OpenTWI.FileTools.csproj
```

## Documentation Rule

If code or format knowledge changes, update:

1. the touched canonical page under `docs/`,
2. `docs/reference/supported-formats.md` when support status changed,
3. `docs/summary/current-state.md`,
4. `docs/summary/page-catalog.md`.
