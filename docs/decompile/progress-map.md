---
title: OpenTPI decompilation progress map
summary: REA dossier coverage and address map for the current Ghidra project inventory, with an explicit incomplete-denominator caveat.
kind: reference
status: active
audience: both
last_verified: 2026-12-14
source_paths:
  - OGData/Game.exe
  - tools/rea/decomp-progress-inventory.json
  - tools/decompilation_progress.py
  - docs/decompile/progress-map-data.json
related:
  - native-animation-model-binding.md
---

# Decompilation progress tracker

The page `progress-map.html` is a local snapshot generated from REA's complete `list_procedures` result and retained `analyze_function` dossiers. The metric is **unique internal, non-thunk functions with pseudocode Evidence / internal, non-thunk functions in the selected Ghidra project inventory**. Dossiers are keyed by the resolved procedure entry in `normalized_result.procedure.address`; if REA was asked about an address inside a function body, the containing function entry is counted. It is count-weighted, not byte-weighted and not source-code matching.

## Current snapshot (2026-12-14)

- Game.exe SHA-256: `6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7`
- Ghidra 12.1.4; project fingerprint `d6bfd3c7588600315d1ee55e5db4eab77bb4b32b6d9dd71f9e595893f7131e8b`
- Current inventory: 16,049 internal non-thunk functions (21,954 procedure entries total; 388 external entries and 5,517 thunks excluded)
- Canonical cumulative REA dossier ledger: **1,332 / 16,049 = 8.299583%** (65 snapshots; 309 ledger entries are absent from the current full-Evidence scan).
- Current fully revalidated baseline: **1,023 / 16,049 = 6.374229%**. Latest raw scan: `2026-12-14T17:25:02+01:00`, 9,701 JSON files. The 11 batch-A, 11 batch-B, 22 batch-C, 26 batch-D, eight batch-E, nine batch-F, nine batch-G, 19 batch-H, eight batch-I, 87 batch-J, 64 batch-K, 59 batch-L, and 67 batch-M dossiers are present; no scan-only addresses remain. The pre-G JSON archive preserves 710 dossiers (732 Evidence records): `/home/bazzite/.hermes/cache/opentpi-neighbor-evidence-snapshot-20261214-r1/evidence.json` (SHA-256 `c637cfbef8ed4965fa708f6db258c47f86fa499e1f92d719f9204b598c54e63e`). Batch-G through batch-M plans, manifests, and Evidence bundles were copied byte-identically to the corresponding `/home/bazzite/.hermes/cache/opentpi-neighbor-evidence-batch-<letter>-20261214-r1/` folders.
- Reconciliation detail: **309** canonical ledger entries are absent from the current full-Evidence scan; all are excluded from the conservative baseline, and there are zero scan-only addresses. Batches J–L recovered five of the six historically missing addresses (`00499ab0`, `00499b30`, `004e01e0`, `00499350`, `0049a0a0`); `006e0490` remains absent. Batches C, E, F, G, H, I, J, K, L and M refreshed 60 historical ledger entries in total. The retained scan at `2026-12-14T16:11:12+01:00` counted 1,027 dossiers; the current count is lower by four, but the prior address set was not persisted. A stale task-list snapshot reported 992 ledger / 958 scan, 45 ledger-only and 11 scan-only; its timestamp and address sets are unavailable, so those per-address differences cannot be reconciled. The current scan is independently revalidated at 1,023 with zero scan-only.
- 8% target: **1,284 / 16,049**. The cumulative ledger exceeds it by 48, but the conservative full-Evidence baseline remains **261 dossiers short**. The 309 ledger-only entries cannot substitute for validated work.
- Since the previous canonical ledger of 992: **340 additional unique dossier addresses** are retained: 11 batch-A, 11 batch-B, 20 new batch-C, 26 batch-D, seven batch-E, eight batch-F, six batch-G, 17 batch-H, seven batch-I, 68 batch-J, 51 batch-K, 48 batch-L, and 60 batch-M dossiers. Batches C, E, F, G, H, I, J, K, L and M also refreshed 60 historical ledger-only dossiers; all batch-A through M Evidence bundles are present in the current scan.
- 63 dated snapshots: 46 (0.286622%) → 53 (0.330239%) → 54 (0.33647%) → 59 (0.367624%) → 60 (0.373855%) → 90 (0.560783%) → 120 (0.74771%) → 168 (1.046794%) → 205 (1.277338%) → 386 (2.405134%) → 391 (2.436289%) → 392 (2.44252%) → 402 (2.504829%) → 404 (2.517291%) → 429 (2.673064%) → 453 (2.822606%) → 459 (2.859991%) → 472 (2.940993%) → 485 (3.021995%) → 507 (3.159075%) → 512 (3.19023%) → 527 (3.283694%) → 548 (3.414543%) → 594 (3.701165%) → 643 (4.00648%) → 687 (4.280641%) → 730 (4.54857%) → 773 (4.816499%) → 815 (5.078198%) → 845 (5.265126%) → 847 (5.277587%) → 855 (5.327435%) → 857 (5.339897%) → 858 (5.346127%) → 860 (5.358589%) → 862 (5.371051%) → 864 (5.383513%) → 865 (5.389744%) → 867 (5.402206%) → 870 (5.420898%) → 870 (5.420898%) → 872 (5.43336%) → 877 (5.464515%) → 878 (5.470746%) → 883 (5.5019%) → 884 (5.508131%) → 886 (5.520593%) → 899 (5.601595%) → 916 (5.707521%) → 921 (5.738675%) → 932 (5.807215%) → 968 (6.031528%) → 992 (6.18107%) → 1,014 (6.318151%) → 1,034 (6.442769%) → 1,060 (6.604773%) → 1,067 (6.648389%) → 1,075 (6.698237%) → 1,081 (6.735622%) → 1,098 (6.841548%) → 1,105 (6.885164%) → 1,173 (7.308867%) → 1,224 (7.626643%) → 1,272 (7.925727%) → 1,332 (8.299583%)
- Existing Ghidra `user_defined` function labels: 101, shown separately; they do not count as dossiers or verified semantics.

Metric correction note: the 884 → 886 snapshot re-keyed two already-retained full dossiers to their resolved function entries (`0063c630` from request address `0063c680`, and `00648070` from `00648360`). That step corrected the tracker and did not add two new REA analyses.

**Important limitation:** REA reports that the selected existing project's original analysis completeness is unknown. The canonical cumulative ledger ratio is **8.299583%**, while the current fully revalidated baseline and raw scan are **6.374229%**; 309 ledger entries are not present in the current scan. The prior 1,027-dossier scan's address set was not persisted, so the four-count difference is not attributable address by address. The stale task-list 992/958 snapshot is likewise not reconcilable by address because its timestamp and address sets are unavailable. This is not a defensible percentage of all code in `Game.exe`. The map plots function entry addresses, not function-body byte ranges. Establishing whole-binary coverage would require a separately validated complete function-discovery/analysis baseline. No code-matching percentage is claimed.

## Refresh after new REA work

1. Choose a new, nonexistent output directory under the Hermes scratch directory. The native batch runner refuses to overwrite an existing directory.
2. Export a fresh inventory with the checked-in REA plan (this opens the original binary through REA's private Ghidra project copy; it does not edit the canonical project):

```bash
GHIDRA_INSTALL_DIR=/home/bazzite/tools/ghidra_12.1.4_PUBLIC \
  /home/bazzite/tools/rea-node/node_modules/.bin/node \
  tools/rea/native-batch.mjs \
  tools/rea/decomp-progress-inventory.json \
  /home/bazzite/.hermes/cache/scratch/decomp-progress-inventory-NEW
```

3. Merge the new inventory and currently retained REA Evidence into the durable local ledger and regenerate the HTML:

```bash
python3 tools/decompilation_progress.py \
  --inventory /home/bazzite/.hermes/cache/scratch/decomp-progress-inventory-NEW/procedure-inventory.json \
  --evidence-root /home/bazzite/.hermes/cache \
  --update
```

The JSON ledger retains cumulative dossier addresses/Evidence IDs and dated snapshots, so the baseline does not fall if old scratch Evidence is later pruned. Review the updated scope and denominator whenever the selected Ghidra project fingerprint changes.
