#!/usr/bin/env python3
"""Replay Inc 00682ee0 with original bank checks and ledger writes.
Only data are synthetic. No executable patches, no hooks, no game run.
"""
import re
import struct
from native_path_search_x86_oracle import Native, ROOT, EXE_SHA256, TILES, EXTRA, STACK, STOP
from unicorn.x86_const import (UC_X86_REG_EAX, UC_X86_REG_ECX, UC_X86_REG_EIP,
                               UC_X86_REG_ESP, UC_X86_REG_EBP, UC_X86_REG_EDI)


def main():
    native = Native()
    u = native.uc
    bank, stats = EXTRA, EXTRA + 0x10000
    cell = TILES + 0x120438 + 40 * 6
    print('Game.exe', EXE_SHA256)

    def put(addr, *values):
        u.mem_write(addr, struct.pack('<' + 'I'*len(values), *(n & 0xffffffff for n in values)))

    def read(addr):
        return struct.unpack('<i', u.mem_read(addr, 4))[0]

    def check(actual, expected):
        if actual != expected:
            raise ValueError(f'expected {expected}, observed {actual}')

    def block(start, end):
        u.reg_write(UC_X86_REG_ESP, STACK + 0x8000)
        u.emu_start(start, end, count=5000)
        check(u.reg_read(UC_X86_REG_EIP), end)

    # Real SAM fields are propagated by 004289c3..d9 through 00674830/70.
    standard = (ROOT / 'OGData/Data/levels/Standard.sam').read_text(encoding='latin1')
    def key(name):
        return int(re.search(r'^Costs\.'+name+r'\s+(\d+)', standard, re.M).group(1))
    kart, water = key('KartTrackCell'), key('WaterTrackCell')
    check((kart, water), (40, 50))
    put(0xa02654, kart, water)
    block(0x4289c3, 0x4289da)
    check((read(0xb1a254), read(0xb1a8a4)), (40, 50))
    put(0xaa1484, TILES)
    put(0xade6b0, TILES, TILES+0x460)
    put(TILES+0x1eab5a, 1)
    put(TILES+0x1eab54, 2)
    put(0xaa18b0+20, bank)
    put(0xaa18b0+40, stats)
    put(0xb21a30, 0)  # no optional clearing of paths on the lower layer
    put(cell, 6)

    # Start type, target type, cash, suppression, bypass balance, withdrawals,
    # expected result, expected amount, expected incremented occupancy.
    cases = [
        (0, 11, 40, 0, 0, 1, 1, 40, 0),
        (0, 11, 39, 0, 0, 1, 0, 0, 0),
        (0, 16, 50, 0, 0, 1, 1, 50, 0),
        (0, 16, 49, 0, 0, 1, 0, 0, 0),
        (7, 11, 85, 0, 0, 1, 1, 40, 0),
        (25, 16, 85, 0, 0, 1, 1, 50, 0),
        (11, 11, 0, 0, 0, 1, 1, 0, 1),
        (16, 16, 0, 0, 0, 1, 1, 0, 1),
        (11, 16, 99, 0, 0, 1, 0, 0, 0),
        (0, 11, 1, 1, 0, 1, 1, 0, 0),
        (0, 16, 1, 0, 1, 1, 1, 50, 0),
        (0, 11, 99, 0, 0, 0, 1, 0, 0),
    ] + [(0, kind, 10, 0, 0, 1, 1, 0, 0) for kind in (12, 13, 17, 18)]

    for old, kind, cash, suppress, bypass, enabled, ok, debit, occupancy in cases:
        put(cell+8, old)
        put(cell+0x20, 0)
        put(0xb13736, suppress)
        put(0xa03c94, bypass)
        put(bank+0x14, cash)
        put(bank+0x11c, enabled)
        put(bank+0x124, 0, 0, 0)
        put(stats+0x1f808, 0)
        u.reg_write(UC_X86_REG_ECX, cell)
        success = native.call(0x682ee0, kind)
        result = (success, read(cell+8), read(cell+0x20), read(bank+0x14),
                  read(stats+0x1f808), read(bank+0x12c))
        check(result, (ok, kind if ok else old, occupancy, cash-debit, debit, -debit))
        print(f'{old:2} -> {kind:2} cash {cash:2} suppress {suppress} bypass {bypass} enabled {enabled}', result)

    # Preview increment only, after topology guards, before the balance UI.
    put(0xa03c94, 0)
    for old, kind, suppress, expected in ((0, 11, 0, 40), (7, 16, 0, 50), (25, 11, 0, 40),
                                           (11, 11, 0, 0), (11, 16, 0, 0), (0, 16, 1, 0)):
        put(cell+8, old)
        put(0xb13736, suppress)
        put(0xb1a2e4, 137)
        put(STACK+0x801c, kart if kind == 11 else water)
        put(STACK+0x8030, kind)
        u.reg_write(UC_X86_REG_EBP, cell)
        block(0x684099, 0x6840dc)
        check(read(0xb1a2e4), 137 + expected)
    print('preview increments OK')

    # Prescribed percentage from 005e75f0, through the real 005c0760 ledger.
    for cost in (kart, water):
        for rate in (0, 33, 75, 100):
            put(bank+0x14, 111)
            put(bank+0x12c, 0)
            put(stats+0x1fef8, 0)
            put(STACK+0x8018, cost)
            u.reg_write(UC_X86_REG_EAX, rate)
            block(0x686138, 0x68615c)
            refund = (cost * rate) // 100
            check((read(bank+0x14), read(bank+0x12c), read(stats+0x1fef8)),
                  (111 + refund, refund, refund))
    print('refunds OK')


if __name__ == '__main__':
    main()
