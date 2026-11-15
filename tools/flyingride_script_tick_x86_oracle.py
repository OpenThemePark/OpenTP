#!/usr/bin/env python3
"""Execute SHA-bound 006a6cf0 and the two native TOUR setters in Unicorn.
All other calls are declared, ordered, fixture-controlled boundaries; not game execution.
No validation uses assert (including when replayed with python -O).
"""
from __future__ import annotations
import argparse, base64, gzip, hashlib, json, re, struct
from pathlib import Path
from flyingride_x86_oracle import Oracle, require_runtime_versions
from unicorn import Uc, UC_ARCH_X86, UC_MODE_32, UC_HOOK_CODE
from unicorn.x86_const import UC_X86_REG_EAX, UC_X86_REG_ESP, UC_X86_REG_EIP, UC_X86_REG_FPCW
ROOT = Path(__file__).resolve().parents[1]
SHA = '6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7'
REGIONS = [0x200000, 0x930000, 0xa30000, 0xaa0000, 0xb80000]
C, D, E, V, O, P = 0x200100, 0x200300, 0x200500, 0x201000, 0x202000, 0x204000
STOP, STACK = 0x300f000, 0x3000000
ARITY = {0x6a73a0:1,0x4e0a70:2,0x6b5e60:2,0x6b5ee0:2,0x47c690:2,0x694370:2,0x6af510:2,0x652c40:4}
THUNKS = {0x40299b,0x408062,0x402f9a,0x40504c,0x401c5d,0x40bcd0,0x40c63a}
CONSTANTS = {0x93ad04:0x3c23d70a,0x93aa78:0x3f000000,0x93abe8:0x3a83126f,0x93a038:0}
def pack(n): return struct.pack('<I',n&0xffffffff)
def fixture(name):
    w=[[0xb8c5b8,1],[0xb8c5bc,0],[0xb8c5b4,99],[0xb8c5c8,C],[0xb8c5cc,0x87654321],
       [C,0],[C+8,1],[C+0x18,0x207000],[C+0x1c,V],[C+0x94,2],[C+0x98,77],[C+0xb8,1],
       [D+8,9],[D+0x18,0x207000],[D+0x1c,V+0x100],[D+0x94,1],[D+0xb8,1],
       [E+8,17],[E+0x18,0x207000],[E+0x1c,V+0x200],[E+0x94,1],[E+0xb8,1],
       [0xb8ec28,O],[0xb8ec2c,P],[C+0xc0,0x1234ffed],[V+12,123456789]]
    for i in range(20): w += [[O+0xe0+i*0xe4,1000+i],[P+0xe0+i*0xe4,2000+i]]
    for a,v in CONSTANTS.items(): w.append([a,v])
    for i in range(128): w.append([0x208000+i*16,(i*0x1234567)^0xaabbccdd])
    return dict(name=name,writes=w,actions=[])
def cases():
    out=[]
    def add(name,w=(),actions=()):
        c=fixture(name); c['writes']+=list(w); c['actions']=list(actions);out.append(c);return c
    add('disabled',[[0xb8c5b8,0],[C+0x3c,-1]])
    add('empty-wrap',[[0xb8c5c8,0],[0xb8c5bc,-1]])
    for counter in (-1,0,0x7fffffff,0xffffffff):
        for ident in range(8): add(f'stagger-{counter}-{ident}',[[0xb8c5bc,counter],[C+8,ident],[C+0xb8,0]])
    for budget in (-2147483648,-1,0,1,3): add(f'budget-{budget}',[[C+0x94,budget]])
    add('linked-order',[[C,D],[D,E]])
    add('disabled-context-cleanup-retains-next',[[C,D],[C+0xec,1],[C+0x3c,-1]],
        [dict(address=0x6af510,ordinal=1,writes=[[C,0],[D+0x94,2],[0xb8c5cc,123]])])
    add('pc-gate',actions=[dict(address=0x6a73a0,ordinal=1,writes=[[C+0x3c,-1]])])
    add('global-budget-suppression',actions=[dict(address=0x6a73a0,ordinal=1,writes=[[0xb8c5b4,1]]),
        dict(address=0x6a73a0,ordinal=2,writes=[[C+0x98,0],[C+0x3c,-1]])])
    add('reload-remaining-and-next',[[C,D]], [dict(address=0x6a73a0,ordinal=1,writes=[[C+0x98,1],[C,E]])])
    add('no-bytecode-keeps-global-and-budget',[[C+0x18,0]])
    for value in (-2147483648,-1001,-19,0,19,2147483647):
        add(f'controls-{value}',[[C+0x8c,4],[C+0x9c,1],[V+12,value],[C+0xc0,value]])
    for owner in (-1,0,1,2,99,100): add(f'owner-{owner}',[[C+0x9c,owner],[C+0x8c,4]])
    add('control-reloads',[[C+0x9c,1],[C+0x8c,4],[C+0xe0,77],[C+0xac,1],[0xaa18c4,0x206000],[0x206030,88],[C+12,9],[C,D]],
        [dict(address=0x6b5e60,ordinal=1,writes=[[C+0x9c,2],[C+0xc0,0xffff8001]]),
         dict(address=0x6b5ee0,ordinal=1,writes=[[C+0xc0,31]]),
         dict(address=0x47c690,ordinal=1,writes=[[C+0xc0,0xfffffff5]])])
    add('asset-callback-reloads',[[C+0xc8,2],[0xa327ac,0x206100],[C+0xe4,999]],
        [dict(address=0x4e0a70,ordinal=1,writes=[[C+0x9c,1],[C+0x8c,4]])])
    add('disabled-skips-effects',[[C+0xec,1],[C+0xb0,0x207100],[0x207108,1],[0x207110,0]])
    add('negative-and-unknown-effects',[[C+0xb0,0x207100],[0x207100,0x207140],[0x207108,1],[0x207110,-1],[0x207148,11]])
    add('stagger-effects-skip-not-turbo',[[C+0xb0,0x207100],[0x207108,3],[C+8,2]])
    # Types 3..10 use original __ftol; finite signed-int32-range float triples admitted here.
    for typ in range(3,11):
        add(f'effect-{typ}',[[C+0xc8,2],[0xa327ac,0x206100],[0x206108,0x206200],[0x206228,0x206300],
            [0x206304,0x206400],[0x206404,0x206500],[0x206530,0x3fc00000],[0x206534,0xc0200000],[0x206538,0x40600000],
            [C+0xb0,0x207100],[0x207108,typ],[0x20710c,77]],
            [dict(address=0x652c40,ordinal=1,writes=[[0x207100,0x207140],[0x207148,99]])])
    add('initial-negative-pc-still-controls',[[C+0x3c,-1],[C+0x9c,1]])
    add('remaining-underflows-and-pc-stops',actions=[dict(address=0x6a73a0,ordinal=1,writes=[[C+0x98,-2147483648],[C+0x3c,-1]])])
    add('bytecode-gate-only-before-loop',actions=[dict(address=0x6a73a0,ordinal=1,writes=[[C+0x18,0]])])
    add('global-disable-not-retested-for-next',[[C,D]], [dict(address=0x6a73a0,ordinal=1,writes=[[0xb8c5b8,0]])])
    add('counter-reloaded-for-next-context',[[C,D],[D+0xb8,0]], [dict(address=0x6a73a0,ordinal=1,writes=[[0xb8c5bc,10]])])
    add('signed-count-three-skips-speed',[[C+0x9c,1],[C+0x8c,3]])
    for control in (-32768,-1,0,32767):
        for factor in (-32768,32767):
            add(f'asset-numerical-{control}-{factor}',[[C+0xc8,2],[0xa327ac,0x206100],[C+0xc0,control],[C+0xe4,factor]])
    add('effect-missing-part-zero-position',[[C+0xc8,2],[0xa327ac,0x206100],[0x206108,0x206200],
        [0x206228,0x206300],[0x206304,0x206400],[C+0xb0,0x207100],[0x207108,3],[0x20710c,77]])
    return out
class TickOracle(Oracle):
    def run_tick(self,c):
        u=Uc(UC_ARCH_X86,UC_MODE_32);u.mem_map(self.base,self.image_size);u.mem_write(self.base,self.mapped)
        u.mem_map(0x200000,0x10000);u.mem_map(STACK,0x10000)
        for a in REGIONS: u.mem_write(a,bytes(0x10000))
        for a,v in c['writes']: u.mem_write(a,pack(v))
        read=lambda a:struct.unpack('<I',u.mem_read(a,4))[0]
        calls=[];counts={}
        def hook(m,a,size,data):
            if a==STOP: m.emu_stop();return
            if a in ARITY:
                sp=m.reg_read(UC_X86_REG_ESP);args=[read(sp+4+i*4) for i in range(ARITY[a])]
                calls.append([a,args]);counts[a]=counts.get(a,0)+1
                if a==0x6a73a0:u.mem_write(args[0]+0x3c,pack(read(args[0]+0x3c)+1))
                for act in c['actions']:
                    if act['address']==a and act['ordinal']==counts[a]:
                        for addr,v in act['writes']:u.mem_write(addr,pack(v))
                if a not in (0x6b5e60,0x6b5ee0):
                    m.reg_write(UC_X86_REG_EAX,0);m.reg_write(UC_X86_REG_EIP,read(sp));m.reg_write(UC_X86_REG_ESP,sp+4)
                return
            if a in THUNKS:return
            if 0x6a6cf0<=a<0x6a70ff or 0x6b5e60<=a<0x6b5eb8 or 0x6b5ee0<=a<0x6b5f11 or 0x86fab0<=a<0x86fb40:return
            raise RuntimeError(f'Unadmitted instruction {a:08x}')
        u.hook_add(UC_HOOK_CODE,hook);sp=STACK+0xe000;u.mem_write(sp,pack(STOP));u.reg_write(UC_X86_REG_ESP,sp);u.reg_write(UC_X86_REG_FPCW,0x27f)
        u.emu_start(0x6a6cf0,STOP+1,count=100000)
        if u.reg_read(UC_X86_REG_EIP)!=STOP:raise RuntimeError('Instruction limit reached')
        post=b''.join(bytes(u.mem_read(a,0x10000)) for a in REGIONS)
        return dict(c,result=u.reg_read(UC_X86_REG_EAX),calls=calls,image=base64.b64encode(gzip.compress(post,mtime=0)).decode())
def generate():
    require_runtime_versions();pe=ROOT/'OGData/Game.exe'
    if hashlib.sha256(pe.read_bytes()).hexdigest()!=SHA:raise RuntimeError('Wrong original PE SHA256')
    o=TickOracle(pe)
    for a,v in CONSTANTS.items():
        if struct.unpack('<I',o.mapped[a-o.base:a-o.base+4])[0]!=v:raise RuntimeError(f'Wrong original constant {a:x}')
    rows=[o.run_tick(c) for c in cases()]
    if len({r['name'] for r in rows})!=len(rows):raise RuntimeError('Duplicate cases')
    return dict(sha256=SHA,regions=REGIONS,cases=rows)
def main():
    p=argparse.ArgumentParser();p.add_argument('--output',type=Path);p.add_argument('--check',action='store_true');args=p.parse_args();result=generate()
    if args.check:
        if args.output:expected=json.loads(args.output.read_text())
        else:
            text=(ROOT/'source/OpenTP.Simulation.Tests/FlyingRideScriptTickCoreTests.cs').read_text();m=re.search(r'// SCRIPT_TICK_ORACLE_BASE64\n\s*"([A-Za-z0-9+/=]+)"',text)
            if not m:raise RuntimeError('Embedded original fixture missing')
            expected=json.loads(gzip.decompress(base64.b64decode(m.group(1))))
        if expected!=result:raise RuntimeError('Original script tick fixture mismatch')
    elif args.output:
        with args.output.open('x') as f:json.dump(result,f,separators=(',',':'))
    else:print(base64.b64encode(gzip.compress(json.dumps(result,separators=(',',':')).encode(),mtime=0)).decode())
    print(json.dumps(dict(cases=len(result['cases']),calls=sum(len(r['calls']) for r in result['cases']),verified=args.check,sha256=SHA)))
if __name__=='__main__':main()
