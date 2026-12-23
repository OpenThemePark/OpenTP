# Static `0x00948ec8` slot `+0x24` target

## Scope

Target: `OGData/Game.exe`, SHA-256 `6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7`; Ghidra project `OpenTP-12.1.4`, program `/Game.exe`. This report resolves a static table cell for objects initialized by `0x0089dfe0`; it does **not** prove those objects are the dynamic linked-block entries returned by `0x0089d8e0`.

## Table and address resolution

Ghidra MCP `read_memory(0x00948ec8,48)` returned:

```text
70de890090348a0090de8900d0348a00b0358a00a04f8a0030428a0040308a00e0308a0030338a00d0318a0000438a00
```

Little-endian table decoding and Ghidra `get_xrefs_to` readback establish:

- Cell `0x00948eec` (`0x00948ec8 + 0x24`) points to `0x008a3330`.
- Cell `0x00948ef0` (`0x00948ec8 + 0x28`) points to `0x008a31d0`.
- `get_xrefs_to(0x008a3330)` includes `0x00948eec [DATA]`; `get_xrefs_to(0x008a31d0)` includes `0x00948ef0 [DATA]`.

Thus `0x008a31d0` is the `+0x28` target, not the `+0x24` target, for this vtable.

## Target function

No Ghidra function existed at `0x008a3330` before this follow-up. After confirming the exact vtable cell and a valid code entry, Ghidra created the function with body `0x008a3330–0x008a348c`. Its decompilation copies three DWORDs to `this+0x10`, `this+0x14`, and `this+0x18`; if `this+0x24` is nonzero, it prepares a local structure and conditionally dispatches through global object's vtable slot `+0x10`; it clears the output DWORD before returning. The function body does not show a write to `this+0x2c`.

The function is named `CopyThreeDwordsAndDispatchToGlobalSlot10`. The name was dry-run, applied, saved, and read back after a fresh MCP reconnection. Its REA dossier is `ev_72f4d5de6a8899f5159e3ae5c354cb3fd23de644435c4d6dce3bf2f26c186dc7`; callers query Evidence is `ev_27b2877410a3eeda751cace533f1f676971dfb98b6f5848b9ab36d7fd20e4a3d` (no direct procedure callers); callee Evidence is `ev_3935bfb66b7867aa879776bcbb1f435256fe20f7ffc029f7aff4fc3cc873f7d9`; reference Evidence is `ev_3474cc9050061179c8c5e6d532fe7ce00c6d989454a7f4ccc876e2f0522e3e15`. Complete REA bundle: [`evidence.json`](evidence.json). Plan: [`static-vtable-slot24-8a3330-20261215.json`](../static-vtable-slot24-8a3330-20261215.json). The bundle is bound to the target SHA above and contains five records, zero REA-recorded unknowns.

## Boundary relative to the dynamic lookup

`0x0089dfe0` calls `0x008a2fa0` then stores `0x00948ec8` in the object's first DWORD (REA Evidence `ev_42a7f9c345dcb11fc362507a70bd041e944d4c2bcc0a9b848815bfff599244ae`). The caller `0x0089d3b0` initializes objects at `receiver+0x3c + index*0x50` and publishes their pointers through `receiver+0x40` after a successful slot `+0x10` call (Evidence `ev_1f64137b20d5184e5436f2178a51b05af8763415dfdaf9ecf1c90ac379c62b21`). That path does not itself write the linked-block head at `receiver+0x1c` or a `block+8` link. The identity relationship to entries returned by `0x0089d8e0` remains unresolved; therefore `0x008a3330` must not be reported as the dynamic receiver's `+0x24` target.

Detailed parent readback and the linked-block lookup boundary: [GHIDRA_READBACK.md](../receiver-00adf080-slot14-20261215-evidence/GHIDRA_READBACK.md).
