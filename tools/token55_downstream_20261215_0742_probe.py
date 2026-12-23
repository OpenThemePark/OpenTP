#!/usr/bin/env python3
"""Research-only original token55 -> bounds body -> original CRT execution.
No runtime attachment, external calls, code substitutions or PE file writes.
"""
import sys
sys.dont_write_bytecode = True
import hashlib
import itertools
import json
import math
import struct
from pathlib import Path
from importlib.metadata import version
import pefile
from unicorn import Uc, UcError, UC_ARCH_X86, UC_MODE_32, UC_HOOK_CODE, UC_HOOK_MEM_WRITE
from unicorn.x86_const import *
ROOT = Path(__file__).resolve().parents[1]
SHA = '6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7'
OBJ, STACK, STOP = 0x2000000, 0x3000000, 0x2007f00
CFG, GROUP = OBJ+0x1000, OBJ+0x2000
NODES = [OBJ+0x3000+i*0x200 for i in range(4)]
DATA = [OBJ+0x4000+i*0x100 for i in range(4)]
PTR, FLAGS, REC = 0xa14c34, 0xa25634, 0xa03c70
OUT = [0xa17ec0,0xa14c94,0xa183e4,0xa14c20]
def require(ok, message):
    if not ok: raise RuntimeError(message)
def signed(v): return (v+0x80000000)%0x100000000-0x80000000
def digest(b): return hashlib.sha256(b).hexdigest()

def run(image,base,case):
    u=Uc(UC_ARCH_X86,UC_MODE_32)
    n=(len(image)+4095)&~4095
    for a,size,fill in [(base,n,None),(OBJ,0x8000,case.get('poison',0xa5)),(STACK,0x10000,0x5a)]:
        u.mem_map(a,size)
        if fill is not None: u.mem_write(a,bytes([fill])*size)
    u.mem_write(base,image)
    def put(a,v): u.mem_write(a,struct.pack('<I',v&0xffffffff))
    def get(a): return struct.unpack('<I',u.mem_read(a,4))[0]
    mode=case.get('mode',0); flags=case.get('flags',0); clear=case.get('clear',False)
    eff=flags&0xffffbfbf if clear else flags
    source=case.get('source',100)
    put(PTR,OBJ);put(OBJ,0xffffffff);put(OBJ+4,CFG);put(OBJ+0x3c,2 if mode else 0)
    put(CFG,2 if clear else 0);put(CFG+0x148,source);put(CFG+0x268,case.get('alternate',81))
    put(FLAGS,flags);put(0xa2560c,2);put(0xa25640,2)
    put(REC,1);put(REC+0x24,1);put(0xa256a8,GROUP)
    put(OBJ+0x60,NODES[0]);put(OBJ+0x58,NODES[1]);put(GROUP+0x68,NODES[2]);put(GROUP+0x64,NODES[3])
    xy=case.get('xy',[60,70])
    for i,(node,data) in enumerate(zip(NODES,DATA)):
        put(node+8,(0x2000 if i==1 and case.get('skip',True) else 0) | (0x10000 if i==2 and case.get('fallback',False) else 0))
        put(node+0x68,NODES[0] if i==1 else 0);put(node+0x100,data)
        put(data+0xc,xy[0]+i*7);put(data+0x10,xy[1]+i*11)
    if case.get('null',False):put(OBJ+0x58,0)
    bounds=case.get('bounds',[10,200,30,160])
    for a,v in zip([0xa2aa5c,0xa2abe4,0xa2ab54,0xa2ac44],bounds):put(a,v)
    for a in OUT:put(a,0xdecafbad)
    sp=STACK+0x8000;put(sp,STOP);u.reg_write(UC_X86_REG_ESP,sp)
    cw=case.get('cw',0x27f);u.reg_write(UC_X86_REG_FPCW,cw)
    saved={r:0x12340000+i for i,r in enumerate([UC_X86_REG_EBX,UC_X86_REG_ESI,UC_X86_REG_EDI,UC_X86_REG_EBP])}
    for r,v in saved.items():u.reg_write(r,v)
    regions=[('PE',base,n),('objects',OBJ,0x8000),('stack',STACK,0x10000)]
    before={name:bytes(u.mem_read(a,size)) for name,a,size in regions}
    expected=bytearray(before['PE']);expected_obj=bytearray(before['objects'])
    def exp(a,v):struct.pack_into('<I',expected,a-base,v&0xffffffff)
    exp(FLAGS,eff);exp(0xa2560c,1);exp(0xa25640,0)
    struct.pack_into('<I',expected_obj,0,0xffffdfff)
    selected=(3 if mode and case.get('fallback',False) else 2) if eff&0x100 else (0 if mode or case.get('skip',True) else 1)
    value=case.get('alternate',81) if eff&0x4040 else source
    radius=math.isqrt(value)+1
    x=signed(xy[0]+selected*7);y=signed(xy[1]+selected*11)
    lo=signed(bounds[0]);ux=signed(bounds[0]+bounds[1]);uy=signed(bounds[2]+bounds[3])
    values=[signed(y+radius) if signed(y+radius)<uy else signed(uy-1),
            signed(x+radius) if signed(x+radius)<ux else signed(ux-1),
            max(signed(x-radius),lo),max(signed(y-radius),lo)]
    fault_expected=case.get('null',False)
    if not fault_expected:
        for a,v in zip(OUT,values):exp(a,v)
    entries=[];writes=[];crt=[];trace=[]
    entry_set={0x409aa7,0x48d490,0x407e4b,0x41cd50,0x403e4f,0x4748c0,0x86fab0}
    def code(uc,a,size,_):
        trace.append(f'{a:08x}')
        require(a in entry_set or 0x48d490<=a<=0x48d4f0 or 0x41cd50<=a<0x41ce00 or 0x4748c0<=a<=0x4749ea or 0x86fab0<=a<=0x86fad6,'instruction admission')
        if a in entry_set:entries.append(f'{a:08x}')
        if a==0x41cd50:require(uc.reg_read(UC_X86_REG_ECX)==REC and get(uc.reg_read(UC_X86_REG_ESP)+4)==55,'producer contract')
        if a==0x47492a and not fault_expected:require(uc.reg_read(UC_X86_REG_EAX)==NODES[selected],'selected node')
        if a==0x47497d:
            q=struct.unpack('<Q',uc.mem_read(uc.reg_read(UC_X86_REG_ESP)+0x10,8))[0]
            require(q==value,'zero extended source');crt.append({'fild_qword':q})
        if a==0x474988:
            require(uc.reg_read(UC_X86_REG_EAX)==math.isqrt(value),'CRT integer conversion')
            require(uc.reg_read(UC_X86_REG_EDX)==0,'CRT high DWORD')
            require(uc.reg_read(UC_X86_REG_FPCW)==cw,'CRT control word restoration')
            crt.append({'eax':uc.reg_read(UC_X86_REG_EAX),'edx':0,'cw':uc.reg_read(UC_X86_REG_FPCW)})
    def write(uc,access,a,size,value,_):
        require(any(start<=a and a+size<=start+length for _,start,length in regions),'write admission')
        writes.append([f'{uc.reg_read(UC_X86_REG_EIP):08x}',f'{a:08x}',size,value])
    u.hook_add(UC_HOOK_CODE,code);u.hook_add(UC_HOOK_MEM_WRITE,write)
    fault=None
    try:u.emu_start(0x409aa7,STOP,count=1000)
    except UcError as e:
        require(fault_expected and u.reg_read(UC_X86_REG_EIP)==0x47492a,'unexpected fault '+str(e))
        fault={'eip':'0047492a','error':str(e)}
    if fault_expected:require(fault is not None,'expected null fault')
    else:
        require(u.reg_read(UC_X86_REG_EIP)==STOP,'bounded return')
        require(u.reg_read(UC_X86_REG_ESP)==sp+4,'stack cleanup')
        require(all(u.reg_read(r)==v for r,v in saved.items()),'callee saved registers')
        require(entries==['00409aa7','0048d490','00407e4b','0041cd50','00403e4f','004748c0','0086fab0'],'entry order')
        require([int(w[1],16) for w in writes if int(w[1],16) in OUT]==OUT,'output store order')
    require(bytes(u.mem_read(base,n))==expected,'complete PE effects')
    require(bytes(u.mem_read(OBJ,0x8000))==expected_obj,'complete object effects')
    memory=[]
    for name,a,size in regions:
        after=bytes(u.mem_read(a,size));old=before[name]
        # Skip identical pages without losing any changed-byte coverage.
        changed=[]
        for off in range(0,size,4096):
            if old[off:off+4096]!=after[off:off+4096]:
                changed.extend([f'{a+j:08x}',old[j],after[j]] for j in range(off,min(off+4096,size)) if old[j]!=after[j])
        memory.append({'region':name,'size':size,'before_sha256':digest(old),'after_sha256':digest(after),'changed_bytes':changed})
    return {'case':case,'entries':entries,'selected_node':None if fault else f'{NODES[selected]:08x}',
            'crt':crt,'outputs':None if fault else [get(a) for a in OUT],'native_writes':writes,'trace':trace,'memory':memory,'fault':fault}

def main():
    require(version('unicorn')=='2.1.4' and version('pefile')=='2024.8.26','versions')
    raw=(ROOT/'OGData/Game.exe').read_bytes();require(digest(raw)==SHA,'original PE hash')
    pe=pefile.PE(data=raw);image=pe.get_memory_mapped_image();base=pe.OPTIONAL_HEADER.ImageBase
    dossier=json.loads((ROOT/'tools/rea/token55-slice-20261215-0701-evidence/downstream.json').read_text())
    require(dossier['subject']['digest']['sha256']==SHA,'dossier SHA')
    require(dossier['normalized_result']['procedure']['body']['total_bytes']==299,'complete retained body')
    cases=[{'mode':m,'flags':f,'fallback':fb,'clear':c} for m,f,fb,c in itertools.product((0,1),(0,0x100,0x40,0x4140),(False,True),(False,True))]
    cases += [{'source':v,'cw':cw,'xy':[-17,2147483640]} for v,cw in itertools.product((0,1,2,15,16,17,0x80000000,0xffffffff),(0x27f,0x67f,0xa7f,0xe7f))]
    cases += [{'skip':False},{'bounds':[-100,200,-50,125],'xy':[-120,-130]},
              {'bounds':[0x7ffffff0,100,0x7ffffff0,100],'xy':[5,8]}, {'null':True}]
    rows=[run(image,base,c) for c in cases]
    negatives=[]
    for name,a,old,new,case,reason in [
        ('remove increment',0x474988,'40','90',{},'complete PE effects'),
        ('wrong high widening DWORD',0x474975,'00000000','01000000',{},'zero extended source'),
        ('remove CRT truncation rounding override',0x86fabf,'80cc0c','909090',{'source':15},'CRT integer conversion')]:
        changed=bytearray(image);old=bytes.fromhex(old);new=bytes.fromhex(new)
        require(changed[a-base:a-base+len(old)]==old,'mutation original bytes '+name)
        changed[a-base:a-base+len(old)]=new
        try:run(bytes(changed),base,case)
        except RuntimeError as e:
            require(str(e)==reason,'negative reason '+str(e));negatives.append({'name':name,'address':f'{a:08x}','rejection':str(e)})
        else:raise RuntimeError('escaped negative '+name)
    require(len(rows)==2*4*2*2+8*4+4 and len(negatives)==3,'totals')
    print(json.dumps({'sha256':SHA,'dossier_evidence_id':dossier['evidence_id'],'case_count':len(rows),'cases':rows,'negative_controls':negatives,
        'limitations':['Controlled Unicorn original-instruction execution, not hardware x87 or original game process.',
        'PC53, masked exceptions, initially empty x87 stack; four rounding modes. No PC24, nonfinite or preexisting stack qualification.',
        'Owner/node/config/bounds and replay-active producer guard are explicit synthetic fixtures; no constructor or runtime resource binding.',
        'Full PE/object postimages checked; complete stack diffs retained, not full stack parity.',
        'No injected service results; original CRT executes. No production code, runtime access, staging or commits.']},indent=2))
if __name__=='__main__':main()
