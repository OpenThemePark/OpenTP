"""Run next to native_world_addons.py with E set to a retail French World tp.exe.
Emulate the rotation selector, per-SAM offsets, correction for the station
and first cell of the rotated footprint. The section lookup itself is stubbed.
"""
from native_world_addons import u, put, word, definition, entry, stack, SP, AX, DI, SI, BP
data = {
    # width, height, first '+' column, Bumper.N/E/S/W[XY]Adjust
    1500: (2, 2, 0, [(1, 0), (0, 0), (0, -1), (1, -1)]),
    1501: (3, 4, 1, [(0, -1), (1, -1), (1, -2), (2, 0)]),
    1502: (4, 4, 1, [(1, 1), (1, 0), (0, 0), (2, -1)])
}
count = 0
for obj, (width, height, first_col, adjustments) in data.items():
    put(definition + 0x18, entry)
    put(entry, width)
    put(entry + 4, height)
    for i, (x, y) in enumerate(adjustments):
        put(definition + 0xa4 + 8*i, x & 0xffffffff)
        put(definition + 0xa8 + 8*i, y & 0xffffffff)
    for k, (dx, dy) in enumerate([(0, -2), (2, 0), (0, 2), (-2, 0)]):
        direction = 1 << (2*k)
        u.reg_write(AX, direction)
        u.reg_write(SP, stack)
        u.emu_start(0x5237bd, 0x5237f4, count=20)
        angle = u.reg_read(AX)
        assert angle == (-90*k) % 360, (direction, angle)
        for parent in (0, 90, 180, 270):
            # One selected 2x2 at (40,40). The snapped coordinate is on
            # the parent's even grid. 005238ab removes the parity offset.
            put(0x8186a4, 40 + (parent in [90, 180]))
            put(0x8186a8, 40 + (parent in [0, 90]))
            put(0x8186ac, entry + 0x100)
            put(entry + 0x110, parent)
            u.reg_write(BP, definition)
            u.reg_write(AX, angle)
            u.emu_start(0x523804, 0x5238dd, count=64)
            put(stack + 0x80, word(0x8186a4))
            put(stack + 0x84, word(0x8186a8))
            put(stack + 0x8c, angle)
            put(stack + 0x90, 1)
            u.reg_write(DI, 0xffffffff)
            u.reg_write(AX, definition)
            u.emu_start(0x528af7, 0x528ce1, count=300)
            ax, ay = u.reg_read(DI) - 40, u.reg_read(SI) - 40
            plus = set()
            for col in (first_col, first_col + 1):
                for row in range(height):
                    x, y = col, row
                    for _ in range(k):
                        x, y = -y, x
                    plus.add((ax + x, ay + y))
            previous = (obj == 1501 and direction in (16, 64)) or (obj == 1502 and direction in (1, 64))
            expected = {(x + (i - previous)*dx, y + (i - previous)*dy)
                        for x in range(2) for y in range(2) for i in range(height//2)}
            assert plus == expected, (obj, direction, parent, plus, expected)
            count += 1
print(count, 'Jungle attachment rotation, anchor and footprint checks passed')
