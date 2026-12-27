"""Inc Game.exe 005db892..005db9bb, settings applied when a ride is built.

Run with tools/ on PYTHONPATH and the existing x86 oracle environment.
Native() checks the executable SHA and maps its PE sections. Synthetic metadata,
ride, context, variables and cached definition. Only 004d15a0 logging is skipped.
The native code performs lookup, narrowing, comparisons, writes, and cdecl cleanup.
"""
import json
import struct
from unicorn import UC_HOOK_CODE
from unicorn.x86_const import (UC_X86_REG_EBP, UC_X86_REG_EBX, UC_X86_REG_ESI,
                              UC_X86_REG_EIP, UC_X86_REG_ESP)
from native_path_search_x86_oracle import Native, EXE_SHA256, TILES, STACK

# (InitSpeed, InitCapacity, InitDuration, MinCapacity, MaxCapacity,
#  MinDuration, MaxDuration), (written speed, capacity, duration).
# Arabian rides/Rides.sam supplies speed 60. The other six fields are from
# rides/ghost/ghost.sam, ghost.wad SHA256
# 0eef1eb109173f4c06c806d6893b3b1f45e71d5d0c398f4d5f8c826afa1bc52b.
CASES = (
    ((60, 1, 30, 1, 2, 1, 3), (60, 1, 3)),
    ((0, 1, 30, 1, 2, 1, 3), (None, 1, 3)),
    ((75, 0, 30, 1, 2, 1, 3), (75, None, 3)),
    ((60, 2, 0, 1, 2, 1, 3), (60, 2, None)),
    ((0, 0, 0, 1, 2, 1, 3), (None, None, None)),
    ((-1, -2, -3, 1, 2, 1, 3), (None, None, None)),
    ((101, 1, 1, 2, 5, 3, 6), (101, 2, 3)),
    ((60, 6, 7, 2, 5, 3, 6), (60, 5, 6)),
    ((60, 2, 3, 2, 5, 3, 6), (60, 2, 3)),
    ((60, 5, 6, 2, 5, 3, 6), (60, 5, 6)),
    ((60, 4, 5, 2, 5, 3, 6), (60, 4, 5)),
    ((60, 8, 8, 0, 0, 0, 0), (60, 8, 0)),
    ((60, 8, 8, -3, 3, -3, 3), (60, 8, 3)),
    ((60, 8, 8, -4, 3, -4, 3), (60, 8, 3)),
    ((65537, 256, 257, 2, 5, 3, 6), (65537, 2, 3)),
    ((60, 260, 261, 2, 5, 3, 6), (60, 4, 5)),
    ((60, 256, 256, 0, 0, 0, 0), (60, 0, 0)),
    ((60, 3, 3, 260, 261, 262, 263), (60, 4, 6)),
    ((60, 1, 1, 4, 2, 5, 3), (60, 4, 5)),
    ((60, 7, 7, 4, 2, 5, 3), (60, 2, 3)),
    ((60, 9, 9, 2147483647, 1, 0, 10), (60, 9, 9)),
)

def main():
    uc = Native().uc
    ride, definition, context, slots = (TILES + n * 0x1000 for n in range(4))
    sp = STACK + 0x8000

    def put(address, value, fmt='I'):
        uc.mem_write(address, struct.pack('<' + fmt, value))

    def get(address, fmt='I'):
        return struct.unpack('<' + fmt, uc.mem_read(address, struct.calcsize('<' + fmt)))[0]

    def skip_log(uc, pc, size, data):
        top = uc.reg_read(UC_X86_REG_ESP)
        assert get(top) in (0x5db8bf, 0x5dfc21, 0x5db9b2)
        uc.reg_write(UC_X86_REG_ESP, top + 4)
        uc.reg_write(UC_X86_REG_EIP, get(top))

    uc.hook_add(UC_HOOK_CODE, skip_log, begin=0x4d15a0, end=0x4d15a0)
    # 0043c700 reads the catalogue cache. 006b0740 matches the ride's script ID.
    put(ride + 0x16, 3106, 'H')
    put(ride + 0x2c, 123)
    put(0xa09ac8 + 0x938, 3106, 'H')
    put(0xa09ac8 + 0x93c, definition)
    put(definition, 3106, 'H')
    put(0xb8c5b8, 1)
    put(context + 8, 123)
    put(context + 0x1c, slots)
    put(context + 0x8c, 4)
    observations = []
    for inputs, expected in CASES:
        for linked in (True, False):
            put(0xb8c5c8, context if linked else 0)
            for offset, value in zip((0x29c, 0x28c, 0x294, 0x1e0, 0x1e4, 0x1e8, 0x1ec), inputs):
                put(definition + offset, value, 'i')
            # Sentinel values distinguish no assignment from an explicit zero.
            put(ride + 0x6c, 0xaaaaaaaa)
            put(ride + 0x70, 0xbbaa, 'H')
            put(context + 0xc0, 0xcccc, 'H')
            put(slots + 8, 0xdddddddd)
            put(slots + 12, 0xeeeeeeee)
            for reg, value in ((UC_X86_REG_ESP, sp), (UC_X86_REG_ESI, ride),
                               (UC_X86_REG_EBP, definition), (UC_X86_REG_EBX, 0)):
                uc.reg_write(reg, value)
            uc.emu_start(0x5db892, 0x5db9bc, count=2000)
            assert uc.reg_read(UC_X86_REG_EIP) == 0x5db9bc
            assert uc.reg_read(UC_X86_REG_ESP) == sp
            speed, capacity, duration = expected
            actual = (get(ride + 0x6c), get(ride + 0x71, 'B'), get(ride + 0x70, 'B'))
            assert actual == tuple(old if v is None else v for old, v in zip(
                (0xaaaaaaaa, 0xbb, 0xaa), expected)), (inputs, actual, expected)
            script = (get(context + 0xc0, 'H'), get(slots + 8), get(slots + 12))
            assert script == (speed & 0xffff if linked and speed is not None else 0xcccc,
                              capacity if linked and capacity is not None else 0xdddddddd,
                              duration if linked and duration is not None else 0xeeeeeeee)
            observations.append(dict(inputs=inputs, linked=linked, ride=actual, script=script))
    print(json.dumps(dict(sha256=EXE_SHA256, observations=observations), separators=(',', ':')))

if __name__ == '__main__':
    main()
