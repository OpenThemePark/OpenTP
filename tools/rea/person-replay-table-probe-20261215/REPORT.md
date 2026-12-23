# Replay classification initialization — bounded native prefix acceptance

## Outcome

Executed the original constructor thunk and constructor prefix through **every classification-table store**, then ran the existing native producer → stream writer → startup → controller → token55 dispatch → EOF completion → explicit clear acceptance with that native-produced table in the **same Unicorn arena**. No existing helper was edited. This is not a full-constructor or ordinary-session acceptance.

Exact path:

- Original PE `0041c250` loads static owner `00a03c70`, calls `004097aa`, then registers `0041c280` with `0086fa6d`. This outer startup/registration path was corroborated by original disassembly, not executed here.
- Executed `004097aa → 0041c2a0`, including its original SEH prologue, three actual `007ce610` base initializers and injected diagnostic `00403e45(2,009a7074)`.
- Classification stores occupy `0041c32f..0041c40d` among related owner writes. **`0041c345` stores class 8 at owner+110 = owner+34+55*4.**
- Execution stops exactly **before `0041c419`**, the first `007ce7a0` stream-binding call. All 31 classification cells have been written by then.

Canonical PE SHA-256: `6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7`.

## Retained evidence

Read the retained complete constructor dossier before original-PE corroboration:

- `tools/rea/person-replay-stream-binding-20261215-evidence/constructor.json`
- Evidence ID `ev_979a4026e79e50b49cec465a06cb89f834ea763bd93d4fb8b0cc42954460b09b`
- `constructor-projection.json` is a projection of that parent, not a new REA result. It retains its subject, evidence ID, pseudocode and complete assembly.
- `constructor-disassembly.txt` retains original-PE constructor/global-entry, thunk and base-initializer disassembly.
- Producer evidence remains `ev_d2001424b2e10379b9be549d6abee987d14da58e4a10877937216317148ee2f5`.
- Controller evidence remains `ev_8c1d4e4a0e61a7212a60cd1a76b7b15cd5d465f6f725631a511ef040a7ad2604`.

No duplicate or fresh REA batch was launched. The earlier `person-replay-vtables-constructors-20261215-evidence` directory contains only target identification, not the constructor dossier; the complete parent is in the stream-binding bundle above.

## Sparse native classification stores

Tokens below are decimal indices into the DWORD table at owner+34. These are native stored values, not gameplay names.

| Class | Tokens |
|---|---|
| 0 | 15, 20 |
| 1 | 0, 10, 25, 30, 35, 50, 61, 62, 66, 67, 68 |
| 2 | 40, 45 |
| 3 | 5 |
| 4 | 57, 58 |
| 5 | 59 |
| 6 | 63, 69 |
| 7 | 60 |
| 8 | 55, 56, 64, 65 |
| 9 | 70, 75 |
| 10 | 80, 85 |
| 11 | 231 |

There is **no bulk clearing of all 256 token cells in this constructor prefix**. The probe poisons the entire table before entry, deliberately erasing the old helper's admitted token55 cell. Unwritten cells remain poison. This does not establish their original static-storage values or validity. Only token55 is consumed by the connected acceptance.

## Actual execution and verification

Python: `/home/bazzite/tools/opentpi-oracle-venv/bin/python`; enforced dependencies Unicorn 2.1.4 and pefile 2024.8.26.

- **18 connected cases:** modes 0/1/2 × companion flags 0/1 × record counts 0/1/9.
- **31 native-written classification cells** per case.
- **43 ordered arena stores** in each executed prefix, including wrapper initialization and owner fields.
- **60 native producer arguments** and **60 token55 engine-handler boundaries**.
- **78 stream-read attempts**, including EOF.
- **66 native seeks**, **18 allocations**, **18 exactly-once frees**.
- All existing producer guard, scalar truncation, full arena, ordered call, controller-completion, inactive-reentry and clear checks execute through the imported helpers.
- Prefix validation compares the **complete 0x6000-byte arena**, unchanged **0x200000-byte manager**, exact ordered arena writes, exact entry sequence and diagnostic arguments. Every native prefix write is constrained to the arena, scratch stack or admitted FS exception-chain cell. The expected image is an independently transcribed dossier check, never the source of table memory or emitted oracle observations.
- A negative mutation NOPs only original store `89 86 10 01 00 00` at `0041c345`. It fails specifically with **`complete initializer arena`**. Thus the inherited helper's old table-cell admission cannot conceal a missing native initializer write.
- All checks use explicit exceptions, not assertions.

Normal and optimized Python both passed; their retained JSON is byte-identical:

`a5c1bbcb2c9cef5084602dc37cecea092cd371b1646acdc9892a5737cfe0897f`

```sh
PY=/home/bazzite/tools/opentpi-oracle-venv/bin/python
OUT=tools/rea/person-replay-table-probe-20261215
$PY -B tools/person_replay_table_x86_probe.py > "$OUT/normal.json"
$PY -B -O tools/person_replay_table_x86_probe.py > "$OUT/optimized.json"
cmp "$OUT/normal.json" "$OUT/optimized.json"
sha256sum "$OUT/normal.json" "$OUT/optimized.json"
```

## Admissions and next boundary

The complete constructor has **not** returned. The probe stops at `0041c419`, before stream binding; it then explicitly re-admits the three existing fixture backend pointers and chosen companion flag. It never restores any classification cell. Producer invocation resets its own stack/receiver, and the scratch exception-chain cell is reset. These are harness transitions, not a claim that the original constructor proceeds directly to this test producer call.

The full retained constructor continues through three `007ce7a0(...,0x200)` calls, zeroes a stack array, writes token **231** followed by **128 bytes** through the main stream, and clears owner+8. Those stream-binding/header operations were **not executed in this acceptance**. The existing capacity-eight fixture is not the constructor's capacity 0x200. The prefix proof removes the table-cell admission, not constructor ownership/binding or header replay admissions.

CRT allocation/free, diagnostics, entity getter and controller/handler engine boundaries remain injected as previously documented. Other table classes, malformed streams, callback mutation, scheduling, complete machine-state parity and gameplay effects remain unproved. No Godot/runtime/9090 access, staging, commits, existing-file edits or production changes occurred.

New files only: `tools/person_replay_table_x86_probe.py` and this evidence directory. Static editor diagnostics could not resolve the isolated oracle dependencies, but both real interpreter modes imported them and completed successfully.
