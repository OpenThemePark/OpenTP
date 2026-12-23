#!/usr/bin/env python3
"""Bounded original-instruction probe; engine/stream callbacks are synthetic.

REA dossier: person-replay-stream-night-20261215-evidence-r2/replay-open.json.
No managed port, real stream semantics, scheduler execution or visual claim.
"""
import hashlib
import json
from pathlib import Path
import struct
from importlib.metadata import version
import pefile
from unicorn import Uc, UC_ARCH_X86, UC_MODE_32, UC_HOOK_CODE
from unicorn.x86_const import UC_X86_REG_EAX, UC_X86_REG_ECX, UC_X86_REG_ESP, UC_X86_REG_EIP

ROOT = Path(__file__).resolve().parents[1]
SHA = '6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7'
OWNER, ENTITY, VT = 0x2000000, 0x2001000, 0x2002000
STACK, STOP, VIRTUAL = 0x3000000, 0x2003000, 0x2003100


def require(ok, message):
    if not ok:
        raise RuntimeError(message)


def run(image, base, active, mode, companion_flag):
    u = Uc(UC_ARCH_X86, UC_MODE_32)
    u.mem_map(base, (len(image) + 4095) & ~4095)
    u.mem_write(base, image)
    u.mem_map(OWNER, 0x4000)
    u.mem_map(STACK, 0x10000)
    def put(addr, value):
        u.mem_write(addr, struct.pack('<I', value & 0xffffffff))
    def get(addr):
        return struct.unpack('<I', u.mem_read(addr, 4))[0]
    u.mem_write(OWNER, bytes([0xa5]) * 0x440)
    u.mem_write(ENTITY, bytes([0x5a]) * 0x200)
    for offset in (0x0c, 0x14, 0x1c):
        put(OWNER + offset, VT)
    put(VT + 0x10, VIRTUAL)
    put(OWNER + 4, companion_flag)
    put(OWNER + 0x24, active)
    put(OWNER + 0x28, 0xdeadbeef)
    initial = bytes(u.mem_read(OWNER, 0x440))
    entity_initial = bytes(u.mem_read(ENTITY, 0x200))
    sp = STACK + 0x8000
    put(sp, STOP)
    put(sp + 4, mode)
    u.reg_write(UC_X86_REG_ESP, sp)
    u.reg_write(UC_X86_REG_ECX, OWNER)
    calls = []
    boundaries = {0x40ae2a: ('entity-getter', 0), 0x403e45: ('diagnostic', 0),
                  0x40832d: ('replay-tick', 0), VIRTUAL: ('virtual-slot-10', 8)}
    def hook(uc, address, size, data):
        if address == STOP:
            uc.emu_stop()
            return
        if address not in boundaries:
            return
        name, cleanup = boundaries[address]
        esp = uc.reg_read(UC_X86_REG_ESP)
        row = {'name': name}
        if address == VIRTUAL:
            row.update(owner_offset=uc.reg_read(UC_X86_REG_ECX) - OWNER,
                       args=[get(esp + 4), get(esp + 8)])
        if address == 0x40832d:
            require(uc.reg_read(UC_X86_REG_ECX) == OWNER, 'tick receiver')
        calls.append(row)
        uc.reg_write(UC_X86_REG_EAX, ENTITY if address == 0x40ae2a else 0)
        uc.reg_write(UC_X86_REG_EIP, get(esp))
        uc.reg_write(UC_X86_REG_ESP, esp + 4 + cleanup)
    u.hook_add(UC_HOOK_CODE, hook)
    u.emu_start(0x41d800, STOP + 1, count=1000)
    require(u.reg_read(UC_X86_REG_EIP) == STOP, 'did not return')
    require(u.reg_read(UC_X86_REG_ESP) == sp + 8, 'RET 4 cleanup')
    expected_owner = bytearray(initial)
    expected_entity = bytearray(entity_initial)
    expected_calls = []
    if active == 0:
        struct.pack_into('<II', expected_owner, 0x24, 1, mode)
        struct.pack_into('<I', expected_entity, 0x11c, 0)
        expected_calls.append({'name': 'entity-getter'})
        offsets = ([0x14, 0x1c] if companion_flag == 0 and mode in (1, 2) else []) + [0x0c]
        expected_calls += [{'name': 'virtual-slot-10', 'owner_offset': off, 'args': [0, 0]} for off in offsets]
        expected_calls += [{'name': 'diagnostic'}, {'name': 'replay-tick'}]
    require(bytes(u.mem_read(OWNER, 0x440)) == expected_owner, 'complete owner image')
    require(bytes(u.mem_read(ENTITY, 0x200)) == expected_entity, 'complete entity image')
    require(calls == expected_calls, 'ordered boundary calls')
    return {'active': active, 'mode': mode, 'companion_flag': companion_flag,
            'calls': calls, 'owner_sha256': hashlib.sha256(expected_owner).hexdigest(),
            'entity_sha256': hashlib.sha256(expected_entity).hexdigest()}


def main():
    require(version('unicorn') == '2.1.4' and version('pefile') == '2024.8.26', 'dependency versions')
    raw = (ROOT / 'OGData/Game.exe').read_bytes()
    require(hashlib.sha256(raw).hexdigest() == SHA, 'original PE hash')
    pe = pefile.PE(data=raw)
    image = pe.get_memory_mapped_image()
    cases = [run(image, pe.OPTIONAL_HEADER.ImageBase, a, m, f)
             for a in (0, 1) for m in (0, 1, 2, 3) for f in (0, 1)]
    require(len(cases) == 16, 'case count')
    print(json.dumps({'sha256': SHA, 'entry': '0041d800', 'cases': cases,
                      'limitations': ['Synthetic getter, stream-slot, diagnostic and tick responses; no callback mutation.',
                                      'No stream constructor, reader, seek, teardown or scheduler internals executed.',
                                      'Return EAX has no asserted semantic meaning.']}, indent=2))


if __name__ == '__main__':
    main()
