"""Original particle survivor prefix, through 0065b2bd only. Synthetic inputs."""
import hashlib
import json
from pathlib import Path
import struct
import sys

import pefile
import unicorn as u
from unicorn.x86_const import UC_X86_REG_EIP, UC_X86_REG_ESP
from decompilation_progress import EXPECTED_SHA256

raw = Path(sys.argv[1] if len(sys.argv) > 1 else 'OGData/Game.exe').read_bytes()
if hashlib.sha256(raw).hexdigest() != EXPECTED_SHA256:
    raise ValueError('wrong Game.exe')
pe = pefile.PE(data=raw, fast_load=True)
CODE, DATA, POOL, STACK = 0x65b000, 0xae9000, 0x2000000, 0x3000000
OWNER, P = 0xae9b34 + 3*320, POOL + 5*52
END = 0x65b2c1


def signed32(v):
    return (v + 2**31) % 2**32 - 2**31


def probe(t, divisor, gate=1, mode=0, count=7, start=-301, end=701):
    m = u.Uc(u.UC_ARCH_X86, u.UC_MODE_32)
    m.mem_map(CODE, 4096, u.UC_PROT_READ | u.UC_PROT_EXEC)
    m.mem_write(CODE, pe.get_data(CODE - pe.OPTIONAL_HEADER.ImageBase, 4096))
    regions = [(DATA, 0xb000), (POOL, 4096)]
    for base, size in regions + [(STACK, 4096)]:
        m.mem_map(base, size, u.UC_PROT_READ | u.UC_PROT_WRITE)
    m.mem_write(POOL, b'\xa5'*4096)
    m.reg_write(UC_X86_REG_ESP, STACK+0xf00)

    def put(a, v, n=2):
        m.mem_write(a, (v % (1 << (8*n))).to_bytes(n, 'little'))

    put(0xaf3954, 3)
    put(0xae9b30, POOL, 4)
    put(OWNER+6, 5)
    put(OWNER+0xd0, -1)
    put(OWNER+0x58, mode, 4)
    put(OWNER+0x78, gate, 4)
    put(OWNER+0x96, count)
    put(OWNER+0x74, start)
    put(OWNER+0xa6, end)
    for i in range(16):
        put(OWNER+0xd8+i*4, 0xabc00000+i, 4)
    put(P+0x20, t+1, 4)
    put(P+0x1c, divisor, 4)
    put(P+0x26, 3)
    put(P+0x30, -1)
    before = {base: bytearray(m.mem_read(base, size)) for base, size in regions}
    faults, visits = [], []

    def interrupt(cpu, number, _):
        faults.append((number, cpu.reg_read(UC_X86_REG_EIP)))
        cpu.emu_stop()

    def trace(cpu, pc, size, _):
        if pc in (0x65b24e, 0x65b27a, 0x65b2b2):
            visits.append(pc)

    m.hook_add(u.UC_HOOK_INTR, interrupt)
    m.hook_add(u.UC_HOOK_CODE, trace)
    m.emu_start(0x65b140, END, count=500)
    expected_visits = []

    def divide(pc, product):
        expected_visits.append(pc)
        num = signed32(product)
        if not divisor or (num == -2**31 and divisor == -1):
            raise ZeroDivisionError(pc)
        return (abs(num)//abs(divisor)) * (-1 if (num < 0) != (divisor < 0) else 1)

    def expect(offset, value, width=2):
        pos = P - POOL + offset
        before[POOL][pos:pos+width] = (value % (1 << (8*width))).to_bytes(width, 'little')

    expect(0x20, t, 4)
    expected_faults = []
    try:
        if mode == 0:
            index = divide(0x65b24e, 15*t) if gate > 0 else 0
            if not 0 <= index < 16:
                raise ValueError('outside admitted table')
            expect(0x18, 0xabc00000+index, 4)
        frame = (count - 1 - divide(0x65b27a, (count-1)*t)) & 65535 if count else 0
        expect(0x2c, frame if frame < count else 0)
        expect(0x28, end + divide(0x65b2b2, (start-end)*t) if gate > 0 else start)
    except ZeroDivisionError as exc:
        expected_faults.append((0, exc.args[0]))
    stop = m.reg_read(UC_X86_REG_EIP)
    if visits != expected_visits or faults != expected_faults or stop != (faults[0][1] if faults else END):
        raise ValueError((t, divisor, visits, faults, hex(stop)))
    for base, expected in before.items():
        if m.mem_read(base, len(expected)) != expected:
            raise ValueError((t, divisor, hex(base), hex(stop)))
    record = bytes(m.mem_read(P, 52))
    return dict(inputs=[t+1, divisor, gate, mode, count, start, end],
                idiv=[hex(pc) for pc in visits], fault=bool(faults), stop=hex(stop), record=record.hex())


cases = [probe(t, 7) for t in (0, 1, 3, 6, 7)]
cases.extend([probe(3, 7, gate=-1), probe(3, 0, gate=0, count=0),
              probe(3, -7, mode=2), probe(3, 0), probe(3, 0, mode=2),
              probe(3, 0, mode=2, count=0), probe(65536, -1, mode=2, count=0, start=-32768, end=0),
              probe(65536, 11, mode=2, count=0, start=32767, end=-32768),
              probe(131072, -1, mode=2, count=16385)])
print(json.dumps(dict(binary=EXPECTED_SHA256, unicorn=u.__version__, cases=cases), indent=2))
