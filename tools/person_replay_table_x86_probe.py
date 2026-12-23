#!/usr/bin/env python3
"""Execute constructor prefix through all replay classification stores.

Stops BEFORE first 007ce7a0 call; this is not complete constructor acceptance.
Native-produced table remains in the same arena used by producer/controller.
"""
import hashlib
import json
from importlib.metadata import version
import struct
import sys
sys.dont_write_bytecode = True
import pefile
from unicorn import UC_HOOK_CODE, UC_HOOK_MEM_WRITE
from unicorn.x86_const import UC_X86_REG_ECX, UC_X86_REG_ESP, UC_X86_REG_EIP
import person_replay_producer_x86_probe as producer
from person_replay_controller_x86_probe import ROOT, SHA, require, OWNER, ARENA_SIZE, STACK, MANAGER

EVIDENCE = 'ev_979a4026e79e50b49cec465a06cb89f834ea763bd93d4fb8b0cc42954460b09b'
# Independent expected post-image transcription of retained constructor dossier.
# These are checks only: none of these values initialize emulator table memory.
FIELDS = {0xd4:2,0xe8:2,0x110:8,0x114:8,0x134:8,0x138:8,
          0x14c:9,0x160:9,0x34:1,0x174:10,0x188:10,0x118:4,0x11c:4,
          0x98:1,0x70:0,0x84:0,4:0,0x48:3,0xac:1,0xc0:1,0x5c:1,
          0xfc:1,0x120:5,0x124:7,0x128:1,0x12c:1,0x130:6,
          0x13c:1,0x140:1,0x144:1,0x148:6,0x3d0:11,0:1}
ORIGINAL_RUN = producer.run


def table_run(image, base, mode, companion, records, **kwargs):
    produce = kwargs.pop('producer')
    initialization = {}
    def initialize_then_produce(u, invoke, calls, allocated):
        def put(a,v):
            u.mem_write(a,struct.pack('<I',v & 0xffffffff))
        def get(a):
            return struct.unpack('<I',u.mem_read(a,4))[0]
        # Erase the old helper's single admitted class cell and poison ALL 256
        # token cells. The constructor writes a sparse subset, not a bulk fill.
        u.mem_write(OWNER+0x34,b'\xa5'*(256*4))
        before = bytes(u.mem_read(OWNER,ARENA_SIZE))
        manager = bytes(u.mem_read(MANAGER,0x200000))
        boundary_start = len(calls)
        u.mem_map(0,0x1000)  # admitted FS base zero / scratch exception-chain cell
        put(0,0xffffffff)
        sp = STACK+0x8000
        put(sp,0x2005f00)
        u.reg_write(UC_X86_REG_ECX,OWNER)
        u.reg_write(UC_X86_REG_ESP,sp)
        entries, writes = [], []
        def code(uc,address,size,data):
            if address in (0x4097aa,0x41c2a0,0x7ce610,0x403e45):
                entries.append(f'{address:08x}')
        def write(uc,access,address,size,value,data):
            if OWNER<=address<OWNER+ARENA_SIZE:
                writes.append([address-OWNER,size,value])
            else:
                require(address==0 or STACK<=address and address+size<=STACK+0x10000,
                        'constructor unexpected write address')
        h1=u.hook_add(UC_HOOK_CODE,code)
        h2=u.hook_add(UC_HOOK_MEM_WRITE,write)
        # Execute original thunk, actual prologue, all three original base
        # initializers, diagnostic boundary, and every native table store.
        u.emu_start(0x4097aa,0x41c419,count=10000)
        u.hook_del(h1)
        u.hook_del(h2)
        require(u.reg_read(UC_X86_REG_EIP)==0x41c419,'bounded constructor prefix stop')
        require(u.reg_read(UC_X86_REG_ESP)==sp-0xb0,'constructor prefix stack')
        expected = bytearray(before)
        for off,val in {**FIELDS,0x24:0,0xc:0x93a0f0,0x10:0,
                        0x14:0x93a0f0,0x18:0,0x1c:0x93a0f0,0x20:0}.items():
            struct.pack_into('<I',expected,off,val)
        require(bytes(u.mem_read(OWNER,ARENA_SIZE))==expected,'complete initializer arena')
        require(bytes(u.mem_read(MANAGER,0x200000))==manager,'initializer manager unchanged')
        expected_entries=['004097aa','0041c2a0','007ce610','007ce610','007ce610','00403e45']
        require(entries==expected_entries,'ordered initializer entries')
        require(calls[boundary_start:]==[['diagnostic',2,0x9a7074]],'ordered initializer boundaries')
        expected_writes=[]
        for off in (0xc,0x14,0x1c):
            expected_writes += [[off+4,4,0],[off,4,0x941260],[off,4,0x93a0f0]]
        expected_writes += [[0x24,4,0]]+[[off,4,val] for off,val in FIELDS.items()]
        require(writes==expected_writes,'ordered complete initializer stores')
        initialization.update({'entry':'004097aa','stop_before':'0041c419',
                               'entries':entries,'boundary_calls':calls[boundary_start:],
                               'ordered_arena_writes':writes,'arena_hex':expected.hex(),
                               'table_cells':{str((off-0x34)//4):val for off,val in FIELDS.items() if off>=0x34}})
        # Prefix did not return or run stream binding/header writer. Re-admit
        # existing fixture backend pointers and chosen companion mode explicitly.
        # Never restore any classification cell. Producer invoke resets ESP/ECX.
        for off in (0x10,0x18,0x20):
            u.mem_write(OWNER+off,before[off:off+4])
        put(OWNER+4,companion)
        put(0,0xffffffff)
        require(get(OWNER+0x34+55*4)==8,'native token55 class')
        produce(u,invoke,calls,allocated)
    row=ORIGINAL_RUN(image,base,mode,companion,records,producer=initialize_then_produce,**kwargs)
    row['initialization']=initialization
    return row


def main():
    require(version('unicorn')=='2.1.4' and version('pefile')=='2024.8.26','dependency versions')
    raw=(ROOT/'OGData/Game.exe').read_bytes()
    require(hashlib.sha256(raw).hexdigest()==SHA,'original PE hash')
    pe=pefile.PE(data=raw)
    image,base=pe.get_memory_mapped_image(),pe.OPTIONAL_HEADER.ImageBase
    dossier=json.loads((ROOT/'tools/rea/person-replay-stream-binding-20261215-evidence/constructor.json').read_text())
    require(dossier['evidence_id']==EVIDENCE and dossier['subject']['digest']['sha256']==SHA,'constructor evidence identity')
    producer.run=table_run
    values=[55,0x137,0x12345637,0x7fffff37,0x80000037,0xffffff37,-201,-2147483593,0xabcdef37]
    rows=[producer.case(image,base,values[:n],m,f) for m in (0,1,2) for f in (0,1) for n in (0,1,9)]
    mutated=bytearray(image)
    at=0x41c345-base
    require(mutated[at:at+6]==bytes.fromhex('898610010000'),'negative bytes admission')
    mutated[at:at+6]=b'\x90'*6
    try:
        producer.case(bytes(mutated),base,[55])
    except RuntimeError as error:
        require(str(error)=='complete initializer arena','negative specific failure: '+str(error))
        negative=str(error)
    else:
        raise RuntimeError('negative escaped')
    cells={str((off-0x34)//4):v for off,v in FIELDS.items() if off>=0x34}
    print(json.dumps({'sha256':SHA,'constructor_evidence':EVIDENCE,
                     'connected_cases':len(rows),'initialized_table_cells':len(cells),'table_cells':cells,
                     'cases':rows,'negative_control':{'address':'0041c345','detected':negative},
                     'limitations':['Constructor prefix only, stops BEFORE 0041c419 call to 007ce7a0.',
                                    'Constructor stream binding and token231/128-byte header remain unexecuted.',
                                    'Unwritten token cells retain poison, not inferred zero or valid classes.',
                                    'Backend pointers and companion flag re-admitted after prefix; capacity8 fixture.',
                                    'Existing producer/controller CRT and engine boundary injections retained.',
                                    'Complete arena and manager compared; stack/FS are scratch, not machine parity.',
                                    'No ordinary-session activation, managed port or gameplay claims.']},indent=2))

if __name__=='__main__':
    main()
