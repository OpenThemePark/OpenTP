---
title: FileTools native evidence previews
summary: Read-only RSE scalar and native HMP cache inspection in the existing asset browser, with raw bytes and explicit live-binding limits.
kind: reference
status: active
audience: both
last_verified: 2026-11-14
source_paths:
  - source/OpenTP.FileTools/MainWindow.Previews.cs
  - source/OpenTP.FileTools/MainWindow.RseCodex.cs
  - source/OpenTP.FileTools/MainWindow.NativeEvidence.cs
related:
  - filetools.md
  - ../decompile/flyingride-native-terrain-source.md
---

# Inspect the native evidence in FileTools

This is an increment in the existing **OpenTP Asset Browser**, not a new dashboard
or an execution adapter. Open the original `OGData/Data` folder and expand
`levels/arabian/rides/tourride.wad`. Select `tourride.hmp` or `TourRide.RSE`.
The same previews work for loose files. The displayed SHA-256 identifies the
selected, decompressed entry bytes, **not** the enclosing WAD or `Game.exe`.

## What can be checked

### RSE

- The preview explicitly calls `RseProgram.Decode(file, true)`. Native fixed
  operand counts are admitted only for GETTIME 7 (one), RAND 28 (two), SETTIMER 95
  (one), and GETTIMER 96 (one). High-bit operand words remain operands there.
- The yellow **Limited native coverage** notice says other opcodes still use the
  delimiter heuristic. Neither the disassembly nor the legacy codex is a claim
  of whole-VM native fidelity.
- Each operand has a selectable raw row: absolute word index, file byte offset
  (`0x34 + 4*word`), full 32-bit hex and high-byte tag. Decoded variable/string/
  address labels are a convenience, not a replacement for those bits. Instruction
  offsets remain word offsets. Copy includes the identity, scope notice, raw rows
  and the four scalar explanations.
- The four corrected scalar descriptions appear inline as well as in **RSE
  CODEX**. They cite GETTIME `006a75d5`, RAND `006a8c47`, SETTIMER `006ab2c8` and
  GETTIMER `006ab2f7`. RAND uses the shared map RNG, a raw signed-16 bound plus one,
  logical shift and signed remainder, including the post-draw divide fault.
  The timer pair uses one context deadline and the shared absolute clock, not a
  timer-slot dictionary or a VM-local elapsed clock. Descriptions preserve result
  publication, destination gating and callback/read order.
- No script or original instructions are executed by selecting a file. The UI
  explicitly says **not active in live game through this preview**. Existing
  debug/script names are not newly attributed to gameplay subsystems.

### HMP

- Magic DWORDs `ab1e0003 / 00640005` select the **native terrain byte cache**
  before the older animation-oriented `HmpFile` branch. Nonmatching inputs retain
  that older viewer; its parser and playback APIs are unchanged. This does not
  revalidate the old animation interpretation for caches matching native magic.
- `NativeTerrainSampleData.FromHmpBytes` supplies all extraction. Width/depth are
  read from ushort header `+08/+0a` and passed as inspection dimensions, **not**
  described as a match to a live resource request.
- The preview shows the magic, dimensions, sample count, each section's actual
  file-relative offset and byte length, min/max/distinct counts, complete byte
  histograms and up to 64 coarse samples with file offsets. Six bounds DWORDs are
  retained as raw bits, not converted into a guessed placement transform.
- **Confirmed binary field** is separate from **live binding unknown**. The native
  load/relocation evidence is `004a6e50`; owner `+cc` attachment is `004a707f`.
  No runtime owner, placement, matching model, or asset identity is derived from
  a basename. Generation `004a7120/004a7830` is not performed.
- Truncated/malformed native caches report a preview error and byte identity;
  they do not fall through to animation parsing or fabricate a replacement grid.

## Verification and retained proof

External evidence lives at
`/home/bazzite/Documents/repos/OpenTPI-filetools-native-evidence/`.
The two original edited source files were copied there before editing. Nothing
was staged or committed and unrelated local changes were not altered.

There is no FileTools test project in this checkout. Instead of adding a framework
or editing project files, the external `Verifier.csproj` references the real
FileTools/Files projects. Reflection calls the same private presenter methods
used by the UI. `red-rse.log` records the missing raw-operand failure before the
RSE change; `red-hmp.log` records the absent HMP presenter before implementation.
The harness is external and is not part of the shipped browser.

The Xvfb harness starts the real App/MainWindow and selects real WAD-backed tree
nodes. It exercises the existing selection event, extension router, WAD read,
preview construction, scrolling and codex button; it is not a standalone
recreation of the preview. It also selects an explicitly named high-bit RSE
fixture to exercise all four arities through the GUI, verifies the retained
animation branch using a labelled non-native compatibility fixture, and rejects
a truncated native cache. Only this isolated test application's windows are
closed; the user's desktop windows and focus are untouched.

Proof images:

- `hmp-browser.png`: actual Arabian WAD cache, dimensions, byte statistics and limits.
- `rse-browser.png`: actual `TourRide.RSE`, identity and coverage notice.
- `rse-native-scalar.png`: scrolled shipped GETTIME and native evidence.
- `rse-codex.png`: existing opcode-guide dialog.
- `rse-high-bit-fixture.png`: explicitly synthetic full-width operands and four scalar descriptions.

The full Files test project passed, including existing native decoder, clock/RNG
and terrain-source regressions. The FileTools build passed with zero warnings
and errors. `gui.log` records actual UI assertions; `files-tests.log` retains the
complete Files test result. The external harness itself had a nullable archive
name warning, unrelated to the browser build.

```sh
dotnet build source/OpenTP.FileTools/OpenTP.FileTools.csproj --no-restore -m:1
dotnet test source/OpenTP.Files.Tests/OpenTP.Files.Tests.csproj --no-restore -m:1

dotnet build /home/bazzite/Documents/repos/OpenTPI-filetools-native-evidence/Verifier.csproj -m:1
dotnet /home/bazzite/Documents/repos/OpenTPI-filetools-native-evidence/bin/Debug/net8.0/Verifier.dll rse
dotnet /home/bazzite/Documents/repos/OpenTPI-filetools-native-evidence/bin/Debug/net8.0/Verifier.dll hmp /home/bazzite/Documents/repos/OpenTPI-filetools-native-evidence/tourride.hmp
xvfb-run -a -s '-screen 0 1600x1200x24' dotnet /home/bazzite/Documents/repos/OpenTPI-filetools-native-evidence/bin/Debug/net8.0/Verifier.dll gui
```

## First missing live dependency

The browser now exposes what can be challenged directly. It does not establish
which live owner ID selects a particular HMP, the actual requested dimensions or
placement writers, nor connect these four RSE scalar primitives into normal game
launch. Those are explicit boundaries, not a completion percentage. See the
terrain-source reference for the unresolved creation/resource-request chain.
