#!/usr/bin/env python3
"""Connect the controller's 18 replay cases to native token-55 handler 0048d490.

Controlled Unicorn replay only; explicit synthetic globals/recorder fixture.
"""
import hashlib
import json
from pathlib import Path
import struct
import sys
from unittest.mock import patch

sys.dont_write_bytecode = True
import pefile
from unicorn import Uc, UC_HOOK_CODE, UC_HOOK_MEM_READ, UC_HOOK_MEM_WRITE
from unicorn.x86_const import UC_X86_REG_EIP, UC_X86_REG_ESP, UC_X86_REG_ECX
import person_replay_controller_x86_probe as controller

OBJ = 0x5000000
PTR, G1, G2, FLAGS = 0xa14c34, 0xa2560c, 0xa25640, 0xa25634
PATH = (0x409aa7, 0x48d490, 0x407e4b, 0x41cd50, 0x403e4f, 0x4748c0, 0x41de4e)
RECORDER = 0x00A03C70


def require(ok, message):
    if not ok:
        raise RuntimeError(message)


def run_case(image, base, mode, companion, records):
    owner = controller.OWNER
    recorder = RECORDER
    events, access, instances, guards = [], [], [], []

    def factory(*args):
        cpu = Uc(*args)
        origin_add = cpu.hook_add
        cpu.mem_map(OBJ, 4096)

        def get(a):
            return struct.unpack('<I', cpu.mem_read(a, 4))[0]

        def hook_add(hook_type, callback, *a, **kw):
            if hook_type == UC_HOOK_CODE:
                def wrapped(uc, address, size, data):
                    if address in PATH:
                        require(address == PATH[len(events) % len(PATH)], 'native path order')
                        events.append(address)
                    sp = uc.reg_read(UC_X86_REG_ESP)
                    if address == 0x409aa7:
                        require(get(sp) == 0x41de4e, 'handler return')
                        if len(events) == 1:
                            for loc, val in ((PTR,OBJ),(OBJ,0xffffffff),(OBJ+4,OBJ+256),
                                             (OBJ+256,2),(G1,2),(G2,2),(FLAGS,0xffffffff),
                                             (recorder,1),(recorder+0x24,1)):
                                uc.mem_write(loc,struct.pack('<I',val))
                        return
                    if address == 0x41cd50:
                        require(uc.reg_read(UC_X86_REG_ECX)==recorder and get(sp+4)==55,
                                'native producer call')
                    if address == 0x4748c0:
                        require(get(sp)==0x41de4e, 'tail return')
                        require([get(x) for x in (OBJ,G1,G2,FLAGS)] ==
                                [0xffffdfff,1,0,0xffffbfbf], 'handler effects')
                        # Reuse the parent fixture's termination response only here.
                        callback(uc, 0x409aa7, size, data)
                        return
                    callback(uc, address, size, data)
                return origin_add(hook_type, wrapped, *a, **kw)
            return origin_add(hook_type, callback, *a, **kw)

        cpu.hook_add = hook_add
        # Watch CPU reads/writes overlapping either independent +0x50 field.
        def mem(uc, kind, addr, size, value, data):
            if addr == recorder+0x24 and size == 4:
                guards.append(uc.reg_read(UC_X86_REG_EIP))
            for label, cell in (('owner', owner+0x50), ('recorder', recorder+0x50)):
                if addr < cell+4 and addr+size > cell:
                    access.append([label, kind, addr-cell, size])
        origin_add(UC_HOOK_MEM_READ | UC_HOOK_MEM_WRITE, mem)
        instances.append(cpu)
        return cpu

    with patch.object(controller, 'Uc', factory):
        result = controller.run(image, base, mode, companion, records)
    require(len(instances) == 1, 'expected single instrumented CPU')
    require(events == list(PATH)*records, 'handler count')
    require(guards == [0x41cd50]*records, 'recorder guard reads')
    require(not access, 'CPU access to owner/recorder +50h: '+repr(access))
    require(result['calls'].count(['token55-engine-handler']) == records,
            'real controller counter independently disagrees with records')
    return {'mode': mode, 'companion': companion, 'records': records,
            'accesses': access, 'guard_reads':len(guards),
            'native_visits': {f'{pc:08x}':events.count(pc) for pc in PATH},
            'cleared_sha256':result['cleared_arena_sha256']}


def main():
    require(len(sys.argv) == 2, 'usage: token07_connected55_x86.py Game.exe')
    raw = Path(sys.argv[1]).read_bytes()
    digest = hashlib.sha256(raw).hexdigest()
    require(digest == controller.SHA, 'wrong PE')
    pe = pefile.PE(data=raw)
    image, base = pe.get_memory_mapped_image(), pe.OPTIONAL_HEADER.ImageBase
    cases = [run_case(image, base, m, f, n)
             for m in (0, 1, 2) for f in (0, 1) for n in (0, 1, 9)]
    require(len(cases) == 18, 'case count')
    print(json.dumps({'sha256': digest, 'case_count': len(cases), 'cases': cases,
                      'limitations': ['Relocated controller distinct from synthetic global recorder; 004748c0 and controller services simulated.',
                      'Controlled Unicorn replay; not live game/runtime behavior.']},
                     sort_keys=True, separators=(',', ':')))

if __name__ == '__main__':
    main()
