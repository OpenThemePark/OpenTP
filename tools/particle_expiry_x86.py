"""Original 0065b140/0065b610, synthetic list. No spawn; --survivors runs full deterministic passes."""
import hashlib
import json
from pathlib import Path
import struct
import argparse

import pefile
import unicorn as u
from unicorn.x86_const import UC_X86_REG_EIP, UC_X86_REG_ESP
from decompilation_progress import EXPECTED_SHA256

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument('binary', nargs='?', default='OGData/Game.exe', type=Path)
modes = parser.add_mutually_exclusive_group()
modes.add_argument('--survivors', action='store_true')
modes.add_argument('--bounds', action='store_true')
modes.add_argument('--rng', action='store_true')
args = parser.parse_args()
full_pass = args.survivors or args.bounds or args.rng
raw = args.binary.read_bytes()
if hashlib.sha256(raw).hexdigest() != EXPECTED_SHA256:
    raise ValueError('wrong Game.exe')
pe = pefile.PE(data=raw, fast_load=True)
CODE, DATA, POOL, STACK = 0x65b000, 0xae9000, 0x2000000, 0x3000000
OWNER = 0xae9b34 + 3 * 0x140
END = CODE + 0xff0


def case(values, disabled=False, initial=1, scale=123, seed="empty", gate=0, random_state=0, mode=1, increments=(7, 0, -13), span=11):
    m = u.Uc(u.UC_ARCH_X86, u.UC_MODE_32)
    m.mem_map(CODE, 4096, u.UC_PROT_READ | u.UC_PROT_EXEC)
    m.mem_write(CODE, pe.get_data(CODE - pe.OPTIONAL_HEADER.ImageBase, 4096))
    regions = [(DATA, 0xb000), (POOL, 4096)]
    for base, size in regions + [(STACK, 4096)]:
        m.mem_map(base, size, u.UC_PROT_READ | u.UC_PROT_WRITE)
    m.mem_write(POOL, b'\xa5' * 4096)

    def put(addr, val, width=2):
        m.mem_write(addr, (val % (1 << (width * 8))).to_bytes(width, 'little'))

    slots = [5, 2, 8][:len(values)]
    put(0xaf3954, 3)
    put(0xae9b30, POOL, 4)
    put(0xae9b08, len(slots), 4)
    put(0xaf395c, 11)
    put(OWNER + 2, int(disabled))
    put(OWNER + 6, slots[0])
    put(OWNER + 8, len(slots))
    put(OWNER + 0x98, -1, 4)
    put(OWNER + 0xd0, -1)
    low, high = -(1 << 31), (1 << 31) - 1
    extrema = [high]*3 + [low]*3 if seed != 'mixed' else [10, 250, -900, 600, 150, -500]
    if args.bounds:
        m.mem_write(OWNER + 0x128, struct.pack('<6i', *extrema))
    if full_pass:
        put(OWNER + 5, gate if args.bounds else 1, 1)
        put(OWNER + 0x80, 3, 4)
        put(OWNER + 0x74, scale)
        put(OWNER + 0xd8, 0x1234abcd, 4)
    if args.rng:
        put(0xae9b18, random_state, 4)
        put(OWNER + 0x58, mode, 4)
        put(OWNER + 0xbe, -4)
        put(OWNER + 0xc6, -4+span)
        put(OWNER + 0x6f, 1, 1)
        for axis, bound in enumerate(increments):
            put(OWNER + 0x84 + 4*axis, bound, 4)
        for idx in range(16):
            put(OWNER + 0xd8 + 4*idx, 0x90000000+idx, 4)
    for i, slot in enumerate(slots):
        p = POOL + slot * 52
        put(p + 0x20, values[i], 4)
        put(p + 0x24, initial)
        if full_pass:
            pos = (high, low, -300) if seed == 'wrap' else (100+slot, 200, -300)
            m.mem_write(p, struct.pack('<6i', *pos, -7, 11, 17))
        put(p + 0x26, 3)
        put(p + 0x30, slots[i+1] if i+1 < len(slots) else -1)
        put(p + 0x32, slots[i-1] if i else -1)
    images = {a: bytearray(m.mem_read(a, n)) for a, n in regions}
    sp = STACK + 0xf00
    put(sp, END, 4)
    m.reg_write(UC_X86_REG_ESP, sp)
    unlinks = []
    calls = []

    def trace(cpu, addr, size, context):
        if addr in (0x65b570, 0x65b5c0):
            bound, = struct.unpack('<i', cpu.mem_read(cpu.reg_read(UC_X86_REG_ESP)+4, 4))
            prior, = struct.unpack('<I', cpu.mem_read(0xae9b18, 4))
            calls.append([hex(addr), bound, prior])
        if addr == 0x65b610:
            unlinks.append(list(struct.unpack('<II', cpu.mem_read(cpu.reg_read(UC_X86_REG_ESP)+4, 8))))

    m.hook_add(u.UC_HOOK_CODE, trace)
    # Stop at the first survivor, before unrelated update logic.
    if not full_pass:
        m.hook_add(u.UC_HOOK_CODE, lambda cpu, *_: cpu.emu_stop(), begin=0x65b20a, end=0x65b20a)
    m.emu_start(0x65b140, END, count=2000)
    stop = m.reg_read(UC_X86_REG_EIP)

    def expect(addr, value, width=2):
        base = POOL if addr >= POOL else DATA
        images[base][addr-base:addr-base+width] = (value % (1 << (8*width))).to_bytes(width, 'little')

    state = random_state
    expected_calls = []

    def draw(bound, masked):
        nonlocal state
        expected_calls.append(['0x65b5c0' if masked else '0x65b570', bound, state])
        if bound == 0:
            return 0
        state = (214013 * state + 0x269ec3) & 0xffffffff
        expect(0xae9b18, state, 4)
        word = state >> 16
        if masked:
            word &= 0x7fff
        elif word >= 0x8000:
            word -= 0x10000
        return (-1 if word < 0 else 1) * (abs(word) % abs(bound))

    survivors = []
    expired = []
    free = 11
    expected_stop = END
    if not disabled:
        for i, slot in enumerate(slots):
            p = POOL + slot * 52
            after = (values[i] - 1) & 0xffffffff
            expect(p + 0x20, after, 4)
            if not after & 0x80000000:
                if not full_pass:
                    expected_stop = 0x65b20a
                    break
                survivors.append(slot)
                if args.bounds and not gate:
                    radius = (abs(scale) // 1024) * (-1 if scale < 0 else 1)
                    coords = (high, low, -300) if seed == 'wrap' else (100+slot, 200, -300)
                    if initial == 1:
                        coords = (93+slot, 208, -283)
                    for axis, value in enumerate(coords):
                        for index, delta, select in ((axis, -radius, min), (axis+3, radius, max)):
                            signed = ((value + delta - low) & 0xffffffff) + low
                            extrema[index] = select(extrema[index], signed)
                            expect(OWNER + 0x128 + index*4, extrema[index], 4)
                vx, vy, vz = -7, 8, 17
                if args.rng:
                    if mode & 1:
                        expect(p + 0x18, 0x90000000 + draw(16, True), 4)
                    elif not mode:
                        expect(p + 0x18, 0x90000000, 4)
                    expect(p + 0x2e, 0xa5a5 - 4 + (draw(span, True) if span else 0))
                    dx, dy, dz = (draw(bound, False) for bound in increments)
                    vx, vy, vz = vx+dx, vy+dy, vz+dz
                    expect(p + 0xc, vx, 4)
                    expect(p + 0x14, vz, 4)
                else:
                    expect(p + 0x18, 0x1234abcd, 4)
                expect(p + 0x10, vy, 4)
                expect(p + 0x28, scale)
                expect(p + 0x2c, 0)
                if initial == 2:
                    expect(p + 0x24, 1)
                else:
                    expect(p, 100+slot+vx, 4)
                    expect(p+4, 200+vy, 4)
                    expect(p+8, -300+vz, 4)
                continue
            expired.append([slot, 3])
            nxt = slots[i+1] if i+1 < len(slots) else -1
            prev = survivors[-1] if survivors else -1
            if prev < 0:
                expect(OWNER + 6, nxt)
            else:
                expect(POOL + prev*52 + 0x30, nxt)
            expect(OWNER + 8, len(slots)-len(expired))
            expect(0xae9b08, len(slots)-len(expired), 4)
            if nxt >= 0:
                expect(POOL + nxt*52 + 0x32, prev)
            expect(p + 0x24, 0)
            expect(p + 0x30, free)
            expect(p + 0x32, -1)
            free = slot
            expect(0xaf395c, free)
    if calls != expected_calls:
        raise ValueError((calls, expected_calls))
    if stop != expected_stop or unlinks != expired or (stop == END and m.reg_read(UC_X86_REG_ESP) != sp+4):
        raise ValueError((values, hex(stop), unlinks))
    digest = hashlib.sha256()
    for base, expected in images.items():
        actual = m.mem_read(base, len(expected))
        if actual != expected:
            raise ValueError((values, hex(base + next(i for i,v in enumerate(actual) if expected[i]!=v))))
        digest.update(actual)
    result = dict(values=values, disabled=disabled, unlinks=unlinks, stop=hex(stop), data_pool_sha256=digest.hexdigest())


    if full_pass:
        result.update(initial=initial, live=survivors, free_head=free,
                      records=[bytes(m.mem_read(POOL + i*52, 52)).hex() for i in slots])
    if args.bounds:
        result.update(scale=scale, seed=seed, gate=gate,
                      extrema=struct.unpack('<6i', m.mem_read(OWNER+0x128, 24)))
    if args.rng:
        result.update(seed=random_state, mode=mode, increments=increments, span=span,
                      calls=calls, final_state=struct.unpack('<I', m.mem_read(0xae9b18, 4))[0])
    return result


if args.rng:
    cases = [case([1, 0, 3], random_state=s, mode=mode, span=span)
             for s in (0, 0x80000000, 0xffffffff) for mode in (0, 1, 2, 3) for span in (-11, 0, 11)]
    cases += [case([1, 2, 3], initial=2, random_state=42, increments=(17, -31, 5)),
              case([1], random_state=42, mode=2, span=0, increments=(0, 0, 0)),
              case([0, 0, 0], random_state=42)]
elif args.bounds:
    cases = [case([1, 0, 3], initial=state, scale=s)
             for state in (1, 2) for s in (-32768, -1025, -1024, -1023, 0, 1023, 1024, 1025, 32767)]
    cases.extend([case([1], initial=2, scale=1024, seed='wrap'),
                  case([1], initial=2, scale=-1024, seed='wrap'),
                  case([1, 2, 0], scale=2048, seed='mixed'),
                  case([1, 0, 3], scale=2048, seed='mixed', gate=1),
                  case([0, 0, 0], scale=2048)])
elif args.survivors:
    cases = [case(v, initial=state) for state in (1, 2)
             for v in ([1, 0, 3], [0, 1, 2], [1, 2, 0], [1, 0, 0], [1, 2, 3])]
else:
    cases = [case(v) for v in ([0], [1], [-1], [-2147483648], [0, 0, 0], [0, 1, 0])]
    cases.append(case([0, 0], True))
print(json.dumps(dict(binary=EXPECTED_SHA256, unicorn=u.__version__, cases=cases), indent=2))
