"""Inc. Native 00474bed allocates a 1x1 foot in manual and .cos placement.
Replay its coordinate/height block, including the actual 004c9b60 call.
Run in the same environment as native_loop_loft.py.
"""
from itertools import product
from native_loop_loft import EXE_SHA256, IP, SP, first, get, put, ride, sp, u
from unicorn.x86_const import (UC_X86_REG_EBP, UC_X86_REG_ESI, UC_X86_REG_FPCW)

terrain, corners = ride + 0x6000, ride + 0x7000


def foot(x, z, heights):
    for (dx, dz), height in zip(product((0, 1), repeat=2), heights):
        put(corners + 4*((z + dz)*9 + x + dx), 'f', height)
    put(sp + 0x18, '2I', x, z)
    u.reg_write(SP, sp)
    u.reg_write(UC_X86_REG_EBP, 0)
    u.reg_write(UC_X86_REG_ESI, first)
    u.emu_start(0x4717b0, 0x4717fa, count=5000)
    assert u.reg_read(IP) == 0x4717fa
    assert get(first + 0x1c, 'f') == 10*x and get(first + 0x24, 'f') == 10*z
    return get(first + 0x20, 'f')


if __name__ == '__main__':
    u.reg_write(UC_X86_REG_FPCW, 0x027f)
    put(0xa2b1e4, 'I', ride)
    put(ride + 0x6c, 'I', terrain)
    put(terrain + 0x18, '2I', 8, 8)
    put(terrain + 0x28, 'I', corners)
    put(corners, '81f', *([1000.]*81))
    checks = different = 0
    for heights in product((-12., 0., 1.75, 12.), repeat=4):
        actual = foot(2, 3, heights)
        assert actual == .5*(min(heights) + max(heights)), (heights, actual)
        checks += 1
        different += actual != sum(heights)/4
    print(EXE_SHA256, checks, 'feet passed,', different, 'different from bilinear')
