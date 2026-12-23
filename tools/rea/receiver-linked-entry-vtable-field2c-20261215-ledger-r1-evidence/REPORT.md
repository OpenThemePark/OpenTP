# Linked-block chain and dynamic-entry boundary

## Scope and artifact

Target: `OGData/Game.exe`, SHA-256 `6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7`; Ghidra 12.1.4. The fresh REA session imported the retained chain-writer, entry-lifecycle, and entry-body Evidence, then recorded and read back two unresolved questions. The exported bundle contains 41 Evidence records and 2 open Unknowns. Plan: [`receiver-linked-entry-vtable-field2c-20261215-ledger-r1.json`](../receiver-linked-entry-vtable-field2c-20261215-ledger-r1.json); bundle: [`evidence.json`](evidence.json); run manifest: [`manifest.json`](manifest.json).

## Confirmed path and separation

- `0x0089d8e0` reads its block-chain head from `[receiver+0x1c]`, follows `[block+8]`, and computes an entry as `block+0x0c + 0x50*((key&0xffff)%100)` after traversing `(key&0xffff)/100` links (Evidence `ev_09e256c23cde53f6057aa92afc8f751cdc22873c135485729e3a9f1c27e08230`). `0x0089d590` checks the returned entry's `+0x2c` against the full lookup key (Evidence `ev_332cfcd8219b3a57e376c9e4fcbadb13045d66e86db2136e716e406624955b89`).
- `0x0089f460` constructs a container at its own `+0x20` through `0x0089cd70` (Evidence `ev_4fe1bf54b0f7c9b1f88844cf9c2ad84bf043b28d5581f05ddec322bc97663d69`). In `0x0089cd70`, instruction `0x0089cdab` writes zero to `[ESI+0x1c]`; this is the container's null-head initialization, not a non-null chain insertion. The same constructor passes `ESI+0x3c` to `0x0089dde0`, allocates separate tables at `+0x40`/`+0x44`, and sets its own vtable to `0x00948ca4` (Evidence `ev_ab361b752c8bcf91bacf03a56f41d1fbe39f5221d223088596072791c6687c4d`). Thus the `+0x1c` head's zero initialization is known; the non-null head publisher and the writer of `block+8` are not located by this bounded caller/initializer set.
- `0x0089d3b0` is a distinct pool path: it computes objects from `receiver+0x3c` at `0x50` stride, initializes via `0x0089dfe0`, calls object slot `+0x10`, then publishes successful pointers through the table at `receiver+0x40`; its body does not store to `receiver+0x1c` or a `block+8` link (Evidence `ev_e722237f3e3e66ae1e44f80657a025d8a97c678d427088ec6dc4d23bc5f4903a`). `0x0089d430` wraps it and sets `receiver+0x38` to 1 on success (Evidence `ev_0eaaebc135ab3881c30ef37f940305fea6eb8f19ccb9d886e1d010e8763088bb`). No identity link to the chain entries returned by `0x0089d8e0` is established.
- `0x0089dfe0` calls `0x008a2fa0`, then stores vtable `0x00948ec8` at object offset 0 (Evidence `ev_42a7f9c345dcb11fc362507a70bd041e944d4c2bcc0a9b848815bfff599244ae`). `0x008a2fa0` clears several fields including `+0x08`, but does not show a write to `+0x2c` (Evidence `ev_60c41a178b4e784b2978bd186d0e67a52cbbfcd912141ce9c24d3578325cc2f2`; field-reference Evidence `ev_4dbd61895ada256b20958b562bb17427d5bdeca26b77411b5af4292b3652a141`). This only describes the `0x0089dfe0` pool objects, not the indexed chain entries.
- The static table `0x00948ec8` has slot `+0x24 → 0x008a3330` and slot `+0x28 → 0x008a31d0`; this mapping is proven only for objects initialized by `0x0089dfe0`. It does not resolve the virtual target for entries selected by `0x0089d8e0`. See the [static-table report](../static-vtable-slot24-8a3330-20261215-evidence-r2/REPORT.md) and [receiver readback](../receiver-00adf080-slot14-20261215-evidence/GHIDRA_READBACK.md).

## Residual Unknowns

The fresh session recorded and verified these open Unknown IDs:

- `unk_f86e1d5337fffdcc25ec6414906af6d8c47aee8541d4e5bb4e6fa915e649463c` — producer of non-null chain head / `block+8` links.
- `unk_8b794eb08cfa01a9e123d77eeae47a75500f7abafddee69fd43334013b582764` — concrete initializer for entries returned by `0x0089d8e0`, including `entry[0]` vtable and `entry+0x2c` key writer.

The `0x00948ec8` vtable and `0x008a3330` slot target must not be generalized to dynamic entries until that identity is proved. These are static REA findings, not runtime observations.
