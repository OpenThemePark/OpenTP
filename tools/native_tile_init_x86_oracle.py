#!/usr/bin/env python3
"""SHA-bound original-instruction oracle for the tile initialisation (0067f970): every
base.map attribute byte, inside and outside the park, with and without theme 3.

Writes source/OpenTP.Simulation.Tests/Fixtures/native-tile-init.json. --check compares
without rewriting. Requires the pinned oracle venv (unicorn 2.1.4, pefile 2024.8.26).
"""
from __future__ import annotations

import argparse
import json
import struct
import sys
from pathlib import Path

from unicorn import UC_HOOK_CODE
from unicorn.x86_const import UC_X86_REG_EAX, UC_X86_REG_ECX, UC_X86_REG_EIP, UC_X86_REG_ESP

sys.path.insert(0, str(Path(__file__).resolve().parent))
from native_path_search_x86_oracle import BUFFER, Native, ROOT, STACK, STOP  # noqa: E402

OUTPUT = ROOT / 'source/OpenTP.Simulation.Tests/Fixtures/native-tile-init.json'
INIT, IN_PARK, SET_TYPE, THEME = 0x67f970, 0x4a4d10, 0x67cde0, 0x00c65b80
# Callees with no effect on the fields under test: address -> bytes of arguments they pop.
STUBS = {0x65cab0: 4, 0x65cba0: 4, 0x67cdc0: 4, 0x6a5ef0: 0, 0x86fa6d: 0}


class TileInit(Native):
    def __init__(self):
        super().__init__()
        self.in_park = 0
        for address, popped in STUBS.items():
            self.uc.hook_add(UC_HOOK_CODE, self.leave, popped, address, address)
        self.uc.hook_add(UC_HOOK_CODE, self.park, None, IN_PARK, IN_PARK)
        self.uc.hook_add(UC_HOOK_CODE, self.set_type, None, SET_TYPE, SET_TYPE)

    def leave(self, uc, address, size, popped):
        esp = uc.reg_read(UC_X86_REG_ESP)
        uc.reg_write(UC_X86_REG_EIP, struct.unpack('<I', uc.mem_read(esp, 4))[0])
        uc.reg_write(UC_X86_REG_ESP, esp + 4 + popped)

    def park(self, uc, address, size, unused):
        uc.reg_write(UC_X86_REG_EAX, self.in_park)
        self.leave(uc, address, size, 0)

    def set_type(self, uc, address, size, unused):
        # 0067cde0(type, ...) stores the type; its queue joining is not under test.
        esp = uc.reg_read(UC_X86_REG_ESP)
        kind = struct.unpack('<I', uc.mem_read(esp + 4, 4))[0]
        uc.mem_write(uc.reg_read(UC_X86_REG_ECX) + 8, struct.pack('<I', kind))
        self.leave(uc, address, size, 20)

    def tile(self, attribute, in_park, theme):
        self.in_park = in_park
        self.uc.mem_write(THEME, struct.pack('<I', theme))
        record = bytearray(b'\xaa' * 0x48)
        struct.pack_into('<H', record, 0, 1)
        struct.pack_into('<H', record, 0x2a, attribute)
        record[0xe:0x10] = b'\0\0'
        self.uc.mem_write(BUFFER, bytes(record))
        esp = STACK + 0x8000
        self.uc.mem_write(esp, struct.pack('<II', STOP, 0))
        self.uc.reg_write(UC_X86_REG_ESP, esp)
        self.uc.reg_write(UC_X86_REG_ECX, BUFFER)
        self.uc.emu_start(INIT, STOP, timeout=30_000_000)
        out = self.uc.mem_read(BUFFER, 0x48)
        return [struct.unpack_from('<I', out, 8)[0], out[0xe], out[0xf]]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--check', action='store_true')
    options = parser.parse_args()
    native = TileInit()
    # [type, flagsE, flagsF] per attribute byte.
    cases = [{'inPark': in_park, 'themeThree': theme == 3,
              'tiles': [native.tile(a, in_park, theme) for a in range(256)]}
             for in_park in (0, 1) for theme in (0, 3)]
    text = json.dumps({'exeSha256': __import__('native_path_search_x86_oracle').EXE_SHA256,
                       'cases': cases}, separators=(',', ':')) + '\n'
    if options.check:
        if OUTPUT.read_text() != text:
            raise SystemExit('native tile init fixture is out of date')
    else:
        OUTPUT.write_text(text)
    print(f'{len(cases) * 256} tile initialisations')


if __name__ == '__main__':
    main()
