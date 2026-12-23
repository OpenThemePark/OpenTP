# Token55 downstream executable increment

## Outcome

Research-only original-instruction execution now continues through:

`00409aa7 -> 0048d490 -> 00407e4b -> 0041cd50` (replay-active early return), then `00403e4f -> 004748c0 -> 0086fab0`, returning through the original tail chain.

**004748c0 and the actual CRT conversion at 0086fab0 execute without a service stub or injected numeric result.** Normal and optimized Python each pass 68 cases: 67 bounded returns and one expected null-selection fault. All three instruction-mutation controls are rejected. This is controlled Unicorn execution, not hardware x87 qualification, original-session observation, production implementation, or live gameplay integration.

## Evidence recovery and identity

- Original PE: `OGData/Game.exe`, SHA-256 `6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7`; checked by each invocation.
- Recovered the entire retained `tools/rea/token55-slice-20261215-0701-evidence/downstream.json`, including assembly and pseudocode, before extending execution. Evidence `ev_b381452cfaea7cdde45a4421930314039f37d09138342005ba85d1dfae06c71e`; function body 299 bytes, `004748c0..004749ea` inclusive.
- `token55-downstream-20261215-0742-recovered.json` is a selected-field projection of that complete parent, not a new REA dossier.
- Exact original-PE objdump output for the full body and `0086fab0..0086fad6` is retained in `token55-downstream-20261215-0742-instructions.txt`. This corroborates the existing dossier and qualifies the small original CRT instruction sequence; no repeated decompilation or fresh REA session/batch was needed. Consequently no new listTools call or batch was performed. Any future batch still requires schema discovery first.
- Read AGENTS.md, the preceding report/probe, REA skill, native guide and evidence guide. Preserved all existing dirty files.

## Instruction-backed behavior

The probe enters the original token55 thunk, rather than calling the downstream body in isolation. Handler gates both equal 2 in this increment; configuration byte bit2 independently determines whether the handler clears global `0x4040`. Previous gate/producer-replacement coverage remains in the previous probe, unchanged.

Node selection is checked at `0047492a` against four distinguishable synthetic nodes:

- Owner `+3c` bit2 set, global `0x100` clear: owner `+60`.
- Both set: `[00a256a8]+68`, falling back to `+64` only if selected node `+8` has `0x10000`.
- Owner bit clear, global bit set: `[00a256a8]+68`, ignoring that fallback flag.
- Both clear: walk owner `+58` through node `+68`, skipping `+8 & 0x2000`. Both first-node acceptance and one skipped node are exercised.

Selected node `+100` points to the fixture with DWORDs `+c/+10`. A null list faults at `0047492a`; handler effects have already occurred and are included in complete postimage checks. Other malformed graphs and cycles are not admitted.

At `00474945..0047497d`, owner `+4` selects configuration `+148`, or `+268` when the **post-handler** flags contain either `0x40` or `0x4000`. The assembly explicitly writes zero to the high stack DWORD at `00474971`, copies the low DWORD at `00474979`, then FILDs a QWORD at `0047497d`. The probe checks that entire source QWORD before execution, and executes `FSQRT` at `00474981`.

Actual CRT code saves CW, ORs rounding-control bits with `0x0c00`, loads that CW, executes `FISTP QWORD`, restores CW, and returns low/high DWORDs in EAX/EDX. The probe checks EAX against integer `isqrt` of the admitted unsigned input, EDX=0, and exact CW restoration at `00474988`, before original `INC EAX`. For source `0xffffffff`, observed conversion is EAX=65535, EDX=0; the original increment then makes the bound delta 65536. The reference is an independent integer expectation, not a generated golden from another floating-point implementation.

Bounds use wrapping signed 32-bit arithmetic and signed branches. Both lower bounds use `[00a2aa5c]`; upper thresholds are wrapped `[00a2aa5c]+[00a2abe4]` and `[00a2ab54]+[00a2ac44]`, with threshold-minus-one on the clamp path. Final stores are checked in order: `00a17ec0`, `00a14c94`, `00a183e4`, `00a14c20`. No gameplay names are assigned to these coordinates, bounds or configuration fields.

## Coverage and verification

- 32 factorial selection/source cases: owner mode, flags in `{0,0x100,0x40,0x4140}`, fallback bit and handler-clear gate.
- 32 numeric cases: sources `{0,1,2,15,16,17,0x80000000,0xffffffff}` crossed with PC53 CW `{0x027f,0x067f,0x0a7f,0x0e7f}`. Inputs include perfect squares and adjacent values, unsigned high bits, and negative/near-overflow coordinate fixtures.
- Four additional cases: first list node accepted, negative bounds/coordinates, upper-threshold signed overflow, and null list.
- All four selected fixture node addresses are observed across successful cases.
- Every case compares the entire 9,277,440-byte mapped PE and entire 32,768-byte object arena against expected effects. Unexpected writes are rejected. All native write events and instruction addresses are retained.
- Complete stack changed-byte lists and pre/post hashes are retained for the 65,536-byte stack; no full stack-content parity claim. Successful cases check stack cleanup, callee-saved registers and original entry order.
- Every mutation alters only a private mapped-image copy; original PE is never written.

| Mutation | Original address | Required rejection |
|---|---|---|
| Remove original INC EAX | `00474988` | `complete PE effects` |
| Change zero high widening DWORD to one | `00474975` | `zero extended source` |
| Remove CRT rounding-control override | `0086fabf` | `CRT integer conversion` |

## Commands and actual results

Working directory `/home/bazzite/Documents/repos/OpenTPI`; existing Python environment, no install:

```sh
/home/bazzite/tools/opentpi-oracle-venv/bin/python -B tools/token55_downstream_20261215_0742_probe.py
/home/bazzite/tools/opentpi-oracle-venv/bin/python -B -O tools/token55_downstream_20261215_0742_probe.py
```

Both final commands exited 0 with empty stderr. Their complete stdout was captured into the normal/optimized JSON files below; outputs are byte-identical (775118 bytes each), SHA-256:

`97eb4870397f071d13a3df5984f73f24bda4b13db0f0af5991cc0e050e45ee98`

Dependency admission checks Unicorn 2.1.4 and pefile 2024.8.26. The first run completed behavioral cases and mutation checks but caught an incorrect hard-coded total (100); corrected to the explicit factor expression yielding 68 and reran both modes. Initial dossier reading was paginated; a partial JSON parse failed, then all pages were recovered and parsed before analysis. Editor diagnostics use a different Python environment and cannot resolve these packages; actual pinned-environment executions succeed.

## New artifacts only

- `tools/token55_downstream_20261215_0742_probe.py`
- `tools/rea/token55-downstream-20261215-0742-recovered.json`
- `tools/rea/token55-downstream-20261215-0742-instructions.txt`
- `tools/rea/token55-downstream-20261215-0742-normal.json`
- `tools/rea/token55-downstream-20261215-0742-optimized.json`
- `tools/rea/token55-downstream-20261215-0742-report.md`

## Limits and next boundary

The numerical admission is masked-exception PC53 with an initially empty x87 stack and the four rounding modes above, finite unsigned DWORD input. No PC24, hardware-vs-Unicorn FSQRT qualification, occupied caller x87 stack, exception-state preservation or historical CPU equivalence is claimed. Explicit configuration/node/global fixtures establish instruction behavior, not actual game object construction, resource binding, scheduler activation or save restoration. Producer execution still uses the admitted replay-active early return; recording backend work is not exercised.

The downstream service boundary is removed **only in this new controlled probe**. The earlier constructor/controller/teardown probe remains unchanged and is not relabelled as having executed this continuation. No production files, existing reports/probes, runtime/9090, Godot, Claude, staging or commits were touched.

Reusable procedure retained here: recover complete parent evidence first; corroborate exact CRT bytes; preserve the handler's pre-body effects; observe source widening and original conversion return; compare entire PE/object images; retain all stack changes; reject targeted instruction mutations under both normal and optimized Python. Parent review checked the complete probe and retained instructions, then freshly reran both modes. `parent-normal.json` and `parent-optimized.json` are byte-identical to each other and the worker output. Programmatic aggregation confirmed 68 cases, 67 returns, one fault, four selected node addresses and three rejected mutations. `git diff --check` passes. Documentation validation still reports the five known unrelated failures (terrain-angle integration, camera, FileTools audio, FileTools SAM, TPW hoardings). No production build or visual acceptance was needed/performed for this research-only slice. The CRT intermediate EAX/EDX is asserted; final caller EAX and complete x87 status are not asserted, so this is not full register/return parity. Simulation and stream follow-up pages now distinguish the new controlled continuation from the unchanged constructor/teardown probe.
