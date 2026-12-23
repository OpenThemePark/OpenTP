# Indexed entries — producer to slot +0x24 (2026-12-15)

Supersedes the unresolved *conditional* mapping in the person-record-walker notes, not the unknown live object. Input: `OGData/Game.exe` SHA256 `6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7`. Hermès predecessor: `../receiver-entry-allocate-caller-20261215-evidence/evidence.json`. Local `evidence.json`: 24 unique analyze_function pseudocode entries, 51 records. Empty REA caller responses for 89d460/89d340 do not negate E8 at 89fa20/89fab1. Original-instruction corroboration: `tools/receiver_chain_x86.py`, `tools/session-state/receiver-chain-r3.json` and paired logs. Run with the project oracle Python, normal and -O. r1 had a harness error (compared ECX for stdcall locks instead of their stack argument), r2 intercepted 8a35b0; r3 executes it.

## Identity argument

`89f460` allocates 0x54, calls `89cd70` and publishes its result at outer+20 (89f4be); 89f4cd installs 948f60. Its PE cells +10/+14 select 89f8e0 and 89faa0. Given the same outer instance and stable +20, 89fa03 → 89fa20 and 89faac → 89fab1 pass the very same container. The loader independently reads outer+20 at 8a162e → 8a1633. The probe actually constructs the outer object separately per route, reads its installed methods, and uses the same object for subsequent lookup. It never writes an entry vtable/key from the host. This establishes structural and controlled pointer identity, not live entry-point reachability of 8a15f0.

`89d460` obtains its entry via `89d630`. Empty +20 causes `89d710` to append a block and retry. `89d690` moves the free entry to +24. `89d6f0` saves old entry+2c, calls `8a1240` (increments container+30), then stores old + (counter << 16) modulo 2^32 at 89d704. The returned full key is checked by 89d590 after 89d8e0 indexes the low word. Do not equate this with the separate +3c pool.

`89db40` grows the same layout via 89dc57, finds a free entry by low word (`89dc9d → 89d6d0`), dispatches by the six-way jump table at 89ddc0, calls 8a4820, restores the full key at 89dd63 and moves the entry via 89dd66. Loaded test indices: 99,100,0,1,2,199. All constructors first install 9491c0 at 8a2fd7; final writes below are conditional, not a universal type.

|Creation selector (hex flags, type=0 unless noted)|Factory|Final store|Load type / final store|Table|+24 target|
|---|---|---|---|---|---|
|0|8a4f50|89dfa8|3 / 89dce8|948dc0|8a3330|
|4|8a5400|8a547e|4 / 89dd02|948d68|8a51c0|
|404|8a54d0|8a5585|6 / 89dd44|948cb8|8a51c0|
|6|8a5830|8a5888|5 / 89dd1b|948d10|8a3330|
|106|8a5ad0|8a5a2e|—|949258|8a3330|
|406|8a5dc0|8a5e18|1 / 89dcca|948e70|8a3330|
|14|8a5e40|8a5ef8|2 / 89dcd9|948e18|8a3330|
|416, type=1|8a5f10|8a5f92|—|9492b0|8a3330|

## Measured scope

All eight factory leaves and six admitted loader tags execute through actual 89faa0 → 89d340 → 89d590 → 89d8e0 and indirect CALL 89d35d on the selected entry. Ten 8a3330 (entry+24 zero) and four 8a51c0 (scale 2, empty child chain); checked vector, key return, lock ordering and fourteen high-bit mismatch rejections. Branch coverage here is 14/14 producer alternatives, not all inputs or game completion.

Fixtures: heap, critical sections, separate +3c pool and registration, descriptor/resource services including slots +38/+3c, device approval, clock/global service, synthetic stream DWORDs, 8a8890/8a86d0 and entry payload 8a4820. Not a real save load. No evidence that a specific Person call selects any one table. Next: qualify 8a4820 payload writes and trace caller/outer binding for 8a15f0 separately. No gameplay changes.
