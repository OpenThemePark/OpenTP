"""Controlled Game.exe 89d340 -> 89d590 -> 89d8e0 -> [slot24] -> 8a51c0.
Blocks, entry identity, vtable selection and callback responses are fixtures.
No claim about production allocation, lock semantics or gameplay activation.
"""
import hashlib
import json
from pathlib import Path
import struct

import pefile
from unicorn import Uc, UC_ARCH_X86, UC_MODE_32, UC_HOOK_CODE
from unicorn.x86_const import UC_X86_REG_EAX as AX, UC_X86_REG_ECX as CX
from unicorn.x86_const import UC_X86_REG_ESP as SP, UC_X86_REG_EIP as IP

SHA = '6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7'
ROOT = Path(__file__).resolve().parents[1]
OWNER, FIRST, SECOND, SRC, LINK, CHILD = (0x2000000 + i * 0x3000 for i in range(6))
STACK, STOP, ENTER, LEAVE = 0x2020000, 0x2021000, 0x2021010, 0x2021020


def check(ok, detail):
    if not ok:
        raise ValueError(detail)


def words(*args):
    return struct.pack('<' + 'I' * len(args), *args)


def run(pe, name, key, slot, cell, flag, hit, mismatch=False, broken=False):
    u = Uc(UC_ARCH_X86, UC_MODE_32)
    u.mem_map(0, 4096)  # flat FS:0 exception chain
    u.mem_map(OWNER, 0x22000)
    for page in (0x89d000, 0x8a2000, 0x8a5000, 0x8ab000, 0x948000, 0xc64000, 0xc68000):
        u.mem_map(page, 4096)
        if page < 0xc00000:
            u.mem_write(page, pe.get_data(page - 0x400000, 4096))

    def get(addr):
        return int.from_bytes(u.mem_read(addr, 4), 'little')

    check(get(cell) == 0x8a51c0, 'PE slot changed')
    entry = (SECOND if slot >= 100 else FIRST) + 12 + (slot % 100) * 0x50
    triple = words(0x80000000, 0x12345678, 0xffffffff)
    u.mem_write(entry, b'\xa5' * 0x50)
    for addr, value in ((0, 0xfeedface), (0xc68f9c, ENTER), (0xc68f60, LEAVE),
                        (OWNER+0x1c, FIRST), (FIRST+8, 0 if broken else SECOND),
                        (entry, cell-0x24), (entry+0x2c, key ^ (0x10000 if mismatch else 0)),
                        (entry+0x30, flag), (entry+0x4c, LINK), (0xc64564, SRC),
                        (SRC+0x2c, 0x3fc00000), (LINK+0x18, CHILD if flag else 0),
                        (CHILD+0x4c, LINK+0x100)):
        u.mem_write(addr, words(value))
    u.mem_write(SRC, triple)
    u.mem_write(STACK, words(STOP, key, SRC))
    u.reg_write(SP, STACK)
    u.reg_write(CX, OWNER)
    before = bytearray(u.mem_read(OWNER, 0x12000))
    events = []
    # Model only stdcall lock imports and three thiscall boundaries, not lookup/dispatch.
    boundaries = {ENTER: 1, LEAVE: 1, 0x8a2790: 3, 0x8a27b0: 1, 0x8abe50: 0}

    def trace(cpu, pc, size, data):
        sp = cpu.reg_read(SP)
        if pc == 0x8a51c0:
            events.append(('slot', cpu.reg_read(CX), get(sp+4), get(sp+8)))
        if pc in boundaries:
            n = boundaries[pc]
            args = [get(sp+4+i*4) for i in range(n)]
            events.append((hex(pc), None if pc in (ENTER, LEAVE) else cpu.reg_read(CX), *args))
            cpu.reg_write(AX, 0xdeadbeef)
            cpu.reg_write(SP, sp+4+n*4)
            cpu.reg_write(IP, get(sp))

    u.hook_add(UC_HOOK_CODE, trace)
    u.emu_start(0x89d340, STOP, count=500)
    expected: list[tuple] = [(hex(a), None, OWNER+4) for a in (ENTER, LEAVE)] if key else []
    if hit:
        expected.append(('slot', entry, STACK+4, SRC))
        if flag:
            expected.extend([('0x8a2790', entry+16, 0, 1, 0), ('0x8abe50', CHILD)])
        else:
            expected.append(('0x8a27b0', entry+16, 0x3fc00000))
        offset = entry-OWNER+16
        before[offset:offset+12] = triple
    check(events == expected, (name, events, expected))
    check(u.mem_read(OWNER, len(before)) == before, (name, 'fixture image'))
    check((u.reg_read(IP), u.reg_read(SP), get(0)) == (STOP, STACK+12, 0xfeedface), name)
    result = (u.reg_read(AX), get(STACK+4))
    check(result == ((key, 0) if hit else (0, key)), (name, result))
    return dict(case=name, cell=hex(cell), result=result, calls=events)


def main():
    raw = (ROOT / 'OGData/Game.exe').read_bytes()
    check(hashlib.sha256(raw).hexdigest() == SHA, 'unexpected Game.exe')
    pe = pefile.PE(data=raw, fast_load=True)
    a, b = 0x948cdc, 0x948d8c
    cases = [run(pe, 'last-first-block', 99, 99, a, 0, True),
             run(pe, 'first-second-block', 0x80000064, 100, b, 8, True),
             run(pe, 'same-low16-wrong-key', 0x80000064, 100, b, 8, False, mismatch=True),
             run(pe, 'missing-link', 100, 100, a, 0, False, broken=True),
             run(pe, 'zero-key', 0, 0, a, 0, False)]
    print(json.dumps(dict(sha256=SHA, cases=cases), sort_keys=True))


if __name__ == '__main__':
    main()
