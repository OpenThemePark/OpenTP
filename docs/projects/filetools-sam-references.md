# FileTools: source-aware SAM related files

## Scope and evidence boundary

The existing FileTools browser routes `.sam` with its actual `TreeNodeVM` to
`ShowSamWithRelatedFiles(data, sourceNode)`. This helper first calls the existing
`ShowSamPreview` and wraps its existing content, preserving Tree/Text (and any
existing Visual mode). `.rss` retains the original route. No replacement browser,
dashboard, DLL execution, script execution, or live gameplay activation is added.

Related files display the source disk path or `archive::internal/path`, plus literal
`Info.Id` when present. IDs are not used to manufacture asset filenames. The source
science SAM says `Info.Name "Meka Bird"`; this is not evidence for calling it
“HighFlyer” or for any live binding.

### Resolution rules

- Parse complete SAM keys and literal filename values, retaining the value's quotes
  and casing in the evidence label. Ignore comments and `---` data blocks.
- Literal `.md2`, `.rse`, and `.hmp` filenames are shown as
  **Explicit SAM reference — full key = literal value**.
- Load only `sourceNode.Parent` through existing `EnsureChildrenLoaded` /
  `FileBrowserNodeLoader`. Match the entire literal to actual immediate file
  siblings using ordinal case-insensitive comparison. Navigation captures the
  actual matching node, keeping original WAD entry spelling.
- No basename stripping, recursive/global search, or numeric-ID-derived path.
  Missing and ambiguous references are explicit non-clickable unresolved text.
- Actual sibling RSE/HMP entries not resolved as explicit references are labeled
  **Same-package companion — not named by SAM**. Co-location is not proof of a
  script binding or activation.
- Clicks reuse `NavigateToNodeAsync`, including existing tree selection and history.
  A missing source parent or sibling-loading error leaves the original preview
  available and reports the resolution limitation.

## Verified matrix (isolated GUI, not live gameplay)

| Case | Real input / fixture | Verified result |
| --- | --- | --- |
| Science SAM | `OGData/Data/levels/science/rides/tourride.wad::tourride.sam` | `Info.Id 1170`; `SupplementalMeshes[0].FileName "plane.md2"` links to actual sibling `plane.MD2` |
| Science mesh | Physical X11 mouse click on explicit link | Existing mesh viewer renders the model; selected object is the exact sibling node; Back returns to exact SAM source |
| Science companion | Actual `TourRide.RSE` sibling | Labeled same-package, not explicit; physical click opens existing RSE inspector with native-coverage warning; Back restores SAM |
| Existing SAM UX | Same science SAM | Physical Text and Tree clicks work; raw literal text retained; both controls remain after Back |
| Arabian companion | `OGData/Data/levels/arabian/rides/tourride.wad` | Actual HMP sibling click selects exact node and existing inspector; Back restores source SAM |
| Water | Actual archive is `OGData/Data/levels/water/rides/TourRide.wad` | Not exercised: the initial verifier used lowercase `tourride.wad` on a case-sensitive filesystem. Independent review confirmed the actual archive exists; no resource-absence claim is made |
| Loose files | Extracted science SAM/plane/RSE in external fixture directory | Case-insensitive literal resolves to actual loose-file node; mesh click and Back work |
| Literal script | Fixture adds `Script.FileName "TourRide.rse"` | Actual `TourRide.RSE` is explicitly labeled with full key/value, not companion |
| Missing target | Fixture adds `SupplementalMeshes[1].FileName "missing.md2"` | Explicit unresolved text; no clickable missing target |
| No basename fallback | Fixture adds `Other.MeshFile "elsewhere/plane.MD2"` | Unresolved despite actual sibling `plane.MD2` |
| RSS compatibility | External `.rss` fixture | Existing unwrapped Tree/Text route, no Related files panel |

## Reproducible external verifier and proof

All verifier sources, fixtures, logs, text captures, and PNGs live **outside the repo**:

`/home/bazzite/Documents/repos/OpenTPI-filetools-sam-references/`

`Program.cs` starts the real FileTools Avalonia application on a separate Xvfb
display, loads real parent nodes via the existing loader, selects the SAM in the
existing tree, and uses `xdotool` physical pointer clicks on button screen positions.
Assertions read back tree-selected node identity and rendered controls after every
navigation. This does not focus, close, or control the user's existing GUI.

```sh
cd /home/bazzite/Documents/repos/OpenTPI-filetools-sam-references
dotnet build Verifier.csproj -v:q
xvfb-run -a -s '-screen 0 1600x1200x24' dotnet bin/Debug/net8.0/Verifier.dll
python3 hashes.py
```

TDD: `red.log` records the behavioral failure before implementation:
`FAIL: routed SAM must offer Related files, not just Tree/Text`.
`green-initial.log` records the minimal green run. `green.log` records the full GUI
verification; final build succeeded with zero warnings and zero errors.
Some builds encountered concurrent missing reference metadata; a bounded retry
succeeded without changing another worker's files.

Primary screenshots (each has a matching `.txt` rendered-text capture):

- `science-sam-tree.png`: source/archive path, identifier, explicit plane link,
  companion labels, and original Tree/Text UI.
- `science-sam-text.png`: original raw SAM text with related links still present.
- `science-plane-click.png`: selected actual `plane.MD2` and rendered mesh.
- `science-back.png`: SAM restored through browser Back.
- `science-rse-click.png`: actual companion opened in existing script inspector.
- `arabian-hmp-click.png`, `arabian-sam.png`: companion navigation and Back.
- `loose-missing.png`: literal script, missing mesh and path-scoped unresolved proof.

`sha256.json` is an externally generated manifest covering the owned implementation
and this document, source WADs, extracted files, verifier, logs, and all PNGs.

Implementation SHA-256:

- `MainWindow.PreviewRouting.cs`: `3fd8e4c3ae1eb7d252f186288c29a17b3f061f5feadc39b40e948485eb2295e7`
- `MainWindow.SamReferences.cs`: `5dc389a29b8bc71096c6ba5f79c262220be324b6bfe46fc2522608944a1e6538`

Source archive SHA-256:

- Science tourride WAD: `e0117dcfb6c7a1f1fe8ec240b0c49a39febd8373db0ac1dfcef8bf7917084741`
- Arabian tourride WAD: `3840393979467af967af3103a493866d760ed10015ce85dd9a42a71ed158f8be`

## Change boundary

Only existing `MainWindow.PreviewRouting.cs` (SAM call, RSS behavior retained), new
`MainWindow.SamReferences.cs`, and this new document are owned by this change.
No staging, commit, deletion, changes to preview/native-evidence/audio worker files,
or canonical coverage-matrix edits were performed. The parent integrator can merge
this matrix into canonical format/project docs after independent audit.
