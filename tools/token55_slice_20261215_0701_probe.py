#!/usr/bin/env python3
"""SHA-bound token55 thunk/handler/producer-guard slice; downstream declared.
Research only. Does not launch the game or modify its executable/project.
"""
import hashlib
import itertools
import json
import struct
import sys
from importlib.metadata import version
sys.dont_write_bytecode = True
import pefile
from unicorn import Uc, UcError, UC_ARCH_X86, UC_MODE_32, UC_HOOK_CODE, UC_HOOK_MEM_WRITE
from unicorn.x86_const import UC_X86_REG_EAX, UC_X86_REG_ECX, UC_X86_REG_ESP, UC_X86_REG_EIP
from person_replay_controller_x86_probe import ROOT, SHA, require

EVIDENCE = ROOT/'tools/rea/token55-slice-20261215-0701-evidence'
OBJ, CHILD, STACK, STOP = 0x2000000, 0x2001000, 0x3000000, 0x2002f00
PTR, GATE1, GATE2, FLAGS, RECORDER = 0xa14c34, 0xa2560c, 0xa25640, 0xa25634, 0xa03c70


def run(image, base, gate1=2, gate2=2, child_flag=2, flags=0xffffffff,
        poison=0xa5, null=False, replace=False):
    u = Uc(UC_ARCH_X86, UC_MODE_32)
    image_size = (len(image)+4095)&~4095
    u.mem_map(base,image_size); u.mem_write(base,image)
    u.mem_map(OBJ,0x3000); u.mem_write(OBJ,bytes([poison])*0x3000)
    u.mem_map(STACK,0x10000); u.mem_write(STACK,bytes([poison])*0x10000)
    def put(a,v): u.mem_write(a,struct.pack('<I',v & 0xffffffff))
    def get(a): return struct.unpack('<I',u.mem_read(a,4))[0]
    put(PTR,0 if null else OBJ)
    put(OBJ,0xffffffff); put(OBJ+4,CHILD)
    put(CHILD,child_flag)
    # Alternate target for explicit producer-entry fixture mutation.
    put(OBJ+0x200,0x1234ffff); put(OBJ+0x204,CHILD)
    put(GATE1,gate1); put(GATE2,gate2); put(FLAGS,flags)
    # Actual producer executes, but replay-active guard suppresses re-recording.
    put(RECORDER,1); put(RECORDER+0x24,1)
    sp=STACK+0x8000
    put(sp,STOP)
    u.reg_write(UC_X86_REG_ESP,sp)
    u.reg_write(UC_X86_REG_ECX,0x12345678)
    before_pe=bytes(u.mem_read(base,image_size))
    before_obj=bytes(u.mem_read(OBJ,0x3000))
    before_stack=bytes(u.mem_read(STACK,0x10000))
    expected_pe=bytearray(before_pe); expected_obj=bytearray(before_obj)
    def exp(a,v):
        target,off=(expected_pe,a-base) if base<=a<base+image_size else (expected_obj,a-OBJ)
        struct.pack_into('<I',target,off,v & 0xffffffff)
    selected=OBJ+0x200 if replace else OBJ
    if replace: exp(PTR,selected)
    if not null:
        exp(selected,(0x1234ffff if replace else 0xffffffff)&0xffffdfff)
        if gate1==2 and gate2==2 and child_flag&2: exp(FLAGS,flags&0xffffbfbf)
        exp(GATE2,0); exp(GATE1,1)
    events=[]; writes=[]; entries=[]
    allowed={0x409aa7,0x48d490,0x407e4b,0x41cd50,0x403e4f,0x4748c0}
    def hook(uc,address,size,data):
        if address in allowed: entries.append(f'{address:08x}')
        if address==0x41cd50:
            s=uc.reg_read(UC_X86_REG_ESP)
            row=['native-producer',uc.reg_read(UC_X86_REG_ECX),get(s+4),get(RECORDER+0x24)]
            require(row==['native-producer',RECORDER,55,1],'producer contract')
            events.append(row)
            if replace: put(PTR,selected)
        elif address==0x4748c0:
            # Original tail JMP + thunk reached; service itself not executed.
            require(bytes(uc.mem_read(base,image_size))==expected_pe,'complete PE effects')
            require(bytes(uc.mem_read(OBJ,0x3000))==expected_obj,'complete object effects')
            events.append(['declared-downstream', '004748c0',get(PTR),get(GATE1),get(GATE2),get(FLAGS)])
            s=uc.reg_read(UC_X86_REG_ESP)
            uc.reg_write(UC_X86_REG_EAX,0x87654321)
            uc.reg_write(UC_X86_REG_ESP,s+4)
            uc.reg_write(UC_X86_REG_EIP,get(s))
    def memory(uc,access,address,size,value,data):
        require((base<=address and address+size<=base+image_size) or
                (OBJ<=address and address+size<=OBJ+0x3000) or
                (STACK<=address and address+size<=STACK+0x10000),'native write admission')
        writes.append([f'{uc.reg_read(UC_X86_REG_EIP):08x}',f'{address:08x}',size,value])
    u.hook_add(UC_HOOK_CODE,hook); u.hook_add(UC_HOOK_MEM_WRITE,memory)
    fault=None
    try: u.emu_start(0x409aa7,STOP,count=1000)
    except UcError as error:
        require(null and u.reg_read(UC_X86_REG_EIP)==0x48d4a1,'unexpected fault: '+str(error))
        fault={'eip':'0048d4a1','error':str(error)}
    if null:
        require(fault is not None,'null must fault before later null guard')
        require(events==[['native-producer',RECORDER,55,1]],'null ordered calls')
    else:
        require(fault is None and u.reg_read(UC_X86_REG_EIP)==STOP,'bounded return')
        require(u.reg_read(UC_X86_REG_ESP)==sp+4,'stack cleanup')
        require(u.reg_read(UC_X86_REG_EAX)==0x87654321,'tail return forwarded')
        expected_flags=flags&0xffffbfbf if gate1==2 and gate2==2 and child_flag&2 else flags
        require(events==[['native-producer',RECORDER,55,1],
                        ['declared-downstream','004748c0',selected,1,0,expected_flags]],'ordered calls')
        require(entries==['00409aa7','0048d490','00407e4b','0041cd50','00403e4f','004748c0'],'entry order')
    require(bytes(u.mem_read(base,image_size))==expected_pe,'complete PE effects')
    require(bytes(u.mem_read(OBJ,0x3000))==expected_obj,'complete object effects')
    # Retain ALL changed bytes (including stack), not only selected scalar fields.
    changes=[]
    for name,address,before in [('PE',base,before_pe),('objects',OBJ,before_obj),('stack',STACK,before_stack)]:
        after=bytes(u.mem_read(address,len(before)))
        changes.append({'region':name,'before_sha256':hashlib.sha256(before).hexdigest(),
                        'after_sha256':hashlib.sha256(after).hexdigest(),
                        'changed_bytes':[[f'{address+i:08x}',a,b] for i,(a,b) in enumerate(zip(before,after)) if a!=b]})
    return {'inputs':{'gate1':gate1,'gate2':gate2,'child_flag':child_flag,'flags':flags,'poison':poison,
                      'null':null,'producer_entry_pointer_replacement_fixture':replace},
            'entries':entries,'calls':events,'native_writes':writes,'memory':changes,'fault':fault}


def main():
    require(version('unicorn')=='2.1.4' and version('pefile')=='2024.8.26','dependency versions')
    raw=(ROOT/'OGData/Game.exe').read_bytes()
    require(hashlib.sha256(raw).hexdigest()==SHA,'original PE hash')
    pe=pefile.PE(data=raw); image=pe.get_memory_mapped_image(); base=pe.OPTIONAL_HEADER.ImageBase
    evidence=json.loads((EVIDENCE/'handler-bytes.json').read_text())
    b=evidence['normalized_result']
    require(evidence['subject']['digest']['sha256']==SHA and b['complete'] and b['returned_bytes']==97,'REA byte admission')
    require(bytes.fromhex(b['bytes_hex'])==image[0x48d490-base:0x48d4f1-base],'REA bytes equal original PE')
    ids={}
    for name in ('handler','downstream'):
        d=json.loads((EVIDENCE/(name+'.json')).read_text())
        require(d['subject']['digest']['sha256']==SHA,'dossier identity')
        ids[name]=d['evidence_id']
    rows=[run(image,base,a,b,c,f,p) for a,b,c,f,p in itertools.product((0,2),(0,2),(0,2),(0,0xffffffff),(0xa5,0x5a))]
    rows += [run(image,base,gate1=0x80000002),run(image,base,gate2=0x80000002),
             run(image,base,child_flag=0xfffffffd),run(image,base,null=True),run(image,base,replace=True)]
    negatives=[]
    for name,address,old,new,reason in [
        ('object bit clear',0x48d4a5,'df','ff','complete object effects'),
        ('gate bypass',0x48d4b4,'7522','9090','complete PE effects'),
        ('flag mask',0x48d4d4,'bfbfffff','ffffffff','complete PE effects')]:
        changed=bytearray(image); old=bytes.fromhex(old); new=bytes.fromhex(new)
        require(changed[address-base:address-base+len(old)]==old,'negative source bytes '+name)
        changed[address-base:address-base+len(old)]=new
        try: run(bytes(changed),base,gate1=0 if name=='gate bypass' else 2)
        except RuntimeError as error:
            require(str(error)==reason,'negative reason '+str(error))
            negatives.append({'name':name,'address':f'{address:08x}','detected':str(error)})
        else: raise RuntimeError('negative escaped '+name)
    require(len(rows)==2**5+5 and len(negatives)==3,'case totals')
    print(json.dumps({'sha256':SHA,'evidence_ids':ids,'case_count':len(rows),'cases':rows,'negative_controls':negatives,
        'limitations':['Controlled Unicorn fixture, not original-process/native hardware or game runtime.',
        '004748c0 body is static evidence only; injected no-op memory service returns sentinel EAX.',
        'Actual 0041cd50 executes only replay-active guard; recorder fields explicitly admitted.',
        'Null faults before late null guard; that guard is unreachable for a stable null pointer in this single-thread fixture.',
        'One explicitly labelled producer-entry pointer replacement fixture, not a native producer effect.',
        'Complete mapped PE and object postimages compared; all stack changes retained but not stack/register parity.',
        'No production edits, runtime/9090, project mutation, staging or commit.']},indent=2))

if __name__=='__main__': main()
