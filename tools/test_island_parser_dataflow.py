#!/usr/bin/env python3
"""Static Game.exe evidence regression, not an original-runtime parity trace.

Run: python3 tools/test_island_parser_dataflow.py
Requires GNU objdump and the repository's OGData/Game.exe. The deliberately
bounded stack ledger covers 007a8937..007a8a33, with ESP=B at its first instruction.
All calls before the constructor in this slice are caller-cleaned or zero-arg.
"""
from pathlib import Path
import re
import subprocess
import unittest

ROOT = Path(__file__).resolve().parents[1]


class IslandParserDataflowTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        output = subprocess.check_output(
            ["objdump", "-Mintel", "-D", "--start-address=0x7a8937",
             "--stop-address=0x7a8a38", str(ROOT / "OGData/Game.exe")],
            text=True,
        )
        cls.instructions = {}
        for line in output.splitlines():
            match = re.match(r"\s*([0-9a-f]+):\s+(?:[0-9a-f]{2}\s+)+\s*([a-z]+)\s*(.*)", line)
            if match:
                cls.instructions[int(match[1], 16)] = (match[2], match[3].strip())

    def test_script_float_survives_allocation_in_distinct_stack_cell(self):
        delta = 0
        memory, registers, normalized, pushed = {}, {}, {}, {}
        float_stores = {
            0x7a895d: "script_float_1", 0x7a898c: "registry_1c",
            0x7a89a2: "script_float_2", 0x7a89cc: "registry_44",
        }
        for address, (mnemonic, operands) in self.instructions.items():
            stack = re.search(r"\[esp\+0x([0-9a-f]+)\]", operands)
            if stack:
                normalized[address] = delta + int(stack[1], 16)
            if mnemonic == "push":
                pushed[address] = registers.get(operands)
                delta -= 4
            elif mnemonic == "add" and operands.startswith("esp,0x"):
                delta += int(operands.split(",")[1], 16)
            elif mnemonic == "fstp" and address in float_stores:
                memory[normalized[address]] = float_stores[address]
            elif mnemonic == "mov" and stack:
                dest, source = operands.split(",", 1)
                if dest.startswith("DWORD PTR [esp"):
                    memory[normalized[address]] = registers.get(source)
                elif source.startswith("DWORD PTR [esp"):
                    registers[dest] = memory.get(normalized[address])
            elif mnemonic == "lea" and stack:
                registers[operands.split(",")[0]] = normalized[address]
            elif mnemonic == "call":
                # Caller-saved registers are not assumed to survive any call.
                for register in ("eax", "ecx", "edx"):
                    registers.pop(register, None)
                if address == 0x7a89d0:
                    self.assertEqual(operands, "0x86fed9")
                    registers["eax"] = "allocation_74"
        expected = {
            0x7a8958: ("call", "0x86f896"),
            0x7a895d: ("fstp", "DWORD PTR [esp+0x24]"),
            0x7a8988: ("fld", "DWORD PTR [edx+esi*4+0x1c]"),
            0x7a898c: ("fstp", "DWORD PTR [esp+0x50]"),
            0x7a899d: ("call", "0x86f896"),
            0x7a89a2: ("fstp", "DWORD PTR [esp+0x28]"),
            0x7a89b5: ("mov", "eax,DWORD PTR [esp+0x18]"),
            0x7a89bf: ("mov", "DWORD PTR [esp+0x48],eax"),
            0x7a89c3: ("push", "0x74"),
            0x7a89c8: ("fld", "DWORD PTR [edx+esi*4+0x44]"),
            0x7a89cc: ("fstp", "DWORD PTR [esp+0x50]"),
            0x7a89d8: ("mov", "DWORD PTR [esp+0x18],eax"),
            0x7a8a0c: ("lea", "ecx,[esp+0x54]"),
            0x7a8a33: ("call", "0x40b5e6"),
        }
        for address, instruction in expected.items():
            self.assertEqual(self.instructions.get(address), instruction, hex(address))
        self.assertEqual(normalized[0x7a895d], 0x14)
        self.assertEqual(normalized[0x7a89a2], 0x18)
        self.assertEqual(normalized[0x7a89bf], 0x48)
        self.assertEqual(normalized[0x7a89d8], 0x18)
        self.assertEqual(pushed[0x7a8a10], 0x44)
        self.assertEqual([memory[o] for o in (0x44, 0x48, 0x4c)],
                         ["registry_1c", "script_float_2", "registry_44"])
        self.assertEqual(memory[0x18], "allocation_74")
        self.assertEqual(pushed[0x7a8a15], "script_float_1")
        self.assertEqual(delta, -0x30)  # Twelve explicit constructor arguments.

    def test_documentation_preserves_script_source(self):
        text = (ROOT / "docs/decompile/subsystem-flyingride.md").read_text()
        self.assertIn("second trailing script float", text)
        self.assertNotIn("allocation result for a 0x74-byte object", text)
        summary = (ROOT / "docs/summary/current-state.md").read_text()
        self.assertNotIn("puts a 0x74-byte allocation result in its middle cell", summary)


if __name__ == "__main__":
    unittest.main(verbosity=2)
