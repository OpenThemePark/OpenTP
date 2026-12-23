# Ghidra MCP readback: `DAT_00adf080` dispatches

This note preserves the data-table readback that is not represented by REA's function dossiers. Target: `OGData/Game.exe`, SHA-256 `6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7`; Ghidra MCP project `OpenTP-12.1.4`, program `/Game.exe`.

## `0x0089c840` slot `+0x14`

REA Evidence `../receiver-00adf080-slot14-20261215-evidence/evidence.json` records `FUN_00651c00 → FUN_0089ca00 → FUN_0089cac0`:

- `FUN_00651c00` passes `&DAT_00adf080` to `FUN_0089ca00` (`ev_1b52a9643a656d9315a7ea550cb0dd1c014b7d00a1c7fb83d26ab3fa3ace8734`).
- `FUN_0089ca00` allocates a `0x34`-byte object and writes `&PTR_FUN_00948c78` to its first dword, then calls `FUN_0089cac0` with that object and the output pointer (`ev_5b5ffd528a6707f14db9f25cd96a23672bf35fb46b3c5813c204cbac367dc65d`).
- `FUN_0089cac0` allocates an 8-byte wrapper, writes `&PTR_LAB_00948c60` at wrapper+0, stores the `0x34`-byte object at wrapper+4, and writes the wrapper pointer through its second argument (`ev_56aa240a94a7c1c493298da62a276592f9c4ca342f6d04d60c3959fc2b367db1`).

Ghidra MCP `read_memory(0x00948c78, 32)` returned:

```text
20cb8900e0138a0030f88900e0fb8900e0f88900a0fa8900c0fa8900c0148a00
```

Interpreted as little-endian DWORD entries, the table is:

| Offset | Target |
|---:|---:|
| `+0x00` | `0x0089cb20` |
| `+0x04` | `0x008a13e0` |
| `+0x08` | `0x0089f830` |
| `+0x0c` | `0x0089fbe0` |
| `+0x10` | `0x0089f8e0` |
| `+0x14` | `0x0089faa0` |
| `+0x18` | `0x0089fac0` |
| `+0x1c` | `0x008a14c0` |

`get_xrefs_to(0x0089faa0)` returned data references from `0x00948c8c` (the `+0x14` cell above) and `0x00948f74`. Thus, for the object constructed by this path, `0x0089c840`'s indirect call through inner-object vtable slot `+0x14` resolves statically to `0x0089faa0`.

`ProcessNonzeroArgumentViaThisPlus20` (`0x0089faa0`, Evidence `ev_85eef0e803bfd0fe2a3250a8c7b291215800951149d93a194dba33fd1329b6b3`) returns zero when its first stack argument is zero. Otherwise it loads `ECX` from `[ECX+0x20]` and calls `0x0089d340` with the original two stack arguments; the thunk's `RET 8` preserves that call's `EAX`. `0x0089d340` calls `0x0089d590`, then conditionally dispatches vtable slot `+0x24` on the returned pointer; that deeper indirect target remains unresolved (`ev_8752327c10ca68cba1f4cd997e4e5bcc4de88c58289bd2623f634a1aba5b2acd`).

## `0x0089c8b0 → 0x0089fc80` callback pointer path

The complete function dossiers are in `../dispatch-006534c0-helpers-20261215-evidence/evidence.json`: `0x0089c8b0` (`ev_ab467c3fb42d197fcffa8ad6b3105076664c6c746c7e8e4917c954f6a852cf4e`) and `0x0089fc80` (`ev_7320b716190cde46a5cf33f1cdb362ac99935164c075d96a3e20f42c51b5208e`). Ghidra MCP instruction readback:

```text
0089c8b0  MOV EAX,[ESP+8]
0089c8b4  MOV ECX,[ECX+4]
0089c8b7  PUSH ESI
0089c8b8  MOV ESI,[ESP+8]
0089c8bc  PUSH EAX
0089c8bd  PUSH ESI
0089c8be  CALL 0089fc80
0089c8c3  MOV EAX,ESI
0089c8c5  POP ESI
0089c8c6  RET 8

0089fc80  MOV EAX,ECX
0089fc82  PUSH ESI
0089fc83  MOV ECX,[ESP+0xc]
0089fc87  MOV ESI,[ESP+8]
0089fc8b  PUSH EAX
0089fc8c  PUSH ESI
0089fc8d  MOV EDX,[ECX]
0089fc8f  CALL [EDX]
0089fc91  MOV EAX,ESI
0089fc93  POP ESI
0089fc94  RET 8
```

For the `0x006534c0` caller, `local_8 = &PTR_LAB_0093ece0`; it passes `&local_4` and `&local_8` to `0x0089c8b0`. `0x0089fc80` therefore invokes the function pointer at `[0x0093ece0]`. Ghidra MCP returned `read_memory(0x0093ece0,4) = 70c98900` and `get_xrefs_to(0x0089c970) = From 0093ece0 [DATA]`, resolving this callsite to `0x0089c970`.

`0x0089c970` (`ProcessArgumentUsingThisPlus4`, Evidence `ev_3d4b9c7f1997f85bb0c968e5c4a60589676a0092bf2306dca9cf8e78b5612de9`) reads its incoming `ECX+4`, calls `0x008a1650` with that dword and its first stack argument while setting `ECX` to its second stack argument, then returns the first argument. `0x008a1650` (`HandleGateResultWithHelperOrMinusOne`, Evidence `ev_188bb3c703e8f7be5b30229f6c2a6cd8ab1c3079a63f530059f11698bb56f69d`) calls `0x008a0600`; if nonzero it calls `0x008ae4b0`, otherwise writes `0xffffffff` through its first argument. The meanings of these fields and the operation behind `0x008ae4b0` are not established here.

The `0x00651c00` initialization sequence also uses `local_8 = &PTR_LAB_0093ece4`; the corresponding data cell contains `0x0089c0f0` (`read_memory(0x0093ece4,4) = f0c08900`; data xref from `0x0093ece4`). `ClearParam1AndSetNestedValuePlus2C` (`0x0089c0f0`, Evidence `ev_d2a962c577a9a939632e6117aa6db4a78cc2d973bbd54be27db3fe8171b1bbbd`) passes the dword at its incoming `ECX+4` to `0x008a05c0` on a receiver obtained from its second stack argument plus `0x24`, then clears the dword pointed to by its first stack argument. `SetDwordAtThisPlus2C` (`0x008a05c0`, Evidence `ev_9f78b1190dc8627f67b8251613686d5e91939d85cf46dfb8e645001eebce2025`) stores its argument at `this+0x2c`.

These are static, callsite-specific address resolutions. They do not prove execution during an ordinary game session or assign gameplay meaning to the globals/fields. The callback destination can vary with the pointer supplied as the second argument to `0x0089fc80`; only the two observed local descriptors above are resolved here.

## Indexed-block lookup behind `0x0089d340` slot `+0x24`

The REA bundles add the constructor and lookup path reached from `ProcessNonzeroArgumentViaThisPlus20` (`0x0089faa0`):

- `InitializeObjectAndBlockContainer` (`0x0089f460`, Evidence `ev_f40cda204feb5249424954891109e66e6ee55141716c5835bab87359f6511684`) is called by `0x0089ca00`. It initializes the outer object's dwords `+4..+0x18` to zero, writes `0x0c` at `+0x1c`, allocates `0x54` bytes, calls `InitializeLinkedBlockContainer` (`0x0089cd70`) with that value and the new allocation as `ECX`, stores its pointer at outer `+0x20`, clears outer `+0x24..+0x30`, and sets its own vtable pointer to `0x00948f60`.
- `InitializeLinkedBlockContainer` (`0x0089cd70`, Evidence `ev_57ee0de9903d65b608c1a38a9d25b098888513cb96bfb80514bc49e5e45a590d`) initializes a critical section at container `+4`, clears its linked-block head at `+0x1c`, initializes other fields and buffers, and writes the container's own vtable pointer `0x00948ca4`. The container vtable is not evidence for the vtable of an entry returned from its linked blocks.
- `FindLinkedBlockEntryAtIndex` (`0x0089d8e0`, Evidence `ev_d478dbcb7447be21af0bf06b9f682ebdc7ce484a930e54510330ea5af7d59326`) reads the head from `ECX+0x1c`. For a parameter `p`, it uses `(p & 0xffff) / 100` to follow that many `+8` links, then returns `block + 0x0c + 0x50 * ((p & 0xffff) % 100)`, or zero if the block is absent.
- `FindEntryByField2CUnderLock` (`0x0089d590`, Evidence `ev_4f4e99f58b41910f55e24ee4851f7588c939c953be07a6b6f9f2a4364defc9d7`) enters the critical section at `ECX+4` for a nonzero parameter, calls `0x0089d8e0`, accepts the returned entry only when `entry+0x2c` equals the full parameter, releases the lock, and returns the entry or zero.
- `DispatchFoundEntrySlot24AndCheckResult` (`0x0089d340`, Evidence `ev_8752327c10ca68cba1f4cd997e4e5bcc4de88c58289bd2623f634a1aba5b2acd`) calls `0x0089d590`; for a returned pointer it loads its vtable from `[entry]` and calls `[vtable+0x24]` with a pointer to a local copy of parameter 1 and parameter 2. A nonnegative first dword from that call returns the original parameter 1; otherwise the function returns zero.

This proves the `+0x24` receiver is the selected linked-block entry for this path, not the `0x54`-byte container. Its first DWORD/vtable remains unproven, so the `+0x24` target for entries returned by `0x0089d8e0` remains unresolved. The seven additional callers of `0x0089d590` are classified in the [caller Evidence bundle](../d590-caller-classification-20261215-evidence/evidence.json): they use the same indexed lookup but perform different post-lookup operations; this does not prove common runtime receiver identity or semantics. Full bundles: [outer constructor](../receiver-0089f460-field20-20261215-evidence/evidence.json), [lookup callers](../receiver-0089d590-slot24-20261215-evidence/evidence.json), and [container/index calculation](../receiver-0089d8e0-indexed-block-lookup-20261215-evidence/evidence.json).

## Separate fixed-pool path and static vtable candidate

The focused `0x0089d3b0` Evidence (`ev_1f64137b20d5184e5436f2178a51b05af8763415dfdaf9ecf1c90ac379c62b21`) shows a separate insertion operation: it scans the pointer table at `receiver+0x40` up to the capacity at `receiver+0x4c`, computes a pool object at `receiver+0x3c + index*0x50`, initializes it via `0x0089dfe0`, calls that object's vtable slot `+0x10`, then stores its pointer in the `+0x40` table if the result is nonnegative. `0x0089d3b0` does not itself write the `receiver+0x1c` head or a `block+8` link. The evidence therefore does not connect this pool to the linked-block chain consumed by `0x0089d8e0`; it also does not establish a writer for the selected linked entry's `+0x2c` field. The operation-based Ghidra labels were dry-run, saved, and read back after a fresh MCP reconnection: `0x0089d3b0` → `InitializeObjectAndPublishPointerInTable`, `0x0089dde0` → `AllocateAndInitialize50ByteStrideArray`, and `0x0089dfe0` → `InitializeObjectWithVtable948EC8`. Separately, `0x0089f460` constructs the container through `0x0089cd70`; assembly at `0x0089cdab` zeroes `[ESI+0x1c]` (Evidence `ev_4fe1bf54b0f7c9b1f88844cf9c2ad84bf043b28d5581f05ddec322bc97663d69`, `ev_ab361b752c8bcf91bacf03a56f41d1fbe39f5221d223088596072791c6687c4d`). This establishes null-head initialization only, not a non-null chain insert or the `block+8` link writer. The remaining linked-chain and dynamic-entry questions are registered in the [fresh REA ledger/report](../receiver-linked-entry-vtable-field2c-20261215-ledger-r1-evidence/REPORT.md).

`0x0089dfe0`'s function dossier (`ev_42a7f9c345dcb11fc362507a70bd041e944d4c2bcc0a9b848815bfff599244ae`) calls `0x008a2fa0` and writes `0x00948ec8` to the object's first DWORD. Direct Ghidra MCP `read_memory(0x00948ec8,48)` returned `70de890090348a0090de8900d0348a00b0358a00a04f8a0030428a0040308a00e0308a0030338a00d0318a0000438a00`. Little-endian decoding gives slot `+0x24` at cell `0x00948eec` → `0x008a3330`, while slot `+0x28` at cell `0x00948ef0` → `0x008a31d0`; direct `get_xrefs_to` readback confirms those respective data cells. Thus `0x008a31d0` is not the `+0x24` target for this table.

After verifying the data cell and instruction boundary, Ghidra function `0x008a3330` was created, named `CopyThreeDwordsAndDispatchToGlobalSlot10`, saved, and read back after a fresh MCP reconnection. Its REA dossier is `ev_72f4d5de6a8899f5159e3ae5c354cb3fd23de644435c4d6dce3bf2f26c186dc7` in [the static slot-target bundle](../static-vtable-slot24-8a3330-20261215-evidence-r2/evidence.json). It copies three DWORDs to `this+0x10..+0x18` and conditionally dispatches via a global object's slot `+0x10`; its body does not establish a write to `this+0x2c`. `0x008a3330` is established as the static `+0x24` target for objects initialized by `0x0089dfe0`, not for entries returned by `0x0089d8e0`.

