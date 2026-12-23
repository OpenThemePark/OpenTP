# OpenTP Session Notes

`docs/` is canonical. Use this file for repo-specific routing and working rules, not for long-form technical reference.

## Primary Docs

- Start at `docs/index.md`.
- Current status lives in `docs/summary/current-state.md`.
- Format support status lives in `docs/reference/supported-formats.md`.
- Runtime architecture lives in `docs/projects/godot-runtime.md`.
- Parser architecture lives in `docs/projects/open-tp-files.md`.
- FileTools architecture lives in `docs/projects/filetools.md`.

## Active Paths

- Primary runtime: repo-root Godot project (`OpenTP.csproj`).
- Shared parser layer: `source/OpenTP.Files`.
- Active desktop viewer: `source/OpenTP.FileTools`.
- Archived editor experiment: `source/Archive/OpenTWI.ModKit`.

## Data Rules

- `OGData/` is original game data. Treat it as read-only.
- `extracted/` is generated output. It can be regenerated.
- Prefer adapting equivalent logic from OpenTP when the format already exists there.

## Build

Local SDK path for this environment:

```bash
/home/bazzite/.dotnet/dotnet
```

(Microsoft build via `dotnet-install.sh`. Don't use Homebrew `dotnet@8` for Godot: its RPATH pulls Homebrew OpenSSL and crashes against the system libcrypto.)

Use that binary if `dotnet` is not on `PATH`.

```bash
dotnet build OpenTP.csproj
dotnet build source/OpenTP.sln
dotnet build source/OpenTP.FileTools/OpenTP.FileTools.csproj
```

## Documentation Rule

If code or format knowledge changes, update:

1. the touched canonical page under `docs/`,
2. `docs/reference/supported-formats.md` when support status changed,
3. `docs/summary/current-state.md`,
4. `docs/summary/page-catalog.md`.
