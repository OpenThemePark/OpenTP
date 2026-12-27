"""Inc WaterLength. Use the existing SHA-bound native_path_search_x86_oracle helper.
Run with project/tools and the oracle's unicorn / pefile dependencies on PYTHONPATH.
Synthetic entity and track lists. No calls to the game or modifications to the executable.
"""
import struct
from native_path_search_x86_oracle import Native, EXE_SHA256, TILES, EXTRA, BUFFER, STACK
from unicorn.x86_const import UC_X86_REG_EAX, UC_X86_REG_ESP, UC_X86_REG_EIP

native = Native()
u = native.uc

def put(p, value):
    u.mem_write(p, struct.pack('<I', value))

def row(count, entity_type=3, field_7c=1, category=0, track_type=2, valid=True):
    return count, entity_type, field_7c, category, track_type, valid

def check(label, rides, expected):
    # The slot table at AA18B0 and the linked entity list starting at AA116C.
    put(0xaa116c, 0xaa18b0 + 20 if rides else 0)
    put(0xa09ac8 + 0x528, len(rides))
    put(0xa09ac8 + 0x938, 0)
    put(0xb8a278, 0x4a454647)
    put(0xb8a280, EXTRA)
    for i, (count, kind, value, category, track, valid) in enumerate(rides, 1):
        slot = 0xaa18b0 + i * 20
        entity = TILES + i * 0x1000
        config = entity + 0x400
        put(slot, entity)
        put(slot + 4, i)
        put(slot + 8, slot + 20 if i < len(rides) else 0)
        put(entity, i | kind << 16)
        put(entity + 0x16, 2000 + i)
        put(entity + 0x7c, value)
        put(entity + 0x30, i | (1 if valid else 2) << 8)
        put(0xa09ac8 + (i - 1) * 4, config)
        put(config, 2000 + i)
        put(config + 0x600, category)
        put(config + 0x14c, track)
        ride = EXTRA + i * 0xd0
        head = EXTRA + i * 0x10000
        put(ride, 1)
        put(ride + 0xbc, head if count else 0)
        for j in range(count):
            node = head + 0x28 * j
            put(node + 4, (8, 9, 10, 11, 12, 13, 14)[j % 7])
            put(node + 0x24, node + 0x28 if j + 1 < count else 0)

    put(BUFFER, 0)
    length = native.call(0x5b6fa0, BUFFER, 2)
    winner = struct.unpack('<H', u.mem_read(BUFFER, 2))[0]
    # Run the actual signed threshold branch. Stop before calling the award service.
    put(0xa028e0, 50)
    u.reg_write(UC_X86_REG_EAX, length)
    u.reg_write(UC_X86_REG_ESP, STACK + 0x8000)
    u.emu_start(0x606d79, 0x606d81, count=2)
    pc = u.reg_read(UC_X86_REG_EIP)
    assert pc in (0x606d81, 0x606dba), hex(pc)
    result = (length, winner, pc == 0x606d81)
    print(label, *result)
    assert result == expected, (label, result, expected)

print('Game.exe', EXE_SHA256)
check('empty park', [], (0, 0, False))
check('empty track', [row(0)], (0, 1, False))
check('stale handle', [row(61, valid=False)], (0, 1, False))
check('49', [row(49)], (49, 1, False))
check('50', [row(50)], (50, 1, True))
check('51', [row(51, field_7c=2)], (51, 1, True))
check('two tracks', [row(30), row(39)], (39, 2, False))
check('first maximum', [row(40), row(53), row(53), row(49)], (53, 2, True))
check('filters', [row(51, entity_type=4), row(52, field_7c=0), row(53, category=2),
                  row(54, track_type=3), row(55, track_type=1), row(49)], (49, 6, False))
