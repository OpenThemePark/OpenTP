# Token55 handler slice — 2026-12-15 07:01 batch

## Outcome

Research-only increment: original `00409aa7 -> 0048d490` now executes in a SHA-bound Unicorn probe rather than being replaced wholesale by an engine callback. The handler's call to `00407e4b -> 0041cd50` also executes, with the replay-active guard explicitly admitted. The handler's final `00403e4f -> 004748c0` tail chain executes up to the **declared downstream service boundary**, not its body.

37 controlled cases and three instruction-mutation controls pass under normal Python and `-O`; their JSON outputs are byte-identical. This is not a production port, original-session observation, or an extension of the earlier whole constructor/controller/teardown probe. That previous chain and all existing files remain unchanged.

## Identity and recovered evidence

- Source: `OGData/Game.exe`, SHA-256 `6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7`, freshly checked by each probe execution.
- Recovered first: `tools/rea/person-replay-controller-20261215-evidence/token-handler-thunk.json`, Evidence `ev_44d22ce5496287ef49d9ea68fd0116163e3522b0cee269a9bdfd392f14613e4c`. Its assembly covers only the thunk; its pseudocode refers to the target body. No claim that its empty callee list disproves the tail jump.
- New full handler dossier: `token55-slice-20261215-0701-evidence/handler.json`, Evidence `ev_dd3a6680091c57edd46b5f7b7aee056f630896ab52270b8eeed8b6d3b7b95c0c`.
- New downstream dossier: `token55-slice-20261215-0701-evidence/downstream.json`, Evidence `ev_b381452cfaea7cdde45a4421930314039f37d09138342005ba85d1dfae06c71e`.
- Handler bytes: `token55-slice-20261215-0701-evidence/handler-bytes.json`, Evidence `ev_dc255823b0c397ab022833fb63330bd656c642012f382f97c16c28499baed683`; complete 97 bytes at `0048d490`, compared with the original mapped PE in the executable probe.
- REA used `existing-project-private-copy-v1` and `read-only-existing-project-v1` for `OpenTP.gpr`, program `Game.exe`. Recorded project-content fingerprint `d6bfd3c7588600315d1ee55e5db4eab77bb4b32b6d9dd71f9e595893f7131e8b` is a different identity domain from the PE hash, not evidence that the PE mismatches. Original project analysis completeness/settings remain unknown.
- `listTools` ran and saved the selected names and input schemas **before** invoking native-batch. Native-batch independently validates its plan against another listTools call before opening the binary. Exported bundle was parsed/read back by native-batch before session close.

All artifact paths in the rest of this report are repository-relative unless stated otherwise.

## Instruction-backed effects

`0048d490..0048d4f0`:

1. Push `55`, set ECX to fixed recorder `00a03c70`, call `00407e4b -> 0041cd50`.
2. Reload pointer `[00a14c34]`, then unconditionally read/write its first DWORD with bit `0x2000` cleared (`AND CH,0xdf`, `0048d4a3`). This dereference precedes the later null test.
3. Only when `[00a2560c]==2`, `[00a25640]==2`, the reloaded pointer is non-null, and byte `[[00a14c34]+4]` has bit `2`, clear bits `0x4040` in `[00a25634]` with mask `0xffffbfbf`.
4. Store `[00a25640]=0`, then `[00a2560c]=1`.
5. Tail-JMP `00403e4f -> 004748c0`. A return from the downstream service goes straight to the original caller; sentinel EAX forwarding is tested, not claimed as a native semantic return value.

No gameplay meaning is assigned to these raw globals or flags.

## Immediate downstream: static evidence only

Full assembly for `004748c0..004749ea` is now retained. It selects a node using owner `+3c` bit2 and global `00a25634` bit `0x100`:

- owner bit set, global bit clear: owner `+60`;
- owner bit set, global bit set: `[00a256a8]+68`, falling back to `+64` if selected node `+8` has bit `0x10000`;
- owner bit clear, global bit set: `[00a256a8]+68`;
- both clear: traverse owner `+58` through node `+68`, skipping nodes whose `+8` has bit `0x2000`.

It dereferences selected node `+100`, then reads that structure's DWORDs `+c/+10`. A null/exhausted selection is not protected from that dereference. The radius-like arithmetic input (technical description only, not a proven gameplay field) comes from owner `+4`, offset `+148` normally or `+268` when global flags contain either bit `0x40` or `0x4000`. Assembly zero-extends that DWORD into a stack QWORD, executes `FILD; FSQRT; CALL 0086fab0`, then increments EAX. This exact unsigned widening and CRT conversion must be retained by any future executable continuation.

It computes four signed 32-bit bounds and clamps them. Both lower bounds use `[00a2aa5c]`; upper bounds use `[00a2aa5c]+[00a2abe4]-1` and `[00a2ab54]+[00a2ac44]-1`. Final stores go to `00a17ec0`, `00a14c94`, `00a183e4`, `00a14c20` in that instruction order. Static evidence does not establish concrete object/resource binding, numerical-domain parity or normal-game activation. **Do not silently replace this body with a gameplay no-op.** The current harness declares it external.

## Probe coverage and admission

New executable artifact: `tools/token55_slice_20261215_0701_probe.py`.

- Reuses existing `ROOT`, SHA and explicit-exception `require` helper; imports do not run the previous probe's main.
- 32 factorial cases: independent first/second equality gates, child bit2, initially clear/set masks, and two poison patterns.
- Five additional cases: high-bit non-equal gate1, high-bit non-equal gate2, child high bits with bit2 absent, null pointer, and explicitly labelled pointer replacement at producer entry.
- The null case faults at original `0048d4a1`, before any persistent writes or downstream call. The later null-guard's taken edge is not naturally reachable for a stable null pointer in this single-thread fixture; no fabricated branch-coverage claim.
- Native producer runs with recorder recording=1 and replay-active=1. It performs its actual early return, suppressing re-recording. Constructor/recorder initialization is not executed here.
- Every successful case compares the **entire mapped PE image** and full `0x3000`-byte object arena against expected effects, both at service entry and return. Every changed byte in PE, objects and the full mapped stack is retained with before/after hashes; native write events include instruction, address, width and value.
- Ordered observations verify native producer receiver/argument/guard, downstream state, original thunk/body entry order, stack cleanup, bounded return and the synthetic downstream EAX sentinel.
- Pointer replacement is an explicit test-fixture mutation at producer entry, not a claim that the real producer changes that pointer. It establishes the handler reloads after that call.
- Stack changes are completely retained, but this is not full stack/register parity. Downstream body and engine/runtime binding remain unexecuted.

Mutation controls (in-memory copies only; never original PE):

| Mutation | Original address | Required rejection |
|---|---|---|
| Disable object bit clear | `0048d4a5` | `complete object effects` |
| Bypass first equality gate | `0048d4b4` | `complete PE effects` |
| Disable global flag mask | `0048d4d4` | `complete PE effects` |

## Commands and actual results

Working directory: `/home/bazzite/Documents/repos/OpenTPI`.

```sh
/home/bazzite/tools/rea-node/node_modules/.bin/node tools/rea/token55-slice-20261215-0701-discover.mjs
GHIDRA_INSTALL_DIR=/home/bazzite/tools/ghidra_12.1.4_PUBLIC \
 /home/bazzite/tools/rea-node/node_modules/.bin/node tools/rea/native-batch.mjs \
 tools/rea/token55-slice-20261215-0701-plan.json \
 tools/rea/token55-slice-20261215-0701-evidence
/home/bazzite/tools/opentpi-oracle-venv/bin/python \
 tools/token55_slice_20261215_0701_probe.py > tools/rea/token55-slice-20261215-0701-normal.json
/home/bazzite/tools/opentpi-oracle-venv/bin/python -O \
 tools/token55_slice_20261215_0701_probe.py > tools/rea/token55-slice-20261215-0701-optimized.json
cmp tools/rea/token55-slice-20261215-0701-normal.json tools/rea/token55-slice-20261215-0701-optimized.json
```

All final commands exited 0. REA exported three records, 155406 bytes, and closed its private session. Probe result: 37 cases, three specifically rejected mutations, one expected null fault. Normal/optimized JSON SHA-256:

`d75e9a5ac2e21785f8d9c309da5fefc409032589dd11a0bbf6a803eb444530cb`

Environment issue encountered: system `python3` lacks Unicorn. Existing pinned `/home/bazzite/tools/opentpi-oracle-venv/bin/python` supplied Unicorn 2.1.4 and pefile 2024.8.26; no installation or environment change. Initial harness run caught an incorrect hard-coded case-total check; corrected to `2**5+5`, then reran both modes. Initial dossier projection through a 2000-line read was incomplete; full JSON files were parsed before using the assembly.

## Artifact inventory and remaining boundary

New files only:

- `tools/token55_slice_20261215_0701_probe.py`
- `tools/rea/token55-slice-20261215-0701-discover.mjs`
- `tools/rea/token55-slice-20261215-0701-tools.json`
- `tools/rea/token55-slice-20261215-0701-plan.json`
- `tools/rea/token55-slice-20261215-0701-evidence/{target,handler,downstream,handler-bytes,evidence,manifest}.json`
- `tools/rea/token55-slice-20261215-0701-{normal,optimized}.json`
- this `tools/rea/token55-slice-20261215-0701-report.md`.

Remaining executable boundary is `004748c0`, with its concrete owner/node/configuration admissions and `0086fab0` x87 conversion to qualify. The earlier constructor→header→producer→controller→EOF→destructor harness still injects token55 and was not changed or relabelled. No production changes, shared documentation edits, Claude use, game launch, runtime/9090 access, staging or commit.

Reusable procedure: recover the thunk parent first, retain actual target assembly, validate tool schemas before the batch, bind target bytes to the PE, test independent gates with complete state comparison and ordered service boundaries, then run normal/-O with a specifically failing instruction mutation. Preserve tail-JMP edges separately from a call-only graph.
