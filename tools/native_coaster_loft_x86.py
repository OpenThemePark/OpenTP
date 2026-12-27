"""Inc. Check a single new support against the original height limits.

Uses tools/native_path_search_x86_oracle.py for SHA-checked Game.exe and PE loading.
Runs the SAM field copies at 0046c8f7, 0046d4af and the complete unstacked height
selection function 004722d0 with synthetic records. No Game.exe instruction is patched.
The requested values of the editor's other levels are inputs, not inferred native steps.
"""
import json
import struct
from unicorn.x86_const import (UC_X86_REG_EAX, UC_X86_REG_EBP, UC_X86_REG_EBX,
                              UC_X86_REG_ESI, UC_X86_REG_EIP, UC_X86_REG_ESP, UC_X86_REG_FPCW)
from native_path_search_x86_oracle import Native, EXE_SHA256, TILES, STACK, STOP

def run():
    u = Native().uc
    u.reg_write(UC_X86_REG_FPCW, 0x027f)
    sam, control, station, cell, result = [TILES + offset for offset in (0, 0x4000, 0x5000, 0x6000, 0x7000)]
    sp = STACK + 0x8000
    def write(addr, fmt, *values):
        u.mem_write(addr, struct.pack('<' + fmt, *values))
    def read(addr, fmt):
        return struct.unpack('<' + fmt, u.mem_read(addr, struct.calcsize('<' + fmt)))
    def execute(pc, end):
        u.emu_start(pc, end, count=500)
        assert u.reg_read(UC_X86_REG_EIP) == end
    rows = []
    for low, high, initial in ((15, 100, 8), (20, 100, 10), (10, 100, 15), (10, 70, 10)):
        write(sam + 0x38c8, 'ff', low, high)
        write(sam + 0x3ae4, 'f', initial)
        u.reg_write(UC_X86_REG_EBX, sam)
        u.reg_write(UC_X86_REG_EBP, control)
        execute(0x46c8f7, 0x46c92f)
        assert read(control + 0x68, 'ff') == (low, high)
        u.reg_write(UC_X86_REG_ESI, sam)
        u.reg_write(UC_X86_REG_EBX, station)
        execute(0x46d4af, 0x46d4ce)
        assert read(station + 0xa4, 'f')[0] == initial
        write(cell + 0x18, 'I', control)
        write(cell + 0x30, 'I', 0)
        write(0xa25634, 'I', 0)
        for requested in (initial, -2, low-0.25, low, low+0.25, high-0.25, high, high+0.25):
            write(result, 'If', -1 & 0xffffffff, -1000)
            write(sp, 'IfIIII', STOP, requested, cell, result, result + 4, 1)
            u.reg_write(UC_X86_REG_ESP, sp)
            execute(0x4722d0, STOP)
            slot, height = read(result, 'If')
            assert u.reg_read(UC_X86_REG_EAX) == 1 and slot == 0
            assert height == min(high, max(low, requested))
            rows.append([low, high, requested, height])
    print(json.dumps(dict(sha256=EXE_SHA256, unstacked=rows)))

if __name__ == '__main__':
    run()
