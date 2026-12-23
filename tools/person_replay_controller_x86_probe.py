#!/usr/bin/env python3
"""SHA-bound writer -> startup -> controller -> dispatch/EOF acceptance.

Reuses retained probes as prerequisites. Class-8 token 55 is an explicitly
admitted dispatch-table cell; its engine handler is injected, not gameplay.
No runtime code, canonical PE or retained evidence is modified.
"""
import hashlib
import json
from importlib.metadata import version
from pathlib import Path
import struct
import sys
sys.dont_write_bytecode = True
import pefile
from unicorn import Uc, UC_ARCH_X86, UC_MODE_32, UC_HOOK_CODE
from unicorn.x86_const import UC_X86_REG_EAX, UC_X86_REG_ECX, UC_X86_REG_ESP, UC_X86_REG_EIP
from person_replay_stream_x86_probe import SHA, require, case as stream_case
from person_replay_start_x86_probe import run as start_case
from person_replay_write_x86_probe import run as write_case

ROOT = Path(__file__).resolve().parents[1]
OWNER, ENTITY, BACKENDS, HEAP, SRC = 0x2000000, 0x2001000, 0x2002000, 0x2003000, 0x2005000
ARENA_SIZE = 0x6000
STACK, STOP, MANAGER = 0x3000000, 0x2005f00, 0x4000000
CAP = 8


def run(image, base, mode, companion_flag, records, *, producer=None, payload=None, replay=True):
    require(mode in (0, 1, 2) and companion_flag in (0, 1) and records in (0, 1, 9), 'case admission')
    payload = bytes([55])*records if payload is None else bytes(payload)
    require(len(payload)==records, 'payload admission')
    require(not replay or payload==bytes([55])*records, 'only token55 replay admitted')
    u = Uc(UC_ARCH_X86, UC_MODE_32)
    u.mem_map(base, (len(image)+4095) & ~4095)
    u.mem_write(base, image)
    u.mem_map(OWNER, ARENA_SIZE)
    u.mem_write(OWNER, b'\xa5'*ARENA_SIZE)
    u.mem_map(STACK, 0x10000)
    u.mem_map(MANAGER, 0x200000)
    def put(a, v):
        u.mem_write(a, struct.pack('<I', v & 0xffffffff))
    def get(a):
        return struct.unpack('<I', u.mem_read(a, 4))[0]
    put(0xaa1484, MANAGER)
    put(MANAGER+0x1eab40, 0x12345678)
    for off, val in [(4,companion_flag),(8,0),(0x24,0),(0x28,0xdeadbeef),(0x30,0)]:
        put(OWNER+off, val)
    # Explicit table admission, not constructor execution or a recovered full schema.
    put(OWNER+0x34+55*4, 8)
    for i, off in enumerate((0xc, 0x14, 0x1c)):
        b = BACKENDS+i*0x100
        put(OWNER+off, 0x93a0f0)
        put(OWNER+off+4, b)
        put(b, 0x941a10)
        for field in range(0xc,0x24,4):
            put(b+field, 0)
        put(b+0x24, CAP)
    u.mem_write(SRC, bytes([55])*records or b'\xa5')
    allocated, freed, calls, visits = [], [], [], {}
    phase = 'write'
    # These boundaries return zero with no state mutations, except allocation/getter.
    boundaries = {0x403e45:'diagnostic', 0x40ae2a:'entity-getter',
                  0x407a9a:'controller-engine-boundary', 0x40bc5d:'completion-engine-boundary',
                  0x401073:'completion-final-boundary', 0x409aa7:'token55-engine-handler'}
    observed = {0x41c580,0x7f8ea0,0x7f9050,0x41d800,0x40832d,0x41d8c0,
                0x4049cb,0x41ddd0,0x7ce6d0,0x4026c1,0x41c550,0x7f8dd0,0x7f90e0}
    def hook(uc, address, size, data):
        if address in observed:
            key = f'{address:08x}'
            visits[key] = visits.get(key, 0)+1
        sp = uc.reg_read(UC_X86_REG_ESP)
        receiver = uc.reg_read(UC_X86_REG_ECX)
        if phase == 'controller' and address == 0x7ce6d0:
            calls.append(['seek',receiver-OWNER,get(sp+4),get(sp+8)])
        if phase == 'controller' and address == 0x4026c1:
            calls.append(['read',receiver-OWNER,get(sp+8)])
        if phase == 'controller' and address == 0x41ddee:
            calls.append(['read-result',uc.reg_read(UC_X86_REG_EAX)])
        if address in (0x86fed9,0x86fece):
            arg = get(sp+4)
            if address == 0x86fed9:
                require(arg == CAP+20 and len(allocated)<3, 'bounded allocator admission')
                result = HEAP+len(allocated)*0x40
                allocated.append(result)
                calls.append(['allocate',arg,result])
                uc.reg_write(UC_X86_REG_EAX,result)
            else:
                require(arg in allocated and arg not in freed, 'exactly-once free')
                freed.append(arg)
                calls.append(['free',arg])
                uc.mem_write(arg,b'\xdd'*(CAP+20))
            uc.reg_write(UC_X86_REG_EIP,get(sp))
            uc.reg_write(UC_X86_REG_ESP,sp+4)
        elif address in boundaries:
            if address == 0x40ae2a:
                # 0041d818 / 0041dc5c (and mode1/2 completion) load [00aa1484].
                require(receiver == MANAGER, 'entity getter receiver')
            row = [boundaries[address]]
            if address == 0x403e45:
                row += [get(sp+4),get(sp+8)]
                if get(sp+8) in (0x9a7654,0x9a71e4,0x9a77a8,0x9a70dc):
                    row.append(get(sp+12))
            elif address == 0x407a9a:
                row.append(get(sp+4))
            calls.append(row)
            uc.reg_write(UC_X86_REG_EAX,ENTITY if address == 0x40ae2a else 0)
            uc.reg_write(UC_X86_REG_EIP,get(sp))
            uc.reg_write(UC_X86_REG_ESP,sp+4)
    u.hook_add(UC_HOOK_CODE,hook)
    def invoke(entry, receiver, *args):
        sp = STACK+0x8000
        for i,v in enumerate((STOP,)+args):
            put(sp+i*4,v)
        u.reg_write(UC_X86_REG_ESP,sp)
        u.reg_write(UC_X86_REG_ECX,receiver)
        u.emu_start(entry,STOP,count=100000)
        require(u.reg_read(UC_X86_REG_EIP)==STOP,'bounded return')
        require(u.reg_read(UC_X86_REG_ESP)==sp+4*(len(args)+1),'stack cleanup')
        return u.reg_read(UC_X86_REG_EAX)
    if producer is None:
        require(invoke(0x40704a,OWNER+0xc,SRC,records)==records,'native write count')
    else:
        producer(u, invoke, calls, allocated)
    require(len(allocated)==(records+7)//8,'native block count')
    # Check actual native-produced bytes before handing that same backend to startup.
    produced = b''.join(bytes(u.mem_read(n+20,min(CAP,records-i*CAP))) for i,n in enumerate(allocated))
    require(produced==payload,'native-produced payload')
    if not replay:
        return {'payload_hex':produced.hex(), 'calls':calls,
                'producer_arena_hex':bytes(u.mem_read(OWNER,ARENA_SIZE)).hex()}
    initial = bytearray(u.mem_read(OWNER,ARENA_SIZE))
    manager_before = bytes(u.mem_read(MANAGER,0x200000))
    phase = 'controller'
    first_call = len(calls)
    invoke(0x41d800,OWNER,mode)
    expected = bytearray(initial)
    def expect(a,v):
        struct.pack_into('<I',expected,a-OWNER,v & 0xffffffff)
    for off,val in [(8,1),(0x24,0),(0x28,mode),(0x30,0 if mode==0 else (2 if mode==1 else 0xffffffff))]:
        expect(OWNER+off,val)
    expect(ENTITY+0x11c,1)
    # Final seek-to-end restores cursor into a partially filled final block.
    active = allocated[-1] if records % CAP else 0
    expect(BACKENDS+0x14,active)
    expect(BACKENDS+0x18,active+20+records%CAP if active else 0)
    require(bytes(u.mem_read(OWNER,ARENA_SIZE))==expected,'complete controller arena')
    require(bytes(u.mem_read(MANAGER,0x200000))==manager_before,'complete manager image')
    diag = lambda *args: ['diagnostic',*args]
    expected_calls = [['entity-getter']]
    if companion_flag==0 and mode in (1,2):
        expected_calls += [['seek',off,0,0] for off in (0x14,0x1c)]
    expected_calls += [['seek',0xc,0,0],diag(0x499602d2,0x9a7194),diag(0x499602d2,0x9a7654,0)]
    # Validate each literal diagnostic push in the original instruction sequence.
    for address in range(0x41d8e6,0x41dac3,15):
        start = address-base
        require(image[start]==0x68,'diagnostic PUSH encoding')
        pointer = struct.unpack_from('<I',image,start+1)[0]
        expected_calls.append(diag(2,pointer))
    expected_calls.append(['controller-engine-boundary',0])
    for index in range(records+1):
        if mode in (1,2):
            expected_calls.append(diag(2,0x9a71e4,0x12345678))
        expected_calls += [['read',0xc,1],['read-result',int(index<records)]]
        if index<records:
            expected_calls += [diag(2,0x9a77a8,55),['token55-engine-handler']]
    expected_calls.append(['seek',0xc,0,2])
    if companion_flag==0:
        expected_calls += [['seek',off,0,2] for off in (0x14,0x1c)]
    expected_calls += [['completion-engine-boundary'] for _ in range(8)]
    expected_calls += [['completion-final-boundary'],['entity-getter'],diag(0x499602d2,0x9a71bc)]
    require(calls[first_call:]==expected_calls,'complete ordered controller calls')
    controller_image = bytes(u.mem_read(OWNER,ARENA_SIZE))
    # Inactive re-entry must be a complete state/call no-op (diagnostics included).
    count_before = len(calls)
    invoke(0x41d8c0,OWNER)
    require(len(calls)==count_before and bytes(u.mem_read(OWNER,ARENA_SIZE))==controller_image,'inactive tick no-op')
    phase = 'clear'
    for i in range(3):
        invoke(0x7f90e0,BACKENDS+i*0x100)
        for off in range(12,36,4):
            expect(BACKENDS+i*0x100+off,0)
    for node in allocated:
        expected[node-OWNER:node-OWNER+28] = b'\xdd'*28
    require(freed==allocated,'ordered native clear reclamation')
    require(bytes(u.mem_read(OWNER,ARENA_SIZE))==expected,'complete clear arena')
    return {'mode':mode,'companion_flag':companion_flag,'records':records,
            'calls':calls,'entry_visits':visits,'controller_arena_hex':controller_image.hex(),
            'cleared_arena_sha256':hashlib.sha256(expected).hexdigest(),
            'owner_fields':{f'{off:02x}':get(OWNER+off) for off in (4,8,0x24,0x28,0x30)},
            'entity_11c':get(ENTITY+0x11c)}


def main():
    require(version('unicorn')=='2.1.4' and version('pefile')=='2024.8.26','dependency versions')
    raw = (ROOT/'OGData/Game.exe').read_bytes()
    require(hashlib.sha256(raw).hexdigest()==SHA,'original PE hash')
    pe = pefile.PE(data=raw)
    image,base = pe.get_memory_mapped_image(),pe.OPTIONAL_HEADER.ImageBase
    # Retained acceptance helpers run unchanged, not copied/reimplemented goldens.
    prior = {'writer':[write_case(image,base,n) for n in (0,1,8,9,16,20)],
             'startup':[start_case(image,base,a,m,f) for a in (0,1) for m in (0,1,2,3) for f in (0,1)],
             'stream':[stream_case(image,base,0,0,20,0)]}
    rows = [run(image,base,m,f,n) for m in (0,1,2) for f in (0,1) for n in (0,1,9)]
    require(len(rows)==18,'controller scenario count')
    mutated = bytearray(image)
    start = 0x41dc29-base
    require(mutated[start:start+3]==bytes.fromhex('896e24'),'negative-control bytes')
    mutated[start:start+3] = b'\x90'*3
    try:
        run(bytes(mutated),base,0,0,1)
    except RuntimeError as error:
        require(str(error)=='complete controller arena','negative-control reason')
    else:
        raise RuntimeError('negative control escaped')
    print(json.dumps({'sha256':SHA,'prerequisite_counts':{k:len(v) for k,v in prior.items()},
                      'controller_case_count':len(rows),'cases':rows,
                      'negative_control':'detected suppressed active=0 at 0041dc29',
                      'limitations':['Constructor-derived wrapper/backend fields and token55 class8 cell admitted.',
                                     'Record bytes supplied to original writer, not produced by event-recording API.',
                                     'CRT allocator/free, diagnostics, getter and named engine boundaries injected.',
                                     'No countdown-resume record, other classes, callback mutation, managed port or live runtime.']},indent=2))


if __name__=='__main__':
    main()
