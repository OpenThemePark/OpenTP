---
title: Person replay startup boundary
summary: Native startup ordering and bounded original-instruction execution with synthetic stream and tick services.
kind: reference
status: active
audience: both
last_verified: 2026-12-15
source_paths:
  - OGData/Game.exe
  - tools/person_replay_start_x86_probe.py
  - tools/rea/person-replay-stream-night-20261215.json
related:
  - subsystem-simulation.md
  - arabian-hierarchy-night-followup.md
---

# Night tranche — 2026-12-15 02:30 CET

## Scope and evidence

Continues the previous Person replay investigation. The bounded increment is
startup of the same controller, not an unrelated call-graph sweep. No production
code changed; no visible runtime, window, level or port 9090 accessed. Existing
changes preserved; no staging or commits. Animation and particles were not widened
in this tranche. `staffrm` remains visually unverified.

Fresh original PE SHA-256:
`6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7`.

The retained `Game_InitGameMode 006a3150` dossier
`ev_4be958a166a236ea98fba3a0442cff9337305b02f89762422d89c029f951b4c6`
shows `PUSH 0; MOV ECX,00a03c70; CALL 0040c24d` at
`006a3b82..006a3b89`. Original bytes at `0040c24d` are
`e9 ae 15 01 00`, a JMP to `0041d800`. This is a conditional static caller,
not proof that every normal game startup takes this path.

New complete Ghidra dossier:
`ev_cfa738459018901e59d28ec7a52fded1b59f31f7270e1c1b53964f17a829d2a7`.
Repo-local bundle and complete function record:
`tools/rea/person-replay-stream-night-20261215-evidence-r2/{evidence.json,replay-open.json}`.
The exporter target was read back and parsed (49,277 bytes, one Evidence record).
No overall progress percentage is claimed; shared pre-existing tracker files were
not overwritten by this narrow run.

## Startup order from 0041d800

| Address | Observed operation |
|---|---|
| `0041d803..0041d808` | Nonzero controller+24 bypasses all startup work. |
| `0041d80a..0041d815` | Set controller+24 to 1, then copy the supplied DWORD mode to +28. |
| `0041d818..0041d823` | Call `0040ae2a → 0064ebe0` with ECX=`[00aa1484]`; set returned entity+11c to zero. |
| `0041d82d..0041d83f` | Only controller+4==0 and mode 1 or 2 admit companion initialization. |
| `0041d841..0041d858` | Call slot+10 on embedded controller+14, then +1c, each with `(0,0)`. |
| `0041d85b..0041d865` | Call slot+10 on embedded controller+0c with `(0,0)` regardless of the companion gate. |
| `0041d868..0041d877` | Emit the starting-layout-replay diagnostic. |
| `0041d87a..0041d882` | Immediately call `0040832d → 0041d8c0` on the same controller, then RET 4. |

Consequences: startup does **not** wait for the next Person tick before entering
replay processing. The +24 field is a reentry guard, not a pure indication of
whether this invocation changed anything. No +30 countdown initialization occurs
in this function. Do not initialize that field by assumption in a future port.
EAX is not assigned a stable semantic result by this routine.

The prior completion path calls the same virtual slot with `(0,2)` rather than
`(0,0)`. This is additional reason not to call those operations frees or closes.
The subsequent [stream-binding tranche](person-replay-stream-night-followup.md)
resolved the constructor-bound backend: slot+10 is seek (007f8fb0), and slot+8
reads linked memory blocks (007f8dd0). Thus `(0,0)` selects the beginning and
`(0,2)` selects logical end. The startup probe below still uses synthetic services;
its original scope has not been retroactively widened.

## Original-instruction acceptance

Run with the already installed isolated interpreter (system Python lacks Unicorn):

```sh
/home/bazzite/tools/opentpi-oracle-venv/bin/python tools/person_replay_start_x86_probe.py
/home/bazzite/tools/opentpi-oracle-venv/bin/python -O tools/person_replay_start_x86_probe.py
```

Dependencies checked in-process: Unicorn 2.1.4 and pefile 2024.8.26. The probe maps
the SHA-bound original PE, executes `0041d800`, and intercepts only the getter,
stream slot+10, diagnostic and replay-tick boundaries. Those services return
synthetic results; the replay tick and its eight-scheduler completion are **not**
executed by this probe.

Sixteen independent combinations cover active={0,1}, mode={0,1,2,3},
controller+4={0,1}. Each verifies the entire 0x440-byte controller image,
0x200-byte entity image, ordered boundary calls, embedded receivers, virtual
arguments and RET 4 stack cleanup. Initial unused bytes are poisoned. The results
are retained in `tools/rea/person-replay-stream-night-20261215-evidence-r2/start-probe.json`.
Normal and optimized Python passed with byte-identical JSON. A deliberately
mutated in-memory instruction immediate (0041d811: startup active value 1→2)
was rejected with `complete owner image`; the original executable was untouched.
This negative control establishes that the probe can detect a wrong state write.
It is not a second implementation's golden and no managed parity is claimed.

Limits: callback mutations, invalid objects, actual stream contents, stream
ownership and the internals of the getter/tick are outside this acceptance.

## Verification and next boundary

- Focused ModelTransformComposerTests: 8 passed, including both Arabian WAD tests.
- Full OpenTP.Files.Tests: 1,827 passed, zero failed/skipped.
- FileTools build with `-p:EnableProjectDataOnBuild=false`: zero warnings/errors.
- `git diff --check`: clean before documentation consolidation.
- Global docs validation still reports the same five pre-existing pages:
  `flyingride-rea-terrain-angle-integration.md`, `subsystem-camera.md`,
  `filetools-audio-playback.md`, `filetools-sam-references.md`,
  `tpw-hoardings-and-land-buying.md`.
- No visual acceptance performed, no gameplay integration added.

REA preflight successfully advertised `analyze_function(procedure, detail)` and
the checked-in plan passed tool-name validation. Initial `open_binary` failed
because this cron environment omitted `GHIDRA_INSTALL_DIR`. Reusing the existing
ASCII-path installation fixed it without installing/upgrading anything:

```sh
GHIDRA_INSTALL_DIR=/home/bazzite/tools/ghidra_12.1.4_PUBLIC \
  node tools/rea/native-batch.mjs tools/rea/person-replay-stream-night-20261215.json NEW_OUTPUT_DIRECTORY
```

The client selects the repo-backed `OpenTP.gpr` read-only through REA. No fresh
whole-binary analysis or direct-PE fallback was needed. Original PE disassembly
was used only to corroborate the thunk edge.

Next bounded question: find the constructor/vtable assignments of the three
embedded streams at controller+0c/+14/+1c, then identify slot+8 and slot+10.
Startup and completion argument pairs now constrain that investigation, but do
not resolve it. Preserve the Arabian loader-flag and isolated visual tasks for
subsequent tranches; do not infer a rendering fix from this replay work.
