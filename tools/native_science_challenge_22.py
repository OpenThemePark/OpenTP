#!/usr/bin/env python3
"""Inc type 17. Replay the original admission and threshold on synthetic slots."""
import struct
from native_path_search_x86_oracle import Native, EXE_SHA256, TILES, EXTRA, STACK
from unicorn.x86_const import (UC_X86_REG_EBX, UC_X86_REG_ECX, UC_X86_REG_ESI,
                               UC_X86_REG_ESP, UC_X86_REG_EIP)


def main():
    n = Native()
    u = n.uc

    def put(addr, value, fmt="I"):
        u.mem_write(addr, struct.pack("<" + fmt, value))

    def get(addr):
        return struct.unpack("<I", u.mem_read(addr, 4))[0]

    def admit(ride_type):
        put(ride + 0x16, ride_type, "H")
        u.reg_write(UC_X86_REG_ESI, visitor)
        u.reg_write(UC_X86_REG_EBX, 0)
        u.reg_write(UC_X86_REG_ESP, STACK + 0x8000)
        u.emu_start(0x61a834, 0x61a89c, count=2000)
        assert u.reg_read(UC_X86_REG_EIP) == 0x61a89c

    def met(final):
        u.reg_write(UC_X86_REG_ECX, slot)
        return n.call(0x5c3f60, int(final)) & 255

    board, visitor, ride = EXTRA, EXTRA + 0x1000, EXTRA + 0x2000
    slot = board + 0x18
    put(0xade6b0, TILES)
    put(TILES + 0x1eab6a, 70, "H")
    put(0xaa18b0 + 20 * 70, board)
    put(0xaa18b0 + 20 * 71, ride)
    put(visitor + 0x204, 71, "H")
    put(0xa9b894, 0, "B")
    put(slot, 17)
    put(slot + 8, 25)
    put(slot + 0x10, 1170, "H")
    trigger = u.mem_read(0x5c3c14 + 17 - 1, 1)[0]
    assert get(0x5c3bb8 + 4 * trigger) == 0x5c3828
    for state, expected in ((0, 0), (1, 0), (2, 1), (3, 2), (4, 2)):
        put(slot + 0x88, state)
        admit(1160)
        admit(1170)
        assert get(slot + 0x70) == expected
        assert get(slot + 0x74) == 0
        print("state", state, "running total", expected)
    put(slot + 0x88, 3)
    for _ in range(22):
        admit(1170)
    for count in (24, 25, 26):
        assert get(slot + 0x70) == count
        pair = met(False), met(True)
        assert pair == (int(count >= 25),) * 2
        print("admissions", count, "met before/at deadline", pair)
        admit(1170)
    print("Game.exe", EXE_SHA256)


if __name__ == "__main__":
    main()
