# OpenTWI.FileTools

`OpenTWI.FileTools` is the active desktop viewer for this repo.

- Use it for browsing archives and previewing supported asset formats.
- Add new preview routes in `MainWindow.PreviewRouting.cs` and `MainWindow.Previews.cs`.
- Keep format knowledge in `OpenTWI.Files`; FileTools should consume parsers rather than re-implement them.

See [docs/projects/filetools.md](../../docs/projects/filetools.md).
