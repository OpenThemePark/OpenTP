#!/usr/bin/env python3
"""SHA-bound original 0040299b/004e0a70 plus connected scheduler probes.
Raw declared model/channel images; not shipped-asset loading or frame advancement.
"""
import argparse,base64,gzip,hashlib,json,re,struct
from pathlib import Path
from flyingride_x86_oracle import Oracle,require_runtime_versions
from flyingride_script_tick_x86_oracle import fixture,REGIONS,ARITY,THUNKS,CONSTANTS,C
from unicorn import Uc,UC_ARCH_X86,UC_MODE_32,UC_HOOK_CODE
from unicorn.x86_const import UC_X86_REG_EAX,UC_X86_REG_ESP,UC_X86_REG_EIP,UC_X86_REG_FPCW
ROOT=Path(__file__).resolve().parents[1]
SHA='6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7'
MODEL,CHANNELS,REPLACEMENT=0x2000100,0x2001000,0x2100000
STACK,STOP=0x3000000,0x300f000
LARGE=0x400000

def pack(v): return struct.pack('<I',v&0xffffffff)
def cases():
    rows=[]
    bits=[0,0x80000000,1,0x80000001,0x007fffff,0x00800000,0x3f800000,0xbf800000,0x7f7fffff,0xff7fffff,0x7f800000,0xff800000,0x7fc12345,0xffc12345]
    for b in bits:
        rows.append(dict(name=f'word-{b:08x}',tick=False,bits=b,count=3,writes=[],actions=[]))
    for count in [0,1,32768,65535]:
        rows.append(dict(name=f'count-{count}',tick=False,bits=0x3f800000,count=count,writes=[],actions=[]))
    for kind in ['replace','stop','grow']:
        writes={'replace':[[MODEL+0x10,REPLACEMENT]],'stop':[[MODEL+0xc,0]],'grow':[[MODEL+0xc,3<<16]]}[kind]
        rows.append(dict(name=kind,tick=False,bits=0x40000000,count=1 if kind=='grow' else 3,writes=[],actions=[dict(after_store=1,writes=writes)]))
    # Real scheduler numeric pipeline and setters; dispatcher is an explicit fixture.
    for control in [-32768,-1,0,32767]:
        for factor in [-32768,32767]:
            f=fixture(f'tick-{control}-{factor}')
            f.update(tick=True,bits=0,count=3)
            f['writes'] += [[C+0xc8,2],[0xa327ac,MODEL],[C+0xc0,control],[C+0xe4,factor],[C+0x9c,1],[C+0x8c,4]]
            rows.append(f)
    f=fixture('tick-boundary-replaces-model-and-owner'); f.update(tick=True,bits=0,count=3)
    f['writes'] += [[C+0xc8,2],[0xa327ac,MODEL],[C+0xe4,1000],[C+0x9c,1],[C+0x8c,4]]
    f['actions']=[dict(address=0x4e0a70,ordinal=1,writes=[[MODEL+0x10,REPLACEMENT],[C+0x9c,2],[C+0xc0,32767],[0xa327ac,0x206000]])]
    rows.append(f)
    return rows

def run(o,row):
    u=Uc(UC_ARCH_X86,UC_MODE_32);u.mem_map(o.base,o.image_size);u.mem_write(o.base,o.mapped)
    u.mem_map(0x2000000,LARGE);u.mem_map(STACK,0x10000)
    if row['tick']:u.mem_map(0x200000,0x10000)
    regions=[(0x2000000,LARGE)] + ([(a,0x10000) for a in REGIONS] if row['tick'] else [])
    for a,n in regions:u.mem_write(a,bytes([0xa5])*n if a==0x2000000 else bytes(n))
    writes=[[MODEL+0xc,row['count']<<16],[MODEL+0x10,CHANNELS]]+row['writes']
    for a,v in writes:u.mem_write(a,pack(v))
    row=dict(row,writes=writes)
    read=lambda a:struct.unpack('<I',u.mem_read(a,4))[0]
    calls=[];counts={};stores=0
    def hook(m,a,size,data):
        nonlocal stores
        if a==STOP:m.emu_stop();return
        if a==0x4e0a8b:
            stores+=1
            for action in row['actions']:
                if action.get('after_store')==stores:
                    for addr,v in action['writes']:m.mem_write(addr,pack(v))
        if row['tick'] and a in ARITY:
            sp=m.reg_read(UC_X86_REG_ESP);args=[read(sp+4+i*4) for i in range(ARITY[a])]
            calls.append([a,args]);counts[a]=counts.get(a,0)+1
            for action in row['actions']:
                if action.get('address')==a and action['ordinal']==counts[a]:
                    for addr,v in action['writes']:m.mem_write(addr,pack(v))
            if a==0x6a73a0:m.mem_write(args[0]+0x3c,pack(read(args[0]+0x3c)+1))
            if a not in [0x4e0a70,0x6b5e60,0x6b5ee0]:
                m.reg_write(UC_X86_REG_EAX,0);m.reg_write(UC_X86_REG_EIP,read(sp));m.reg_write(UC_X86_REG_ESP,sp+4)
            return
        if a in THUNKS or 0x4e0a70<=a<=0x4e0a99:return
        if row['tick'] and (0x6a6cf0<=a<0x6a70ff or 0x6b5e60<=a<0x6b5eb8 or 0x6b5ee0<=a<0x6b5f11):return
        raise RuntimeError(f'Unadmitted instruction {a:08x}')
    u.hook_add(UC_HOOK_CODE,hook);sp=STACK+0xe000
    u.mem_write(sp,pack(STOP)+pack(MODEL)+pack(row['bits']));u.reg_write(UC_X86_REG_ESP,sp);u.reg_write(UC_X86_REG_FPCW,0x27f)
    u.emu_start(0x6a6cf0 if row['tick'] else 0x40299b,STOP+1,count=2000000)
    if u.reg_read(UC_X86_REG_EIP)!=STOP:raise RuntimeError('Instruction limit')
    post=b''.join(bytes(u.mem_read(a,n)) for a,n in regions)
    return dict(row,regions=[list(r) for r in regions],result=u.reg_read(UC_X86_REG_EAX),calls=calls,image=base64.b64encode(gzip.compress(post,mtime=0)).decode())
def generate():
    require_runtime_versions();o=Oracle(ROOT/'OGData/Game.exe')
    for a,v in CONSTANTS.items():
        if struct.unpack_from('<I',o.mapped,a-o.base)[0]!=v:raise RuntimeError('Wrong float constant')
    return dict(sha256=SHA,cases=[run(o,c) for c in cases()])
def main():
    p=argparse.ArgumentParser();p.add_argument('--output');p.add_argument('--check',action='store_true');a=p.parse_args()
    data=generate()
    if a.output:Path(a.output).write_text(json.dumps(data,separators=(',',':')))
    if a.check:
        text=(ROOT/'source/OpenTP.Simulation.Tests/NativeSchedulerAssetControlCoreTests.cs').read_text()
        encoded=re.search(r'// ASSET_CONTROL_ORACLE_BASE64\s*"([^"]+)"',text)
        if not encoded:raise RuntimeError('Missing embedded evidence')
        expected=json.loads(gzip.decompress(base64.b64decode(encoded[1])))
        if data!=expected:raise RuntimeError('Embedded native observations differ')
    print(json.dumps(dict(sha256=SHA,cases=len(data['cases']),calls=sum(len(r['calls']) for r in data['cases']),verified=a.check)))
if __name__=='__main__':main()
