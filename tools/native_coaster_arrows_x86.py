#!/usr/bin/env python3
"""Inc station markers. Use the same environment as native_path_search_x86_oracle.
Runs the type-23 preview dispatch and actual neighboring tile/heading routines.
Only intercepts the drawing callback at 0067ad00. No external saves or game process.
"""
from collections import Counter
import json
import struct
from unicorn import UC_HOOK_CODE
from unicorn.x86_const import (UC_X86_REG_EAX as A, UC_X86_REG_ECX as C,
    UC_X86_REG_EDX as D, UC_X86_REG_EIP as IP, UC_X86_REG_ESI as SI, UC_X86_REG_ESP as SP)
from native_path_search_x86_oracle import Native, ROOT, EXE_SHA256, TILES, STACK


def footprints():
    # 0048f110. Both shipped directories, including upper-case extensions.
    counts = Counter()
    for folder in ('my coasters', 'My Coasters'):
        for file in sorted((ROOT / 'OGData/Data' / folder).iterdir()):
            if file.suffix.lower() != '.cos':
                continue
            raw = file.read_bytes()
            assert struct.unpack_from('<I', raw)[0] == 2
            marks = [(i % 40, i // 40, code, direction)
                     for i, (code, direction) in enumerate(struct.iter_unpack('<IB3x', raw[164:12964]))
                     if code not in (0, 4)]
            assert len(marks) == 4
            left, right = [(x, y, d) for x, y, t, d in marks if t == 23]
            assert left[0] < right[0] and left[1] == right[1] and (left[2], right[2]) == (64, 4)
            assert [(t, d) for _, _, t, d in marks if t == 9] == [(9, 16)]
            (flag,) = [d for _, _, t, d in marks if t == 10]
            counts[flag] += 1
    assert counts == {1: 46, 16: 5}, counts
    return counts


def main():
    u = Native().uc
    u.mem_map(0, 4096)  # local FS chain in 005d91b0
    sp = STACK + 0x8000

    def put(addr, value, fmt='I'):
        u.mem_write(addr, struct.pack('<' + fmt, value))

    def get(addr, fmt='I'):
        return struct.unpack('<' + fmt, u.mem_read(addr, struct.calcsize('<' + fmt)))[0]

    put(0xade6b0, TILES)
    # Same direction constructors as tools/mechanic_direction_x86.py.
    for i, size in enumerate((25, 25, 25, 20, 25, 25, 25, 18)):
        start = 0x5d95d0 + i * 96
        u.reg_write(SP, sp)
        u.emu_start(start, start + size, count=10)
        assert u.reg_read(IP) == start + size
    assert get(0x688ecc) == 0x9d6a98  # mesh material table at +14
    for slot, name in ((3, b'm_enter'), (4, b'm_exit'), (5, b'm_direct')):
        ptr = get(0x9d6a98 + 16 * slot + 4)
        assert bytes(u.mem_read(ptr, len(name) + 5)) == name + b'.tga\0'
        assert (ROOT / 'OGData/Data/generic/dynamic/textures' / (name.decode() + '.fsh')).is_file()
    seen = []

    def preview(cpu, pc, length, _):
        top = cpu.reg_read(SP)
        offset = (cpu.reg_read(C) - TILES - 0x418) // 72 - 1
        args = struct.unpack('<3I', cpu.mem_read(top + 4, 12))
        seen.append((offset % 128 - 60, offset // 128 - 60, *args))
        cpu.reg_write(A, 1)
        cpu.reg_write(SP, top + 16)
        cpu.reg_write(IP, get(top))

    u.hook_add(UC_HOOK_CODE, preview, begin=0x67ad00, end=0x67ad00)
    center = TILES + 0x418 + 72 * (60 * 129 + 1)
    put(center, 60 * 129 + 1, 'H')
    out = []
    # Check that heading 0x10 reverses both UV axes (00689965).
    u.reg_write(SP, sp)
    put(sp + 0x40, 16)
    u.reg_write(C, 0)
    u.emu_start(0x68993b, 0x689979, count=20)
    from unicorn.x86_const import UC_X86_REG_EBX as B, UC_X86_REG_EBP as BP
    assert tuple(u.reg_read(reg) for reg in (A, B, BP, C)) == (3, 2, 1, 0)
    for rotation, heading, right in ((1, 16, (1, 0)), (4, 64, (0, 1)),
                                     (16, 1, (-1, 0)), (64, 4, (0, -1))):
        for flag in (64, 4):
            seen.clear()
            u.reg_write(SP, sp)
            u.reg_write(SI, center)
            u.reg_write(D, 23)
            put(sp + 0x14, rotation)
            put(sp + 0x2c, flag)
            put(sp + 0x4bc, 0)
            put(sp + 0x4c0, 0)
            u.emu_start(0x66853a, 0x668b77, count=2000)
            assert u.reg_read(IP) == 0x668b77
            dx, dy = right if flag == 4 else (-right[0], -right[1])
            assert seen == [(0, 0, 0x104, 0, heading), (dx, dy, 0x104, 5, heading)], seen
            out.append((rotation, flag, list(seen)))
    print(json.dumps(dict(sha256=EXE_SHA256, designs=footprints(), previews=out)))


if __name__ == '__main__':
    main()
