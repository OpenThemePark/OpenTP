#!/usr/bin/env python3
"""Bounded SHA-bound 0041cd50 -> real writer -> retained replay controller.

Only low-byte 55 reaches replay; other bytes stop after producer verification.
All CRT/engine boundaries and table admissions are inherited, not gameplay.
"""
import hashlib
import json
from importlib.metadata import version
import struct
import sys
sys.dont_write_bytecode = True
import pefile
from unicorn import UC_HOOK_CODE
from unicorn.x86_const import UC_X86_REG_EAX, UC_X86_REG_ECX, UC_X86_REG_ESP
from person_replay_controller_x86_probe import (
    run, ROOT, SHA, require, OWNER, ARENA_SIZE, MANAGER, BACKENDS, HEAP, CAP, STACK)

EVIDENCE = 'ev_d2001424b2e10379b9be549d6abee987d14da58e4a10877937216317148ee2f5'


def case(image, base, values, mode=0, companion=0, replay=True, guards=True):
    observations = []
    def produce(u, invoke, calls, allocated):
        def put(a, v):
            u.mem_write(a, struct.pack('<I', v & 0xffffffff))
        def get(a):
            return struct.unpack('<I', u.mem_read(a, 4))[0]
        def arena():
            return bytes(u.mem_read(OWNER, ARENA_SIZE))
        manager = bytes(u.mem_read(MANAGER, 0x200000))
        writes, returns = [], []
        def hook(uc, address, size, data):
            sp = uc.reg_read(UC_X86_REG_ESP)
            if address == 0x40704a:
                writes.append([uc.reg_read(UC_X86_REG_ECX), get(sp+4), get(sp+8), get(get(sp+4))])
            if address == 0x41cd6c:
                returns.append(uc.reg_read(UC_X86_REG_EAX))
        handle = u.hook_add(UC_HOOK_CODE, hook)
        if guards:
            # Both guards, including nonboolean high-bit state and populated stream.
            for recording, active in ((1,1),(1,0x80000000),(0,0),(0,1)):
                put(OWNER, recording)
                put(OWNER+0x24, active)
                before, trace, wc = arena(), list(calls), len(writes)
                invoke(0x41cd50, OWNER, 0xfedcba37)
                require(arena()==before and calls==trace and len(writes)==wc,
                        'rejected producer zero effects')
                require(bytes(u.mem_read(MANAGER,0x200000))==manager, 'producer manager image')
                observations.append({'guard':[recording,active], 'zero_effects':True})
        put(OWNER, 0x80000000)  # any nonzero recording DWORD, not just boolean one
        put(OWNER+0x24, 0)
        expected = bytearray(arena())
        def expect(a, v):
            struct.pack_into('<I', expected, a-OWNER, v & 0xffffffff)
        for index, value in enumerate(values):
            before_calls = len(calls)
            invoke(0x41cd50, OWNER, value)
            node = HEAP+(index//CAP)*0x40
            expected_calls = []
            if index % CAP == 0:
                previous = node-0x40 if index else 0
                for off, v in ((0,previous),(4,0),(8,node+20),(12,index),(16,index+CAP)):
                    expect(node+off,v)
                if previous:
                    expect(previous+4,node)
                else:
                    expect(BACKENDS+12,node)
                expect(BACKENDS+16,node)
                expected_calls.append(['allocate',CAP+20,node])
            expected[node+20+index%CAP-OWNER] = value & 255
            count = index+1
            active = node if count % CAP else 0
            for off, v in ((20,active),(24,node+20+count%CAP if active else 0),(28,count),(32,count)):
                expect(BACKENDS+off,v)
            expected_calls.append(['diagnostic',2,0x9a70dc,value & 0xffffffff])
            require(arena()==expected, 'complete producer arena')
            require(calls[before_calls:]==expected_calls, 'ordered producer calls full DWORD')
            require(writes[-1]==[OWNER+12,STACK+0x8004,1,value & 0xffffffff], 'native producer write arguments')
            require(returns[-1]==1, 'native producer writer return')
            require(bytes(u.mem_read(MANAGER,0x200000))==manager, 'producer manager image')
            observations.append({'argument':value,'argument_u32':value & 0xffffffff,
                                 'write':writes[-1], 'writer_return':returns[-1],
                                 'arena_sha256':hashlib.sha256(expected).hexdigest()})
        if guards and values:
            # Rejected calls must also leave an already allocated native stream intact.
            for recording, active in ((1,1),(0,0)):
                put(OWNER, recording)
                put(OWNER+0x24,active)
                before, trace, wc = arena(), list(calls), len(writes)
                invoke(0x41cd50,OWNER,-1)
                require(arena()==before and calls==trace and len(writes)==wc,
                        'rejected producer zero effects')
                require(bytes(u.mem_read(MANAGER,0x200000))==manager, 'producer manager image')
                observations.append({'populated_guard':[recording,active], 'zero_effects':True})
            put(OWNER,0x80000000)
            put(OWNER+0x24,0)
        require(len(writes)==len(values) and len(returns)==len(values), 'producer write count')
        u.hook_del(handle)
    row = run(image,base,mode,companion,len(values), producer=produce,
              payload=bytes(v & 255 for v in values), replay=replay)
    return {'values':values, 'replay':replay, 'producer_observations':observations, 'result':row}


def main():
    require(version('unicorn')=='2.1.4' and version('pefile')=='2024.8.26','dependency versions')
    raw = (ROOT/'OGData/Game.exe').read_bytes()
    require(hashlib.sha256(raw).hexdigest()==SHA,'original PE hash')
    pe = pefile.PE(data=raw)
    image, base = pe.get_memory_mapped_image(), pe.OPTIONAL_HEADER.ImageBase
    retained = ROOT/'tools/rea/person-replay-producer-20261215-evidence'
    dossier = json.loads((retained/'producer.json').read_text())
    require(dossier['evidence_id']==EVIDENCE and dossier['subject']['digest']['sha256']==SHA,'producer evidence identity')
    evidence = json.loads((retained/'producer-bytes.json').read_text())
    b = evidence['normalized_result']
    require(evidence['subject']['digest']['sha256']==SHA and b['complete'] and
            int(b['address'],16)==0x41cd50 and b['returned_bytes']==b['requested_bytes']==256,
            'retained producer bytes admission')
    require(bytes.fromhex(b['bytes_hex'])==image[0x41cd50-base:0x41ce50-base],'retained bytes match PE')
    values = [55,0x137,0x12345637,0x7fffff37,0x80000037,0xffffff37,-201,-2147483593,0xabcdef37]
    rows = [case(image,base,values[:n],m,f) for m in (0,1,2) for f in (0,1) for n in (0,1,9)]
    # Full-width/signed scalar inputs with non-55 low bytes do not enter unknown dispatch classes.
    scalars = [0,255,256,-1,-2147483648,2147483647,0xffffffff,0x12345678]
    scalar_rows = [case(image,base,[v],replay=False) for v in scalars]
    negatives = []
    for name,address,original,replacement,reason,kwargs in (
        ('replay guard',0x41cd55,'7529','9090','rejected producer zero effects',{}),
        ('recording guard',0x41cd5a,'7424','9090','rejected producer zero effects',{}),
        ('DWORD instead of low byte',0x41cd66,'6a01','6a04','complete producer arena',{'guards':False}),
        ('second byte instead of low byte',0x41cd65,'04','05','complete producer arena',{'guards':False}),
        ('getter receiver',0x41d818,'8b0d8414aa00','b90000000290','entity getter receiver',{'guards':False}),
    ):
        mutation = bytearray(image)
        old, new = bytes.fromhex(original), bytes.fromhex(replacement)
        require(mutation[address-base:address-base+len(old)]==old and len(old)==len(new),'mutation byte admission')
        mutation[address-base:address-base+len(old)] = new
        try:
            case(bytes(mutation),base,[0x12345637],**kwargs)
        except RuntimeError as error:
            require(str(error)==reason, 'negative reason: '+str(error))
            negatives.append({'mutation':name,'address':f'{address:08x}','detected':str(error)})
        else:
            raise RuntimeError('negative escaped: '+name)
    require(len(rows)==18 and len(scalar_rows)==8 and len(negatives)==5,'scenario counts')
    print(json.dumps({'sha256':SHA,'producer_evidence':EVIDENCE,'connected_count':len(rows),
                     'scalar_count':len(scalar_rows),'cases':rows,'scalar_cases':scalar_rows,
                     'negative_controls':negatives,
                     'limitations':['Only token55 -> class8 table cell admitted; no table initialization.',
                                    'Constructor fields, CRT allocator/free and named engine boundaries injected.',
                                    'Scalar-only cases stop before controller and explicit clear; emulator then discarded.',
                                    'Full arena and manager compared; not complete PE/stack/register snapshots.',
                                    'No allocation failure, callback mutation, managed gameplay or runtime acceptance.']},indent=2))


if __name__=='__main__':
    main()
