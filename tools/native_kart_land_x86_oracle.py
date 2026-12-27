#!/usr/bin/env python3
"""Inc 00683900 upper-layer track placement query and 004c9b60 footprint.
Synthetic park and ground. Original instructions, no patches or return hooks.
"""
import struct
from native_path_search_x86_oracle import Native, TILES, EXTRA, STACK, STOP, EXE_SHA256
from unicorn.x86_const import (UC_X86_REG_EAX, UC_X86_REG_ECX, UC_X86_REG_EIP,
                               UC_X86_REG_ESP, UC_X86_REG_FPCW)


def check(actual, expected):
    if actual != expected:
        raise ValueError(f'expected {expected}, observed {actual}')


def main():
    native = Native()
    u = native.uc
    u.mem_map(0, 0x1000)  # temporary FS chain in the two neighbour lookups
    sp = STACK + 0x8000
    print('Game.exe', EXE_SHA256)

    def put(addr, *values):
        u.mem_write(addr, struct.pack('<' + 'I'*len(values), *(n & 0xffffffff for n in values)))

    def read(addr):
        return struct.unpack('<I', u.mem_read(addr, 4))[0]

    def block(start, end):
        u.reg_write(UC_X86_REG_ESP, sp)
        u.emu_start(start, end, count=5000)
        check(u.reg_read(UC_X86_REG_EIP), end)

    # Static constructors also used by tools/mechanic_direction_x86.py.
    for i, size in enumerate((25, 25, 25, 20, 25, 25, 25, 18)):
        start = 0x5d95d0 + 96*i
        block(start, start+size)
    directions = [struct.unpack('<ii', u.mem_read(a, 8)) for a in (0xa9d330, 0xa9d320, 0xa9d310)]
    check(directions, [(1, 0), (1, 1), (0, 1)])
    put(0xaa1484, TILES)
    put(0xade6b0, TILES, TILES + 0x460)
    put(TILES+0x1eab5a, 1)
    put(0xaa18b0+20, EXTRA)
    put(EXTRA+0x14, 1000)
    put(0xb1a254, 40)
    put(0xb1a8a4, 50)
    put(0xc64e3e, 1)  # already-initialised cost view
    put(0xc65b80, 0)
    put(0xa03c94, 0)
    put(0xb13736, 0)
    put(0xa2b1e4, 0)
    u.reg_write(UC_X86_REG_FPCW, 0x027f)
    root = 20*128+20+1
    lower = lambda n: TILES + 0x418 + n * 72
    upper = lambda n: TILES + 0x120438 + n * 40
    footprint = [root, root+1, root+128, root+129]
    for slot in footprint:
        u.mem_write(lower(slot), bytes(72))
        u.mem_write(upper(slot), bytes(40))
        put(lower(slot), slot)
        put(upper(slot), slot)
    put(0xaa18b0+19*20, EXTRA+0x3000)
    put(EXTRA+0x3002, 3)
    put(EXTRA+0x3016, 1160)
    put(0xa09ac8+0x938, 1160, EXTRA+0x4000)
    put(EXTRA+0x407c, 1)
    put(0xb17e60, 0)

    def query(target, end, ground=0, flags=0, occupied=0, which=0):
        put(0xb21a30, end)
        put(0xaf7520, 0, 0, 0, 0)
        put(0xb1a2e4, 0)
        for i, slot in enumerate(footprint):
            put(lower(slot)+8, ground if i == which else 0)
            put(lower(slot)+0xe, flags if i == which else 0)
            put(lower(slot)+0x10, slot)
            put(lower(slot)+0x24, occupied if i == which else 0)
            put(lower(slot)+0x28, 19)
        u.reg_write(UC_X86_REG_ECX, upper(root))
        put(sp, STOP, target, 0, 0x10)
        block(0x683900, STOP)
        return u.reg_read(UC_X86_REG_EAX), read(0xb1a2e4)
    probes = 0
    for target, cost in ((11, 40), (16, 50)):
        for end in (0, 1):
            for i in range(4):
                for ground in range(31):
                    blocked = ground in (4, 5, 7, 9, 10, 21, 30) or (end and ground == 3)
                    check(query(target, end, ground, which=i), (int(blocked), cost))
                    probes += 1
                for flag in (0x10, 0x20, 0x40):
                    blocked = flag == 0x40 or (end and flag == 0x20)
                    check(query(target, end, flags=flag, which=i), (int(blocked), 0 if flag == 0x40 else cost))
                    probes += 1
                check(query(target, end, occupied=1, which=i), (1, 0))
                probes += 1
    print(probes, 'placement queries OK, including all four offsets, both types and endpoints')

    block(0x65cfa0, 0x65cfb5)
    check((read(0xafa758), read(0xafa75c)), (2, 2))
    terrain, corners = EXTRA + 0x6000, EXTRA + 0x7000
    put(0xa2b1e4, EXTRA + 0x5000)
    put(EXTRA + 0x506c, terrain)
    put(terrain + 0x18, 8, 8)
    put(terrain + 0x28, corners)
    for z in range(9):
        for x in range(9):
            h = (1000. if not (2 <= x <= 4 and 3 <= z <= 5) else (z-3)*3 + (x-2))
            if (x,z) == (3,4):
                h = 75.
            u.mem_write(corners+4*(z*9+x), struct.pack('<f', h))
    # Ground coordinates of this height witness are (2,3). Placement queries
    # above use a null terrain pointer so no height source can be read there.
    for angle in (0, 90, 180, 270):
        put(sp, 0x4c39ac, 2, 3, 0xafa758, 2, 2, 0x33a, angle)
        block(0x4c9b60, 0x4c39b0)
        value = struct.unpack('<f', u.mem_read(sp + 4 + 0x4c, 4))[0]
        check(value, 37.5)
        print('height', angle, value)


if __name__ == '__main__':
    main()
