#!/usr/bin/env python3
"""Inc Science prebuilt station. Infer wire fields via serializer buffer writes.
Replay untouched object/surface selectors in a fresh Game.exe image. The source
is the saved park. Runtime edits and the HMP/model transform are out of scope.
"""
import hashlib
from pathlib import Path
import struct
import zlib

from native_path_search_x86_oracle import Native, TILES, EXTRA, BUFFER, STACK, STOP, ROOT
from unicorn import UC_HOOK_CODE
from unicorn.x86_const import (UC_X86_REG_EAX, UC_X86_REG_EBP, UC_X86_REG_ECX,
                               UC_X86_REG_EIP, UC_X86_REG_ESP)


def check(test, why):
    if not test:
        raise ValueError(why)


def serializer_layouts():
    # 005d6d40 serializes one presence byte and up to three components.
    # Only intercept profiling and output, leaving field selection untouched.
    probe = Native()
    u = probe.uc
    u.mem_write(0x441da0, b'\xc2\x0c\x00')
    u.mem_write(0x7cc960, b'\xc3')
    fields = []

    def capture(uc, addr, size, state):
        sp = uc.reg_read(UC_X86_REG_ESP)
        _, status, _, address, length, done = struct.unpack('<6I', uc.mem_read(sp, 24))
        fields.append((address - TILES, length))
        uc.mem_write(status, bytes(4))
        uc.mem_write(done, struct.pack('<I', length))
        uc.reg_write(UC_X86_REG_EAX, status)

    u.hook_add(UC_HOOK_CODE, capture, begin=0x7cc960, end=0x7cc960)
    layouts = []
    for fn, size in ((0x5d8580, 56), (0x638fb0, 31), (0x61ad30, 10)):
        fields.clear()
        u.reg_write(UC_X86_REG_ECX, TILES)
        check(probe.call(fn, 0, 1, 1, 0) == 0, hex(fn))
        check(sum(n for off, n in fields) == size, fields)
        layouts.append(fields.copy())
    return layouts


def main():
    save = (ROOT / 'OGData/Data/PreBuilt/prebuilt.TPWS').read_bytes()
    check(hashlib.sha256(save).hexdigest() == '05ea01f2151757b3f4bbe7c15a1cb702af9f53b959c533c5e346d970695d882d',
          'Different save. Offsets below only apply to the pinned prebuilt park.')
    d = zlib.decompress(save[save.index(b'BILZ')+28:])
    layouts = serializer_layouts()
    # 0064ac3c passes world+460h, i.e. cell 1. 005d6f40 increments 48h/28h/ah.
    # Omit the third component's bytes from the image: neither selector reads it.
    offset = 0x1bcc
    image = bytearray(0x200000)
    for i in range(1, 16385):
        mask = d[offset]
        check(mask in (3, 7), (i, offset, mask))
        offset += 1
        for bit, (layout, at) in enumerate(zip(layouts, (0x418 + i * 72, 0x120438 + i * 40, None))):
            if mask & (1 << bit):
                for dest, size in layout:
                    if at is not None:
                        image[at+dest:at+dest+size] = d[offset:offset+size]
                    offset += size
    check(offset + 4 == d.index(b'EATC'), 'bad save cursor')
    # 0064aff0 → 005dc430 → 00637230. Index 18, type 3, slot 19.
    # +04/+06/+0a/+08, +18/+16, 8 dwords, +28 model owner (005dc5eb / 005dd6ad).
    p = 0x165c94
    check(struct.unpack_from('<II8s', d, p-16) == (18, 3, b'LDMTEJBO'), 'station')
    station = bytearray(0x100)
    station[2] = 3
    station[4:8], station[10:12], station[8:10] = d[p:p+4], d[p+4:p+6], d[p+6:p+8]
    station[0x16:0x18], station[0x28:0x2c] = d[p+12:p+14], d[p+46:p+50]
    station[0x44:0x46] = d[p+196:p+198]
    check(struct.unpack_from('<H', station, 0x16)[0] == 1170, 'wrong definition')
    check(struct.unpack_from('<I', station, 0x28)[0] == 39, 'wrong station model')
    native = Native()
    u = native.uc

    def put(addr, *words):
        u.mem_write(addr, struct.pack('<' + 'I'*len(words), *words))

    u.mem_write(TILES, bytes(image))
    u.mem_write(EXTRA, bytes(station))
    put(0xaa18b0 + 19*20, EXTRA)
    put(0xa025d0, 0, 0, 0)  # special row disabled
    put(0xa09ac8 + 0x938, 1170, EXTRA + 0x1000)  # 0043c700 cache hit
    owners = {}
    for z in range(128):
        for x in range(128):
            surface = native.call(0x686dd0, x, z)
            if surface:
                owners[x, z] = surface
    check(owners == {(65, 67): 37, (68, 67): 35, (75, 67): 36}, owners)
    print('00686dd0 direct owners on 16384 saved cells', owners)

    def obj(x, z):
        result = native.call(0x666d20, BUFFER, x, z)
        return struct.unpack('<H', u.mem_read(result, 2))[0]

    for z in range(23, 30):
        for x in range(78, 83):
            check(obj(x, z) == 19, (x, z))
            for override in (0, 1):
                # Stop before HMP lookup. The owner's ID is independent of the
                # configuration flag. Do not assign a live value to that flag.
                put(EXTRA + 0x104c, override)
                sp = STACK + 0x8000
                put(sp, STOP, x, z, 0)
                u.reg_write(UC_X86_REG_ESP, sp)
                u.emu_start(0x4a8760, 0x4a87f6, count=5000)
                check(u.reg_read(UC_X86_REG_EIP) == 0x4a87f6, 'native stop')
                check(u.reg_read(UC_X86_REG_EBP) == 39, (x, z, override))
    print('35 cells x 2 config values: 00666d20 returns 19, 004a87f6 holds model 39')
    # Additional synthetic cases isolate the chain and the special row.
    root = TILES + 0x418 + 3023*72
    u.mem_write(root + 0x28, struct.pack('<H', 42))
    put(0xaa18b0 + 42*20, EXTRA + 0x2000)
    u.mem_write(EXTRA + 0x2002, bytes([2]))
    u.mem_write(EXTRA + 0x200a, struct.pack('<H', 19))
    check(obj(80, 23) == 19, 'skip type 2')
    u.mem_write(EXTRA + 0x200a, bytes(2))
    check(obj(80, 23) == 0, 'list exhausted')
    put(0xa025d0, 79, 23, 81)
    u.mem_write(TILES + 0x1eab66, struct.pack('<H', 73))
    check([obj(x, 23) for x in range(77, 84)] == [0, 73, 73, 73, 73, 73, 0], 'special row')
    check(obj(80, 24) == obj(-1, 2) == obj(128, 2) == 0, 'outside')
    print('synthetic chain, bounds and row override OK')


if __name__ == '__main__':
    main()
