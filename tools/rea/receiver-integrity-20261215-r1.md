# Receiver evidence integrity snapshot — 2026-12-15

Scope: `tools/rea/receiver-*/evidence.json`. All 733 records in 23 exports declare the current `OGData/Game.exe` SHA256 `6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7`. Grouping by `evidence_id` yields 256 distinct IDs. No ID has conflicting `normalized_result` values (sorted-key JSON). This is a consistency check, not independent proof of correctness or a function count.

No aggregate in `receiver-entry-slot24-target-8a51c0-20261215-evidence` or `receiver-owner-static-20261215-r1-evidence`. Preserve both; use the corresponding r2 exports for aggregate checks. Do not retry or remove files merely because an ID repeats.

| Export | Records | File SHA256 |
|---|---:|---|
| [receiver-0089d590-slot24-20261215-evidence](receiver-0089d590-slot24-20261215-evidence/evidence.json) | 8 | `e0860f4dfccbaaf69389c17df59de6457105f0571866781c14613cb391dc62d4` |
| [receiver-0089d8e0-indexed-block-lookup-20261215-evidence](receiver-0089d8e0-indexed-block-lookup-20261215-evidence/evidence.json) | 6 | `5141b5f7e21b84fcc24c52b04773c45080770484ce364bf825c16607c1570570` |
| [receiver-0089f460-field20-20261215-evidence](receiver-0089f460-field20-20261215-evidence/evidence.json) | 6 | `e019512ab06e9ead38cc2b9f7e04dd631758ca074de002a04e31dee4be7c1edf` |
| [receiver-00adf080-slot14-20261215-evidence](receiver-00adf080-slot14-20261215-evidence/evidence.json) | 11 | `73c5da68f1d5f5463b2af44022bb2245ad9bd8be989a2d3ecbecd9f5cf604f7a` |
| [receiver-entry-allocate-caller-20261215-evidence](receiver-entry-allocate-caller-20261215-evidence/evidence.json) | 51 | `a46cf44cf181bb222465543108bb0d355853e991a6b3fc759cb5e58e88d52344` |
| [receiver-entry-insertion-0089d3b0-followup-20261215-evidence](receiver-entry-insertion-0089d3b0-followup-20261215-evidence/evidence.json) | 6 | `2a153dd2aeaeb01ec2f01c35abf6a43e8e45ebe36db21f6832c005e3f70611ac` |
| [receiver-entry-population-caller-20261215-evidence](receiver-entry-population-caller-20261215-evidence/evidence.json) | 50 | `e1233f90cdedafd1fd62b5b80ee040617521b53e330c075aa5d093b9e485e62a` |
| [receiver-entry-slot24-target-8a51c0-20261215-r2-evidence](receiver-entry-slot24-target-8a51c0-20261215-r2-evidence/evidence.json) | 86 | `2c39c7c7cc9c977b600212d03a3b85841f5bbb3e4efc451a18480ef161aa9015` |
| [receiver-entry-vtable-concrete-readback-20261215-evidence](receiver-entry-vtable-concrete-readback-20261215-evidence/evidence.json) | 72 | `c326b444bcb3ec4f48a7ff7c220c6324603fb9c503b2add2270fec390122fd6a` |
| [receiver-entry-vtable-writers-20261215-evidence](receiver-entry-vtable-writers-20261215-evidence/evidence.json) | 11 | `d8d7771a1d3ca192c1ee3fb52274c6b397cb190d75f9b6682de4791c43721d57` |
| [receiver-linked-block-chain-writers-20261215-evidence](receiver-linked-block-chain-writers-20261215-evidence/evidence.json) | 19 | `6ac1993bd38fc2f56194b453ff1678652f9018655187b5cf6df7af8df4411df9` |
| [receiver-linked-block-chain-writers-followup-20261215-evidence](receiver-linked-block-chain-writers-followup-20261215-evidence/evidence.json) | 10 | `5e3983e56a60c52a54b6556e730d676bc4a9d52f90cbfe0dd374420ae758ccb7` |
| [receiver-linked-entry-allocator-dispatch-followup-20261215-evidence](receiver-linked-entry-allocator-dispatch-followup-20261215-evidence/evidence.json) | 46 | `a3ee65755ab2da0cc0d3d690c5d4b5d076615cdf135d46c8d10ea87285c82266` |
| [receiver-linked-entry-constructor-lifecycle-followup-20261215-evidence](receiver-linked-entry-constructor-lifecycle-followup-20261215-evidence/evidence.json) | 65 | `f458d3c77ca9f2245c6c829b695dc456662878816d70a87319c9e47db9134d71` |
| [receiver-linked-entry-field-write-scan-20261215-evidence](receiver-linked-entry-field-write-scan-20261215-evidence/evidence.json) | 14 | `148198ccf695c83f48cf37b69c36594936e0573668abaef8c5453f22ddbc470c` |
| [receiver-linked-entry-owner-identity-20261215-evidence](receiver-linked-entry-owner-identity-20261215-evidence/evidence.json) | 101 | `11951f790be998efbec12fe9880056565c93e2d58cc59a9343036a2919e6af39` |
| [receiver-linked-entry-vtable-field2c-20261215-evidence](receiver-linked-entry-vtable-field2c-20261215-evidence/evidence.json) | 11 | `d8d7771a1d3ca192c1ee3fb52274c6b397cb190d75f9b6682de4791c43721d57` |
| [receiver-linked-entry-vtable-field2c-20261215-ledger-r1-evidence](receiver-linked-entry-vtable-field2c-20261215-ledger-r1-evidence/evidence.json) | 41 | `a374dbaf56549c0a657996e107b094c9c6f999e6a437becbabcdd0943ce8b05e` |
| [receiver-linked-entry-writer-candidates-followup-20261215-evidence](receiver-linked-entry-writer-candidates-followup-20261215-evidence/evidence.json) | 29 | `a3c031938e26e158a88de5cd6c49ea3ef92466fa7840ff4f7fdf46b6f7d7a8b7` |
| [receiver-owner-static-20261215-r2-evidence](receiver-owner-static-20261215-r2-evidence/evidence.json) | 27 | `8085b3399f02d98de28bfe4a7d6573e9c553725344b421a5f6c7be60e915ba79` |
| [receiver-producer-20261215-r1-evidence](receiver-producer-20261215-r1-evidence/evidence.json) | 51 | `90e6cc284a76865f8732827e397b120682832bfbbe065575c83efb28cbe8553b` |
| [receiver-publication-audit-20261215-r1-evidence](receiver-publication-audit-20261215-r1-evidence/evidence.json) | 2 | `8eb5ddad61bd549d8465c8fe6eb4d0da7f54dfb68aed96dbe93890eeaeff1045` |
| [receiver-slot0-targets-20261215-evidence](receiver-slot0-targets-20261215-evidence/evidence.json) | 10 | `25517107c5702cc73bcb87f01c0109ef0a0a847c34c916362e7eb24fe6faa733` |
