# OpenTWI FileTools

`docs/` is canonical. Use this file for FileTools-specific routing.

## Architecture

- `MainWindow.PreviewRouting.cs` dispatches by extension or magic bytes.
- `MainWindow.Previews.cs` builds text/structured previews.
- `MainWindow.Navigation.cs` and `TreeNodeVM.cs` handle tree navigation and lazy loading.
- `FileBrowserNodeLoader.cs` resolves filesystem and WAD tree nodes.

## Active Viewer Coverage

- Mesh: `.md2`
- Texture/image: `.fsh`, `.wct`, `.tga`, `.png`, `.jpg`, `.jpeg`, `.bmp`
- Text/config: `.str`, `.txt`, `.rss`, `.sam`, `.dat` with BFMU detection
- Map/save/audio/script: `.map`, `.tpws`, `.tpwi`, `.lays`, `.sdt`, `.rse`, `.hmp`
- Sign metadata: `.sgn`

For the authoritative coverage matrix, update `docs/reference/supported-formats.md`.

## Adding a Viewer

1. Route the extension or magic in `MainWindow.PreviewRouting.cs`.
2. Add `Show*Preview` logic in `MainWindow.Previews.cs`.
3. Reuse `OpenTWI.Files` parsers instead of reimplementing format logic.
4. Update `docs/reference/supported-formats.md` and `docs/projects/filetools.md`.
