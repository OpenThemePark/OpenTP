#!/usr/bin/env python3
"""SHA-bound original-instruction oracle for the admission decision (006157d0).

Writes source/OpenTP.Simulation.Tests/Fixtures/native-admission.json. --check compares
without rewriting. Requires the pinned oracle venv (unicorn 2.1.4, pefile 2024.8.26).
"""
from __future__ import annotations

import argparse
import json
import random
import struct
import sys
from pathlib import Path

from unicorn import UC_HOOK_CODE
from unicorn.x86_const import UC_X86_REG_EAX, UC_X86_REG_ECX, UC_X86_REG_EIP, UC_X86_REG_ESP

sys.path.insert(0, str(Path(__file__).resolve().parent))
from native_path_search_x86_oracle import BUFFER, EXE_SHA256, EXTRA, Native, ROOT, STACK, STOP  # noqa: E402

OUTPUT = ROOT / 'source/OpenTP.Simulation.Tests/Fixtures/native-admission.json'
JUDGE, FINANCE = 0x6157d0, EXTRA + 0x1000
# PeepInfo of levels/Standard.sam: divisor, least fee and the three price multipliers.
SETTINGS = {0x00a01a90: ('<I', 6), 0x00a01a94: ('<I', 20), 0x00a01a98: ('<f', 0.75),
            0x00a01a9c: ('<f', 1.25), 0x00a01aa0: ('<f', 2.0)}


class Admission(Native):
    def __init__(self):
        super().__init__()
        self.score = self.roll = 0
        for address, (form, value) in SETTINGS.items():
            self.uc.mem_write(address, struct.pack(form, value))
        # The log, the park, the score, the random draw, the account and the advisor.
        for address, popped, result in [(0x4d15a0, 0, lambda: 0), (0x64eac0, 0, lambda: 0),
                                        (0x5b05d0, 0, lambda: self.score), (0x6493e0, 0, lambda: self.roll),
                                        (0x64ebe0, 0, lambda: FINANCE), (0x5aede0, 8, lambda: 0)]:
            self.uc.hook_add(UC_HOOK_CODE, self.stub, (popped, result), address, address)

    def stub(self, uc, address, size, data):
        popped, result = data
        esp = uc.reg_read(UC_X86_REG_ESP)
        uc.reg_write(UC_X86_REG_EAX, result() & 0xffffffff)
        uc.reg_write(UC_X86_REG_EIP, struct.unpack('<I', uc.mem_read(esp, 4))[0])
        uc.reg_write(UC_X86_REG_ESP, esp + 4 + popped)

    def judge(self, score, fee, roll):
        self.score, self.roll = score, roll
        self.uc.mem_write(FINANCE + 0x120, struct.pack('<I', fee))
        esp = STACK + 0x8000
        self.uc.mem_write(esp, struct.pack('<I', STOP))
        self.uc.reg_write(UC_X86_REG_ESP, esp)
        self.uc.reg_write(UC_X86_REG_ECX, BUFFER)
        self.uc.emu_start(JUDGE, STOP, timeout=30_000_000)
        return self.uc.reg_read(UC_X86_REG_EAX)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--check', action='store_true')
    options = parser.parse_args()
    native = Admission()
    draw = random.Random(20261223)
    inputs = [(score, fee, roll) for score in (0, 20, 100, 400) for fee in range(0, 101, 5) for roll in range(4)]
    inputs += [(draw.randrange(5000), draw.randrange(1000), draw.randrange(1 << 31)) for _ in range(2000)]
    cases = [[score, fee, roll, native.judge(score, fee, roll)] for score, fee, roll in inputs]
    text = json.dumps({'exeSha256': EXE_SHA256, 'cases': cases}, separators=(',', ':')) + '\n'
    if options.check:
        if OUTPUT.read_text() != text:
            raise SystemExit('native admission fixture is out of date')
    else:
        OUTPUT.write_text(text)
    print(f'{len(cases)} admission decisions, verdicts {sorted({case[3] for case in cases})}')


if __name__ == '__main__':
    main()
