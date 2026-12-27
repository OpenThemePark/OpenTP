"""Inc security award, SHA-bound native patrol, regional effect and threshold scans.
Use the same interpreter and dependencies as native_path_search_x86_oracle.py.
Inputs are synthetic tile types, staff slots and Standard.sam RegionFX[3,4].
"""
import struct
from native_path_search_x86_oracle import Native, EXE_SHA256, TILES, EXTRA, STACK
from unicorn.x86_const import (UC_X86_REG_ECX, UC_X86_REG_EAX, UC_X86_REG_EDI,
                               UC_X86_REG_ESP, UC_X86_REG_EIP)

native = Native()
u = native.uc
world = TILES + 0x460

def put(p, value):
    u.mem_write(p, struct.pack('<I', value))

def run(label, guards, cameras, size, expected):
    # The square is surrounded by the three types skipped by 005b8a70 and 005b8d10.
    put(0xade6b0, TILES)
    put(0xade6b4, world)
    put(0xaa116c, 0xaa18b0 + 20 if guards else 0)
    image = bytearray(128 * 128 * 72)
    for i in range(128 * 128):
        if i % 128 >= size or i // 128 >= size:
            image[72 * i + 8] = (2, 7, 30)[i % 3]
    u.mem_write(world, bytes(image))
    u.mem_write(world + 0x1c1104, bytes(128 * 128 * 10))
    for k, strength in ((3, 10), (4, 25)):
        u.mem_write(world + 0x1e9104 + k * 12, struct.pack('<6h', 0, 0, 0, strength, 0, 0))

    def spread(k, x, y, radius):
        u.reg_write(UC_X86_REG_ECX, world)
        native.call(0x5d7770, 1, k, 1 + x + 128 * y, radius)

    for i, (rect, x, y, xp) in enumerate(guards, 1):
        slot = 0xaa18b0 + i * 20
        entity = EXTRA + i * 0x1000
        put(slot, entity)
        put(slot + 4, i)
        put(slot + 8, slot + 20 if i < len(guards) else 0)
        put(entity, i | 7 << 16)
        u.mem_write(entity + 0x24c, struct.pack('<4I', *rect))
        spread(3, x, y, native.call(0x62c900, 0, 100000, xp, 5, 10))
    for x, y in cameras:
        spread(4, x, y, 8)
    patrol = native.call(0x5b8a70, 7, 0)
    region = native.call(0x5b8d10)
    effects = u.mem_read(world + 0x1c1104, 128 * 128 * 10)
    affected = sum(v[3] > 0 for v in struct.iter_unpack('<5h', effects))
    put(0xa028cc, 25)
    u.reg_write(UC_X86_REG_ESP, STACK + 0x8000)
    u.reg_write(UC_X86_REG_EDI, patrol)
    u.reg_write(UC_X86_REG_EAX, region)
    u.emu_start(0x606ce0, 0x606ceb, count=4)
    pc = u.reg_read(UC_X86_REG_EIP)
    if pc not in (0x606ceb, 0x606d06):
        raise AssertionError(hex(pc))
    result = (patrol, region, affected, pc == 0x606ceb)
    print(label, result)
    if result != expected:
        raise AssertionError((label, result, expected))

print('Game.exe', EXE_SHA256)
whole = (0, 0, 127, 127)
run('empty', [], [], 0, (0, 0, 0, False))
run('no patrol', [(whole, 20, 20, 0)], [], 40, (0, 7, 117, False))
run('camera clipped', [], [(0, 0)], 40, (0, 5, 81, False))
run('two cameras overlap', [], [(10, 10), (10, 10)], 34, (0, 25, 289, True))
run('full experience', [(whole, 12, 12, 100000)], [], 40, (0, 11, 181, False))
run('overlap', [((0, 0, 15, 17), 10, 10, 0)] * 2, [], 40, (18, 7, 117, True))
run('truncate twice', [((0, 0, 18, 14), 10, 10, 0)], [], 40, (17, 7, 117, False))
run('shared patrol and camera', [((0, 0, 15, 17), 10, 10, 0)], [(10, 10)], 40, (18, 18, 289, True))
run('half experience', [(whole, 20, 20, 50000)], [], 40, (0, 10, 165, False))
