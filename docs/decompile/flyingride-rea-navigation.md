---
title: FlyingRide REA navigation port
summary: Executable-backed orbit and loiter waypoint mechanics, retained REA provenance, and bounded x86 differential verification.
kind: reference
status: active
audience: both
last_verified: 2026-11-07
source_paths:
  - OGData/Game.exe
  - source/OpenTP.Simulation/FlyingRides/FlyingRideNavigationCore.cs
  - tools/flyingride_x86_oracle.py
related:
  - subsystem-flyingride.md
  - ../summary/current-state.md
---

# FlyingRide navigation port

## Scope and implementation

`OpenTP.Simulation.FlyingRides` now implements two actual waypoint mechanics:

- **Orbit/return navigation**: `AdvanceOrbitWaypoint`, original `006b41f0–006b42b5`.
  It commits the old target, increments the four-corner cycle, and sets X/Z to
  island position ±25000 and Y to signed `max(wrap32(islandY+5000),14000)`.
  It neither consumes RNG nor changes flight state. The caller must resolve
  the slot's island-table owner before invoking this operation.
- **State-3 loiter planning**: `PlanLoiterWaypoint`, original `006b4310–006b4bb2`.
  It commits the old target, consumes exactly one RNG value, tries the signed
  dominant-axis continuation or the ordered four-probe fallback, raises the
  clearance threshold by 5000 only after a rejected full lap, snaps to grid,
  queries both endpoint heights, and queries the selected endpoint **again**.
  Equal heights select the current-position endpoint. The result is offset by
  5000 and clamped to at least 12000. It does not change flight state.

The planner preserves the non-floor negative grid rule: an exact negative
multiple such as −20000 snaps to −30000, not −10000. Signed 32-bit overflow and
`INT_MIN` absolute-value behavior are preserved explicitly. No retry limit or
invented default waypoint is introduced into the original clearance loop.

The 0x122c-byte state image retains all unrelated bytes and raw handle cells;
slot views start at **+0x5c**, stride **0xe4**, with 20 slots. This does not
initialize a new original-game island, acquire resources, or implement save
container framing. It supplies storage for the proven mechanics without
inventing meanings for unknown fields.

## Explicit boundaries and incomplete integration

`IFlyingRideNavigationEnvironment` supplies:

1. One signed low-DWORD ParkMap RNG result, in the original call order.
2. Clearance cost at candidate X/Z (`006b4df0`), not a guessed constant.
3. Terrain height **after original `004a8760` → `__ftol` truncation**, before the
   port multiplies its signed low DWORD by 300.

Cell conversion and clamping are implemented in the port, proven by both the
inlined branches and `00469ee0`. A zero cell dimension retains the original
upper-bound result −1 instead of being silently normalized.

The runtime supplies none of these boundaries implicitly. Godot is **not**
connected to these helpers. The full 1–9 per-owner movement dispatcher is now reconstructed
and connected to lifecycle/control operations in `FlyingRideDomainCore`, with ordered registry
iteration and a tested scripted-boundary scenario; see `flyingride-rea-movement.md` and
`flyingride-rea-domain.md`. Actual numerical/terrain/engine adapters and Godot scheduling
remain separate obligations.
The supplied executable proves Theme Park **Inc** behavior; it does not prove
that Theme Park **World** has identical code or constants.

## REA provenance

Analysis uses the checked-out and built REA **6.8.0**, checkout
`abfccc0683e73ee396087309ab98c78c9f6dde4b`, and its native investigation and
Evidence workflow guides. REA opens the existing Ghidra **12.1.4** project via
`existing-project-private-copy-v1`, read-only. Original executable and canonical
project are not opened for mutation by the backend. Prior project analysis
completeness/settings remain unknown; existing annotations are not fresh findings.

Executable SHA-256:
`6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7`.
Ghidra analysis-profile digest:
`717e185ee63c0009f65b5d8d376051189c5ed129b420833c16cc8a47ef7a0b10`.

| Observation | REA Evidence ID |
|---|---|
| Orbit dossier: pseudocode, assembly, references, CFG and p-code | `ev_fee6a8f6049f8df5c06575a41eaadb59b4c98ecbf52b09615427f4ca1c620482` |
| Loiter dossier | `ev_a60bc58b6cd566e2b9ec2a1bbceb4633a6c55b14dc27071dcc2059d73872701c` |
| Cell clamp dossier | `ev_0be5102b8434c09c01e92de8e03ad524f5675b0a2e0e0b3e813119154ceacd5c` |
| Full movement dispatcher dossier | `ev_b9859fc63d94c73c3f8a4535abd5f1fef67346967ddb749c5411a9a227402395` |
| Orbit value-flow graph, 90 nodes / 96 edges, complete at selected seed | `ev_6139e7f1e2a808e2817d45ed3af18669764f4538dd0f3c3d9795e8c4681edb5a` |
| Explicit movement → orbit call path | `ev_d2da741a28935e13e8a15da7ef58e26e5711db8b2e2033bac395823aa8ae3418` |
| Explicit movement → loiter call path | `ev_72baf176385f6be480332871df736994349be47c1f03e382c705bd817d30d8e3` |

The two call paths are found in one hop. Their broader search is **not
exhaustive**: other reachable movement callees were not supplied to the path
builder. A found direct edge is not proof that the whole movement system is ported.

Whole-game parity remains an open REA Unknown:
`unk_75062b1a5e67d32d6f029baee4f015d12c7dba849e9363548fa6b71add3e7c03`.

The verified portable bundle is stored locally outside the Git repository:
`/home/bazzite/Documents/repos/OpenTPI-rea-navigation-verified/evidence.json`
(14 records, one explicit Unknown). It can be imported into a new REA connection;
retained references do not persist automatically between MCP processes.

## Reproduce REA analysis

The batch client uses REA's **public MCP tools**, not a replacement decompiler.
It discovers tool availability, reuses one session, passes retained Evidence
references to `build_call_path`, records the runtime gap, exports the complete
bundle, reads the export back, and closes the native session. It does not change
Hermes registration or other client configuration.

```bash
GHIDRA_INSTALL_DIR=/home/bazzite/tools/ghidra_12.1.4_PUBLIC \
  /home/bazzite/tools/rea-node/node_modules/.bin/node \
  tools/rea/native-batch.mjs tools/rea/flyingride-navigation.json \
  /absolute/path/to/a-new-output-directory
```

`REA_ROOT` optionally selects a different existing REA checkout; the default is
its sibling `../rea`. REA's pinned Node **24.22.1** was installed separately
under `/home/bazzite/tools/rea-node`, not by modifying Hermes's Node runtime.
Existing output directories and evidence exports are never overwritten.

## Differential verification

`tools/flyingride_x86_oracle.py` loads the SHA-bound original PE into Unicorn
**2.1.4**, x86-32. It does not launch Windows, Wine, the game process or OS imports.
It whitelists helper execution, caps instructions, refuses unexpected code paths,
and runs the **original orbit/planner/clamp and x87 truncation instructions**.
For planner cases, RNG, clearance responses and integer terrain samples are
explicit fixture-controlled boundaries, not claimed original implementations.

The fixture contains **384 real emulated executions**: 128 orbit and 256 loiter
cases. Tests compare each complete 0x122c-byte post-image by SHA-256, all recorded
changed words, and ordered boundary-call arguments. Cases cover all 20 slots,
all orbit corners, negative/exact-multiple grid coordinates, signed overflow,
`INT_MIN`, zero cell dimensions, rejected probe laps, terrain boundaries and
repeated endpoint queries. No original executable bytes are embedded in the
fixture. These are helper-level differential results, **not** whole-game runtime
or terrain/RNG implementation equivalence.

```bash
/home/bazzite/tools/opentpi-oracle-venv/bin/python \
  tools/flyingride_x86_oracle.py --check

dotnet test source/OpenTP.Simulation.Tests/OpenTP.Simulation.Tests.csproj \
  --no-restore --filter FullyQualifiedName~FlyingRide
```

The oracle environment needs `unicorn==2.1.4` and `pefile==2024.8.26`.
Without `--check`, fixture generation requires a nonexistent output file.
Hand-authored tests separately describe corner order, height overflow,
negative-grid behavior, strict rejection at equal cost and threshold escalation.
