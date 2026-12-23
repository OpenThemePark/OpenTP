---
title: Buzzy session lifecycle audit
summary: Measured configuration, recovery test and limits of unattended continuation.
kind: reference
status: active
audience: both
last_verified: 2026-12-15
source_paths:
  - tools/session_lifecycle.py
  - tools/session_verify.py
related:
  - session-handoff.md
  - session-lifecycle.md
---

# Audit

| Area | Observed state / applied action |
|---|---|
| Runtime | Hermes 1.0.2+1608.g07ff4c2; gateway active, systemd Restart=always. CLI warns Python 3.11 vs dependency environment 3.14; independent execution nevertheless succeeded. No update/restart performed. |
| Compression | Both profiles threshold .5, target .2, lean tail, protect_last_n 20, in_place true; checkpoints not required, native Codex compaction. Kept unchanged because checkpoint_required is incompatible with app-server and no v2 memory provider is configured. |
| Persistent memory | Buzzy enabled, limits 2200/1375 chars; injected memory nearly full with duplicated Dreamcast facts and historical contradictory Claude preferences. Not a suitable technical checkpoint. Project records added instead; global memories left unchanged. |
| History | SQLite/FTS, native session_search; 1 Buzzy and 363 default sessions at audit, before independent test. Cross-profile history read-only. Full histories not imported. |
| Recovery | Native explicit --resume, new --in project sessions, gateway persistence; native cron reused for deterministic local continuation. Current main chat preserved. |
| Existing documentation | AGENTS fidelity contract, canonical gameplay roadmap, current-state index, REA bundles reused. Added short handoff and policy, not another task board. |
| Delegation | Initially inherited parent model, 10 children, no dedicated duration/iteration limit. Buzzy now Luna/openai-codex, one child, 8 rounds/180s, 2000-char summaries, empty provider fallback list. Applies to future initialized execution; no cache-breaking current-session reload. advanced-delegation not in installed non-bundled list; standard routing retained. |
| Tokens | Independent Luna actual counters 23555 input, 794 output, 60887 cache read, 5 calls. Full snapshot in session-audit-results.json. Parent cache/input counters recorded separately; not interpreted as euros or quota units. Auxiliary attribution incomplete. |
| Quotas | Native usage API initially Session21/Weekly3%, later58/9%. Shared-account delta not attributable to this task. Proposed night envelope cannot be guaranteed or safely reserved per call. Unattended model loop disabled; only local/no-model follow-on allowed. |
| Hourly questions | No initial cron in either profile, no project systemd timer. Relevant inherited goal cleared after prior 20/20 turn exhaustion. Exact origin of historic hourly prompts remains unproved. Legacy Claude continuation script inspected but neither run nor changed. |

# Results
Independent session starts without parent transcript, follows project handoff, executes
normal/-O original-instruction probe, inspects receipts, explains scope without a human:
13 cases equal. Parent reads and compares actual JSON. Five lifecycle tests pass, including
real isolated-process interruption, child-held lock, no duplicate execution and continuing
an independent batch. Source hash mismatch handling added after the independent agent
identified missing input identity. Historical receipts are not falsely backfilled.

Local follow-on: Files1827/1827, Simulation946/946, build0 errors/0 warnings. No live
Godot gameplay test here. Whole project completion is not claimed. Documentation check
still fails on five inherited pages, not the new pages.

984 inherited files were archived before changes; two were subsequently changed by
other activity (paths in audit JSON), not by Buzzy. Their newer versions remain untouched.
Original AGENTS fidelity text preserved with a lifecycle pointer appended. No staging,
commit, reset, clean, session deletion or default-profile modification.

# Operational limits
Native no-model resume cron manually fired and status read back OK; daily08:00 Paris
report configured with origin delivery, not yet observed. Cron resumes only the explicit
finite verification recipe; it does not autonomously design new gameplay changes.
The project is recoverable from disk but unrestricted autonomous implementation remains
blocked by enforceable inference-budget and concurrent-work coordination limits.
