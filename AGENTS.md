# OpenTPI development contract

## Gameplay fidelity is mandatory

All gameplay and simulation logic must reproduce Theme Park Inc 1:1. This includes
economy, visitors, staff, AI, advisor behavior, research, rides, clocks, random number
generation, integer and floating-point rounding, lookup tables, state transitions,
event order, cooldowns, and save-state semantics.

- Treat `OGData/Game.exe`, the repo-backed Ghidra project, shipped SAM/data files, and
  original save files as the sources of truth.
- Do not invent, fit, simplify, rebalance, or approximate missing gameplay behavior.
- A configuration value proves a value, not the code that consumes it. Decompile and
  reproduce the consuming function before connecting that behavior to gameplay.
- Preserve operation order, signedness, truncation, overflow behavior, RNG algorithm
  and call order when they affect results.
- Every gameplay port must cite executable addresses/data offsets and have focused
  parity tests. Prefer golden traces against the original executable when available.
- If evidence is incomplete, keep the feature explicitly unimplemented or disconnected.
  Never hide a guess behind a default or a "temporary" gameplay implementation.
- When new Ghidra evidence disproves existing code or documentation, correct both and
  add a regression test.

## Graphics exception

Rendering and presentation may be adapted to Godot when necessary. This exception does
not extend to gameplay-visible geometry, collision, pathing, animation timing used by
simulation, interaction hitboxes, or any visual state that changes gameplay outcomes.

## Session continuity (Buzzy / Hermes handoff)

Before continuing project work, read `docs/projects/session-handoff.md` and only the
next action's linked evidence; never reload the full documentation by default.
The lifecycle policy is `docs/projects/session-lifecycle.md`. Keep the existing
roadmap authoritative. Preserve inherited dirty files, original data and agent
history. Record completed work, decisions, hypotheses, blockers, test evidence,
relevant files, budget and next action after each batch and before any rotation.
Reconcile on-disk receipts and live processes before redispatch; ambiguous work
must not be repeated. No Claude, staging, commits, reset or clean in this mission.
