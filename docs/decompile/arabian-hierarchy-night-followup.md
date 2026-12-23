---
title: Arabian hierarchy and Person replay follow-up
summary: Bounded native matrix-mode audit, raw Arabian nodes and Person replay completion boundary.
kind: reference
status: active
audience: both
last_verified: 2026-12-15
source_paths:
  - OGData/Game.exe
  - tools/arabian_hierarchy_audit.py
  - source/OpenTP.Files/Formats/Model/ModelTransformComposer.cs
related:
  - subsystem-simulation.md
  - native-animation-model-binding.md
---

# Night tranche — 2026-12-15 02:00 CET

## Scope and reproducibility

No production code changed; no visible runtime, window or MCP 9090 accessed.
No staging or commits. Existing dirty work preserved.
Original executable SHA-256 freshly checked:
`6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7`.
Existing complete REA/Ghidra dossiers were reused, not re-decompiled.

Raw corpus: `python3 tools/arabian_hierarchy_audit.py`.
The retained result is [arabian-hierarchy-raw-20261215.json](arabian-hierarchy-raw-20261215.json).
Normal Python and `python3 -O` produced identical JSON. The audit uses the pure
RefPack decoder from `tools/native_animation_model_binding_x86_oracle.py`, not
that script's CLI/native oracle. That currently untracked dependency must be
preserved for reproduction. It enumerates both archive directories and selects
exactly one filename-matched primary MD2 per archive; this is a file-identity
claim, not native template-loader reachability.

## Matrix inheritance: exact branch gates

Full parent Evidence:
- `00499b30`: `ev_cfcd4e268454d234160b1e216c5f44f75afe4e1d68e23c729dbbe6295c5c94af`, durable `opentpi-neighbor-evidence-batch-k-20261214-r1/evidence.json` under `/home/bazzite/.hermes/cache/`.
- `004dbfc0`: `ev_341c3e9cc3ae2af5a7a855047273c0e60fbcf8a51903ce1bf047ca8011e9462a`, durable `opentpi-neighbor-evidence-snapshot-20261214-r1/evidence.json` under the same cache.
- `00499ab0`: `ev_5f3fff34304a7c63b68e256d417e4513c274553109c303dc0ddda28d13ff7ca3`, durable batch J.

Original PE disassembly corroborates the gates and thunk `00401eab JMP 004dbfc0`.
These are static instruction observations, not an original-executable run.

| Site | Gate and effect |
|---|---|
| `00499b3b..00499b42` | Node DWORD+0 bit `0x20000000` clear selects the unconditional local-matrix composition at `00499efe..00499f0c`. |
| `00499b4e..00499b79` | When that bit is set, index is `(ushort(node+50)-ushort(owner+46))*20`. Read the separate output-table row's flags. Skip local composition/publication only when `(flags & 0x20)!=0 && (flags & 0x0e)==0`. This is not a test of the node's low flags. |
| `00499b7f..00499b88` / `00499efe..00499f07` | Pass local matrix `node+10` and the accumulated matrix by address through `00401eab` to `004dbfc0`. |
| `00499b92..00499ba6` | After composition in indexed mode, descriptor flags `0x40040` together with parent-node bit `0x200000` admit a separate geometry-derived adjustment path. Otherwise copy 16 DWORDs to the output-table matrix pointer. |
| `00499f12..00499f21` | Both node bits `0x10000000` and `0x10000` are required for `004042dc → 004dffc0`. This is a separate post-composition action. |
| `00499f29..00499f6b` | Walk node+0c children through sibling+8. Child bit `0x40000000` skips that child's recursive invocation. Each visited child receives a **copy of all 16 accumulated matrix DWORDs** before `CALL 00499b30`. |

`004dbfc0` copies its second matrix to a temporary, writes the 12 affine
basis/translation cells back into that second matrix and preserves its other
four cells. Its translation expressions include the parent's full basis, not
just its translation. This supports full-basis composition on the ordinary path,
not unconditional equivalence between the managed composer and every native mode.
`00499ab0` itself requires bit 0 in both its instance and instance+28 resource,
gets an initial matrix via `004da200`, and starts from the loaded image+78 root.

### Actual Arabian source nodes

| Primary entry | Primary meshes | Body parent link | Raw flags |
|---|---:|---|---|
| `info.MD2` | 5 | `foodkiosk @2394 → base @22f4`; `window/neck/monitor → foodkiosk` | All primary nodes `0x1`; four additional linked helper nodes `0x200`. |
| `staffrm.MD2` | 2 | `tent @2c90 → base @2bf0` | Both primary nodes `0x1`; three additional linked helper nodes `0x200`. |

Offsets are **file-relative hexadecimal**, not allocated pointers. The JSON retains
complete matrices, child/sibling/parent links and archive/decoded-entry hashes.
None of these raw nodes carries the four high-bit gates above. If unchanged at
walker admission they take the ordinary composition path. **Loader/runtime flag
writers and indexed output-table initialization have not yet been traced for
these two assets**, so raw flags cannot establish their final live modes.
No object-specific exception was introduced.

## Connected Person suffix: layout replay completion

Reused snapshot parent dossiers:
- `Person_SimulationTick 00649450`: `ev_071d1803b902627cc33664a7018d61b0ccecf24013c39f67d89281520b849c0c`.
- `0041d8c0`: `ev_8c1d4e4a0e61a7212a60cd1a76b7b15cd5d465f6f725631a511ef040a7ad2604`.
- `0041ddd0`: `ev_5f0de18da21346af6cb8c2db7bad98e0257a9087019646fe8435180f9cb88d78`.
- `006665e0`: `ev_8bb1532a9281523ff4dd71887558bacf30330bf0dea67da9dd7f204ed80c8cfa`.
- `0064ebe0`: `ev_db3d61dfc622a1bc185af282ac80d5208b9865d7ac0e58dee83bb0b8161923ca`.

The reachable suffix after `005d65e0` calls `0040832d → 0041d8c0`
with ECX=`00a03c70` at `0064986d..00649872`; an earlier Person return can
bypass it. Native strings identify layout/action replay, not ordinary visitor AI.
When controller+24 is zero it returns. Otherwise diagnostics precede
`006665e0(0)` (writes `00af7514=0`). Mode controller+28 selects immediate
processing (0), countdown processing (1 or 2), or no record processing.
The record handler is `004049cb → 0041ddd0`.

Handler-zero completion calls virtual slot +10 with `(0,2)` on the **embedded
subobject address controller+0c**; if controller+4 is zero it does likewise at
+14/+1c. These calls are not proven frees or closes. It then sets controller+24=0,
+8=1, calls `0040bc5d → 006a6cf0` **eight times**, calls
`00401073 → 00479f70`, obtains an entity through `0064ebe0` with ECX=`[00aa1484]`,
and stores entity+11c=1. The getter returns the DWORD stored at
`00aa18b0 + 20*WORD[map+1eab5a]`, not the address of that slot.

Timed processing still reaches `0041dbb4..0041dbda` after completion: decrement
controller+30; only mode 1 with a record attempt clamps an unsigned result above
2 to 2. Thus zero can wrap before the clamp. Do not model this as an early-return
cleanup or a saturating timer. No end-to-end managed replay port or native
execution is claimed; injected engine services would need their own admission.

**Next missing boundary:** `0041ddd0` reads one byte via virtual slot +8 on
controller+0c at `0041dddb..0041ddee`; a result other than 1 returns zero. Identify
the stream backend before generalizing EOF or read-failure semantics. The later
[stream-binding tranche](person-replay-stream-night-followup.md) identifies the
constructor-bound reader and proves slot+10 is seek, not release. Recording
allocation and handler interpretation remain the next boundaries; this is not a
reason to sweep another unrelated call-graph frontier.

## Verification and continuity

- `dotnet test source/OpenTP.Files.Tests/OpenTP.Files.Tests.csproj --no-restore --filter 'FullyQualifiedName~ModelTransformComposerTests' --verbosity quiet`: **8 passed**, including both real Arabian WAD footprint tests.
- Full same project, without filter: **1,827 passed**, zero failed/skipped.
- `dotnet build source/OpenTP.FileTools/OpenTP.FileTools.csproj --no-restore --verbosity quiet -p:EnableProjectDataOnBuild=false`: **0 warnings, 0 errors**.
- `git diff --check`: clean. Global `python3 tools/validate_docs.py` remains blocked by five unrelated pages: missing frontmatter in `flyingride-rea-terrain-angle-integration.md`, `subsystem-camera.md`, `filetools-sam-references.md`, and `tpw-hoardings-and-land-buying.md`; missing required project sections in `filetools-audio-playback.md`. None is changed by this tranche.
- Visual `info`: user-confirmed previously; not re-observed this tranche.
- Visual `staffrm`: **still not verified**. No sandbox was launched and no live user session was disturbed.
- Next: trace loader flag writers for the precise primary records and output-table modes; resolve replay stream vtable; separately prepare an isolated visual capture of `staffrm` without using the user's 9090 runtime.
