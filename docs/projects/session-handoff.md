---
title: Buzzy selective session handoff
summary: Entry point for independent recovery without loading the complete project.
kind: project
status: active
audience: both
last_verified: 2026-12-15
source_paths:
  - tools/session_verify.py
related:
  - session-lifecycle.md
  - roadmap-live-gameplay.md
---

# Current checkpoint — Buzzy takeover

## Purpose
Keep project knowledge independent from conversations.

## Responsibilities
Buzzy pilots; temporary executors return bounded evidence.

## Entry Points
Read this checkpoint and only next-action sources.

## Dependencies
Existing Hermes gateway, Git worktree, local Python/.NET and retained evidence.

## Build / Test
`python3 tools/test_session_lifecycle.py`; `python3 tools/session_verify.py`.

## Current State
See the measured results and blockers below; no whole-game completion claim.


## Identity / preservation
Repository `/home/bazzite/Documents/repos/OpenTPI`, branch `main`, inherited HEAD
`bf8f540` (verify at restart). Prior work: Hermes/user; this lifecycle tranche: Buzzy.
No reset, clean, staging, commit or original binary/Ghidra modification allowed.
984 inherited modified/untracked files copied (189080350 bytes) to sibling
`OpenTPI-buzzy-preservation-20261215/dirty-files.tar`; SHA256 manifest alongside.
Do not restore over newer work. Parent session remains active; test sessions must not
edit its state or take over its production work. No Claude or paid API fallback.

## Completed / decisions
- PDF mission read; native config, sessions, cron, provider usage and project instructions audited.
- Existing roadmap retained; no replacement board or model polling scheduler.
- Added scoped lifecycle policy, verification receipts/lock and unit tests.
- Initial behavioral tests: duplicate completion, interrupted receipt, overlapping lock pass.
- Compression unchanged: 0.5 threshold/0.2 target. Enabling checkpoint_required is
  incompatible with native Codex app-server; project checkpoints are explicit.
- Historical Hermes session: default/20261211_203701_421d72. Search narrowly only if needed.

## Technical frontier / evidence
Replay read/seek native original-instruction probe already exists (Hermes), documented in
`docs/decompile/person-replay-stream-night-followup.md`, acceptance lines 116–145.
Script `tools/person_replay_stream_x86_probe.py`; Python
`/home/bazzite/tools/opentpi-oracle-venv/bin/python`. Execute normal and `-O`; compare
JSON observations. This is a declared two-block fixture, not whole replay, allocator,
writer, runtime scheduler or rendered-game acceptance. Do not redecompile it.
Canonical game roadmap remains `docs/projects/roadmap-live-gameplay.md` (read only
relevant section). Production integration status is partial, not globally validated.

## Completed recovery test — historical recipe (do not repeat)
Read this file + AGENTS.md, then run `python3 tools/session_verify.py --resume-test`.
It runs the retained stream probe normally and optimized exactly once in a new receipt,
compares both JSON outputs, and saves proof under `tools/session-state/`.
Inspect receipt and logs, report recovered constraints, actual result and next boundary.
No gameplay/source changes. No ask-for-confirmation for this scoped read-only proof.
After that, pilot runs `python3 tools/session_verify.py` for local managed-suite/build
baseline. Already completed IDs are skipped, not repeated. Preserve failures as baseline.

## Hypotheses / blockers / budget
- Hourly prompt cause unproven: zero cron jobs in buzzy/default at audit; old default
  continuation script calls Claude and is NOT reused or changed. A standing goal or
  prior gateway continuation remains possible, not established.
- Session quota: 21% used, weekly 3% at 18:42:53Z. Percentages cannot guarantee per-call
  spending. Unattended follow-on is local/no-model; no automated inference loop enabled.
- Broad code/game acceptance and independent review remain incomplete.
- Receipts with running state after lost lock become blocked_interrupted; inspect
  evidence, never repeat ambiguous batch IDs. Other independent work may continue.

## Latest measured checkpoint — 2026-12-15
- Independent session `local-a9a132557c408148e663e44ab34445358ee2ffb94288dd687311204a8f88b2f3`,
  actual model gpt-6-luna: 5 API calls, input counter 23555, output 794, cached-read 60887.
  It independently read the handoff, executed the stream acceptance, inspected receipts
  and returned without human intervention. Parent verified the original JSON equality.
- 13 native stream cases normal == optimized; negative seek-cursor control detected.
- Files 1827/1827; Simulation 946/946; Godot project build 0 errors/0 warnings.
  Commands/logs: `tools/session-state/baseline-*.json` and `*-0.log`.
- Lifecycle tests 5/5, including actual isolated pilot-process kill, inherited child
  lock, blocked ambiguous batch and successful next independent batch. Evidence:
  `tools/session-state/lifecycle-tests.log`. No current chat/process was interrupted.
- New receipts can bind SHA256 inputs; changed inputs block reuse. Old receipts were
  NOT backfilled with after-the-fact hashes. Their statuses are historical only.
- Documentation validation has 5 pre-existing failures; new lifecycle pages pass its
  requirements. Do not repair unrelated pages by guessing their content.
- Other activity changed `docs/decompile/subsystem-simulation.md` and
  `tools/rea/person-record-walker-20261215/REPORT.md` after preservation. Buzzy did not
  edit those files. Reconcile this concurrent work before any gameplay/research batch.
- Read-only inherited goal lookup: default/20261211_203701_421d72 goal is cleared,
  previously 20/20 turns exhausted. No active hourly cron identified.
- Shared quota measured 58% Session / 9% Weekly at 18:51:13Z, from initial 21%/3%.
  Proposed percentage envelope is already exceeded at account level; attribution to
  this task versus other sessions is unavailable. No additional inference workers.
- Buzzy-only future delegation settings read back: Luna/openai-codex, one child,
  8 rounds, 180 seconds, 2000-character summary, fallback_providers=[]; not a hard
  token cap and no claim that current cached session adopted these settings.
- Native no-model cron IDs: resume `72e4339f4d5f` (15m, local/silent if complete),
  morning report `cbb9f91d4531` (08:00 Europe/Paris, origin). No default-profile edits.
  Resume cron manual fire read back: last_status=ok at 19:54:12 CET. Morning delivery
  is configured but not yet observed; inbox rejects no_agent, so origin was used.
  Stop these project jobs at whole-project completion. No second scheduler installed.

## Next action now / rotation gate
The finite local baseline is complete: do NOT rerun unchanged batch IDs or redecompile
the retained stream evidence. Read the tail of the concurrently updated person-record
walker REPORT and its exact referenced evidence to reconcile the technical frontier,
Report reconciliation completed: the latest linked-entry ledger retains two unresolved
boundaries: non-null `receiver+0x1c` / `block+8` chain producers, and concrete
`0089d8e0` entry initializer/vtable/`+0x2c` writer. Source:
`tools/rea/receiver-linked-entry-vtable-field2c-20261215-ledger-r1-evidence/REPORT.md`.
Do not confuse the `0089d3b0` pool with those dynamic entries. Choose a single
connected acceptance from the existing roadmap only when a reliable
model budget can be enforced. Unattended inference is BLOCKED_BUDGET, not running.
Local native cron only resumes uncompleted known verification steps; it cannot invent
or autonomously implement the next gameplay feature. An interrupted ambiguous step
remains blocked while independent steps continue. Main Buzzy conversation is preserved;
no rotation/reset was performed. A fresh pilot can start from this file, not full history.

## Astra checkpoint — 2026-12-15 (supersedes next action above)
- main bf8f540, empty index diff. Historical four passed receipts not repeated.
  FileTools/debugger and Ghidra lock preserved. Walker report and simulation notes
  predate Hermes `tools/rea/receiver-entry-{population-caller-20261215,slot24-target-8a51c0-20261215-r2}-evidence/`.
  Use r2, not the incomplete first directory. No change to their files or originals.
- Added `tools/receiver_slot24_x86_probe.py`. Exact commands, SHA256 inputs and logs:
  `tools/session-state/receiver-slot24-20261215-r1.json` and sibling `-0/-1/-2.log`.
  Oracle venv Python normal and -O, cmp identical, five cases. Actual instructions
  0089d340 → 0089d590 → 0089d8e0 → [vtable+24] → 008a51c0. Slots 99/100 pass;
  wrong high bits, missing link and zero key reject. Lock release before dispatch;
  both +30 bit 3 branches, triple copy, result zero and original key return checked.
  Cells 00948cdc/00948d8c are PE-backed; assigning their tables to these entries,
  block links, IDs, lock services and helper responses are fixtures, not runtime proof.
- Luna follow-up checked against PE: supersedes r1 unknowns for initial stores.
  0089d710 publishes head at 0089d76b or tail link at 0089d762. From block+0xc,
  100 entries stride 0x50 receive the old owner+2c counter at entry+2c (0089d786)
  before 0089d7b0 prepends each to owner+20. Not proof of later active keys/vtables.
- Next: execute 0089d710 twice with controlled 0089d850 allocation, then feed the
  produced blocks to 0089d8e0 at 99/100. Trace actual vtable installation separately;
  keep 0089d3b0 distinct. No gameplay or Godot change.
- Astra pilot; one read-only gpt-6-luna child finished (7 API calls, 38s); quota
  unavailable. No unattended inference or verification job left.

## Durable local shift — 2026-12-15 (current, main bf8f540)
- `python3 -B tools/project_atlas.py --update` then `python3 -B tools/project_atlas.py 0089d710`
  or `Person_SimulationTick`. Rebuildable ~/.local/state/opentpi/atlas-v1.sqlite;
  repo-local REA pseudocode, docs, C#, Python and receipts. Mentions ≠ parity.
  `python3 -B tools/test_project_atlas.py` passed add/no-change/edit/removal.
- `python3 -B tools/local_shift.py`: tools/receiver_population_x86.py now runs
  89d710 → 89d850 (only 86fed9 heap supplied) → 89d7b0 then 89d8e0. Zero owner,
  poison heap. Verified all entry bytes/links, allocation failure and 99/100 crossing.
  `tools/session-state/population-r1-{2,1}blocks.json` + logs: normal == -O,
  65538 and 8 lookups respectively. No vtable inferred; not gameplay acceptance.
- Existing Buzzy scripts opentpi-resume.sh / opentpi-report.sh extended and tested
  directly. Every 15 min one remaining size (3,655,656) under existing lock and
  reference hashes, plus incremental index. Inspect receipts, never requeue blindly.
  08:00 Paris report delivery pending. No new service, no unattended model calls;
  quota unknown. Once finite recipe drains only index maintenance remains.
- Next pilot: check the latest `tools/rea/receiver-linked-entry-owner-identity-20261215-evidence/`
  (incoming 89d710: 89d630/89db40); identify the owner and active vtable writer
  before more receiver work. If no connection to Person can be established, return
  to the roadmap's simulation-spine rather than extending unrelated infrastructure.

## Active split — 2026-12-15, main bf8f540
- Hermes owns 0089d8e0 producers/entry vtable/+2c/slot24. Do NOT duplicate;
  reconcile its eventual evidence. Astra/Luna: independent phase 3 simulation clock.
- `tools/person_calendar_x86.py` executes 00649450 → 005d65e0 → 006083d0
  through 007d8df0, stopping on entry to 007d91e0 or actual alternate return.
  Status 0x11, empty lists/queue, fixture 005bcb10/00631b40. One injected global
  map replacement demonstrates a fresh DAT_00ade6b0 read (77 vs incremented 4),
  not evidence that real callbacks replace it. Nonzero byte bypasses calendar
  after increment. Byte meaning unresolved. No scheduler or Godot changes.
- `tools/session-state/person-calendar-r1.json` (oracle normal/-O, cmp identical,
  25 distinct cases); `person-calendar-managed-r1.json` (python3 -B
  tools/person_calendar_compare.py): isolated real GameTimeFunnyClockCore.cs
  matches all 11 FILETIME results; 14 bypass cases checked separately. Both passed;
  hashes, commands and sibling logs retained. No paid fallback, one read-only Luna
  review stopped at iteration cap (8 calls): confirmed documented byte gate only;
  not independent acceptance or duplicate audit. Quota unknown; schedules unchanged.
- Next: qualify 007d91e0 conversion success and failure separately, then check
  calendar event ordering on a day boundary. Do not invent failed SYSTEMTIME data.

## Receiver reconciliation — 2026-12-15, main bf8f540
- Hermes finished; verified allocate-caller bundle (51 records). New evidence:
  `tools/rea/receiver-producer-20261215-r1-evidence/REPORT.md` and adjacent REA
  bundle/manifest, plan `tools/rea/receiver-producer-20261215-r1.json`. Read report first.
- `tools/receiver_chain_x86.py` → `tools/session-state/receiver-chain-r3.json`:
  normal/-O identical, SHA inputs current. All 8 factory leaves + 6 loader tags
  reached indexed dispatch under controlled services, 14 wrong-generation rejections.
  948d68/948cb8 → 8a51c0; six other demonstrated tables → 8a3330. No universal target.
  r1 lock assertion fixed; r2 passed with slot10 stub, r3 executes native slot10.
- Do not infer live Person identity or real save compatibility. Next receiver gate:
  replace payload stub 8a4820; prove 8a15f0 live caller separately. Global historical
  progress map unchanged (pinned inventory scratch not found). No gameplay edit.
  Luna review truncated (8 calls), not approval. Its ECX objection conflated the
  teardown node at 89dba7 with the container: r3 checks ECX=HEAP at both 89db40
  and 89d8e0, ECX=entry at slot24, plus 89dd63 and table stores. Conditional only;
  pre-existing active list teardown untested. Quota unknown; schedules unchanged.

## Organisation and accounting — 2026-12-15 21h CET
- main bf8f540; empty staged diff. Buzzy goal observed active (20-turn cap),
  Luna confirmed snapshot only: 1,023 revalidated, 309 pending reconciliation. No paid fallback, no unattended model cron.
  Existing local population recipe exhausted; all five sizes passed with current
  hashes. r1/r2 chain superseded by r3. Baseline receipts without hashes historical.
- `python3 -B tools/coverage_audit.py` normal and -O agree. 1,332 historical
  + 79 additional (99 qualifying local) = 1,411 / 16,049; 8,025 target. Not a
  fresh global scan or gameplay percentage. Keep original snapshot intact.
  Buzzy opentpi-report.sh tested directly; delivery at 08:00 not verified.
  Existing roadmap and Atlas updated. No Godot or gameplay change. No quota-reset
  guarantee. Exclusion audit completed: 117 local addresses, 99 in inventory,
  13 thunks and 5 internal addresses outside it. No denominator change. Normal,
  -O and morning report agree. No paid calls or concurrent code edits for this audit.
  Implementation requires user-provided source material or an original design.
- Existing Godot C# source-only isolated build: `tools/session-state/godot-isolated-build-r1.json`
  and sibling -0.log, 268 inputs, 0 errors, 3 nullable warnings (MusicPlayer.cs:430-431,
  LevelLoader.MeshSpawning.cs:161). Godot Mono 4.7.2, .NET SDK 8.0.425. No launch,
  assets, or gameplay edits. Next maintenance gate: verify nullable warnings against contracts.
- Static-only reconciliation 2026-12-15: person-record-walker REPORT and
  subsystem-simulation.md updated. `tools/rea/receiver-owner-static-20261215-r2-evidence/`
  retains 27 records; all 25 Ghidra byte ranges match PE. r1 partial, retained.
  Conditional entry table matrix only; same live outer/container, caller of 8a15f0
  and post-callback stability remain open. No gameplay changes; git diff --check OK.
  Original broad goal paused, no change to scheduling. Next static gate: evidence
  for live-owner provenance, not another assumed common +20 field.
- Goal observed active again (20-turn cap). Static evidence review only: walker
  REPORT now distinguishes publishing wrapper (89cae6), storing O (89caf2),
  and conditional failure clear (89ca99). No new dossier or gameplay change.
  Luna review complete: publication of wrapper/O is not insertion of an entry.
  No specific live entry established. Next: check later lifetime/alias evidence
  before claiming the initialization instance persists across dispatches.
- Static follow-up: `tools/rea/receiver-publication-audit-20261215-r1-evidence/REPORT.md`.
  Ghidra 12.1.4 xrefs and PE agree: 58 wrapper references, 38 gate references.
  651dd2 clears the gate; 89c7a6 conditionally clears wrapper+4. Not proof of
  lifetime across calls. No new function dossiers or gameplay changes. Next open
  issue: possible indirect changes through aliases. No new model jobs at that checkpoint.
- Static follow-up, same report: 652d7c passes the gate address, not the wrapper;
  7cc98a writes the caller-local result. Stream slot +0xc effects remain unknown.
  Retained xrefs + PE only, no new model run for this check; Luna review complete:
  gate and wrapper distinguished; alias writes not excluded.
  Keep one bounded Luna task at a time; favor local checks. No gameplay edit.
- Local-only integrity baseline: `tools/rea/receiver-integrity-20261215-r1.md`.
  23 exports, 733 records, 256 unique IDs; no conflicting normalized results or
  PE digest mismatches. Two partial folders preserved; use r2, not a rerun.
  No coverage change. Check baseline hashes before repeating any receiver export.
- Atlas maintenance: `tools/project_atlas.py` now rolls back failed refreshes
  even when a caller catches a parse error and reuses the connection. Isolated
  source copies (both tools untracked), regression failed before change;
  `python3 -B tools/test_project_atlas.py` and -O both passed 2/2 afterward.
  Second live refresh unchanged. No new REA exports, gameplay or paid API calls.
  Next maintenance check: a malformed export after a separate edited document.
- Atlas cross-file check complete. `tools/test_project_atlas.py` detects loss of
  the earlier Markdown FTS entry in an isolated rollback-disabled negative control.
  Current code: 3/3 normal and -O, old search survives malformed JSON; retry
  switches to the new text exactly once. No production edit, new API or REA job.
  No further Atlas work needed for this case. No native coverage change.
- Roadmap coverage reconciliation: independent address + evidence-ID join
  matched all 20 overlapping addresses, 79 local-only. Cumulative 1411/16049,
  not a fresh scan. No change to canonical inventory. No new inference jobs.
  Remaining gap: 309 historical records outside the last revalidated baseline.
- Coverage audit boundary: progress-map-data.json has aggregate revalidation
  counts only. No per-address scan snapshot found among candidate reports under
  docs/ or tools/. Scan + local union bounded at 1102–1122, not a rescan. Do not
  label individual addresses missing without the source scan. Roadmap updated.
- Read-only sibling archive reconciliation (see roadmap): 1464 JSON, 210 eligible
  addresses, 99 outside both local exports and ledger. Two matching passes.
  96 historical address overlaps but no same-ID matches; retain separate scope.
  No official tracker change or new decompilation. Preserve sibling archives.
- `tools/rea/archive-provenance-20261215-r1.json`: one witness per archive-only
  candidate; independent recursive JSON traversal confirmed 99/99 entries in
  87 source files by file hash, PE digest, ID, resolved address and nonempty
  pseudocode. Metadata only; not a new scan or functional verification. No need
  to repeat this audit on unchanged sources. Published metric unchanged.
- Retained address join supersedes the earlier uncertainty for available files only.
  `python3 -B tools/retained_dossiers.py` from repo root; redirect outside tools/rea
  and compare to tools/rea/retained-dossiers-20261215-r1.json. Normal and -O identical.
  Saved pre-G and G–M: 1023 exact address/ID matches. With local and sibling REA:
  1243/16049 retained, 267 ledger-only, 178 outside ledger. Historical map unchanged.
  Not proof of the old scan's exact set. No gameplay or new Ghidra run. Next: use
  ledger_without_retained to target connected missing callees, not a bulk rescan.
  Worktree OpenTPI-buzzy-archive-admission-r1. Local CPU only for join.
- Superseding r2: Luna verified 99/99 archive IDs visible to records_from; exact
  witness pairs independently matched. Run tools/fixed_step_frontier.py with oracle
  venv against r1; static PE edges in tools/rea/fixed-step-frontier-20261215-r1-edges.json.
  All ten missing targets exported in sibling -evidence folder under tools/rea.
  Compare retained_dossiers.py stdout outside scan tree to retained-dossiers-20261215-r2.json
  now, not r1: 1253 available, 264 ledger-only. Corrected signed head vs base in
  subsystem-simulation.md. No live execution. Next: follow 006598b0 calls 0065aa30
  and 0065b140 using r2 first. No additional inference scheduler.
- Current receipt: tools/rea/retained-dossiers-20261215-r3.json (1263, gap 6762).
  Compare retained_dossiers.py stdout outside tools/rea. Normal/-O identical.
  Oracle venv: tools/fixed_step_frontier.py --particles reproduces particle-tick-20261215-r1-edges.json
  against r2; default fixed-step unchanged. Ten new REA parents; 0065aa30 signed
  link documented. Static only. Luna review of 0065b140 pending; check original
  branch before naming expiry. No Claude or extra API. Preserve all prior receipts.
- Current receipt r4: 1266/16049 retained. New 0065b610, 0065b570, 0065b5c0
  parents in particle-lifecycle-20261215-r1-evidence. Oracle venv Python -B and
  -OB tools/particle_expiry_x86.py match tools/rea/particle-expiry-x86-20261215-r1.json.
  Seven controlled x86 cases, original unlink, no spawn or survivor processing.
  See subsystem-simulation.md. Next: admit a survivor through 0065b20a and test
  middle unlink. Luna confirmed sign branch and counters, not saved link:
  coordinate pushes are distinct. Pilot checked 0065b18f/198 record+30 to
  stack+10 and reload 0065b466 against the ordered x86 unlink receipt.
  Local execution; no extra API.
- Survivor gate complete. Oracle venv tools/particle_expiry_x86.py --survivors
  normal/-O identical to tools/rea/particle-survivors-x86-20261215-r1.json.
  Default receipt preserved. Negative control (incorrect next link) rejected at
  0x2000134. Ten full x86 passes, no RNG, spawn or bounds. r4 unchanged.
  Next: isolate owner+5 zero bounds, signed scale and extrema using same fixture.
  Local CPU only. No C# runtime integration.
- Bounds fixture complete: --bounds, particle-bounds-x86-20261215-r1.json.
  23 cases; all three modes byte-identical normal/-O. Floor-division negative
  control failed at 00aea01c as intended. No new dossiers or Godot execution.
  Luna confirmed bound pairs and wrap risk; reject floor interpretation:
  0065b3d3 CDQ produces sign mask in EDX, not the source word. AND EDX,3ff
  adds 1023 for negatives. Receipt Y pairs for -1023 and -1025 are (208,208)
  and (209,207), proving truncation toward zero for these cases.
- Interpolation prefix complete: tools/particle_interpolation_x86.py with oracle
  venv -B/-OB matches particle-interpolation-x86-20261215-r1.json under tools/rea.
  14 distinct inputs, nine prefix completions and five #DE including two quotient
  overflows. Negative unwrapped-product control failed. No new dossiers or port.
  Next: owner+58 odd selector, shared RNG via 0065b5c0, inspect retained parents
  before new analysis. Local CPU only.
- Particle RNG complete for controlled survivor branch: --rng normal/-O, receipt
  particle-rng-x86-20261215-r1.json, 39 cases. Masking both helpers failed negative
  control. r4 unchanged. Next: connect allocation to expiry: retained 00659e20 calls
  0065a800 at 00659e2a, check r4 and 0065bd10 parent before requesting missing
  callees. No additional inference workers for RNG; no game execution.
- Current retained-dossiers-20261215-r5.json: 1269 retained, 6756 to threshold.
  Three new particle-allocation parents. Oracle venv tools/particle_lifecycle_x86.py
  normal/-O matches particle-lifecycle-x86-20261215-r1.json. Four continuous
  synthetic cycles, 30 top-level returns; wrong reuse negative control failed.
  No outer spawn or game execution. Next: inspect 0065bbe0 admission and owner
  initialization in retained 0065bd10 / 0065b6e0 before broadening. Local CPU only.
- Outer spawn exercised. Oracle venv tools/particle_lifecycle_x86.py --outer
  normal/-O matches particle-outer-x86-20261215-r1.json. Four synthetic success
  paths and ten rejects. Legacy receipt preserved. Negative vector-floor control
  rejected. See subsystem-simulation.md. Next: trace owner retirement at 006598b0
  after pool drains; distinguish free owner head 00af3958 from particle 00af395c.
  No extra inference job. r5 unchanged, no engine integration.
- Retirement complete in controlled x86. Oracle venv tools/particle_lifecycle_x86.py
  --retire matches particle-retirement-x86-20261215-r1.json normal/-O, both legacy
  modes unchanged. Twelve spawn→tick→drain→retire→respawn scenarios; serial-zero
  inactive slot passes 0065c320; active-only negative control failed. See simulation
  docs. r5 unchanged. Next: recover actual owner serial initialization / free pool
  producer for 00ae9b20 and 00af3958; do not assume zero is issued on startup.
  Local CPU only; no live game execution.
- Retained r6: 1272 available, 6753 to threshold. New particle-init bundle.
  Oracle venv tools/particle_init_x86.py -B/-OB identical; first serial 1 then 2,
  setup re-entry preserved state; zero-first negative control failed. Table and heap
  fixture boundaries explicit. Next: inspect 00658810 and actual PLB parser/header
  before inferring stream identity. Do not equate stream restore with setup.
  No paid API or game execution. See subsystem-simulation.md.
- Current retained r7: 1275, gap 6750. particle-stream bundle. Oracle venv
  tools/particle_init_x86.py --plb OGData/Data/Particle/Tp2.plb matches
  particle-plb-x86-20261215-r1.json normal/-O. Real bytes, original loader and
  index 63 spawn, explicit I/O and heap fixtures, emulated FSIN only. No level.
  00658810 is state transfer, not PLB. Next: follow loaded LaserRing through
  006598b0 to retirement; check required engine callbacks first. No paid API.
- LaserRing full controlled fixture complete. Add --cycle to --plb invocation;
  receipt particle-laserring-x86-20261215-r1.json. Normal/-O all three modes pass.
  44 direct ticks; re-emission at 20, not 21 (negative control failed at 20).
  No rendered frames or level scheduling. r7 unchanged. Next: compare actual C#
  PlbFile records with native normalized table for this asset, preserving raw bytes.
  Local execution only.
- C# PLB comparison complete. PlbNativeTable.Build and PlbNativeTableTests;
  --normalization-probe with --plb produces particle-normalization-x86-20261215-r1.json.
  RED raw-only mismatch; GREEN 5 focused; main Files suite 1832 passed, no skips.
  No Godot integration. r7 unchanged. Next: expose raw versus normalized fields
  in existing FileTools PLB inspector, distinguish shipped equality from controlled
  mutations. No extra inference job. Local CPU only.
- FileTools preview implemented and exercised via tools/PlbPreviewCheck under Xvfb
  in both trees: original 0 changed, controlled 5, primary/auxiliary selection and
  raw-only fallback. RED before integration. No Godot. Luna review deleg_53d0ff7d
  complete: fixed base correct for admitted layout. Extended Xvfb fixture to six
  changes, auxiliary 19 verified at 00ae9aa0. Prioritize Luna for implementation and
  investigation, not just occasional reviews; reserve Astra for final validation.
- Dispatched Luna implementation deleg_b26caf62: sibling worktree
  OpenTPI-buzzy-luna-particle-owner-r1, ParticleOwnerHandle.cs and tests only.
  Pending review; do not redispatch. Retirement receipt has 360 comparisons
  (25 distinct serial/handle/result triples, 100 positive), not 360 unique inputs.
  Preserve inherited Simulation.Tests csproj diff; no runtime connection yet.
- Astra independent x86 oracle: tools/particle_handle_x86.py normal/-O identical,
  particle-handle-x86-20261215-r1.json. 735 inputs, 240 accepts, every slot.
  Separate from Luna retirement corpus. Use for additional managed comparison
  at integration; no redispatch.
- Current retained r8: 1278, gap 6747. Three new particle-services parents.
  Original 007cc930/007cc440 now run in particle_init_x86.py. All four modes
  normal/-O unchanged. Short-count negative control rejected by probe. Open and
  virtual methods remain fixtures. No worker redispatch, no C# integration claim.
- Current retained r9: 1282, gap 6743. --plb-open against r8 verified; four new
  parents in plb-open bundle. See particle-assets.md. Next boundary: exercise
  004557c0 with two virtual providers, including saved-next mutation and non-1
  responses, not a physical open. Local scripts. No managed worker redispatch.
- Controlled fallback finished: plb_fallback_x86.py normal/-O, ten cases; stale
  object negative control rejected. Original thunk and traversal only. See
  particle-assets.md. Next: identify concrete stream vtable from retained 007ce610
  and trace slot +8 before assigning any physical backend. No extra model job.
- Base stream 007ce610 + vtable 00941260 exercised for PLB. All four modes
  normal/-O identical, wrong receiver rejected. Actual backend still supplied;
  see particle-assets.md. Next: follow 00770800 object attachment to 007ce720
  from retained callers before assuming any provider. Local CPU only, r9 unchanged.
- 2026-12-17: review-gated workflow replaces timed batch queue. Night files
  preserved separately. Luna authored tools/function_status.py, tests and 3
  candidate cards; Astra verified PE digest, direct calls, body instructions,
  corrected index stride vs bounds and screen meaning from 006a11e4. 8 tests
  normal/-O, empty-witness mutation rejected. See docs/projects/function-status.md
  (python3 -B tools/function_status.py). 1 understood, 2 partial; remaining
  inventory not evaluated under this rubric. Static only; retained r9 unchanged.
  Next: trace 00638160 -> 0040cdfb -> 007ca4e0 and 0047e520 against prior evidence.
  One Luna at a time, no paid fallback; no Godot or gameplay port.
- Node release 006491f0 reviewed (Luna deleg_c7370426 + Astra PE inspection).
  007ca294 is the return, not a second release path. Counter decrement precedes
  tag check. Both coalescing branches verified statically. See function-status.md.
  Next unresolved card: 0047c690 via 0047e520. No extra REA parent counted.
- 0047c690: Luna identified ride caller. Astra checked signed load vs zero high
  DWORD at 0047e546, PE constants and formula. Remains partial. Next: identify
  00473c20 / 0047c230 consumer of +34; camera label not independently proved.
  Static only, no new dossier. See function-status.md.
- Retained r10, 1288/16049, gap 6737. ride-speed-release-20261217-r1.json
  executed on isolated copy of OpenTPGhidraExact (r2-evidence). First attempt
  on empty checkout failed; keep r1 target only in worktree. Six PE-linked
  parents confirmed, normal/-O identical. 0047c230 traverses +54 then +64,
  invokes 0047a980 and sets bit 0x200000 at node+8. No direct read of +34.
  Luna deleg_cbb5e18e on 00473c20 only; reconcile before further claims.
- Astra static cross-check of r10: docs/decompile/ride-speed-recorder.md.
  0048dd90 → 0041cf40 requests token 0x45 + two words, gated by 00a03c94.
  This is not a consumer of +34. Luna deleg_82ffc20a owns 3 separate cards;
  do not redispatch. No new dossier or gameplay claim.
- Verified token 0x45 reader statically: 0041ddd0 class 6 → 0048ddc0 →
  0047c690 then set 0x8000 on non-null reloaded entry. See ride-speed-recorder.md.
  Next controlled tests: short reads, duplicate, high bit, null table entry.
  No r10 witness for 0048ddc0 yet; no new dossier counted.
- Luna deleg_82ffc20a reconciled: 00481b10 is a plain RET, not the thunk.
  00473c20 and 0047c230 take the object, not its descriptor. Both partial.
  Six reviewed cards: 3 understood, 3 partial. r10 unchanged. Static only.
  Next: reader 0048ddc0 as above; do not repeat the three cards.
- r11: 1290/16049 retained; 6735 to target. Both class-6 handlers admitted
  (0048ddc0, 0048d7b0), see ride-speed-recorder.md. Normal/-O identical.
  Luna deleg_41b22743 assigned token45_reader_x86.py, pending review. Do not
  redispatch or treat the two static dossiers as execution evidence.
- 0x3f static correction: 00481120 returns the nth linked node in EAX despite
  void pseudocode. Two stores confirmed. See ride-speed-recorder.md. 004874a3
  reads +34 on an independently looked-up pointer, not a proven alias. Next
  candidate: validate zero/one/two hops and owner reload. No receipt change.
- Astra independent 0x3f validation: token3f_nodes_x86.py, 32 controlled cases,
  both modes match token3f-nodes-20261217-r1.json. Stale owner mutation rejected.
  00487270 remains a stub. Next review 00481120 for a semantic card; no new
  dossier. Separate from delegated 0x45 reader.
- Astra reviewed 0x3f cards from existing PE and token3f-nodes receipt:
  00481120 understood; 0048d7b0 partial (00487270 effects out of scope).
  4 understood + 4 partial in r11. Luna continuation deleg_b815ddfd for 0x45
  pending validation; first draft lacked fixture checks. No new REA exports.
- Static review 00487270: first selection vs cancellation vs 0x3f producer
  distinguished. See ride-speed-recorder.md. 0048d7b0 remains partial. Next:
  check first-word numbering against list order, not assumed by node probe.
  No extra REA run. 0x45 delegated separately, do not redispatch.
- Astra static: 00489dd0 card reviewed; 0048a480 renumbers inline after unlink.
  0x3f correspondence conditional on order and 16-bit range. See ride-speed-recorder.md.
  Reused r11, no new export. Next: test suffix renumbering with nonzero predecessor
  and low-word rollover. Separate from Luna 0x45. No runtime claim.
- 0x45 closed for controlled reader only: Luna deleg_b815ddfd implementation,
  Astra corrected mismatched stream index 0x1234 vs slot 7, short-read expectations,
  gate fixtures and exact calls/writes. token45-reader-x86-20261217-r1.json:
  eight cases identical -B/-OB, gate0 negative rejected. No pending redispatch.
  No new dossier or gameplay claim. Next: suffix renumbering as above.
- Astra reviewed 0048ddc0 with r11 and eight reader cases. Marking is independent
  of speed acceptance. Six understood, four partial; no new export or runtime claim.
  Luna deleg_124ec5f6 assigned suffix probe, pending verification. Do not redispatch.
- Astra reviewed writer cards 0048dd90 and 0041cf40 from retained r11 and PE.
  8 understood / 4 partial. Static only: unchecked virtual return values; next
  use a short-write sink and feed captured bytes to 0x45 reader. No new export.
- Luna deleg_124ec5f6 reconciled. Astra fixed poison overwriting links and
  compared full synthetic pool plus ordered stores. token3f_renumber_x86.py:
  5 inputs x 2 paths, 48 stores, -B/-OB identical, 16-bit negative rejected.
  No whole unlink or new dossier. Next: short-write sink as above.
- Astra: token45_reader_x86.run_case now accepts payload bytes after the token.
  test_token45_payload.py passes both modes (0..3 bytes, mutation, trailing data);
  eight original cases still byte-identical. Luna deleg_1222038a assigned writer.
  Pending: check writer, strip only verified 0x45, replay accepted bytes. No live I/O.
- Astra dispatcher extension supersedes stripping: run_case(frame=...) starts
  0041ddd0, synthetic class entry 6; six prefix lengths and foreign-code rejection.
  Five tests in both modes, original receipt unchanged. For pending writer use
  complete accepted frame including token; never assume a dropped token is 0x45.
- Astra removed injected class in frame mode: 004097aa through 0041c419
  initializes the same receiver; assert store at 0041c407. Diagnostic and stream
  simulated, not full startup. Original receipt unchanged. Writer remains separate.
- Luna deleg_1222038a reconciled: Astra fixed outer cdecl stack, isolated diagnostic,
  connected writer bytes to frame reader. token45-roundtrip-20261217-r1.json:
  7 writer cases, 6 dispatches, missing token excluded. -B/-OB identical.
  No physical I/O. Next: consecutive records after a short field; do not assume EOF.
  No pending delegation or new REA dossier.
- Astra linked retained controller loop 0041db17..25 and block writer evidence
  in ride-speed-recorder.md. Luna deleg_46101458 assigned adjacent byte sequences.
  Pending: distinguish synthetic recovery from actual backend retry; no new export.
- Astra independent native backend retry: token45_block_retry_x86.py, 4 cases,
  both modes identical; false full-write expectation rejected. Compare readback
  against delegated sequences when delivered. No physical I/O or new dossier.
- Astra reviewed wrapper pair 0041c550 / 0041c580 (r11). Four local Unicorn
  checks: null 0xffffffff vs injected partial count 1/2, receiver, arguments,
  ESP verified. 10 understood, 4 partial. 007f8dd0 and 007f8ea0 are PE targets
  outside pinned function inventory; no new dossier. Sequence delegation separate.
- Luna deleg_46101458 reconciled. Astra fixed token literal, call schema and exact
  suffix checks, connected four native block readbacks. Three sequence cases match
  -B/-OB, intact-suffix negative rejected. No new dossier. Next: check class of
  remaining 07 in controller initialization before any dispatch, not assumed valid.
- Astra token07_suffix_x86.py: two synthetic seeds, one dispatch each, EAX=1
  despite different cursors. Both modes match; negative rejected. Luna deleg_ee9169a3
  separately examining initial state. No new dossier or claim of live value.
- Luna deleg_ee9169a3 checked constructor references. Astra verified PE zero-fill
  and global prefix in token07_global_x86.py. Normal/-O match; mutation to 69 rejected.
  No live class claim. Next: check later owner writes before actual replay. No pending child.
- Astra reconciled both complete constructor receipts: +0x50 untouched through
  successful opens. Cards 0041c2a0 partial, 0041cd50 understood. 11 understood,
  5 partial, r11 unchanged. Luna deleg_8ada2629 investigating later writes only.
- Luna deleg_8ada2629 reconciled. Astra ran startup via oracle venv, then
  token07_watch_x86.py on 16+18 existing cases. No guest access at +50h;
  +24h positive controls and negative mutation verified. Both modes match.
  Next: replace injected token55 callback with bounded existing native slice.
  No pending delegation or new REA dossier.
- Astra reviewed 0048d490 (partial): sites 0041de49 and 0041e7cd via 00409aa7;
  standalone handler receipt distinct from connected controller. 11 understood,
  6 partial. Luna deleg_135c83fa assigned connection through 004748c0 boundary.
  Check separate recorder vs controller owner before accepting counts.
- Astra reviewed 004748c0 standalone downstream receipt (68 cases), partial.
  00473c90 copies four bounds to caller at 0065f800/0065fa3e via 0040bc17.
  Next trace stack destinations and loop units in retained 0065e170. No r11
  witness for 00473c90. Separate from pending connected 55 delegation.
- Luna deleg_135c83fa draft completed by Astra. token07_connected55_x86.py:
  same 18 cases, 60 native handler passages and guard reads, no +50h access on
  either owner. Both negative controls rejected. 004748c0 remains a boundary.
  No pending delegation. Next: 0065e170 bound consumers as above.
- Astra bounds_consumers_x86.py: 2 sites x 9 cases, unsigned half-open loops,
  bodies skipped, inclusive negative rejected. See ride-speed-recorder.md.
  Luna deleg_fd81de01 investigating body units separately. No new REA dossier.
- Astra reviewed 005d7260 (36 boundary pairs) and separated preceding grid
  validation from bounds consumers. 12 understood / 7 partial, r11 unchanged.
- Reconciled deleg_fd81de01: correct index, rejected inclusive upper limits.
  Astra bounds_cells_x86.py: 8 cases, 18 ParkMap positions, 8 native flag tests,
  4 next-filter calls. Both modes match; stride 64 rejected. No new dossier.
  deleg_22267d13 assigned 0067eca0 card. Next trace 0040b109 and 0x11f.
- Luna deleg_22267d13 drafted 0067eca0; Astra corrected status/review schema,
  verified 63 mask pairs (including high half only), ESP and adjacent word.
  13 understood / 7 partial, r11 unchanged. No pending worker. Next connect
  0040b109 → 0067f780 (static DWORD +8 in {2,5,7,8}) to both scans.
- User patrol hypothesis: Astra verified three native corner readers + reset
  on empty vector. Corrected swapped +250/+254 in subsystem-research.md;
  preserve unrelated differences in that file. No link to 004748c0 proved.
  deleg_3a8399eb investigating staff movement. Next trace edit writes and +25c.
- deleg_3a8399eb truncated without a result. Astra traced 0060a1f7 → 00406a78
  → 0062c610. 14 synthetic candidate sets, 41 calls, inclusive and normalized.
  No pending delegation. Next trace 0060a088 → 0040af10 and bypass local +2c.
  No r11 witness for 0062c610. No change in coverage.
- Astra patrol_return_x86.py: 6 cases; 0060a095 sets bypass on failed
  return after 30 attempts. Path result injected, not actual walking.
  User hypotheses: rest/strike and manual drop on outside task. Next trace
  pickup/drop → task versus ordinary dispatch; no proof of exclusive reasons.
- Astra patrol_drop_x86.py: 12 suffix cases, full grid at 3 work entries.
  Work itself simulated. Extreme corner OR condition routes to full grid.
  Next trace actual task selection. deleg_5c3e9f5f investigating UI separately.
- deleg_5c3e9f5f reconciled: Astra followed 00408db9 through 006345c0
  and 0040605f to 00629b20. Two UI suffixes verified to entry, return stubbed.
  No pending worker. Job selection still open.
- Astra patrol_gardener_x86.py: 8 cases, outside access rejected under
  ordinary dispatch but reserved via drop suffix when injected path succeeds.
  No walking or watering. Next trace 0x1f consumer. deleg_79975a5a on mechanic.
- Astra patrol_water_x86.py: 4 connected-memory cases. 005d2a60 dispatch
  1f → 20; native plant +54h=100.0 and +72h/+78h cleared strictly after
  injected deadline; missing reservation aborts. Stop before 00628180(0).
  No walking or zone restoration. Next trace reset. Mechanic review separate.
- Luna deleg_79975a5a reconciled: Astra corrected diagnostic order and ran
  patrol_mechanic_x86.py, 6 cases. Neighbor and path injected, work not run.
  No pending delegation. Next trace 005d92e0 direction and 005daad0 selection.
- Astra mechanic_direction_x86.py: 24 synthetic cases, native direction,
  neighbor and filter; no-diagonal control rejected. No new dossier.
  deleg_2127a2d0 on selector 005daad0; still need real map mask provenance.
- Astra verified 005e9582 direction production and 0065cba0/0065cc40
  accessors on 50 cases. 15 understood / 7 partial, r11 unchanged. Not proof
  of initial placement. Trace +4ch/+20h selection next; mechanic analysis separate.
- Astra access_choice_x86.py: 40 whole-function 005e9320 cases, 560 checks;
  synthetic cache/map, no stubbed calls, last-tie negative rejected. No new dossier.
  Next replace gardener access fixture with native selection. Mechanic separate.
- Luna deleg_2127a2d0 reconciled: Astra separated receiver cursor from
  candidate links; mechanic_cursor_x86.py 20 cases, +a0=1 only. Next connect
  selector to zone filter. No pending worker, r11 unchanged.
- Astra mechanic_zone_choice_x86.py: 8 cases from dispatch to first zone
  rejection or path result. No inside-first preference in this fixture. r11 unchanged.
  deleg_090a1bde assigned refusal continuation 005da537. No repair tested.
- deleg_090a1bde truncated; Astra verified 005da537 → random move request
  then state 1/0 up to 0062d85d in six --fallback cases. Existing eight intact.
  Next trace 00628180 state application; no pending worker, r11 unchanged.
- Astra --state: 12 native state applications after simulated movement,
  threshold zero. Tick at +23c only on 1 → 0 in tested matrix. Old 8/6 preserved.
  deleg_947e4fe1 examines post-dispatch timing. Next check readers of +23c.
  No new dossier, no Godot run.
- Astra --retry: 38 isolated state-0 checks after native refusal handling.
  0062ca10 shared idle gate, strict unsigned tick > adjusted +23c. Corrected
  research/index. Synthetic ratio; identify +210 and divisor source next.
  No new dossier. Post-dispatch worker independent of this entry gate.
- deleg_947e4fe1 reconciled statically: +234h comparison is not evidence
  of a timer; states 0/1 exit either way. No pending worker. Next +210h.
- Astra --ratio: constructor stores to +214/+210 and idle comparison on same
  memory. 10 pairs, 38 checks; wage independent. Synthetic cap. No new dossier.
  deleg_54435071 on configuration key; reconcile before naming loaded value.
- Astra staff_experience_caps_x86.py: 20 cases, state 8 completion allows
  the cap; 00629731 limits to cap minus one. Skipped services documented.
  Next trace 00628cbd caller conditions. No new dossier, config separate.
- Astra staff_work_gain_x86.py: 72 cases from day message 0x0b to history
  entry. Work and research count. Max minus one even for no gain. No new dossier.
  Next trace zero-total guard and accounting inputs. Config worker separate.
- deleg_54435071 verified Standard.sam:518 = 100000, PE strings 00999568
  and 00999acc. Loader binding to 00a02260 not proved. No pending worker.
- Astra staff_sam_binding_x86.py: 26 destinations confirmed in two arenas,
  descriptor 199 MaxExperience → 00a02260. No file parsing or new dossier.
  deleg_a2b0f48a on load route. Next trace 00402b1c and the scalar writer.
- Astra staff_sam_value_x86.py: 00419cd0 option 1 on original SAM line,
  native DWORD store 0041a256 → 00a02260 = 100000; variant 76543. No new dossier.
  File wrapper and override order remain separate. Load-route delegation pending.
- deleg_a2b0f48a inconclusive; Astra corrected index via retained 00648070
  and PE. Standard call 00648207 uses option 0, then option 1. Next test reset
  and overrides. No pending worker.
- 2026-12-18 Astra: r12 1307 retained (+17, gap 6718), 25 new reviewed
  cards. Scoped native-symbols.json contract checked by function_status.py.
  deleg_6284744f truncated without files; Astra authored and reviewed all three SAM cards.
  20 understood / 30 partial, 0 pending. Both SAM receipts reproduced; 9 tests pass -B/-OB.
  Next: option 0 and layered loads. No gameplay change.
- User-authorized OpenTP.gpr sync: 48 renames, 2 matching names, 50 comments; fresh headless readback zero differences. Backup and mapping: /var/home/bazzite/Documents/repos/OpenTPI-ghidra-backup-YYK7IBHl.
- Native navigation: tools/native_nav/README.txt → docs/native-nav.html. Ghidra synchronized copy, symbols compared to canonical; static call sites, not runtime. Next review cited functions without cards.
- Generated unreviewed documentary leads under docs/function-drafts; authoritative set in manifest.json. Rebuild tools/native_nav/build.py then run verify.py. Review name divergences before promotion; no automatic Ghidra renames.
- Static alias reconciliation: 00755c70/00756e10 online manager, 00657550 audio categories, 005b2db0 restricted active count. No new reviewed contracts. Next: scheduler and clock aliases.
- Static review via r12 + PE: 004e3a70 ParkScriptVM_SchedulerTick and 00607e90 GameTime_Construct promoted. Ghidra open; scheduler rename and both comments pending. Next renderer/audio/language aliases.
- Static alias pass: GameMode_Set, Language_BindTable, AdvisorMusic_Update, Device_SubmitStateCommands. Last is descriptive only: trace 0089fc80 → backend before claiming D3D or audio. No Ghidra writes or card promotions.
- Static volume path verified by tools/audio_volume_route.py: conditional QMIXER slot +80h, 28 PE imports. Next: prove backend selection. No runtime or Ghidra edit.
- Astra audio_select_x86: 10 controlled cases; 008ac400 keeps first backend for nonnegative status, QMIXER fallback only on negative. Backend investigation closed by user. Next: trace game-side music/SFX triggers, gains, transitions and stops to the existing audio engine boundary; no QMIXER recreation. No live hardware, Ghidra edit or card promotion.
- Luna deleg_33887cf4 draft; Astra corrected schema, addresses and separate argument at 006528ca. Sound_PlayAtPos partial. Weather EBX cleared 00642239. Ghidra sync pending; no backend work.
- Luna deleg_bc1f231d + deleg_575a04ab: six additional call sites checked by Astra; 00500e50 forwards EAX. First argument zero on examined paths, meaning still unknown.
- Luna 14d3ccb2 five partial cards integrated after Astra corrected stop-on-2, exact type 1, ABI. Reverse BFS tool 5f13313e verified against independent SQL edges. Ghidra sync remains pending.
- Asset Browser TGA thumbnail fix: reproduced exact `Invalid source bitmap type` in real Avalonia.Skia 11.0 using valid synthetic 192x96 TGA (no navigation needed). `MainWindow.TextureDecoding.cs` now scales decoded RGBA through existing FSH/WCT helper before creating WriteableBitmap. Regression command: `dotnet run --project tools/TextureThumbnailCheck/TextureThumbnailCheck.csproj`; 24 size/orientation/alpha cases + 100 parallel decodes + PNG scaling pass. FileTools build 0 warnings/errors; Files tests 1832/1832. No live UI navigation verification or restart; user must relaunch rebuilt browser. No gameplay, original assets, inherited edits, staging or commits changed. Scoped work complete; no delegated/model-budget batch.
- Luna da2b7bbd parser missed thunk; Astra corrected. python3 -OB tools/audio_call_inventory.py . | cmp - tools/rea/audio-call-inventory.json. 113/113 plus four unmatched static sites. Check parentage before admission; arguments are linear candidates.
- Font preview added in MainWindow.FontPreview.cs and PreviewRouting: Skia loads TTF/OTF bytes directly, no installation/fallback; alphabet/digits/accents/sample at 16/24/36/48, metadata, existing zoom/export, dispose raster on detach. ModelThumbnailCheck initially failed on missing UTAHMRG_ preview; now passes all real fonts.wad TTF entries plus malformed input and existing UI tests under Xvfb. ARIAL raster visually inspected; artifacts /var/home/bazzite/.hermes/cache/scratch/opentp-model-thumbnails-41e521bd40594f968ca4185c97241c57. OTF lacks fixture. No live desktop restart or gameplay change.
- Asset Browser sorting: bottom thumbnails context menu now has Trier par > Nom / Type (extension), directories first then ascending case-insensitive names. Reorders existing controls without decoding; chosen sort applies to later folder loads in session. Also available on empty scroll area. ModelThumbnailCheck observed missing menu failure before implementation, then passed actual menu click events and full WAD/MD2/cache/zoom/navigation suite under Xvfb. Build succeeded; running user app not restarted.
- Asset Browser lower header follow-up: moved existing BackButton/ForwardButton from top toolbar beside bottom breadcrumb; enlarged header from 28 to 44. ModelThumbnailCheck failed before edit and passes after, including all cache/slider/zoom/navigation checks. Screenshot inspected: /var/home/bazzite/.hermes/cache/scratch/opentp-model-thumbnails-14dd739c52704550a50e34983927fc75/browser.png. Running user instance not restarted; rebuild complete.
- Asset Browser UI: existing WAD/MD2 thumbnails and .thumb cache confirmed (previous chat status was stale). Added bottom-right 48–192 icon slider; Viewbox scales existing badges/images without decoding or cache writes, size survives folder navigation within session. Wheel now proportional camera dolly with fixed FOV and bounded distance, replacing coarse constant steps. Extended tools/ModelThumbnailCheck: observed missing-slider/proportional-zoom failures before fixes; xvfb-run -a dotnet run --project tools/ModelThumbnailCheck/ModelThumbnailCheck.csproj passes real shops, cache recovery/reuse, MD2, rapid navigation, slider and camera assertions. FileTools build 0 warnings/errors. Screenshot inspected at /var/home/bazzite/.hermes/cache/scratch/opentp-model-thumbnails-5accbc629b6f4903a7ac3abf0c255abf/browser.png. User's running app not restarted. No gameplay changes, commits or delegation. Next: user relaunch and assess mouse feel; icon size not persisted across app restarts.
- 2026-12-19 lobby debug rendering: demo replaced with lobby; loads standalone lobby.wad/terrain, not levels/lobby. User follow-up connected lobby.txt positions plus jungle/fantasy/hallow/space.txt headings and SKYCOLOUR. Four island frames at authored X/Z (Godot negates Z/yaw), root Y=0 per 007a3ed1; final script float retained as focus height. REA r1/r2/r4/r5 under tools/rea/lobby-render-20261219-*; r3 partial preserved. See docs/decompile/lobby-rendering.md. Rendering only; no guessed flying populations, GTicket/globe placement or lobby simulation. New LevelLoader.Lobby.cs and LobbySkyPreview.cs restore park sky state on unload.
  RED live tests saw missing choice/geometry/layout and black sky. Final runtime_lobby_load_test.py modes --choices/default/--ui/--layout passed: actual button click, 9 meshes/151 material-bound surfaces, four positions/headings. runtime_lobby_sky_test.py passed all four colors and unload restoration; Water reload interaction regression passed. Final Files 1832/1832, Simulation 946/946, native parser static regression 2/2; build 0 errors/3 inherited nullable warnings. Existing Spa_isle unresolved texture frame remains a renderer fallback, not claimed fixed.
  Desktop game left on lobby; temporary evidence camera removed and processing/input restored. Inspected overview /var/home/bazzite/.hermes/cache/scratch/lobby-four-islands-clear.png shows four separated islands and sky. wmctrl confirmed visible OpenPark window. No OGData edits, staging or commits; inherited work preserved. Next only if requested: native gate/flight/globe behavior, not arbitrary object scattering.

- 2026-12-20 standalone wIntro test, independent of paused audit. Fixed WadArchive.GetItem missing intermediate directory throwing InvalidOperationException during path texture probes. Added tools/test_camera_intro.gd. Godot 4.7.2 Mono isolated main scene with rebuilt OpenTP.Files, existing OpenTP.dll, original local data, 60 fixed fps. Before fix Main failed before CameraIntro. After fix 6/6 pictures loaded, 135 ScriptEvent signals, flag set and controls restored at 22.08s. Vulkan preview verified, HUD hidden in test only. Audio off. One visual run lingered after printing success, headless exited with 4 ObjectDB leaks. CameraIntro still uses estimated 5-point path, VM animation request (2,0) ignored. Next verify native camera track and animation binding. No extra agents or Luna calls, no token count available.
- 2026-12-20 wIntro follow-up, still separate from audit. Replaced guessed path and picture overlays in scripts/App/CameraIntro.cs with cameram.MD2 track 4, helper 145 (801 key pairs), 33.3ms loader tick. IntroSceneMotion.cs plus scoped hook in LevelLoader.CompactAnimation.Playback.cs restore desk helper 147 translation (500.0222,104.77832,559.3824 composed), 28 tracks including miniature lift. IntroEffects.cs resolves 7 type-5 samples, 9 plays via cat_ridesSFX.map. SP_1018..1020 via ffmpeg and speech status. Configurable 1.5s gaps and 20s orbit are presentation choices. Headless passed 41.93s, Wayland/Vulkan with PulseAudio passed 42.07s, 135 events, orbit and 3 voices. Manual loop exit via ui_accept passed 46.03s. Launcher snapshot at /home/bazzite/Documents/repos/OpenTPI-workspace/intro-godot/intro.sh. Test tools/test_camera_intro.gd. Missing type-2 positional loops, unbound RSE animation 2 warning, exit leaks, park first-visit dispatch unverified. Next check original timing and generic anchor issue. Of 534 parsed geometry files under extracted/Data/levels the same two-stage shift affects desk and two end.MD2 meshes repeated across four levels, no global change. No extra agents or Luna, token count unavailable.
- 2026-12-20 wIntro framing. CameraIntro.cs keeps the horizontal field of the scene's 60 degree vertical projection at 4:3, with no masks. Restores both FOV and axis on exit. First rendered frame at key 0 verified in Vulkan at 1440x810, no exposed edges. Updated snapshot and tools/test_camera_intro.gd. Installed headless 60 fps run passed at 41.93s with 75.178 horizontal, 46.826 vertical, 135 events and restored projection. Presentation choice only, no claim of native FOV. No delegation, token count unavailable. Previous timing and sound follow-ups remain.
- 2026-12-20 Asset Browser. Moved wIntro desk parent handling into shared ModelFile.ResolveNodeHierarchy for camera.MD2 node 55 / parent 147 at 0xd5200. Removed duplicate translation from IntroSceneMotion and bumped ModelThumbnailCache version. Updated Debug FileTools and isolated Godot launcher. ModelThumbnailCheck reproduced old position then passed with real Camera.wad and Skia via Avalonia.Headless in isolated build. ModelThumbnailCacheCheck passed. Godot 60 fps passed 41.93s, 135 events, desk (500.0222,104.77832,559.3824). No interactive desktop check, no unrelated model changes, no agents, token count unavailable. Other models remain to verify separately.
- 2026-12-20 wIntro desk. LevelLoader.DeskShutter.cs and compact animation state/playback now sample packed tracks 5 and 6 for Tube01 and Cylinder03, retaining all expanded UV corners. tools/test_camera_intro.gd measured Tube01 aperture radii 7.05/7.05/7.05 before, 7.02/20.02/39.39 after. Headless complete intro passed 41.93s 135 events, Vulkan stepped frames verified at 16/17.5/18.7s. Installed launcher updated. No other clips enabled or agents used, token count unavailable. Next investigate science bridge.
- 2026-12-20 science Bridge placement, after shutter. ModelTransformComposer now preserves authored science bridge baseobject for static and animated transforms. LevelWadInstaller skips redundant tile translation and terrain snap for Bridge 1702 with explicit world-space settings. Before bb02 X=27.045, after X=659.98, native footprint center (660,-210). ModelTransformComposerTests 9 passed. Godot tools/test_science_bridge.gd passed bounds center (658.17,-210), Vulkan overhead confirmed closed banks aligned. Opened state not exercised. Headless sign renderer still warns about dummy textures. Rebuilt game, launcher and browser parser, revalidated wIntro 41.93s 135 events with aperture 7.02/20.02/39.39. No agents, token count unavailable. Next check bridge opening separately.
- 2026-12-20 Shared rendering corrections supersede the three asset-specific fixes above. Removed IntroSceneMotion and DeskShutter. Compact position and packed vertex tracks bind through hierarchy and vertex order. Internal helper chains retain translation. Local footprint recentering requires a corner near the origin within the existing overshoot tolerance. Explicit SAM engine offset zero wins over MapOffset. Skip terrain snap for DontApplyOffset at origin. End orbit uses the final forward direction and configurable radius 30. Deployed runtime, portable intro and Asset Browser (thumbnail cache v3). Ten focused transform tests passed including renamed meshes, thumbnail harness passed. Godot wIntro 801 poses, aperture 7.02/20.02/39.39, 135 events, orbit and restore passed. Bridge closed bounds center (658.17,-210), Vulkan banks aligned. Open state untested. Root diagnostic comparison across 534 parsed models also changed science/instal2 and water/sealout, inspect in game next. Existing RSE request 2 warning remains. No agents, token count unavailable.
- 2026-12-20 Obstacle presentation and wIntro. The introduction skips terrain textures, perimeter, height field and tile floor and clears prior terrain state. tools/test_camera_intro.gd passed without terrain, 135 events, orbit and restore. Added support for compact MD2 payload flag 1 (animated descriptor 1 onward) and flag 3 (constant corners in descriptor 1 plus varying corners from descriptor 2). Direct children of visible parents use authored translations. Hidden helper tracks no longer fall back to unrelated visible mesh ordinals. 16 focused transform/vertex tests passed, thumbnail harness passed.
- Science bridge.RSE dispatches VAR_ATV=1 to word 30 (preview) and 2 to word 161 (deployment), then WAITANIM at word 515. tools/test_science_bridge.gd saw children, crossing, return to park and final movement. Camera measured 23.303 s at 60 FPS cap and 23.352 s at 30 FPS cap. Use normal time for visible previews. Portable intro-godot/bridge.sh runs the test in real time. At one low camera angle grass appears through part of the far approach. Terrain coverage merits separate verification.
- Generalized right-click Trigger obstacle. Obstacle SAM metadata gates movement routing. VAR_ATV/VAR_ACN scripts compare activation command 2, others use VAR_OBSTACLETRIG. RSE controls numbered/single movement selection, waits and chaining. Camera uses matching cubic and quaternion key times including sparse paths. Portal gates use vertex tracks only. tools/test_obstacle_menu.gd -- LEVEL --repeat (headless fixed fps 10) passed 30 invocations via actual popup signal: science 5, water 5, arabian 4, wIntro 1, each twice. Checked geometry motion, camera when authored, restore and script acknowledgement. Scripted presentation only. No pathing, obstacle purchase, progression, saves or speculative event effects added. Existing unsupported ambient animation requests and dummy texture warnings remain. No agents. Token count unavailable. Investigation series still paused.
- 2026-12-20 Obstacle corrections. Reproduced Arabian deployment below terrain and Rock returning after the last movement. Presentation now preserves authored obstacle axes and absolute keys under hidden roots, carries local positions into vertex-only continuations, and applies rotation keys once. The compact record at +0x10 has separate ushort rotation/scale counts. Arabian bridgem3 node 29 has 2 keys at 0 and 49, formerly read as 131074. For dual-command scripts Trigger obstacle now requests VAR_ATV 1 (site setup) then 2 after VAR_ACN, retaining the shot over setup waits. Original clip speed unchanged. Escape advances only the active obstacle presentation to the script-selected final pose, suppressing skipped effects. Escape also exits wIntro. No gameplay or progression changes. Deployed repository, portable launcher and shared browser parser.
- Verified visible Arabian bridge ramps, tents and fence entry in Arabian and Science via Godot Vulkan. Strengthened tools/test_obstacle_menu.gd -- LEVEL --skip with final geometry equality checks and Arabian height checks. All 15 SAM obstacles passed normal playback and two Escape points (45 runs across science, arabian, water and wIntro). Complete intro 135 events and Science bridge restored camera passed. 17 focused .NET tests and thumbnail harness passed. Preexisting dummy sign texture and exit ObjectDB warnings remain. No agents, token count unavailable. Audit series still paused.
- 2026-12-20 Feature animation and obstacle continuity. Feature RSE loop and trigger requests now resolve sections against clips bound to the local WAD (selectors 2/i, 5/m, 11/o, default channel, forward). No feature path whitelist. Other categories retain their existing routing. Features use authored local axes and absolute rotation keys. Science falltree m2 lowers the logs and m3 keys only the ground. Preserve preceding translations for explicitly unkeyed mesh records (0x20000) without reviving absent actors. No placement or progression changes.
- Verified Science install1 and instal2 visually in Godot and via tools/test_feature_animation.gd (4 and 2 wraps over 8 seconds, changed vertices). Also observed motion in Arabian instal1/instal2 and Water penguins/sealout. No assumption that every feature requests autoplay. Unknown selectors and missing companions remain unsupported. All 15 obstacles passed normal playback and two Escape points (45 runs), including a new final log height check. 17 focused .NET tests and browser thumbnail harness passed. Deployed repository, portable launcher and shared browser parser. Audit series still paused.
- 2026-12-20 Science catalog placement. Preserved feature and sideshow animation routing for templates, placed instances and previews. WAITANIM(0,0) now observes the already running construction on that instance. Alternate preview clips bind without simultaneous autoplay. Shared meshes use CPU morph updates where transform rebuilds can alternate with morphs (stree previously lost surfaces). For mixed MD2 records with an unusable morph descriptor, decode the packed vertex tracks indicated by flag 0x1000 at +0x04 and payload at +0x28. This restored nine ltree/mtree clips. No gameplay, interaction or progression changes.
- Science baseline had 60/96 feature and 24/26 sideshow placement clips bound. After changes all 122 bound in both placement and previews. Godot tools/test_catalog_animation.gd places all 31 features and 6 sideshows, observes 24 construction completions and checks vertex changes by seeking each clip. During 260 fixed frames 43 clips ran naturally, including fount construction then loop, rock_sm construction only, eshoot construction, and lite_ss idle. This does not verify every event trigger. The separate 256-byte atmdeskm.MD2 has zero frames and no track table at animation header 0xb8, and atmdesk.RSE requests no animation. Left it unsupported. All five Science obstacle tests with both skips, Science feature loops, 17 focused .NET tests and browser thumbnails passed. Headless dummy sign texture and shutdown ObjectDB warnings persist. Repository, portable launcher and shared browser library updated. Audit series remains paused.
- 2026-12-20 Park sound presentation. RSE_EVENT_Dispatch 0x006ad3c0 and docs/decompile/subsystem-rse.md identify category banks for EVENT 3–9. Implemented positional one-shots and a presentation observer for ADDOBJ audio, KILLOBJ and FADEOBJ. Science CAT_AMBIENT.ply and cat_ambientBANK.map route gate effects 126, 127 and 224 to archive 2 (RideHD.sdt), including gatesteam.mp2, gatecloseB.mp2 and nine spark variants. Fountain 76 and 158 share a slot. Cache decoded mono PCM and streams per level, use the existing ffmpeg dependency and GameOptions effects volume. Intro stays on its own path.
- Presentation limits. Emitters follow the object origin, not individual native spline nodes (0x006acbd0). Godot attenuation, fade duration, sample choice and persistent replay are presentation choices. Native sound pool types 1/2, entity type 10, complex group transitions and exact native mixing remain unresolved. No gameplay state changes. tools/test_park_sound.gd captured stereo output from Gates opening and closing in Science, Arabian and Water. Channel dominance reversed with camera position and distant signal was zero. Confirmed Science spark and both placed fountain voices. Full wIntro passed 135 events with 7 effects loaded. 17 focused .NET tests passed. Headless sign texture and shutdown warnings persist. Repository and portable launcher updated. Audit series still paused.
- 2026-12-20 Water and cross-park ground. Removed redundant scene-axis inference on world-space obstacles (swamp was vertical). Corrected a trailing empty line in the floor footprint parser that shifted SAM masks one row. Terrain drawing now uses base.MD2 cell flags at terrain+0x2c, bit 0 interpreted as a cutout from map and mesh comparisons. Kept the prior base.map runtime registration and terrain heights. Hoarding brightness includes newly drawn cells. The renderer samples projected triangle coverage on an 8 × 8 grid within each obstacle footprint. It hides covered tiles during presentation and restores them on completion including Escape, hiding cleared meshes where SAM specifies DeleteAfterUse. No per-object dispatch or simulation changes.
- Verified tools/test_park_floor.gd with independent cell counts and row-major sums across 24,480 cells. Science, Arabian and Water generated 6698, 6755 and 6677 tiles with 293, 221 and 366 temporarily hidden. All 14 park obstacles passed normal plus two Escape runs (42). Vulkan overhead comparisons with contrasting backdrop before and after deployment show no missing whole tiles. Three isolated background pixels remain in two Water locations at 970 × 860. Top-down checks cannot exclude every oblique seam. Prior headless sign and audio warnings remain. Repository and portable launcher updated. Investigation series still paused.
- 2026-12-20 Mission perimeter preview. Game.exe 0x0074c050 loads the mission indexed by +0x105c. 0x005f0770 selects a showcase from +0x10e0 and +0x10d4/+0x10d0. 0x005f0940 checks +0x10dc then requests extents/extent.%03d. 0x00678b00 consumes 128×128 bytes, clears tile +0x0e bit 0x40 on eligible zero cells and refreshes paths and visuals. No such extents were found in this installation. Preserve that distinction. Only F1 and Trigger obstacle use the debug sandbox approximation. It overlays the cumulative orthogonal BoundaryClicks from the twelve LoadNewHoardings missions on the initial hoardings.map, anchored using the entrance B + (3,0) convention from 0x005d7a70 and 0x00677cf0. Exact edge cells remain unverified. No campaign or save writes, mission evaluation, rewards, physical fence replay or obstacle pose seeking on mission selection.
- F1 Level selects the start of Miss00–17 across park changes and clears manual additions. An off-order obstacle previews its own region. A current obstacle advances the preview. Theme gates do not grant land. Batch brightness, terrain colors and placement locks change together at VM completion, including Escape. Preserve live composed MD2 vertices during recoloring. Replaying a single track reset the Science logs and Arabian rocks. tools/test_mission_preview.gd checked all selections and twelve rejected/accepted placements around real triggers. tools/test_obstacle_menu.gd exercised replay and Escape. Vulkan overhead checks still show the pre-existing few Water seam pixels.
- CinematicView borrows first-person fog, clipping and layers with camera-local overrides for WIntro, obstacle tracks and playable showcases. SkyBox now uses the current level at load and reload. tools/test_cinematic_view.gd verified the three parks and WIntro, including Escape restoration. Headless dummy rendering still reports the known null texture messages. Built .NET and synced the repository and portable snapshot. No staging, commit or original data edits.
- 2026-12-20 Mission preview perimeter correction. The terminal SAM contours missed 574 drawn Water cells, 601 Science and 517 Arabian. Extended only unassigned floor from adjacent regions via four-neighbour traversal on base.MD2 drawn ground. Initially lit cells may carry adjacency into strips beside water but keep their original ownership. This remains a debug interpretation of missing extent masks. Verified zero dim floor cells at Miss17 in all three parks, preserved all floor counts and covered subsets, tested 9 new edge placements and 12 mission triggers with Escape. Synced both builds.
- 2026-12-20 Obstacle audio. The RSE_EVENT_Dispatch 0x006ad3c0 presentation mapping already emitted the cues. World-space MD2 roots remained at zero, placing the first Science bridge cue 617 units from the camera with a 320-unit cutoff. Anchor ParkSounds at the centroid of the authored SAM footprint on the terrain, adding footprint radius to the cutoff. Reconnect ObjectCue after VM replacement and clear voices before replay. These are presentation choices pending native spline source resolution. Verified 340 in-range voice starts across 12 obstacles, no audio cues from the two inter-park gates, all 14 menu presentations completed. tools/test_obstacle_sound.gd captured nonzero mixed audio for each bridge on both runs and checked Escape cleanup. Existing Science gate panning, cutoff and fountain checks passed. Synced both builds.
- 2026-12-20 Entrance gate menu. Resolve the entrance via ParkName.GateObjectId and use the attached Gates.RSE VAR_STATUS for the available action. Send VAR_COMMAND 1 for open and 0 for close. Disable the item during transitions and leave terminal command 2 alone. F1 Park Open now also drives the gate. Science script word offsets 28/50, Water 23/45 and Arabian 17/33 select opposite open/close section ordering in Arabian. Keep one-way obstacle scripts separate. Verified two complete right-click cycles on each park with tools/test_gate_toggle.gd, checking menu labels, actual vertex movement, acknowledgments and events 126/127. Synced both builds.
- 2026-12-20 Science entrance position. Gates.MD2 root helper at 0xc820 converts Z-up to Y-up and carries (-20,0,-7.5). Its translation displaced the rendered entrance from world X=480 to 460. Treat translation on this class of outer axis-conversion helpers as an export pivot in the shared MD2 reader, retaining the orientation for static geometry and absolute child position keys in Godot. This is a rendering inference, tested against entrance columns 47/48 and the matching clip keys. No per-object or park condition. Gate electricity now stays above the door. Verified Vulkan views, alignment and two gate cycles per park, 17 transform tests and headless browser checks. Updated thumbnail cache version and synced browser, game and portable build.

### 2026-12-20 — MD2 animated textures in Godot

RSE selects the clip. The model supplies texture slot names and the compact clip supplies timed slot/frame keys. Godot samples these on the clip clock, including texture-only clips, with per-instance material updates. No gate-specific playback rules. Deployed shared reader and runtime to the project and refreshed the portable game build.

Verified Water Gates (26 keys, eight walface frames) and Science Gates (216 keys, three lightning frames) idle, opening and closing via tools/test_gate_textures.gd and captured idle frames in Godot. Model tests 20/20, Science catalog 37 objects and 122 clips with zero failures, browser thumbnail smoke passed. Other animated slots have not been exhaustively checked visually.

### 2026-12-20 — Quieter level loading

Godot --verbose restores routine track, controller, placement and sign diagnostics. Normal mode retains invalid tracks and reports missing textures once per model/texture pair and invalid mesh data once per message per level. Water headless gate test produced 137 LevelLoader/GodotRideVM lines vs 1,523 before and 1,523 in verbose mode. Water and Science gate tests passed. Existing headless sign rendering errors remain visible.

### 2026-12-20 — Loading screen

Main startup and LevelLoader reload show a minimal Loading overlay. Weighted milestones and catalog item counts update the bar synchronously using ForceDraw. Headless runs skip rendering. Verified Vulkan screenshots during Science startup and Water reload, then confirmed restored 3D and HUD. wIntro started with 801 poses and first speech. This covers runtime loading after Godot starts, not editor compilation.

### 2026-12-20 — Facility construction clips

Both Arabian toilet construction companions failed binding because vertex-only tracks were excluded for facilities. Shared the catalog clip decision between preview and placement and included Facility. No object or park overrides. Extended test_catalog_animation.gd with the facilities argument. Headless placement, changing vertices and construction completion passed on Arabian (8 objects, 13 clips) and Water (8 objects, 15 clips). Science features and sideshows passed (37 objects, 122 clips).

### 2026-12-20 — Fixed crossing lights

Fixed crossing controllers (VAR_CROSSINGSTAT) with DontApplyOffset and no object offset now use MapInfo.FixedItemOrigin. Explicit engine overrides remain authoritative. Compared all feature transforms and bounds before and after placement at startup and after 12 frames on Jungle, Hallow, Space and Fantasy. Only the crossing lights changed. A Vulkan capture on Jungle confirmed four posts at the crosswalk corners. Other world-space objects were left alone.

### 2026-12-21 — Terrain flags

LevelLoader.Flags.cs and park_flag.gdshader now attach visual cloth to flag_pole transforms in base.MD2 using the terrain gte_lgo1 atlas. Native references include anchors at 0x9d6c84, grid setup at 0x688170 and deformation at 0x688b30. Cloth dimensions, wind timing and logo assignment by row remain visual approximations. No simulation changes. Built with Godot 4.7.2 and deployed to the project and portable test copy. tools/test_terrain_flags.gd passed on jungle, hallow, space and fantasy (8 anchors each, atlas, wind and pause). Headless sign capture emits unrelated dummy viewport errors. Checked Jungle visually in Vulkan. No external review used. Next fidelity check is original wind timing and logo selection.

### 2026-12-21 — Science signs and isolated particle preview

Verified 28 Science SGN v101 headers (face 0x11, filename 0x51). Gates and Bellows have adjacent sign1/sign2 surfaces with separate full UVs. Isolated Godot 4.7.2 build with updated SGN source and local dependencies, Vulkan tools/test_science_signs.gd -- --capture produced Baylac Science at x=127..384, y=84..172 on a 512x256 canvas. Quoted Info.Name restored in SamLoader. Gate uses exported ParkName or level name. First LOGFONT height and centered fit are provisional. Second style, native line layout, colors and saved park name remain open. No deployment.
tools/preview_park_particles.gd loads PLB palettes for Sparks 1, Smoke 2, Explode 14 and WaterJet 37. Vulkan preview only. Motion illustrative. Verify native timing, attachments and event sources before runtime wiring.

### 2026-12-21 — Science startup and localized sign checks

Deployed optimized OpenTP assembly to the local Godot project. Backup in sibling OpenTPI-workspace/backups/pre-speed-ninTGP. Portable Godot 4.7.2 Vulkan 1280x720, same Science scene, first post-draw 6408 ms after initialization vs 12572 and 12759 ms previously. Cold decoded texture cache 6707 ms. Warm experiments 6246 and 6348 ms. Benchmark measures first draw, not interaction latency. A few benchmark runs hung during shutdown after measurements. PreloadCatalog remains available for full template tests. 37 placements and 122 clips in each path passed. Texture batch keeps VFS and GPU on main thread and parallelizes detached decoding. No disk model cache. Terrain already grouped by material, brightness and mission.

ObjectSignNames maps 326 SAM IDs to OBJECT_NAMES BFST lines from the local Game.exe 0x009a9118 table. French Vulkan tools/test_placed_signs.gd -- --capture passed for Gates 1601, Bellows 1100 and Bungee 1105. SGN row gradients and separate font slots applied to cloned models. Lighting, framing and shadow remain approximate. User language unchanged. Local isolated build used updated SGN source and existing parser dependencies.

### 2026-12-22 — Hallow and Fantasy entrance gates

Hallow Gates.RSE words 20/32 select M2/M1. Both MD2 sections at 0x210 span ticks 0–50 despite rotation keys at 422 and 600 (section bounds in 004df220 / 004decb0). ModelFile.CompactAnimation now exposes zero-based geometry durations without texture tracks. LevelLoader.CompactAnimation limits these two clips to the declared section. LevelLoader and GodotRideVM sample M1 at the closed endpoint on entry without issuing a command. Fantasy words 16/34 select slots 4/6, now bound to S/E for entrance gates. Existing WAIT 600/300 and sound events retained.

Godot 4.7.2 headless at 30 fps, tools/test_gate_toggle.gd passed twice through open/close on Hallow, Fantasy, Science, Arabian and Water. Hallow startup matched closed vertices. Hallow and Fantasy held open for 120 frames each cycle. Isolated Release build using local dependencies, installed OpenTP and OpenTP.Files into the local Godot project and reran both affected parks successfully. Backup in OpenTPI-workspace/backups/pre-gates-lXftpI. No changes to OGData. No fixed budget. Visual comparison with the original game and terminal command 2 remain outside this check.

### 2026-12-22 — Arabian Cliff particle research

Read-only Ghidra and native x86 probe. Added --trace-effect with --sprite-esp to tools/particle_init_x86.py. All 229 first-slot packets checked for IDs 16, 24, 79 and 92. Default PLB output unchanged byte for byte. See docs/formats/particle-assets.md for commands, inputs, fixture boundaries and results. Next trace the native ESP loader and packet flags through texture blending. No runtime or OGData edits.

### 2026-12-22 — Cliff sprite reads and blend factors

Extended the same probe with native ESP reads, texture options, packet override and isolated device setter. Both texture modes gave 5/2 for #24 and #79 and 5/6 for #16 and #92 on the ordinary path. All four traces passed (229 samples), default PLB output unchanged and cycle passed. See docs/formats/particle-assets.md for dimensions and limits. Next verify actual texture modulation, alternate device path and batch state. No runtime or OGData edits.

### 2026-12-22 — Shared Godot particle renderer and model markers

RseParticles now uses ParticleSprite for authored RSE events and demolition. ParticleBrowser uses the same sprite bank, rendering and motion with ordinary standalone velocity. Replaced guessed helper names with 00499720 + 0049a3d0 marker binding. See docs/formats/particle-assets.md and docs/formats/md2-models.md. No game data, simulation, Advisor, launcher or Ghidra writes. The user changed other sources and the local build concurrently. Rebuilt a fresh isolated copy using current scripts and dependencies, leaving their local assembly in place.

Godot 4.7.2 Vulkan at 30 fps. tools/test_particle_packets.gd read back 229 first-slot samples against tools/rea/particle-render-cliff.json with zero mismatches (16, 24, 79, 92). Early headless attempt returned identity transforms from the dummy renderer. The test now requires GPU readback and waits for presentation before exit. Final isolated GPU test exited 0. tools/test_particle_browser.gd selected 105 definitions, rendered WaterJet, checked hide/pause and Gates rename. Replaced a six-frame timeout with a bounded wait for the user's async sign texture. Current project test_rse_particles.gd passed Arabian Cliff (36 distinct #24, 12 #16, 32 #92, 2 #79), skip, Science gates, wIntro and Science ride placement (bellows, power, spout). No active emitters at cinematic end. The optional interaction server failed to bind 9090 during tests. Some runs logged Godot exit resource warnings. No fixed budget.

Remaining evidence needed for full parity includes final framebuffer modulation and alternate device states, cross-emitter RNG/pool ordering, auxiliary templates, bounce and animated direction updates. Test more than the first slot and compare synchronized reference frames. No claim of whole-system or pixel parity.

## 2026-12-22 — Manual advisor call

LevelLoader.CallAdvisor(SP number) and StopAdvisor() drive a reusable lower-right overlay from F1 Advisor. Global voice, LIP, generated motions and global costume markers only. See subsystem-sound.md for native evidence and scope. No economy hooks. Isolated Godot 4.7.2 Science run of tools/test_advisor_dialogue.gd passed five samples (107, 101, 637, 7, 2), including costume checks, a silence interval, interruption and natural exit. Dummy audio, no listening test. Port 9090 already in use and exit ObjectDB warning observed.

### Advisor image quality
LevelLoader.AdvisorPreview now fills only missing textures from stexture. In Science the live Sphere_new and Eye2_left materials changed from 16x16 to 64x64. AdvisorDialogue uses a 640 square viewport (previously 400), 4x MSAA and linear compositing. Verified full-frame lower-right placement and five dialogue regression cases in an isolated Godot build. No changes to OGData or other models. Remaining limitation is original source resolution.

### Advisor viewport alignment
Removed the 12-unit inset from AdvisorDialogue. The Science dialogue test now verifies the bottom-right corner against the visible viewport. Five samples passed, final exit frame checked. No global filtering changes.

### Advisor eyelids and texture policy
Removed the costume mask on ShutEye L/R. Authored visibility tracks alternate eyes and lids. Science SP_0101 closed-frame capture confirmed both lids, five cases passed with eye/lid assertions. User excludes stexture even as fallback. Removed it from Advisor and FileTools preview lookup, updated debug label. Godot build verified, FileTools not built.

### Advisor gestures, hands and list
Replaced F1 Advisor preview with a single lazy ItemList of 1132 global SP clips. Click to play or restart. LevelLoader.AdvisorPose restores animated helper transforms, AdvisorDialogue delays speech 800 ms and supports two global movement presets. Reset visibility on replay and finish the exit pose. Lit glove normals update with deformation, independent of terrain brightness. See subsystem-sound.md. Isolated Godot Science test passed seven lines, single-click signal, timing, lids, mouths, costumes and natural exit. Compared 96 sampled poses before/after. Native light coefficients and themed sequences remain unverified. Dummy audio, unrelated MCP port conflict.

### Advisor size
Reduced the dialogue viewport and container from 640 to 480 at user request. Science SP_0107 verified both sizes and flush bottom-right anchoring.

### 2026-12-22 — WebP texture pack
TexturePack, TpiLoader, LevelLoader.TextureBatch and TexturePackExporter accept WebP alongside PNG. The 4k-textures-pack now has 8,992 keyed replacements and one Snowtrac path override. Original archives are unchanged. Godot 4.7.2 headless decoded all 8,993 WebP files byte-for-byte identically to the source PNGs after RGBA8 conversion. WebP-only smoke tests covered FSH, WCT, TGA, UI and Snowtrac. The Water gate texture test passed all three transitions. The separate MCP listener could not bind port 9090 during the test. A rendered visual check remains optional.

### 2026-12-22 — Local park launcher
The local launcher now logs park arguments. tools/launch_park.gd accepts lobby, menu, case-insensitive park names and optional camera flags, retaining the scene default when no park is specified. The sky shader uses its resource path and initial V-Sync uses Enabled. An occupied loopback port disables MCP only for the second instance. OPENTPI_MCP_PORT selects a different port. Godot 4.7.2 passed tools/test_launch_park_args.gd (16 cases), the Wayland lobby log showed 4 islands and 167 textures, and a separate run listened on port 19090. An early headless lobby exit reported an ObjectDB cleanup warning.

### 2026-12-23 — Camcorder footsteps
User-requested presentation addition, separate from original gameplay. CamcorderCamera feeds horizontal movement after collisions into CamcorderFootsteps. LevelLoader.Walk reads live path and queue cells (ParkTerrainRuntime.Queues). Science uses earth for paths and queues, Hallow uses stone for queues per the final example. CC0 clips and provenance in content/footsteps replace inaccessible Claude scratch files. Gravel stands in for rocky ground and mud for earth. No simulation RNG or save changes.
Isolated Godot 4.7.2 .NET build against local project libraries passed. Headless checks covered 21 park/surface combinations on a test grid with a connected queue, 34 non-looping clips, movement input, cadence, mute and camera exit. No audio device audition. Next check mix in a live park and compare the user's original recordings when available. No ongoing job or external spend.

### 2026-12-23 — Local footstep recordings
CamcorderFootsteps prefers optional local numbered Ogg files in content/footsteps/local (ignored by Git and Godot import, loaded directly). User bank includes 23 snow, 5 concrete, 8 sand and 8 carpet takes, level adjusted. Omitted neige_2890_06 due to low signal. Keep local pending redistribution rights. Other surfaces and clean checkouts use the unchanged CC0 bank. Isolated headless Godot tests passed with and without local audio, including decoding all 44 local clips, 34 fallback clips, 21 surface cases and stride/exit/mute. Next check the mix by ear in a park.

### 2026-12-23 — Lobby island motion
LevelLoader.Lobby collects idle and gate clips before registering flyers. ModelFile.CompactAnimation now defers the checked rotation start read until rotation keys exist, preserving Fantasy's UV tracks. See docs/decompile/lobby-rendering.md. Before the fix Jungle and Hallow could remain on frame zero and Fantasy had no clips. Isolated .NET Godot 4.7.2 test tools/test_lobby_islands.gd passed three cycles of water UV changes on all four islands and Jungle dinosaur motion. Existing headless shutdown resource leaks persist. No OGData changes or ongoing jobs. Next optional check is an in-window orbit after rebuilding.

### 2026-12-23 — Menu titles
MainMenu.cs now shows titles alone on main and campaign tiles. Removed the description field and reused the 80 px park title band. Isolated .NET build and Godot headless navigation passed, with one label on each of five tiles. No pending task.

### 2026-12-23 — Campaign cover and original transition effects
MainMenu.IncCover reads Init/1280/welcome.png and uses a top-left 1070×922 atlas region with the existing tile mask. UiSoundPlayer loads keyexplode from SfxHD for accepted LobbyController.Enter requests and statik1 from RideHD for IncBuildLayer camera static transitions. Game.exe 006a5381 and 006a53b8 give 300 ms and event 309. Isolated Roslyn build and Godot 4.7.2 headless check confirmed the 800 px cover width, Inc navigation, 0.300 s static and a 0.070 s arrow click, a 0.279 s rejection for locked Space and the 3.048 s key cue on entering Jungle. Existing shutdown RID leaks observed. No pending jobs. Optional next check is live playback and visual review.

### 2026-12-23 — Camcorder bounds and obstacle sound
CamcorderCamera now reads ParkWorldBounds from its current loader instead of caching the menu bounds in Main. Reproduced the frozen origin via Campaign → Inc → Science. After the fix the camera kept (475, -420) and moved 8.4 units with ui_up. Added menu regression checks in tools/test_menu.gd and ran the focused assertions in isolated headless Godot. IncCameraStaticOverlay.Play now triggers the 300 ms sound for both camera paths. Science obstacle test passed 5/5, with eight sound starts over four camera sequences. Isolated Roslyn build passed. No pending jobs. Optional next check is live input and sound.

### 2026-12-23 — Menu input and Jungle origin
ParkCamera checks UiWindowStack, popups, debug panel and hovered controls. Queue connection remains an Escape action without a camera lock. Startup feature installation now filters WhichUiType 4 before spawning nodes and skips Ground, GroundC (m_erase) and End. The catalog and celebration loaders remain independent. Jungle retains the bus, ferry, gates, lights and seaplane. No active spatial player was observed at zero even before the change. Scape ambience remains. Bridge unchanged at user request. Isolated Roslyn build, tools/test_jungle_menu.gd checks and both Science animation loops passed. Existing headless shutdown leaks remain. No pending jobs.

### 2026-12-23 — Build catalog and mystery boxes
ParkCamera leaves the park interactive outside the F1 panel. IncAttractDialog and IncAttractionListDialog filter SAM IsSpecial, UI type 4 and Research.Group (rides/Rides.sam identifies group 0 as initially available). No completed research source is connected. Four parks supply rides/mystery.wad. Session UI uses UsageInfo.GoldenTicketCost, keyed by park WAD path, with explicit debug credit only in F1 Level. No native award, persistence or purchase parity is claimed. Replaced the personnel placeholder balance. Isolated Roslyn build, seven park list checks and tools/test_mystery_catalog.gd passed, including zero credit, box mesh, debit, reveal and debug camera. No pending jobs. Native ticket earning and research completion remain separate work.

### 2026-12-23 — Shared MD2 materials and ground variants
ModelFile strips mesh NUL terminators. Zero frame offsets use a neutral white surface in LevelLoader.MeshSpawning, while invalid nonzero references retain diagnostics. Logger sends one copy to Godot. LevelLoader.TextureCache reads gtexture and only borrows missing textures for byte-identical MD2 copies, scoped to one model. IncParkAwardsDialog requests one UI mesh state per icon. TileFloor discovers consecutive siblings of the configured base tile and labels hoarding masks. Original base.lnd selection is still unknown, so coordinate mixing remains. Next check native terrain selection and compare neutral surfaces visually.
Isolated Roslyn build and Godot 4.7.2 headless tools/test_park_materials.gd passed all seven parks and eight icons with both mods and with neither. Logs in /tmp/tpi-inc-menu/{before,finalmods,finaloriginal}.log show 21 MISS and 26 unresolved offsets before, zero after in both runs. Existing isolated UID warnings and shutdown leaks remain. No gameplay or asset changes, no dedicated budget.

### 2026-12-23 — wIntro door jitter
CameraIntro now owns the compact pose clock during playback and releases it on restore. LevelLoader.CompactAnimation.Playback and Types leave the RSE clock and completion flags running while the scene follows fractional camera ticks. No simulation or asset changes. The old 60 fps trace showed 55 backwards frames during opening after the initial blade tightening. Updated tools/test_camera_intro.gd checks outward motion on Tube01. Isolated Roslyn build and Godot headless at 30 and 60 fps passed with zero reversals, 41.93 s, 135 events, all three voices, orbit and restore (/tmp/tpi-inc-menu/verified30.log and verified60.log). Existing shutdown RID warnings remain. No dedicated budget. Next optional check is visual playback on desktop.

### 2026-12-23 — wIntro tabletop
CameraIntro hands the room pose to LevelLoader after tick 800. CompactAnimation.Playback, CompactTranslations, Types and Modules repeat ticks 560–800 for the miniature rides, hold lift helper 155 at its final position and distribute residual rotation across the cycle. This is a presentation choice based on matching car, ring and boat position keys, not a recovered native loop instruction. MeshSpawning disables automatic terrain texture scrolling in wIntro. Camera, script, shutter and voices remain one-shot. No gameplay or asset changes.
Isolated Roslyn build and Godot headless tools/test_camera_intro.gd passed at 30 and 60 fps through 43.3 s including two loop boundaries, stationary lake, three moving miniatures, 0 shutter reversals, 135 events, 3 voices and camera restore. Logs /tmp/tpi-inc-menu/table30.log and table60.log. Existing exit RID warnings persist. No dedicated budget. Next optional check is visual comparison with the original tabletop.

### 2026-12-23 — wIntro personnel file and portraits
CameraIntro shows the ui.wad Maybury portrait during speech and opens the personnel file through Main and PauseMenu. Skip seeks the tabletop. PersonnelModels renders MD2 states in an orthographic viewport with a vertical UV correction limited to mugshot. IncPersonnelFileDialog uses the 2048 × 1536 Game.exe rectangles c738–c75e, four numbered profiles, localized labels, PERSONNELFILEBIG and an independent camera for the table. PersonnelSummary reads v12 autosave metadata (74d110, 74d840, 74fef0, 7753e0). LevelLoader.SaveState passes the chosen TPWS directly. No save writes. New players are session-only. Delete and Coaster Design Kit remain disabled. The manual picker is a Godot popup. Exact typography, price conversion, mission theme field, portrait state during speech and native button transitions still need comparison. No dedicated budget.
Isolated Roslyn build, Godot Vulkan screenshots /tmp/tpi-inc-menu/{portrait,dossier}.png, headless tools/test_camera_intro.gd at 30 fps (135 events, all voices, no reversals, portrait and file visible). Temporary integration scripts under /tmp/tpi-inc-menu verified switching through an empty slot, OpenTP autosave (20/48 paths) and ScienceThreeHorizRoads5wide (11/19). Existing restore only applies paths and clock. UID and shutdown RID warnings remain. Next investigate the native load dialog and complete TPWS restore.

### 2026-12-23 — Personnel file HD text
Replaced the bitmap handwriting with game-supplied Poggio Bookhand TTF and local linear filtering. This is a visual substitute. The objective now wraps onto two ruled lines and keeps the park name together. Corrected filebutok V orientation on the new-player tab. Isolated Roslyn build and Godot Vulkan verified one-line and two-line objectives and the upright checkmark (/tmp/tpi-inc-menu/hd.log, wrap.png and new.png). The preceding 60 fps intro regression also passed. No global font or texture changes.

### 2026-12-23 — UTAHMRG and file speech
Personnel entries now inherit UTAHMRG_ as requested. The objective uses 52-unit line spacing, verified at one and two lines in Godot Vulkan. CameraIntro decodes SP_1108 from the existing speechHD bank and passes it through PauseMenu to a dialog-owned player. This cue is user-selected. Game.exe 712939 associates SP_1108 with event 3dc, while 56c2b5 queues event 26b mapped at 70f2c2 to SP_0743. A native trigger for SP_1108 on this screen remains unconfirmed. Isolated Roslyn build and temporary Godot headless speech.gd verified 6.426 s, playing on skip, same player across tab switch and stopped on park entry. Logs in /tmp/tpi-inc-menu/{hd,speech}.log. Existing shutdown RID warnings remain.

### 2026-12-24 — Original World island lobby UI
WorldLobbyHud loads the separate World ui.wad and language files. LobbyController uses the original panel, controls, 3D key, cost and owned-key icon. Inc stays pinned elsewhere. Mixed data with only Inc UI keeps the previous display. See docs/decompile/lobby-rendering.md for tp.exe addresses and presentation choices. Online remains disabled, Escape returns to the menu. UiText.ReadTable and LevelLoader.BuildUiSingleStateMesh are now internal. No simulation or original game data changes. No dedicated budget.
Tested an isolated Roslyn build with the World data extracted from the provided zip under /tmp/tpi-inc-menu/world and OGData as Inc. Godot Vulkan shots jungle.png, fantasy.png, hallow.png, space.png. Headless tools/test_world_lobby_ui.gd and tools/test_lobby.gd both returned 0 failures (ui.log, test.log). The standalone early capture probe had an audio reference leak at shutdown. The focused test frees its scene before quitting. World lacks the Inc error3 clip, and older project UID warnings remain. Next compare native font metrics and key effects. Prior Skip click also passed in /tmp/tpi-inc-menu/skip.log.

### 2026-12-24 — World lobby key effects
WorldLobbyHud greys online, hides controls during entry and restores them on Escape. WorldKeyParticles reuses ParticleSprite for World definitions 97/98. See docs/decompile/lobby-rendering.md for addresses and the unverified projection and spin. No simulation change. Isolated Roslyn build, tools/test_world_lobby_ui.gd at 30 fps (zero failures, exit 0) and Vulkan captures /tmp/tpi-inc-menu/world/fx9.png and fx16.png passed. One earlier headless run crashed on shutdown after passing assertions. Final runs still report ObjectDB leaks on exit. No explicit budget. Next fidelity check is the exact turn transform if a native trace becomes available.

### 2026-12-24 — Original Inc profiles after changing install
IncPersonnelFileDialog also reads the project's OGData/save/users in editor builds. Active profiles retain priority, archived versions of matching names remain available via Load. Original files untouched. The installed path in life.log is outside the visible filesystem. Tested with a separate Inc Data directory without sibling saves and temporary XDG_DATA_HOME. All 17 TPWS parsed, Antonin 10 and OpenTP 7. Isolated Roslyn build and extended tools/test_save_load.gd passed with zero failures (/tmp/tpi-inc-menu/inc-test/run56Nw/test.log). Fixed tab reassignment after first OpenTP save during testing. The Science original reports 110 path tiles and both new saves report 70, with 18 placed objects, 5 queues and 5 staff. Next investigate path accounting in CaptureSave separately. No explicit budget.

### 2026-12-24 — Mods folder
MainMenu now exposes the existing mods folder action above the scroll area, displays GameData.ModsDirectory and creates it on click if absent. Tested isolated Roslyn build and Godot headless Mods page with a simulated xdg-open receiver (/tmp/tpi-inc-menu/modcheck/runX2g6). All five checks passed, including folder creation. Receiver got the correct escaped file URI with spaces and accents. Added visibility and path checks in tools/test_menu.gd. No budget or pending code work. Desktop file manager itself was not opened.

### 2026-12-24 — Park audio loops
ParkSoundBank and ParkSoundEmitter retain SFX groups, transitions, delays and loop flags. RseMachine and GodotRideVM forward only the presentation SETOBJPARAM event. See docs/decompile/subsystem-sound.md. No simulation edits. Isolated Roslyn build and Godot Dummy tests under /tmp/tpi-inc-menu/snd. test_park_sound_sequences.gd passed with Water bus 51..54 then 50 and 49 in one player, seal calls at 425/1398/2445/3438/10396 ms, ride 206/207 and slot release. Science test_obstacle_sound.gd passed twice. test_park_sound.gd passed with distant energy zero after measuring settling time by captured samples to reject a stale 4096-frame block. Exit reports ObjectDB leaks. No physical listening test, no explicit budget. Next check any remaining named ride reproductions and multi-control modulation.

### 2026-12-24 — Ride mix measurements and park controller UI
ParkSoundEmitter sends 3D park effects through one Godot hard limiter at -3 dBFS, without gain below threshold. tools/test_ride_mix.gd isolated Water rides, excluding music and speech. Six active near, peak -7.68 dBFS unchanged, silent when distant. Thirty staggered voices measured -0.93 before and -3 after, thirty synthetic synchronised copies +21.27 before and -3 after, no output overloads. Dummy audio, no listening test. Logs in /tmp/tpi-inc-menu/snd/measure.log.
GamepadControls maps Triangle to ParkActionWheel for the centre hit via ObjectInteractor.Pick, Square to switching grid/buttons. Uses the mouse menu's actions and availability except logging placeholders. IncWindowSkin centres fixed panels, symmetric margins for catalogue, awards and research. Isolated Roslyn build and tools/test_park_action_wheel.gd with Vulkan synthetic pad events passed open, cancel, stick, confirm, window centre at 1920x1080 and 1600x1200. No hardware pad test. Next check other object types on hardware. No explicit budget.

### 2026-12-24 — Context actions and park controls
ObjectInteractor shares up to eight actions between the classic popup and ParkActionWheel. Inc Game.exe 0x70e587–0x70e71a registers UITEXT 524–535. The player requested a single engineer toggle and omission of upgrade, rename and buy another. GameOptions persists game/radial_mouse_menu (default false). Triangle always opens the wheel. The manual request in NativeRide and NativeVisitors.Staff follows regular mechanic routing and clears at service. ParkCursorController supports editing a connected queue from the end without cutting the connection on cancel. Deletion uses terrain and refund logic. Ride POV and opinion summary have no working backend and remain disabled.
GamepadControls and ParkCamera now use tile steps on the D-pad, fast movement on left stick, orbit and zoom on right stick, Share for park map, Start for quick pause, L3+R3 for debug. Isolated Roslyn build and tools/test_park_action_wheel.gd in Science, both mouse modes with matching game option (pass screenshot directory and radial for wheel mode). Additional connected Bellows fixture checked engineer toggle, queue edit and financial controls. The latter fixture reported texture lifetime errors on engine shutdown. Retest actual staff travel and repair with a hired mechanic.

### 2026-12-24 — Controller focus
GamepadControls now uses two small cyan chevrons around the hovered control. Verified the Science toolbar capture pad_focus.png and the radial input test with zero failures.

### 2026-12-24 — Park placement and toolbar
Triangle switches between terrain and toolbar, including returning from a category bubble. Square opens ParkActionWheel. GamepadControls keeps non-modal queue, exit and patrol tools on the grid, filters HUD buttons from window navigation and draws hints over the bottom strip or bubble. IncToolPalette returns focus on tool choice. IncCameraCluster now only renders the upper-right menu button. PauseMenu uses one large PAUSE heading and six actions. Updated tools/test_park_action_wheel.gd passed in Science including a Cross placement at 36,52 and queue movement. Checked screenshots of dock, category and pause. Intermittent texture RID errors remain at Godot teardown.

### 2026-12-24 — Contextual gamepad controls and menu navigation
GamepadControls now uses tap Triangle for toolbar, hold 350 ms for object wheel, Square for copying/repeat and shoulders for placement rotation. Start opens the full pause menu. IncAttractDialog supports row selection and category changes. OptionsMenuDialog fits and centres its sheet at narrow aspect ratios. ParkCamera snaps the pan target on stick release and separates pitch from trigger zoom. ParkCursorController resumes repeat placement after a successful queue and exit, clearing it on cancel.
Isolated Godot Science test tools/test_park_action_wheel.gd passed 50 checks in radial mode, including catalogue navigation, pause/options, both rotation directions, queue placement and two separate flower beds. Separate title-screen probe verified tile navigation and options return. Inputs were injected, no physical pad test. Texture shutdown errors persist after the checks. Further check full queue-to-next-ride repeat with a physical controller.

### 2026-12-25 — Park camera zoom and tilt
ParkCamera.cs caps zoom at 9 while retaining the original 1–10 height and pan scale. Default tilt from vertical now decreases to 15°, 10° and 5° at levels 7–9. Manual pitch remains independent. Numerical checks passed for all 17 half-steps and all eight zoom clamps share the cap. No SDK found locally. Verify feel in Godot on next launch. No pending jobs.

### 2026-12-25 — Fence connections, WCT transparency and preview ground
LevelLoader.Hoardings applies the opposite neighbour at both gate cells per World 0053aa1d–0053aa54. TextureFile uses the WCT alpha block size even when byte 1 is clear. LevelLoader.TextureBatch uses cache v2. CatalogPreview adds a local tiled ground quad to the displayed clone using TileFloor's park material, with a half-tile margin around the rounded model bounds. Margin is a presentation choice. No park or object name checks in runtime changes.
Isolated Roslyn Files and Godot builds passed. Godot Vulkan test_fences.gd passed 29 checks before and after purchase. test_catalog_preview.gd passed 19 selections in Jungle plus the shop alpha check and 24 in Science. Visually inspected the entrance and shop in a separate preview viewport. No pending jobs or blockers. Other themes and third-party texture packs remain untested.

### 2026-12-25 — Scripted catalogue previews and non-directed effects
RseParticles and ParticleSprite now accept ordinary type 1 events/ADDOBJ using PLB velocity (0065bd10) alongside directed type 2 (0065b6e0). CatalogPreview runs the shop and sideshow RSE on displayed clones only, with GodotRideVM audio disabled. Stop processing before removing clip bindings. IncAttractDialog omits ground for ticket-locked entries and restores it on reveal.
Isolated Roslyn build and Godot tests passed. Jungle catalog 19 entries including 17 distinct local Strength Bird poses and visible effect 58. Placed Coconut also emitted bubbles after construction. Science 24 entries, directed packet tests 229 comparisons, mystery test 9 checks including reveal in isolated save data. Existing shutdown ObjectDB warnings remain. Other themes untested. No pending jobs.

### 2026-12-25 — Ground decals and transparency order
LevelLoader.BaseConform keeps the original plate for seams and sloped underlays. Transparent surfaces fully inside the base height band get a render-only 0.02 world unit separation via the persistent pose offsets and priority -1 before raised translucent details. This presentation choice fixes coplanar depth flicker and shadows over leaves. No object-name rules.
Isolated Roslyn build, tests tools/test_ground_decals.gd (Jungle, five objects after construction) and tools/test_ground_seams.gd (Science) passed. Vulkan inspections at multiple angles covered Jungle, Science, Arabian, Water, Fantasy, Hallow and Space. Space tested plasma and gyrotron. A separate static square remains visible in the gyrotron centre (gy_base3 alpha sampled zero at centre and corner). Investigate original mask semantics before changing it. First Space run reported shutdown errors, rerun completed with ObjectDB leak warning. No pending jobs.

### 2026-12-25 — Model and path texture name collisions
LevelLoader.TextureCache and LevelLoader.BuildTerrainTextureCache keep pathtex and spathtex out of normal model lookup, filling missing keys only after model and terrain art. ParkTerrainRuntime still loads walkway art directly. Water's ww_cnr1.fsh is shared snow and rocks for models and a different plank turn in the path table. Scanned seven parks. Science also has a duplicate ns_pathcnr, with no main-model references found in the four scanned categories.
Isolated Roslyn build and tools/test_path_texture_collision.gd passed with original data for 15 Water path turns, 15 previews and the placed water ride. Vulkan capture confirmed the placed fountain has rocks instead of planks. No pending jobs. Third-party overrides untested.

### 2026-12-25 — Facility clicks and World park menus
ObjectInteractor uses the catalogue training-room archive and ThinkingSpace flag to open the existing facility windows. LevelLoader classifies the current park for IncBottomBar, IncBuildLayer, IncStaffDialog and ParkMissions. World hides Objectives, Challenges and Train Staff, including the employee card action, and skips Inc campaign processing.
Isolated Roslyn build passed. Godot 4.7.2 headless probes opened and closed each facility via a left click in Science and checked the menu entries after reloading Jungle on the same UI. The standalone Jungle menu checks passed too. Logs: /var/home/bazzite/Documents/Codex/2026-12-25/opentp-asset-browser-j-arrive-le/work/validation-uYgZpq/{training-verified,research-verified,world}.log. Employee card visibility was verified in code. No delegated budget or pending jobs.

### 2026-12-25 — Obstacle operation menus and ride backdrop
ObjectInteractor and ParkActionWheel display the localized operation for campaign obstacles. Open Objectives shares the park menu action. Resolve is only offered for the current obstacle when ParkMissions can complete it and rechecks on selection. RideDialog removes the intermediate solid sheet so the existing waves show behind the content.
Isolated Roslyn build and 15 Godot 4.7.2 headless checks passed in Science. The probe covered actual right-click selection, current and future operation titles, a stale Resolve action, objective opening, the radial heading, completion and the ride window’s visible wave node and transparent body. Log: /var/home/bazzite/Documents/Codex/2026-12-25/opentp-asset-browser-j-arrive-le/work/obstacle-validation-ZzvxCK/integration-final.log. No pending jobs.

### 2026-12-25 — Inc park atlas and inter-park travel
ParkAtlas uses the executable’s fifteen zone slots and mission unlock table. IncParkAtlasDialog renders the installed ATM and ATMDesk meshes in the park UI, shades locked zones and accepts map clicks or explicit selection. LevelLoader writes an atomic checkpoint per park and profile and restores through EnterFromFiles. The camera focuses on the restored mission area or entrance because the original runtime camera table initializer has not been traced. Corrected the existing local declaration order of the mission close button to unblock compilation. See docs/decompile/subsystem-gamescreen-cinematics.md.
Isolated Roslyn build passed. Godot 4.7.2 headless checked the initial locks, France’s Carte du parc label, direct Water click, Science → Water → Arabian → Science, preserved Science buildings and balance, and World’s local map. Logs: /var/home/bazzite/Documents/Codex/2026-12-25/opentp-asset-browser-j-arrive-le/work/atlas-validation-UXdM4e/{fresh,late,fr-final,world}.log. Existing snapshot coverage applies and no interactive desktop render was checked. No pending jobs.
The final atlas build resolves shared textures from byte-identical ATM models plus the park texture cache. Science, Water and Arabian log zero missing atlas textures and no camera warnings. The French direct-click and Share checks pass in /var/home/bazzite/Documents/Codex/2026-12-25/opentp-asset-browser-j-arrive-le/work/atlas-validation-UXdM4e/fr-render-final.log.

### 2026-12-25 — Full-screen atlas and park music
IncBuildLayer places the atlas in a full-screen viewport on the main display, above the desktop lower-screen preview. IncParkWindow retains the centered skin for its management windows. The atlas switches the named ParkMusic player's local bank preview when a different park comes into view. The preview starts from that park's opening intensity, follows the existing volume and focus pause, and leaves the active park's track suspended until the atlas returns to it or closes.
Isolated Roslyn build and Godot 4.7.2 headless probes passed. Verified full viewport coverage, the desktop second-screen preview, French navigation, direct mouse travel, Share, locked zones, travel with saved Science state, Science audio suspension/reprise and playback from Water and Arabian banks with Dummy audio. Native AynThor screens and audible output were not tested. Logs: /var/home/bazzite/Documents/Codex/2026-12-25/opentp-asset-browser-j-arrive-le/work/atlas-fullscreen-1e7AKM/{build,final-click,second-screen,fresh,late}.log. No pending jobs.

### 2026-12-25 — Debug menu cleanup
Removed the SAM object browser and its refresh pass from DebugMenu, and removed the UI Builder partial, UID, and F2/Delete handlers. Level SAM summaries and the MCP FocusSamObject method remain available. Isolated Roslyn build passed. A Godot 4.7.2 headless F1 check confirmed the seven remaining tabs and the search field. Log: /var/home/bazzite/Documents/Codex/2026-12-25/opentp-asset-browser-j-arrive-le/work/atlas-fullscreen-1e7AKM/debug-tabs-final.log. No pending jobs.

### 2026-12-25 — Research lab overview and project chooser
IncResearchLabDialog now shows two team cards, a WAD cadence slider and effort1–effort9 portraits selected by the documented work-rate event. The project chooser lists existing research candidates with SAM category, catalogue description, consultant metadata, relative time at a common work rate, and cost. Editing retains the active project until confirmation and replaces the chosen team atomically through ResearchLab.Assign. The chooser does not add a separate consultant assignment system or change progress costs. Isolated Roslyn build passed. Godot 4.7.2 rendered the French lab on Wayland and passed nine checks including actual mouse confirmation and Back, team replacement, and effort frame changes. Logs: /var/home/bazzite/Documents/Codex/2026-12-25/opentp-asset-browser-j-arrive-le/work/lab-ui-fcijs7/{checks,graphics}/run.log.

### 2026-12-25 — Fixed inter-park gate shots
LevelLoader.ShowcaseAnim.PlayGate was reframing its cinematic camera every process frame from the gate's deformed bounds. Measured about 69 units of matching camera travel in both NS2WWgate (1750) and WW2ANgate (2750). The fixed shot now frames the site once at terrain level with space for the bounce. The original managed eight-second shot and RSE movement are kept. Godot 4.7.2 measured zero translation and rotation for all 480 frames of both campaign unlocks, confirmed the emerging mesh fit and checked return to the park camera. Logs: /var/home/bazzite/Documents/Codex/2026-12-25/opentp-asset-browser-j-arrive-le/work/atlas-fullscreen-1e7AKM/gate-verified-{science,water}.log. No pending jobs.

### 2026-12-27 — Astra PC87/PC88 and Claude F02 integration

The PC87 campaign evidence and subsequent PC88 and F02 runs cover wins for all 30 Inc challenges across multiple save branches. No single 30-win campaign has been demonstrated. PC88 covers costume sales and strikes (17 and 18). F02 covers pranks, guard pursuits, escorts and save recovery (7, 15 and 19). The F02 patch SHA-256 is `df6a198c0bd67019f4b196776f9dccaba7ef5e8579e35d2d4ce5531b227a3e09`.

The merged Godot build passed 2,138 Files and 1,837 Simulation tests and four native x86 checks. Isolated Xvfb runs reproduced a loss on 19, won 19, 15 and 7 from mid-retry saves and cold-loaded the 7 victory with the same ticket balance. World Fantasy with 1,504 visitors matched the PC88 reference byte for byte after 5, 100, 300 and 600 turns. The native data, recovery profiles and reference captures stay outside Git.

Share-price effects, completion of bin fires and plants drying out remain unimplemented. The next gameplay check when the plan resumes is the World adviser and shared warning bindings.
