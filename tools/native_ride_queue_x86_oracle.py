#!/usr/bin/env python3
"""Gate of Game.exe:005e5670. Stub VM variable and SAM reads only.
Stop before calling the guest, checking an earlier call, or evicting the head.
The synthetic queue cases are replayed in NativeVisitorsTests.
"""
import struct
from native_bumper_x86_oracle import Bumper, CONFIG
from native_path_search_x86_oracle import STACK
from unicorn.x86_const import UC_X86_REG_ECX, UC_X86_REG_ESP, UC_X86_REG_EIP

ENTITY = CONFIG + 0x1000
STOP = {0x5e5767: 'Boarding', 0x5e57e1: 'InQueue', 0x5e5814: 'Deciding'}


class Queue(Bumper):
    def _stub(self, uc, address, size, user):
        if address in STOP:
            uc.emu_stop()
            return
        if address == 0x6b0c90:
            var = self.dword(uc.reg_read(UC_X86_REG_ESP) + 8)
            self.results[address] = self.variables[var]
        super()._stub(uc, address, size, user)

    def test(self, kind, capacity, aboard, pending, running, continuous):
        self.stubs.update({0x6b0740: 0, 0x6b0c90: 0})
        self.results[0x6b0740] = CONFIG + 0x2000
        self.variables = {0: pending, 2: capacity, 5: aboard, 9: running}
        self.uc.mem_write(CONFIG + 0x14c, struct.pack('<I', kind))
        self.uc.mem_write(ENTITY + 0x16, struct.pack('<H', 1160))
        self.uc.mem_write(ENTITY + 0x42, bytes([4, int(continuous)]))
        self.uc.mem_write(ENTITY + 0x7c, struct.pack('<IH', 1, 0))
        self.uc.reg_write(UC_X86_REG_ECX, ENTITY)
        self.uc.reg_write(UC_X86_REG_ESP, STACK + 0x8000)
        self.uc.emu_start(0x5e5670, 0x5e581b, count=1000)
        return STOP[self.uc.reg_read(UC_X86_REG_EIP)]


if __name__ == '__main__':
    native = Queue()
    for case in [(0,3,2,0,0,False), (0,3,3,0,0,True), (1,3,3,0,0,True), (2,3,3,0,0,True),
                 (2,3,6,0,1,True), (2,3,3,0,1,False), (2,3,3,9,0,True), (2,0,0,0,0,True),
                 (3,3,3,0,0,False)]:
        print(*case, native.test(*case), sep=',')
