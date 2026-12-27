#!/usr/bin/env python3
"""Inc 3150 flat-circuit oracle. Run with tools and the path oracle's deps on PYTHONPATH.

Only model, audio and animation calls are replaced as in native_bumper_x86_oracle.
The map, the station tile and rider 54 are synthetic. This does not test the park's
construction rules, the RSE interpreter, admission or payment. No installed data is written.
"""
import struct
from unicorn.x86_const import UC_X86_REG_ECX
from native_bumper_x86_oracle import (
    Bumper, CONFIG, PARKMAP, RIDES, OPEN, ADD, BOARD, DURATION, START, LEAVER, SPEED, TICK,
)
from native_path_search_x86_oracle import BUFFER, EXE_SHA256

UNIT = 3072
N = Bumper()
ENTITY = CONFIG + 0x11000


def put(address, value):
    N.uc.mem_write(address, struct.pack('<I', value & 0xffffffff))


def chain(pointer, offset):
    p = N.dword(pointer)
    while p:
        yield p
        p = N.dword(p + offset)


def tile(x, y):
    return 1 + x + 128 * y


def cell(x, y):
    return PARKMAP + 0x120438 + 40 * tile(x, y)


def direction(a, b):
    return {(0, -2): 1, (2, 0): 4, (0, 2): 16, (-2, 0): 64}[b[0] - a[0], b[1] - a[1]]


def rectangle():
    return ([(x, 65) for x in range(16, 27, 2)] + [(26, y) for y in range(67, 77, 2)] +
            [(x, 77) for x in range(26, 9, -2)] + [(10, y) for y in range(75, 64, -2)] +
            [(12, 65), (14, 65)])


def build():
    N.reset(22)
    points = rectangle()
    # North orientation. 0066a210 adjusts the editor origin (+4,+1).
    # 00669b20 and 00669b93 shift the ride (-2,+1) and (+4,+1) from (16,64).
    x, y = points[0]
    h = N.create(-4, (x + 2) * UNIT, (y + 1) * UNIT)
    put(0x9d678c, 0)
    put(0x9d6894, x + 4)
    put(0x9d6898, y)
    put(0xb17ea4, 4)
    put(0xb1a94c, 1)
    # Bind the first track node to the ride through tile 1's entity chain.
    put(0xaa18b0 + 20, ENTITY)
    put(ENTITY, 1 | (3 << 16))
    put(ENTITY + 0x30, h)
    put(0xade6b4, PARKMAP + 0x20000)
    put(PARKMAP + 0x20000 + 40, 1)
    put(cell(0, 0), 1)
    for i, p in enumerate(points):
        at = cell(*p)
        put(at, tile(*p))
        put(at + 8, 11)
        put(at + 12, direction(p, points[i - 1]) | direction(p, points[(i + 1) % len(points)]))
        put(at + 16, 1)

    bend = cell(*points[5]) + 12
    original = N.dword(bend)
    put(bend, direction(points[5], points[4]))
    assert N.call(0x66a9e0, 1) == 0
    put(bend, original)
    assert N.call(0x66a9e0, 1) == 1
    assert N.dword(RIDES + 0xbc) == 0
    assert N.call(0x66a9e0, 0) == 1
    nodes = list(chain(RIDES + 0xbc, 0x24))
    assert [(N.dword(p + 20), N.dword(p + 24)) for p in nodes] == [
        (x * UNIT, y * UNIT) for x, y in points]
    types = [N.dword(p + 4) for p in nodes]
    assert types == [0x10009] * 2 + [9] * 3 + [7] + [10] * 5 + [6] + [9] * 7 + [5] + [10] * 5 + [8, 9, 9]
    buoys = list(chain(RIDES + 0xa8, 20))
    assert len(buoys) == 35
    assert [N.dword(p) for p in buoys] == [3] * 8 + [5] + [1] * 26
    assert [(N.signed(p + 8), N.signed(p + 12)) for p in buoys[:9]] == [
        (18 * UNIT + (6 - i) * 1024, 66 * UNIT + (1 - 2 * (i % 2)) * 1024)
        for i in range(8)] + [(17 * UNIT, 66 * UNIT)]
    areas = [list(chain(p + 0x1c, 0x14)) for p in nodes]
    assert sum(map(len, areas)) == 32
    assert [N.dword(row[-1] + 28) for row in areas] == [0, 0] + buoys[9:]
    for i in (0, 2, 5, 6, 11, 19, 25):
        print('section', points[i], types[i], 'areas', [
            (hex(N.dword(c)), *(N.signed(c + t) for t in (4, 8, 12, 16))) for c in areas[i]],
            'target', (N.signed(buoys[7 + i] + 8), N.signed(buoys[7 + i] + 12)) if i >= 2 else None)
    count = N.call(0x694530, h, BUFFER, BUFFER + 4, BUFFER + 8, BUFFER + 12)
    stats = struct.unpack('<4i', N.uc.mem_read(BUFFER, 16))
    assert count == 28 and stats[:3] == (4, 7, 0)
    print('closure open=0 closed=1 sections', count, 'statistics', stats, 'buoys', len(buoys))
    put(0xa09ac8 + 0x528, 1)
    put(0xa09ac8 + 0x938, 0)
    put(0xa09ac8, CONFIG)
    put(ENTITY + 0x16, 3150)
    put(ENTITY + 0x7c, 1)
    put(CONFIG, 3150)
    put(CONFIG + 0x600, 0)
    put(CONFIG + 0x14c, 1)
    put(CONFIG + 0x29c, 60)
    put(CONFIG + 0x294, 3)
    put(CONFIG + 0x1f8, 75)
    for duration, speed, expected in ((3, 60, 60), (4, 60, 75), (3, 75, 75)):
        put(ENTITY + 0x6c, speed)
        put(ENTITY + 0x70, duration)
        N.uc.reg_write(UC_X86_REG_ECX, ENTITY)
        rate = N.call(0x5e41d0, 0) & 255
        print('duration', duration, 'speed', speed, 'excitement', rate)
        assert rate == expected
    return h


def race(h):
    N.call(OPEN, h)
    N.call(SPEED, h, 60)
    assert N.signed(RIDES + 0x50) == 1
    assert N.call(BOARD, h, 54)
    assert N.call(ADD, h, 0)
    N.call(DURATION, h, -4)
    N.call(START, h)
    assert N.signed(RIDES + 0x50) == 2
    for tick in range(1, 3001):
        N.call(TICK)
        if tick == 1 or tick % 400 == 0:
            print(tick, N.state())
        if not N.dword(RIDES + 0x5c):
            break
    assert tick == 2130 and N.signed(RIDES + 0x50) == 1
    assert N.call(LEAVER, h) == 54 and N.call(LEAVER, h) == 0
    print('released once', 54, 'tick', tick, N.state())


if __name__ == '__main__':
    print('Inc', EXE_SHA256)
    race(build())
