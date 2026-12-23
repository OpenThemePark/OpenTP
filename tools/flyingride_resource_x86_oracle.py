#!/usr/bin/env python3
"""SHA-bound original-instruction resource oracle. No game process or OS calls.

Run using /home/bazzite/tools/opentpi-oracle-venv/bin/python. The only injected
services are positioned-sound allocation and Enter/LeaveCriticalSection. Native
registry lookup, channel writes, position copies and release flags all execute.
The embedded test payload is checked, never silently updated by --check.
"""
from __future__ import annotations
import argparse
import base64
import gzip
import hashlib
import json
import re
import struct
from pathlib import Path
from flyingride_x86_oracle import Oracle, require_runtime_versions, signed
from unicorn import Uc, UC_ARCH_X86, UC_MODE_32, UC_HOOK_CODE
from unicorn.x86_const import UC_X86_REG_EAX, UC_X86_REG_ESP, UC_X86_REG_EIP, UC_X86_REG_ECX, UC_X86_REG_FPCW

ROOT = Path(__file__).resolve().parents[1]
BASE, SIZE, STACK, STOP, ALLOC = 0x2000000, 0x10000, 0x3000000, 0x300f000, 0x300f100
GLOBALS = [0xadf07c, 0xadf088, 0xadf080, 0xb8c5b8, 0xb8c5c8]
TEST = ROOT / 'source/OpenTP.Simulation.Tests/FlyingRideResourceCoreTests.cs'

def pack(n):
    return struct.pack('<I', n & 0xffffffff)

def fixture(name, index=7, generation=0xabcd):
    handle = signed(generation << 16 | index)
    page = BASE + (0x1000 if index < 100 else 0x3000)
    resource = page + 12 + index % 100 * 0x50
    writes = [[0,1],[4,1],[8,BASE+0x100],[12,1],[16,BASE+0x5000],
              [0x100,BASE+0x180],[0x104,BASE+0x200],[0x188,ALLOC],
              [0x200,0x948c78],[0x220,BASE+0x300], [0x31c,BASE+0x1000],
              [0x1008,BASE+0x3000],[0x3008,0],
              [resource-BASE,0x948ec8],[resource-BASE+0x24,0],
              [resource-BASE+0x2c,handle],[resource-BASE+0x30,0],[resource-BASE+0x4c,BASE+0x4000],
              [0x4000,0x0a070a00],[0x4004,0x44332211],
              [0x5000,BASE+0x5100],[0x5008,77],[0x5014,88],
              [0x5100,0],[0x5108,88],[0x511c,BASE+0x5400],[0x518c,11],
              [0x5400,0x4321],[0x5428,0x1234]]
    return dict(name=name, fill=29, writes=writes, handle=handle, resource=resource,
                allocation_return=handle, allocation_writes=[[resource-BASE+0x2c,handle]],
                enter_writes=[], leave_writes=[], allocation_mutations=[],
                operations=[['create',77,0,0xabcdef,0,-300,14000,16777217],
                            ['adjust',handle,10,80],['move',handle,-2147483648,16777219,2147483647],
                            ['release',handle]])

def cases():
    out=[]
    for index in (0,7,99,100,199):
        for generation in (0,0xabcd,0xffff):
            c=fixture(f'lifecycle-{index}-{generation}',index,generation); out.append(c)
    for mode,init in ((0,1),(1,0),(0,0),(-1,-1)):
        c=fixture(f'gates-{mode}-{init}'); c['writes'] += [[0,mode],[4,init]]; out.append(c)
    for selector in (-2147483648,-1,0,10,11,2147483647):
        c=fixture(f'resolve-{selector}'); c['operations']=[['resolve',77,selector],['create',77,-9,33,selector,1,2,3]]; out.append(c)
    for label,extra in [('disabled',[[12,0]]),('empty',[[16,0]]),('missing-key',[[0x5008,78]]),
                        ('missing-parent',[[0x5014,99]]),('negative-count',[[0x518c,-1]]),
                        ('zero-sound',[[0x5400,0]]),('duplicate-key',[[0x5108,77]])]:
        c=fixture(label); c['writes'] += extra; out.append(c)
    for selector in (0,7,10,256,266,-246):
        for amount in (0,80,256,-1):
            c=fixture(f'tag-{selector}-{amount}'); c['operations']=[['adjust',c['handle'],selector,amount]]; out.append(c)
    for label,h in [('zero',0),('stale',0x12340007),('missing-page',0x123400c8)]:
        c=fixture(label); c['operations']=[['adjust',h,10,80],['move',h,1,2,3],['release',h]]; out.append(c)
    c=fixture('no-registry'); c['writes'] += [[0x220,0]]; c['operations']=[['adjust',c['handle'],10,80],['release',c['handle']]]; out.append(c)
    c=fixture('enter-invalidates-generation'); c['enter_writes']=[[c['resource']-BASE+0x2c,44]]; out.append(c)
    c=fixture('leave-retains-selected-pointer'); c['leave_writes']=[[0x31c,0],[c['resource']-BASE+0x30,0x80000000]]; out.append(c)
    c=fixture('allocate-disables-later-services'); c['allocation_mutations']=[[0,0],[16,0]]; out.append(c)
    c=fixture('adjust-protected-refresh'); c['writes'] += [[c['resource']-BASE+0x30,0x4000]]; out.append(c)
    c=fixture('release-repeat'); c['operations']=[['release',c['handle']],['release',c['handle']],['move',c['handle'],3,4,5]]; out.append(c)
    return out

class ResourceOracle(Oracle):
    def run_resource(self, c):
        u=Uc(UC_ARCH_X86,UC_MODE_32)
        u.mem_map(self.base,self.image_size); u.mem_write(self.base,self.mapped)
        u.mem_map(BASE,SIZE); u.mem_map(STACK,0x10000); u.mem_map(0,0x1000)
        image=bytearray((i*37+c['fill'])&255 for i in range(SIZE))
        for off,val in c['writes']: image[off:off+4]=pack(val)
        u.mem_write(BASE,bytes(image)); calls=[]
        def read(a): return struct.unpack('<I',u.mem_read(a,4))[0]
        def sync_to_globals():
            for i,a in enumerate(GLOBALS): u.mem_write(a,bytes(u.mem_read(BASE+i*4,4)))
        def sync_from_globals():
            for i,a in enumerate(GLOBALS): u.mem_write(BASE+i*4,bytes(u.mem_read(a,4)))
        def mutations(writes):
            for off,val in writes: u.mem_write(BASE+off,pack(val))
            sync_to_globals()
        sync_to_globals()
        enter,leave=read(0xc68f9c),read(0xc68f60)
        # Capture PE original vtable identity; no fabricated backend methods.
        for address,expected in [(0x948c78+12,0x89fbe0),(0x948c78+20,0x89faa0),
                                  (0x948c78+24,0x89fac0),(0x948ec8+36,0x8a3330),
                                  (0x948ec8+40,0x8a31d0),(0x93ed5c,0x89c400)]:
            if read(address)!=expected: raise RuntimeError('Vtable identity mismatch')
        def ret(value,cleanup):
            sp=u.reg_read(UC_X86_REG_ESP); dest=read(sp)
            u.reg_write(UC_X86_REG_EAX,value&0xffffffff)
            u.reg_write(UC_X86_REG_ESP,sp+4+cleanup); u.reg_write(UC_X86_REG_EIP,dest)
        ranges=[(0x657950,0x65798c),(0x6b0cd0,0x6b0d28),(0x652860,0x6528e8),
                (0x652390,0x6523c0),(0x652c40,0x652c8c),(0x652cb0,0x652cee),
                (0x89c840,0x89c853),(0x89c860,0x89c87a),(0x89c8b0,0x89c8c9),
                (0x89fc80,0x89fc95),(0x89c400,0x89c41b),
                (0x89faa0,0x89fabc),(0x89fac0,0x89fb15),(0x89fbe0,0x89fc05),
                (0x89d340,0x89d371),(0x89d380,0x89d3ac),(0x89d590,0x89d625),
                (0x89d8e0,0x89d931),(0x8a31d0,0x8a322e),(0x8a3230,0x8a332d),
                (0x8a3330,0x8a348d),(0x8a4230,0x8a42d8),(0x89dee0,0x89dee6)]
        def hook(machine,a,size,data):
            sp=machine.reg_read(UC_X86_REG_ESP)
            if a==STOP: machine.emu_stop(); return
            if a==ALLOC:
                request=bytes(machine.mem_read(read(sp+8),28))
                calls.append('allocate:'+str(machine.reg_read(UC_X86_REG_ECX))+':'+str(signed(read(sp+4)))+':'+request.hex())
                mutations(c['allocation_writes']+c['allocation_mutations']); ret(c['allocation_return'],8); return
            if a in (enter,leave):
                label='enter' if a==enter else 'leave'
                calls.append(label+':'+str(read(sp+4)))
                mutations(c[label+'_writes']); ret(0,4); return
            if a in (0x409db3,0x402dab): return
            if not any(lo<=a<hi for lo,hi in ranges): raise RuntimeError(f'Unadmitted instruction {a:08x}')
        u.hook_add(UC_HOOK_CODE,hook); results=[]
        targets={'create':0x657950,'resolve':0x6b0cd0,'adjust':0x652390,'move':0x652c40,'release':0x652cb0}
        for op,*args in c['operations']:
            sp=STACK+0xe000
            u.mem_write(sp,pack(STOP)+b''.join(pack(x) for x in args))
            u.reg_write(UC_X86_REG_ESP,sp); u.reg_write(UC_X86_REG_FPCW,0x37f)
            u.emu_start(targets[op],STOP+1,count=20000)
            if u.reg_read(UC_X86_REG_EIP)!=STOP: raise RuntimeError('Instruction limit reached')
            results.append(None if op=='release' else signed(u.reg_read(UC_X86_REG_EAX)))
        sync_from_globals(); after=bytes(u.mem_read(BASE,SIZE))
        return dict(c, results=results, calls=calls, image_sha256=hashlib.sha256(after).hexdigest())

def generate():
    require_runtime_versions()
    o=ResourceOracle(ROOT/'OGData/Game.exe')
    return {'sha256':hashlib.sha256((ROOT/'OGData/Game.exe').read_bytes()).hexdigest(),
            'cases':[o.run_resource(c) for c in cases()]}

def main():
    p=argparse.ArgumentParser(); p.add_argument('--check',action='store_true'); p.add_argument('--output',type=Path); args=p.parse_args()
    result=generate()
    if args.check:
        if args.output: expected=json.loads(args.output.read_text())
        else:
            m=re.search(r'// RESOURCE_ORACLE_BASE64\n\s*"([A-Za-z0-9+/=]+)"',TEST.read_text())
            if not m: raise RuntimeError('Embedded oracle payload missing')
            expected=json.loads(gzip.decompress(base64.b64decode(m.group(1))))
        if expected!=result: raise RuntimeError('Original-instruction resource fixture mismatch')
    elif args.output:
        with args.output.open('x') as f: json.dump(result,f,separators=(',',':'))
    else:
        print(base64.b64encode(gzip.compress(json.dumps(result,separators=(',',':')).encode(),mtime=0)).decode())
    print(json.dumps({'cases':len(result['cases']),'verified':args.check,'sha256':result['sha256']}))

if __name__=='__main__': main()
