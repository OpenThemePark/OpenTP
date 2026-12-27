"""Run with the existing native_path_search_x86_oracle helper on PYTHONPATH.
Synthetic rail samples and object table. Executes the original 0047e5c0 loop,
004809c0 result writes, 005b7210 park scan and 00606c07 threshold branch.
Geometry baking and the award service are outside this isolated oracle.
"""
import struct
from native_path_search_x86_oracle import Native, EXE_SHA256, TILES, EXTRA, BUFFER, STACK, STOP
from unicorn.x86_const import UC_X86_REG_EAX, UC_X86_REG_EIP, UC_X86_REG_ESP, UC_X86_REG_FPCW

native = Native()
u = native.uc
sp = STACK + 0x8000
def put(addr, *values, fmt=None):
    u.mem_write(addr, struct.pack('<' + (fmt or 'I'*len(values)), *values))
def read(addr, fmt='I'):
    return struct.unpack('<'+fmt, u.mem_read(addr, struct.calcsize('<'+fmt)))[0]

def measure(ys):
    assert len(ys) >= 2
    ride, definition, sample, brace, piece = EXTRA, EXTRA+0x1000, EXTRA+0x2000, EXTRA+0x3000, EXTRA+0x4000
    u.mem_write(ride, bytes(0x5000))
    put(ride+4, definition)
    put(ride+0x10, 23)
    put(ride+0x34, 110, fmt='f')
    put(ride+0x58, brace)
    put(ride+0x9c, sample)
    put(ride+0xa4, len(ys), len(ys)-1, 3, fmt='Iff')
    put(definition+0x24, 1.5, 1, 1, fmt='fff')
    put(definition+0x44, 5, fmt='f')
    put(brace+0xfc, 1)
    put(brace+0x10, piece)
    for i, y in enumerate(ys):
        s = sample + 0x38*i
        put(s+4, 600 + i*3, y, 400, fmt='fff')
        put(s+0x2c, brace)
    put(sp, STOP, ride)
    u.reg_write(UC_X86_REG_ESP, sp)
    u.reg_write(UC_X86_REG_FPCW, 0x027f)
    u.emu_start(0x47e5c0, 0x47ebf4, count=50000)
    assert u.reg_read(UC_X86_REG_EIP) == 0x47ebf4
    peak = read(ride+0x110, 'f')

    # A single type-3 attraction with an active, completed track.
    slot, entity, config = 0xaa18b0+20, TILES+0x1000, TILES+0x2000
    put(0xaa116c, slot)
    put(slot, entity, 1, 0)
    put(entity, 1 | (3<<16))
    put(entity+0x16, 3180)
    put(entity+0x28, 23)
    put(entity+0x3f, 1, 1, fmt='BB')
    put(entity+0x7c, 1)
    put(0xa09ac8, config)
    put(0xa09ac8+0x528, 1)
    put(0xa09ac8+0x938, 0)
    put(config, 3180)
    put(config+0x14c, 3)
    put(0xa14c28, ride)
    result = native.call(0x5b7210, BUFFER, 0)
    assert read(BUFFER, 'H') == 1
    put(0xa028bc, 110)
    u.reg_write(UC_X86_REG_EAX, result)
    u.reg_write(UC_X86_REG_ESP, sp)
    u.emu_start(0x606c07, 0x606c0f, count=2)
    pc = u.reg_read(UC_X86_REG_EIP)
    assert pc in (0x606c0f, 0x606c2a), hex(pc)
    return peak, result, pc == 0x606c0f

print('Game.exe', EXE_SHA256)
for label, ys, expected in [
    ('endpoints only', [128, 128], (0, 0, False)),
    ('underground', [128, -1, -2, 128], (0, 0, False)),
    ('first and last excluded', [119, 43, 42, 130], (43, 43, False)),
    ('below', [0, 109.99999237060547, 0], (109.99999237060547, 109, False)),
    ('exact', [10, 110, 30], (110, 110, True)),
    ('above', [0, 110.75, 4], (110.75, 110, True)),
    ('absolute, not range', [109, 110.25, 110.5, 110.25, 109], (110.5, 110, True)),
    ('last interior', [0, 1, 2, 111.125, 0], (111.125, 111, True)),
    ('equal peaks', [0, 111, 111, 0], (111, 111, True)),
]:
    actual = measure(ys)
    print(label, ys, actual)
    assert actual == expected
