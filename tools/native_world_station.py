"""tp.exe World FR, Jungle gokarts (SAM 1150, -4, WhichTrackType 1).

Set E to tp.exe. Execute the placement and lookup instructions on a synthetic
map, with no player state. Stop at each call that applies the type to the next
tile rather than invoking the economy and renderer. The separate lookups and
edge masks run unmodified. These checks cover no slopes or crossings.
"""
import hashlib
import os
from pathlib import Path
import struct
import pefile
from unicorn import Uc, UC_ARCH_X86, UC_MODE_32
from unicorn.x86_const import (UC_X86_REG_EAX as AX, UC_X86_REG_EDI as DI,
                               UC_X86_REG_ESI as SI, UC_X86_REG_EBP as BP,
                               UC_X86_REG_EIP as IP, UC_X86_REG_ESP as SP,
                               UC_X86_REG_ECX as CX, UC_X86_REG_EDX as DX, UC_X86_REG_EBX as BX)

exe = Path(os.environ['E']).read_bytes()
sha = hashlib.sha256(exe).hexdigest()
assert sha == 'd0399acfc1bcbdcbe5836814b19e386486bfa06f057646ae7821bc25e9927ac9'
u = Uc(UC_ARCH_X86, UC_MODE_32)
u.mem_map(0x400000, 0xc00000)
for segment in pefile.PE(data=exe, fast_load=True).sections:
    u.mem_write(0x400000 + segment.VirtualAddress, segment.get_data())

u.mem_map(0, 0x1000)  # fs:[0] for the MSVC exception frame
obj, stack, world, lower = 0x2000000, 0x2008000, 0x2100000, 0x2400000
u.mem_map(obj, 0x600000)


def put(at, value, fmt='I'):
    u.mem_write(at, struct.pack('<' + fmt, value))


def get(at, fmt='I'):
    return struct.unpack('<' + fmt, u.mem_read(at, struct.calcsize('<' + fmt)))[0]


def run(start, until):
    u.emu_start(start, until, count=1000)
    assert u.reg_read(IP) == until, hex(u.reg_read(IP))


def index(x, y):
    return 1 + x + 128 * y


def upper(tile):
    return world + 40 * (0x6cde + tile)


put(0x7cf83c, world)
put(0x80239c, world)
put(0x8023a0, lower)
put(0x8186ac, obj)
put(0x81ecac, 1)
put(0x8187f8, 0)
put(0x81b4cc, 0, 'B')
put(obj + 2, 3, 'B')
put(obj + 5, 40, 'B')
put(obj + 7, 40, 'B')
owner = index(40, 40)
put(upper(owner), owner, 'H')
put(0x8186c4, upper(owner))
put(lower + (owner - 1) * 68 + 0x24, 7, 'H')
put(0x7cfb90, obj)
put(0x7cfb90 + 7 * 20, obj)
put(obj + 0x28, 0x2009000)

# Static direction constructors, stopping before atexit registration.
for start, stop in ((0x4d9b00, 0x4d9b19), (0x4d9b50, 0x4d9b64), (0x4d9b90, 0x4d9ba9)):
    u.reg_write(SP, stack)
    run(start, stop)

for degrees, expected in ((0, (44,41,38,41,4)), (90, (41,35,41,41,1)),
                          (180, (35,38,41,38,64)), (270, (38,44,38,38,16))):
    put(obj + 0x10, degrees)
    u.reg_write(SP, stack)
    run(0x5251bb, 0x525259)
    assert get(0x818698, 'H') == owner
    actual = (*struct.unpack('<4i', u.mem_read(0x7639e0, 16)), get(0x818c50, 'B'))
    assert actual == expected, actual
    x, y, rx, ry, direction = actual
    first = index(x - (x - rx) // 6 * 4, y - (y - ry) // 6 * 4)
    root = upper(first)
    put(root, first, 'H')
    put(root + 8, 0xd)
    put(root + 0x10, 0, 'H')
    u.reg_write(SP, stack)
    u.reg_write(BP, root)
    put(stack + 0x14, root)
    children = []
    for start, stop, delta in ((0x53880a, 0x53889d, 128),
                               (0x5388a2, 0x5388ca, 1),
                               (0x5388cf, 0x5388fb, 129)):
        run(start, stop)
        assert get(root + 0x10, 'H') == owner
        child = u.reg_read(CX)
        assert child == upper(first + delta)
        assert get(child + 0x10, 'H') == first
        assert get(u.reg_read(SP)) == 0xc
        # The skipped thiscall 00538fc0 would set type and pop four bytes.
        put(child + 8, 0xc)
        put(child, first + delta, 'H')
        u.reg_write(SP, u.reg_read(SP) + 4)
        children.append(child)
    for position in [root, *children]:
        u.reg_write(SP, stack)
        run(0x52a970, 0x52aa11)
        assert u.reg_read(SI) == root
        # Enter the shared follower/root resolution branch with any of the four tiles.
        u.reg_write(SI, position)
        run(0x52aa11, 0x52aaab)
        assert u.reg_read(SI) == root and u.reg_read(DX) == obj
        assert u.reg_read(AX) == get(obj + 0x28)
    print(f'{degrees:3}° forward=({x},{y}) return=({rx},{ry}) dir={direction} first={first} owner={owner} cells=4')

# Same location, same type. Check that the north edge is not forged across
# two adjacent but distinct stations, and that a full section stays closed.
here, north = upper(index(60, 60)), upper(index(60, 58))
for station, mask, accepted in ((owner, 0, True), (owner, 4, True), (0, 0, True),
                                (owner + 1, 0, False), (owner, 5, False)):
    u.reg_write(SP, stack)
    u.reg_write(SI, here)
    u.reg_write(DI, north)
    put(stack + 0x1c, 0xb)
    put(here + 8, 0xb)
    put(here + 0xc, 0, 'B')
    put(north + 8, 0xb)
    put(north + 0xc, mask, 'B')
    put(north + 0x10, station, 'H')
    run(0x5353ba, 0x5353f5)
    assert get(here + 0xc, 'B') == int(accepted)
    assert get(north + 0xc, 'B') == (mask | (16 if accepted else 0))
    print(f'neighbour owner={station} mask={mask} connected={accepted}')

# Repeat the exact 24-section route of test_world_kart.gd. Validation mode
# runs the full closure check with no pool allocation or graphics calls.
for start, stop in ((0x4d9a60, 0x4d9a79), (0x4d9c30, 0x4d9c49)):
    u.reg_write(SP, stack)
    run(start, stop)

put(obj + 5, 81, 'B')
put(obj + 7, 18, 'B')
put(obj + 0x10, 90)
owner = index(81, 18)
put(upper(owner), owner, 'H')
put(lower + (owner - 1) * 68 + 0x24, 7, 'H')
put(0x8186c4, upper(owner))
u.reg_write(SP, stack)
run(0x5251bb, 0x525259)
route = ([(82, y) for y in range(17, 6, -2)] + [(x, 7) for x in range(84, 91, 2)] +
         [(90, y) for y in range(9, 24, 2)] + [(x, 23) for x in range(88, 81, -2)] +
         [(82, 21), (82, 19)])


def edge(a, b):
    return {(0, -2): 1, (2, 0): 4, (0, 2): 16, (-2, 0): 64}[b[0] - a[0], b[1] - a[1]]


def closed():
    u.reg_write(SP, stack)
    put(stack, 0x880000)
    put(stack + 4, 1)
    u.emu_start(0x52a970, 0x880000, count=100000)
    assert u.reg_read(IP) == 0x880000, hex(u.reg_read(IP))
    return u.reg_read(AX)


for i, xy in enumerate(route):
    at = upper(index(*xy))
    put(at, index(*xy), 'H')
    put(at + 8, 0xd if i < 2 else 0xb)
    put(at + 12, edge(xy, route[i - 1]) | edge(xy, route[(i + 1) % len(route)]))
    put(at + 16, owner, 'H')

assert len(route) == 24 and closed() == 1
bend = upper(index(82, 7)) + 12
assert get(bend, 'B') == 0x14
put(bend, 0x10, 'B')
assert closed() == 0
print('90° anchor=(81,18) sections=24 closed=1 missing east edge at (82,7)=0')

# The statistics path takes a linked section list. A synthetic handle and
# the same 24 flat section types are sufficient to test it independently.
ride, nodes = obj + 0xa000, obj + 0xb000
put(0x877b58, 0x4a454647)
put(0x877b60, ride)
put(ride, 1)
put(ride + 0xbc, nodes)
types = [0x1000a] * 2 + [10] * 3 + [8] + [9] * 3 + [7] + [10] * 7 + [6] + [9] * 3 + [5, 10, 10]
assert len(types) == len(route)
for i, kind in enumerate(types):
    node = nodes + i * 0x28
    put(node + 4, kind)
    put(node + 0x24, node + 0x28 if i + 1 < len(types) else 0)
u.reg_write(SP, stack)
u.reg_write(AX, 0x100)
u.reg_write(BX, 80)  # UsageInfo.ExcitementLevel in Jungle GoKarts.sam
u.reg_write(BP, 0)
run(0x4e06d4, 0x4e06fe)
assert u.reg_read(AX) == 24
assert (get(stack + 0x14), get(stack + 0x10), get(stack + 0x30)) == (4, 7, 0)
run(0x4e06fe, 0x4e075e)
assert get(stack + 0x30) == 63
print('World ride 1150 bends=4 longest=7 crossings=0 level=80 base excitement=63')

# World Standard.sam Costs.KartTrackCell=400. Execute the tuning assignment,
# charge selection, balance gate and account update, skipping the visual work.
account, stats = obj + 0xd000, obj + 0x10000
put(world + 0x1da726, 8, 'H')
put(world + 0x1da720, 9, 'H')
put(0x7cfb90 + 8 * 20, account)
put(0x7cfb90 + 9 * 20, stats)
put(account + 0x114, 1)
put(0x785604, 400)
put(0x785a2c, 0)
u.reg_write(SP, stack - 4)
run(0x4081ac, 0x4081bb)
for kind, preview, balance, expected in ((11, 0, 400, 400), (11, 0, 399, None),
                                          (11, 1, 0, 0), (12, 0, 0, 0), (13, 0, 0, 0)):
    put(0x8186d4, preview, 'B')
    put(account + 0xc, balance)
    u.reg_write(SP, stack)
    u.reg_write(CX, upper(index(82, 13)))
    put(stack + 4, kind)
    run(0x538fc0, 0x539003)
    if expected is None:
        run(0x539044, 0x539080)
        assert get(account + 0xc) == balance
    else:
        run(0x539044, 0x53908c)
        run(0x5391ba, 0x5391e3)
        assert balance - get(account + 0xc) == expected
print('400 accepted, 399 refused, preview=0, linked tile=0, station section=0')
