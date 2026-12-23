---
title: Session lifecycle and selective recovery
summary: Durable project checkpoints and bounded verification across Buzzy sessions.
kind: project
status: active
audience: both
last_verified: 2026-12-15
source_paths:
  - tools/session_lifecycle.py
related:
  - roadmap-live-gameplay.md
---

# Session lifecycle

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


## Authority and preservation
Buzzy pilots; previous OpenTPI work belongs to Hermes/user. The existing
`roadmap-live-gameplay.md` is the plan, `docs/summary/current-state.md` the technical
index and `tools/rea/` the evidence store. These are not replaced by a new board.
No reset, clean, staging, commit, original-data/Ghidra edits, or silent gameplay approximations.
Snapshot of inherited dirty/untracked files: sibling
`OpenTPI-buzzy-preservation-20261215/dirty-files.tar` + SHA256 manifest.
This archive is a safety copy, not permission to overwrite newer edits.

## Minimal recovery route
1. Read AGENTS.md then `docs/projects/session-handoff.md` only.
2. Inspect branch, HEAD, targeted diff and `tools/session-state/*.json` receipts.
3. Check live processes/locks before running anything. An absent agent reply does not
   mean absent work. Reconcile files, tests and original evidence before redispatch.
4. Open only the handoff's next-action sources; use search + bounded excerpts.
   Search default-profile Hermes history read-only only if disk evidence is insufficient.
5. The main pilot alone updates handoff and canonical roadmap. Temporary children get
   one acceptance, allowed files, maximum turns/time and a short evidence return.
   They do not inherit responsibility for the whole project. No Claude.
6. Code writers require isolated worktrees and explicit file ownership. Research is
   read-only. Initially one executor; concurrency only after measured benefit.

## Checkpoint contract (every batch, before rotation)
Record completed work, exact commands/results/logs, decisions, hypotheses separately,
blockers, input/revision identity, modified paths, model/provider usage or unavailable,
active children/processes, and one executable next action. Durable receipt is written
before and after each local command. Do not equate compression summaries with project memory.
Keep the handoff short; detailed evidence stays at linked paths.
Rotate at an accepted milestone, blocked boundary, or before context becomes expensive;
never mid-unreconciled write. Save first, then start a fresh `hermes chat --in <repo>`
with the handoff path. Preserve the old session; `--resume <explicit id>` is for targeted
historical continuity, not blindly `--continue` (which can select the test session).
Compression remains native and unchanged (50% threshold, 20% target); native Codex
compaction has no guaranteed pre-compress hook. Do not enable checkpoint_required:
installed source refuses it on codex_app_server and requires memory checkpoint API v2.

## Native durable execution
Hermes gateway/service persists sessions; session search is selective and no-model.
Native cron with `no_agent=true` executes the bounded local verification recipe
`tools/session_verify.py`; no second scheduler/service or hourly model polling.
`session_lifecycle.py` adds only the missing project receipt/instance-lock glue.
Completed IDs never rerun. If interrupted after admission, retain log, mark
blocked_interrupted, and proceed to other independent batches. An orphan child inherits
the lock until it exits. Ambiguous side effects are never blindly replayed.
Receipts are historical observations, NOT proof against changed input files; fresh
acceptance after changes requires an explicit new ID and a new source hash manifest.
The script stops once its finite recipe ends. More implementation requires a new
bounded acceptance from the existing roadmap, not an endlessly self-renewing loop.

## Budget
Use existing subscription only; no paid API fallback. Native `/usage` measures percentage
windows, not exact token balance or euros. Initial reading 2026-12-15T18:42:53Z:
Session 21% used, Weekly 3% used. A proposed 10%-of-remaining envelope would be
7.9 and 9.7 percentage points respectively, with 20% reserved; this is NOT a hard
per-request token cap. No reliable conversion or maximum call debit is available.
Therefore unattended continuation is local/no-model until a dependable enforced model
budget exists. The specifically requested independent-session test is bounded to one
Luna invocation (8 tool rounds/180 seconds), never a provider/model fallback.
Read actual session token counters after execution; report cached tokens separately,
unknown cost as unknown. Do not sum parent and child counters unless their attribution
is verified. Auxiliary calls may not be fully attributable; note that gap.

## Completion standard
Separate native decompilation, managed implementation, integration and visible Godot
behavior. Passing a local replay probe does not complete the game. Stop on unknown
permissions, uncontrolled spend or irreversible operations. After two failed attempts,
retain evidence and select another independent task. Daily report uses no-model cron
and lists measured facts, unknown denominator, blockers and next action.
