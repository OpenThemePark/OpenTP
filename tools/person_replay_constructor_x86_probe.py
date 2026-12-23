#!/usr/bin/env python3
"""Original replay constructor, binding, header and stream roundtrip.

Only CRT allocation/free, CreateSemaphoreA and InterlockedIncrement plus diagnostics
are synthetic boundaries. No backend pointer or header byte is injected.
"""
import hashlib
import json
import struct
import sys
from importlib.metadata import version
sys.dont_write_bytecode = True
import pefile
from unicorn import Uc, UC_ARCH_X86, UC_MODE_32, UC_HOOK_CODE, UC_HOOK_MEM_WRITE
from unicorn.x86_const import UC_X86_REG_EAX, UC_X86_REG_ECX, UC_X86_REG_ESP, UC_X86_REG_EIP
from person_replay_table_x86_probe import FIELDS, EVIDENCE
from person_replay_controller_x86_probe import ROOT, SHA, require, OWNER, ARENA_SIZE, STACK, BACKENDS, HEAP, STOP

DOSSIERS = {
 'person-replay-stream-binding-20261215-evidence/constructor.json': EVIDENCE,
 'person-replay-stream-operations-20261215-evidence-r2/stream-open.json': 'ev_0b017069ebc244caba58fc2b453e295c81dd87e3eb6944613120cc4fef88ea55',
 'person-replay-stream-backend-20261215-evidence/stream-bind.json': 'ev_82f7cd8070b1ea357b49c4413001a43d6735771dcd10b27c1c8a006c545454e2',
 'person-replay-stream-backend-20261215-evidence/backend-constructor.json': 'ev_320ca76e441c6cc77020d18adeba7e3dc09628ccf5d5f4bb035f3c3678caf136',
}
CAP = 0x200


def run(image, base, poison=0xa5):
    u = Uc(UC_ARCH_X86, UC_MODE_32)
    u.mem_map(base,(len(image)+4095)&~4095)
    u.mem_write(base,image)
    u.mem_map(OWNER,ARENA_SIZE)
    u.mem_write(OWNER,bytes([poison])*ARENA_SIZE)
    u.mem_map(STACK,0x10000)
    u.mem_write(STACK,bytes([poison])*0x10000)
    u.mem_map(0,0x1000)  # admitted FS=0 exception chain scratch, not Windows TEB
    def put(a,v): u.mem_write(a,struct.pack('<I',v & 0xffffffff))
    def get(a): return struct.unpack('<I',u.mem_read(a,4))[0]
    put(0,0xffffffff)
    calls, entries, writes, allocated, freed = [], [], [], [], []
    observed = {0x4097aa,0x41c2a0,0x7ce610,0x7ce7a0,0x7f8ce0,
                0x7f8b90,0x815320,0x7ce720,0x7f8be0,0x40704a,0x41c580,
                0x7f8ea0,0x7f9050}
    def hook(uc,address,size,data):
        sp=uc.reg_read(UC_X86_REG_ESP)
        receiver=uc.reg_read(UC_X86_REG_ECX)
        if address in observed: entries.append(f'{address:08x}')
        if address == 0x7ce7a0:
            calls.append(['open',receiver,get(sp+4),get(sp+8)])
        if address == 0x7ce720:
            calls.append(['bind',receiver,get(sp+4)])
        if address == 0x40704a:
            calls.append(['write',receiver,get(sp+8),bytes(uc.mem_read(get(sp+4),get(sp+8))).hex()])
        if address in (0x41c46e,0x41c480):
            calls.append(['write-return',uc.reg_read(UC_X86_REG_EAX)])
        if address == 0x81532b:
            args=[get(sp+i*4) for i in range(4)]
            require(args==[0,1,1,0],'CreateSemaphoreA exact arguments')
            handle=0x70000000+sum(c[0]=='CreateSemaphoreA' for c in calls)
            calls.append(['CreateSemaphoreA',args,handle])
            uc.reg_write(UC_X86_REG_EAX,handle)
            uc.reg_write(UC_X86_REG_ESP,sp+16)
            uc.reg_write(UC_X86_REG_EIP,address+6)
        elif address == 0x7f8be4:
            ptr=get(sp)
            require(ptr in [BACKENDS+i*0x100+8 for i in range(3)],'reference pointer')
            require(get(ptr)==0,'initial reference count')
            put(ptr,get(ptr)+1)
            calls.append(['InterlockedIncrement',ptr,1])
            uc.reg_write(UC_X86_REG_EAX,1)
            uc.reg_write(UC_X86_REG_ESP,sp+4)
            uc.reg_write(UC_X86_REG_EIP,address+6)
        elif address in (0x86fed9,0x86fece,0x403e45):
            if address==0x86fed9:
                n=len(allocated); arg=get(sp+4)
                require(n<4 and arg==(44 if n<3 else CAP+20),'allocation order and size')
                result=BACKENDS+n*0x100 if n<3 else HEAP
                allocated.append(result); calls.append(['allocate',arg,result])
            elif address==0x86fece:
                arg=get(sp+4)
                require(arg==HEAP and arg not in freed,'block free once')
                freed.append(arg); calls.append(['free',arg])
                uc.mem_write(arg,b'\xdd'*(CAP+20)); result=0
            else:
                args=[get(sp+4),get(sp+8)]
                if args[1] in (0x9a7054,0x9a70dc): args.append(get(sp+12))
                calls.append(['diagnostic',*args]); result=0
            uc.reg_write(UC_X86_REG_EAX,result)
            uc.reg_write(UC_X86_REG_EIP,get(sp)); uc.reg_write(UC_X86_REG_ESP,sp+4)
    def memory(uc,access,address,size,value,data):
        require((OWNER<=address and address+size<=OWNER+ARENA_SIZE) or
                (STACK<=address and address+size<=STACK+0x10000) or
                (address==0 and size==4),'native write range')
        if OWNER<=address<OWNER+ARENA_SIZE:
            writes.append([address-OWNER,size,value])
    u.hook_add(UC_HOOK_CODE,hook)
    u.hook_add(UC_HOOK_MEM_WRITE,memory)
    def invoke(entry,receiver,*args):
        sp=STACK+0x8000
        for i,v in enumerate((STOP,)+args): put(sp+i*4,v)
        u.reg_write(UC_X86_REG_ECX,receiver); u.reg_write(UC_X86_REG_ESP,sp)
        u.emu_start(entry,STOP,count=100000)
        require(u.reg_read(UC_X86_REG_EIP)==STOP,'bounded return')
        require(u.reg_read(UC_X86_REG_ESP)==sp+4*(len(args)+1),'stack cleanup')
        require(get(0)==0xffffffff,'SEH chain restored')
        return u.reg_read(UC_X86_REG_EAX)
    require(invoke(0x4097aa,OWNER)==OWNER,'constructor return owner')
    expected=bytearray(bytes([poison])*ARENA_SIZE)
    def expect(a,v): struct.pack_into('<I',expected,a-OWNER,v)
    for off,val in {**FIELDS,8:0,0x24:0}.items(): expect(OWNER+off,val)
    for i,off in enumerate((12,20,28)):
        b=BACKENDS+i*0x100
        expect(OWNER+off,0x93a0f0); expect(OWNER+off+4,b)
        for field,val in {0:0x941a10,4:0,8:1,12:0,16:0,20:0,24:0,28:0,32:0,36:512,40:0x70000000+i}.items(): expect(b+field,val)
    for off,val in {12:HEAP,16:HEAP,20:HEAP,24:HEAP+20+129,28:129,32:129}.items(): expect(BACKENDS+off,val)
    for off,val in {0:0,4:0,8:HEAP+20,12:0,16:512}.items(): expect(HEAP+off,val)
    payload=b'\xe7'+bytes(128)
    expected[HEAP+20-OWNER:HEAP+20-OWNER+129]=payload
    require(bytes(u.mem_read(OWNER,ARENA_SIZE))==expected,'complete constructor arena')
    expected_calls=[['diagnostic',2,0x9a7074]]
    for i,off in enumerate((12,20,28)):
        b=BACKENDS+i*0x100
        expected_calls += [['open',OWNER+off,STACK+0x8000-0x94,512],['allocate',44,b],
                           ['CreateSemaphoreA',[0,1,1,0],0x70000000+i],['bind',OWNER+off,b],
                           ['InterlockedIncrement',b+8,1]]
    expected_calls += [['write',OWNER+12,1,'e7'],['allocate',532,HEAP],['write-return',1],
                       ['write',OWNER+12,128,bytes(128).hex()],['write-return',128],['diagnostic',2,0x9a7054,231]]
    require(calls==expected_calls,'exact constructor ordered calls')
    expected_entries=['004097aa','0041c2a0']+['007ce610']*3
    expected_entries += ['007ce7a0','007f8ce0','007f8b90','00815320','007ce720','007f8be0']*3
    expected_entries += ['0040704a','0041c580','007f8ea0','007f9050','0040704a','0041c580','007f8ea0']
    require(entries==expected_entries,'exact constructor entry order')
    constructor={'arena_hex':bytes(u.mem_read(OWNER,ARENA_SIZE)).hex(),'calls':list(calls),
                 'entries':list(entries),'native_arena_writes':list(writes)}
    # Append through actual recording producer without replacing native bindings.
    require(invoke(0x41cd50,OWNER,0x12345637)==0,'producer diagnostic return')
    expected[HEAP+20+129-OWNER]=55
    for off,val in ((24,HEAP+20+130),(28,130),(32,130)): expect(BACKENDS+off,val)
    require(bytes(u.mem_read(OWNER,ARENA_SIZE))==expected,'complete append arena')
    require(calls[len(expected_calls):]==[['write',OWNER+12,1,'37'],['diagnostic',2,0x9a70dc,0x12345637]],'append calls')
    dst=OWNER+0x5000
    require(invoke(0x7ce6d0,OWNER+12,0,0)==0,'rewind')
    require(invoke(0x4026c1,OWNER+12,dst,133)==130,'header readback count')
    expected[dst-OWNER:dst-OWNER+130]=payload+b'\x37'
    for off in (20,24): expect(BACKENDS+off,0)
    require(bytes(u.mem_read(OWNER,ARENA_SIZE))==expected,'complete readback arena')
    for i in range(3):
        invoke(0x7f90e0,BACKENDS+i*0x100)
        for off in range(12,36,4): expect(BACKENDS+i*0x100+off,0)
    expected[HEAP-OWNER:HEAP-OWNER+532]=b'\xdd'*532
    require(freed==[HEAP],'native clear reclamation')
    require(calls[len(expected_calls)+2:]==[['free',HEAP]],'roundtrip ordered boundaries')
    require(bytes(u.mem_read(OWNER,ARENA_SIZE))==expected,'complete clear arena')
    return {'poison':poison,'constructor':constructor,'payload_hex':payload.hex(),
            'roundtrip_bytes':130,'calls':calls,'final_arena_sha256':hashlib.sha256(expected).hexdigest()}


def main():
    require(version('unicorn')=='2.1.4' and version('pefile')=='2024.8.26','dependency versions')
    raw=(ROOT/'OGData/Game.exe').read_bytes()
    require(hashlib.sha256(raw).hexdigest()==SHA,'original PE hash')
    pe=pefile.PE(data=raw); image=pe.get_memory_mapped_image(); base=pe.OPTIONAL_HEADER.ImageBase
    for path,eid in DOSSIERS.items():
        d=json.loads((ROOT/'tools/rea'/path).read_text())
        require(d['evidence_id']==eid and d['subject']['digest']['sha256']==SHA,'retained evidence identity')
    imports={s.address:s.name.decode() if s.name else str(s.ordinal)
             for dll in pe.DIRECTORY_ENTRY_IMPORT for s in dll.imports}
    for address,encoded in ((0x81532b,'ff150c8fc600'),(0x7f8be4,'ff15a48ec600')):
        require(image[address-base:address-base+6]==bytes.fromhex(encoded),'injected IAT call bytes')
    require(imports[0xc68f0c]=='CreateSemaphoreA' and imports[0xc68ea4]=='InterlockedIncrement','IAT boundary identity')
    rows=[run(image,base,p) for p in (0xa5,0x5a)]
    negatives=[]
    for name,address,old,new in [('capacity',0x7f8d19,'894624','909090'),
                                  ('header zeroing',0x41c44c,'f3ab','9090'),
                                  ('token231',0x41c46a,'e7','e6')]:
        mutated=bytearray(image); old=bytes.fromhex(old); new=bytes.fromhex(new)
        require(mutated[address-base:address-base+len(old)]==old,'negative original bytes')
        mutated[address-base:address-base+len(old)]=new
        try: run(bytes(mutated),base)
        except RuntimeError as error:
            expected_reason='allocation order and size' if name=='capacity' else 'complete constructor arena'
            require(str(error)==expected_reason,'specific negative rejection: '+str(error))
            negatives.append({'name':name,'address':f'{address:08x}','detected':str(error)})
        else: raise RuntimeError('negative escaped: '+name)
    print(json.dumps({'sha256':SHA,'dossiers':DOSSIERS,'cases':rows,'negative_controls':negatives,
        'limitations':['Injected CRT allocator/free, CreateSemaphoreA handles and InterlockedIncrement effect; diagnostic no-op.',
                       'Success path only; no allocation failure, concurrent refcounts or Windows semaphore behavior.',
                       'Header is read back as bytes, not dispatched through replay class11.',
                       'Native block clear exercised; backend object/semaphore destruction not exercised.',
                       'Complete arena checks, not full PE/stack/register parity. FS=0 scratch and relocated owner admitted.',
                       'No gameplay port, ordinary-session or runtime/9090 access.']},indent=2))

if __name__=='__main__': main()
