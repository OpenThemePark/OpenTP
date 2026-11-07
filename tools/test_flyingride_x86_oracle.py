"""Dependency provenance checks; no Game.exe or emulation required."""
import unittest
from unittest.mock import patch

import flyingride_x86_oracle as oracle


class RuntimeVersionTests(unittest.TestCase):
    def test_accepts_exact_pinned_versions(self):
        with patch.object(oracle, 'version', side_effect={'unicorn': '2.1.4', 'pefile': '2024.8.26'}.__getitem__):
            oracle.require_runtime_versions()

    def test_rejects_wrong_emulator_version(self):
        with patch.object(oracle, 'version', side_effect={'unicorn': '2.1.3', 'pefile': '2024.8.26'}.__getitem__):
            with self.assertRaisesRegex(RuntimeError, 'unicorn.*2.1.3'):
                oracle.require_runtime_versions()

    def test_rejects_wrong_pe_parser_version(self):
        with patch.object(oracle, 'version', side_effect={'unicorn': '2.1.4', 'pefile': '2023.2.7'}.__getitem__):
            with self.assertRaisesRegex(RuntimeError, 'pefile.*2023.2.7'):
                oracle.require_runtime_versions()


if __name__ == '__main__':
    unittest.main()
