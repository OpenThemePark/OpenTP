from __future__ import annotations

import importlib.util
import io
import json
from contextlib import redirect_stdout
from pathlib import Path
import sys
import tempfile
import unittest
from unittest import mock


REPO_ROOT = Path(__file__).resolve().parents[1]
SCRIPT = REPO_ROOT / "tools" / "decompilation_progress.py"
SPEC = importlib.util.spec_from_file_location("decompilation_progress", SCRIPT)
assert SPEC and SPEC.loader
progress = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(progress)


class CollectDossiersTests(unittest.TestCase):
    def test_counts_resolved_function_entry_when_request_address_is_inside_body(self) -> None:
        entry = 0x0063C630
        interior = 0x0063C680
        record = {
            "operation": "analyze_function",
            "evidence_id": "ev_test_interior_query",
            "subject": {"digest": {"sha256": progress.EXPECTED_SHA256}},
            "parameters": {"procedure": f"0x{interior:08x}"},
            "normalized_result": {
                "procedure": {"address": f"0x{entry:08x}"},
                "pseudocode": "void FUN_0063c630(void) { return; }",
            },
        }
        with tempfile.TemporaryDirectory() as temporary:
            evidence = Path(temporary) / "evidence.json"
            evidence.write_text(json.dumps({"records": [record]}), encoding="utf-8")
            dossiers, _ = progress.collect_dossiers(
                Path(temporary), progress.EXPECTED_SHA256, {entry}
            )
        self.assertEqual(dossiers, {entry: {"ev_test_interior_query"}})


class ProgressMapUpdateTests(unittest.TestCase):
    def test_update_refreshes_audit_and_renders_reconciliation_banner(self) -> None:
        entry = 0x00400000
        historical = 0x00400010
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            evidence_root = root / "evidence"
            evidence_root.mkdir()
            inventory_path = root / "inventory.json"
            inventory = {
                "subject": {"digest": {"sha256": progress.EXPECTED_SHA256}},
                "evidence_id": "ev_inventory_test",
                "provider": {"version": "12.1.4"},
                "analysis_profile": {
                    "digest": "profile-test",
                    "parameters": {
                        "existing_project": {"sha256": "project-test"},
                        "original_analysis": {"completeness": "unknown"},
                    },
                },
                "normalized_result": [
                    {
                        "address": f"0x{address:08x}",
                        "value": f"FUN_{address:08x}",
                        "symbol": {"type": "function", "source": "default"},
                        "procedure": {"external": False, "thunk": False},
                    }
                    for address in (entry, historical)
                ],
            }
            inventory_path.write_text(json.dumps(inventory), encoding="utf-8")
            evidence = {
                "records": [
                    {
                        "operation": "analyze_function",
                        "evidence_id": "ev_current_entry",
                        "subject": {"digest": {"sha256": progress.EXPECTED_SHA256}},
                        "parameters": {"procedure": f"0x{entry:08x}"},
                        "normalized_result": {
                            "procedure": {"address": f"0x{entry:08x}"},
                            "pseudocode": f"void FUN_{entry:08x}(void) {{ return; }}",
                        },
                    }
                ]
            }
            (evidence_root / "current.json").write_text(json.dumps(evidence), encoding="utf-8")
            audit = {
                "source_scan_numerator": 0,
                "last_fully_revalidated_numerator": 0,
                "verified_dossiers_added_after_source_scan": 0,
                "latest_raw_scan_numerator": 0,
                "cumulative_ledger_entries_absent_from_revalidated_baseline": 1,
                "state": "reconciliation_pending",
                "notes": "stale audit",
            }
            data_path = root / "progress.json"
            data_path.write_text(
                json.dumps(
                    {
                        "binary": {"sha256": progress.EXPECTED_SHA256},
                        "functions": [
                            {"address": f"0x{historical:08x}", "evidence_ids": ["ev_historical"]}
                        ],
                        "history": [],
                        "fresh_scan_audit": audit,
                    }
                ),
                encoding="utf-8",
            )
            html_path = root / "progress.html"
            argv = [
                str(SCRIPT),
                "--inventory", str(inventory_path),
                "--evidence-root", str(evidence_root),
                "--data", str(data_path),
                "--html", str(html_path),
                "--update",
            ]
            with mock.patch.object(sys, "argv", argv), redirect_stdout(io.StringIO()):
                self.assertEqual(progress.main(), 0)

            updated = json.loads(data_path.read_text(encoding="utf-8"))
            refreshed = updated["fresh_scan_audit"]
            self.assertEqual(refreshed["source_scan_numerator"], 0)
            self.assertEqual(refreshed["last_fully_revalidated_numerator"], 1)
            self.assertEqual(refreshed["verified_dossiers_added_after_source_scan"], 1)
            self.assertEqual(refreshed["latest_raw_scan_numerator"], 1)
            self.assertEqual(refreshed["cumulative_ledger_entries_absent_from_revalidated_baseline"], 1)
            self.assertEqual(refreshed["state"], "reconciliation_pending")
            self.assertEqual(updated["metric"]["numerator"], 2)
            rendered = html_path.read_text(encoding="utf-8")
            self.assertIn('id="reconciliationCard"', rendered)
            self.assertIn("Metric reconciliation pending", rendered)


if __name__ == "__main__":
    unittest.main()
