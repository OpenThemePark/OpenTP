"""Inc Game.exe 00490322 and 0049069a. Exercise the original .cos reader's
cell and yaw transforms without loading a level, a saved park or the game UI.
Run with tools/ on PYTHONPATH and the existing x86 oracle environment.
"""
from pathlib import Path
import math
from fractions import Fraction
import struct
from unicorn.x86_const import UC_X86_REG_ESI, UC_X86_REG_ESP
from native_path_search_x86_oracle import Native, STACK


def main():
    uc = Native().uc
    sp = STACK + 0x8000
    uc.reg_write(UC_X86_REG_ESP, sp)

    def put(offset, value, fmt='i'):
        uc.mem_write(sp + offset, struct.pack('<' + fmt, value))

    def get(offset, fmt='i'):
        return struct.unpack('<' + fmt, uc.mem_read(sp + offset, 4))[0]

    def native(x, y, yaw, angle):
        uc.reg_write(UC_X86_REG_ESI, 0)
        put(0x2c, x)
        put(0x34, y)
        put(0x60, angle)
        put(0x30, 50)
        put(0x4c, 70)
        uc.emu_start(0x490322, 0x4903a5)
        put(0x44, yaw, 'f')
        put(0x28, 0)
        uc.emu_start(0x49069a, 0x4906b7)
        return get(0x1c) - 70, get(0x10) - 50, get(0x44, 'I')

    for angle in range(0, 360, 90):
        print(angle, native(8, -1, 1, angle))

    pi = struct.unpack('<f', struct.pack('<f', math.pi))[0]
    files = sorted(Path('OGData/Data').glob('*[Cc]oasters/*.cos'))
    assert files
    checks = 0
    for path in files:
        data = path.read_bytes()
        count, = struct.unpack_from('<i', data, 12964)
        offset = 12968 + 10 * count
        for i in range(count):
            x, y = struct.unpack_from('<ii', data, 12968 + 10 * i)
            yaw, segments = struct.unpack_from('<f12xi', data, offset + 8)
            offset += 28 + segments * 4
            for angle, (row, col) in enumerate(((y, x), (-x, y), (-y, -x), (x, -y))):
                degrees = angle * 90
                # The double 1/180 is slightly high. Preserve the x87 product's
                # low bits when the final single lies halfway or cancels out.
                product = Fraction(pi) * degrees * Fraction(1 / 180)
                precision = 1 << (63 - math.floor(math.log2(product))) if product else 1
                extended = Fraction(round(product * precision), precision) + Fraction(yaw)
                rounded = float(extended)
                if Fraction(rounded) != extended:
                    rounded = math.nextafter(rounded, math.inf if extended > rounded else -math.inf)
                bits, = struct.unpack('<I', struct.pack('<f', rounded))
                actual = native(x, y, yaw, degrees)
                assert actual == (row, col, bits), (path, i, degrees, actual, row, col, bits)
                checks += 1
    print(len(files), 'designs,', checks, 'cell and yaw comparisons')


if __name__ == '__main__':
    main()
