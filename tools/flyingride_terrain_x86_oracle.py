#!/usr/bin/env python3
"""SHA-bound terrain helpers: original x86 + native Linux i386 x87 corroboration.
Only named engine callbacks are fixtures. No terrain/numeric instructions replaced.
"""
from __future__ import annotations
import argparse
import base64
import hashlib
import json
import os
from pathlib import Path
import random
import struct
import subprocess
import tempfile
from flyingride_numeric_x86_oracle import load, require, SHA
from unicorn import Uc, UC_ARCH_X86, UC_MODE_32, UC_HOOK_CODE
from unicorn.x86_const import UC_X86_REG_ESP, UC_X86_REG_EIP, UC_X86_REG_EAX, UC_X86_REG_ECX, UC_X86_REG_EDI, UC_X86_REG_EBP, UC_X86_REG_FPCW

ROOT = Path(__file__).resolve().parents[1]
DATA, STACK, STOP, RUNNER = 0x2000000, 0x3000000, 0x300f000, 0x4000000
OWNER, WRAPPER, DESC, RECORD, GRID, PIXELS = [DATA + n for n in (0x100, 0x300, 0x400, 0x500, 0x700, 0x2000)]
MAP, OBJ, DEF = DATA+0x10000, DATA+0xb00, DATA+0xc00
BOUNDARIES = {0x407036:'object', 0x401357:'override', 0x4022f2:'definition', 0x40ade4:'fallback'}

def i32(n): return (n+2**31)%2**32-2**31

def patches_for(c):
    p=[]
    def raw(a,b): p.append([a,base64.b64encode(b).decode()])
    def w(a,n):raw(a,struct.pack('<I',n&0xffffffff))
    def f(a,n):raw(a,struct.pack('<f',n))
    for a,n in zip((0x9d94b8,0x9d94b4,0x9d94c0,0x9d94bc,0xa2abe4,0xa2ac44),c['map']):w(a,n)
    for n in range(99):w(0xb8ec28+n*4,0)
    w(0xaa1484,MAP)
    cell=(c['cell'][1]*128+1+c['cell'][0])&65535
    w(MAP+0x120438+cell*40+4,c['surface'])
    if 'track_type' in c:
        w(MAP+0x120438+cell*40+8,c['track_type'])
        raw(MAP+0x120438+cell*40+0x10,struct.pack('<H',42))
        w(MAP+0x120438+42*40+4,1)
    w(0xa327a4+4,OWNER)
    w(OWNER+8,WRAPPER);w(OWNER+0xcc,GRID if c.get('grid',True) else 0)
    w(WRAPPER+4,DESC);w(WRAPPER+0x10,c['rotation']);w(DESC+0x78,RECORD)
    for i,n in enumerate(c['triple']):raw(RECORD+0x40+i*4,struct.pack('<I',n))
    raw(GRID+8,struct.pack('<H',64));w(GRID+0x10,PIXELS+8192)
    raw(PIXELS,bytes([c['sample_byte']])*16384 if 'sample_byte' in c else bytes((i*37+13)&255 for i in range(16384)))
    w(0xaa18b0+20*7,OBJ);raw(OBJ+2,b'\x03');raw(OBJ+5,b'\x00');raw(OBJ+7,b'\x00');w(OBJ+0x28,1)
    w(DEF+0x34,0);w(DEF+0x38,0)
    for n,(x,z) in enumerate(c.get('islands',[])):
        a=DATA+0xd00+n*0x20;w(0xb8ec28+n*4,a);w(a+0x14,x);w(a+0x1c,z)
    if c.get('mutation'):
        # Post-callback reads must see changed owner ID, owner image, grid and
        # descriptor +78 pointer. The pre-callback object address stays retained.
        w(0xa327a4+8,DATA+0x1100);w(DATA+0x1108,WRAPPER);w(DATA+0x11cc,DATA+0x1500)
        raw(DATA+0x1508,struct.pack('<H',32));w(DATA+0x1510,DATA+0xa000)
        raw(DATA+0x8000,bytes([201])*16384)
        for i,n in enumerate((-1.5,-50.25,2.25)):f(DATA+0x1440+i*4,n)
        c['mutation_writes']=[[OBJ+0x28,base64.b64encode(struct.pack('<I',2)).decode()],
                              [DESC+0x78,base64.b64encode(struct.pack('<I',DATA+0x1400)).decode()]]
    return p

def cases():
    def bits(f):return struct.unpack('<I',struct.pack('<f',f))[0]
    def make(name,**kw):
        c=dict(name=name,operation='height',cell=[1,2],world=[3000,6000],map=[-10000,120000,-10000,120000,40,40],surface=1,rotation=0,triple=[0,0,0],cw=0x37f,override=False)
        c.update(kw);c['patches']=patches_for(c);return c
    result=[make('normal')]
    for cw in (0x27f,0x37f):
        for rot in (0,90,180,270,360):
            for middle in (0.0,-12.75,0.5,2147483648.0,1e30):
                result.append(make(f'rotation-{cw}-{rot}-{middle}',cw=cw,rotation=rot,triple=[bits(0.125),bits(middle),bits(-0.375)]))
        for cell in ([-1,-1],[0,0],[1,0],[2,3],[40,40]):result.append(make(f'cell-{cw}-{cell}',cw=cw,cell=cell))
        for b in (0x7f800000,0xff800000,0x7fc00000,0x80000000,0x00000001):
            result.append(make(f'middle-bits-{cw}-{b}',cw=cw,triple=[0,b,0]))
    result += [make('track-12',track_type=12),make('track-17',track_type=17),make('missing-owner-image',surface=2)]
    result += [make('object-path',surface=0),make('override-path',surface=0,override=True),
               make('override-mutation',surface=0,override=True,mutation=True),
               make('fallback-missing-owner',surface=0,object_id=0),make('fallback-missing-grid',grid=False)]
    for x,z in [(-30001,0),(-30000,0),(-10001,0),(-10000,0),(0,0),(2999,3000),(3000,3000),(119999,119999),(120000,0),(139999,0),(140000,0)]:
        result.append(make(f'cost-{x}-{z}',operation='cost',world=[x,z],cell=[max(0,min(x//3000,39)),max(0,min(z//3000,39))]))
    for distance in (0,9999,10000,10015,10016,10031,10032):
        result.append(make(f'proximity-{distance}',operation='cost',world=[0,0],cell=[0,0],islands=[[distance,0]]))
    result.append(make('overflow-square',operation='cost',world=[0,0],cell=[0,0],islands=[[2147483647,0]]))
    result.append(make('zero-dimension',operation='cost',world=[3000,6000],cell=[-1,-1],map=[-10000,120000,-10000,120000,0,0]))
    # Cancellation distinguishes PC53/64 from narrowing intermediate products.
    # Single inputs and exact original scale constant, not a second terrain model.
    rng=random.Random(764)
    for i in range(48):
        result.append(make(f'cancellation-{i}',cell=[rng.randrange(-2,4),rng.randrange(-2,4)],triple=[0,bits(-rng.randrange(0,100)+rng.choice([0.0,0.25,0.5])),0],cw=(0x27f,0x37f)[i%2]))
    for cw in (0x27f,0x37f):
        for sample_byte in range(256):
            result.append(make(f'byte-{cw}-{sample_byte}',cw=cw,sample_byte=sample_byte,triple=[0,bits(-2.0**53),0]))
    return result

def capture(base,image,c):
    uc=Uc(UC_ARCH_X86,UC_MODE_32);uc.mem_map(base,(len(image)+4095)&~4095);uc.mem_write(base,bytes(image))
    uc.mem_map(DATA,0x400000);uc.mem_map(STACK,0x10000)
    for a,b in c['patches']:uc.mem_write(a,base64.b64decode(b))
    # Fixture fallback returns exact signed int via ST0; original caller FTOL runs.
    uc.mem_write(0x40ade4,b'\xdb\x05'+struct.pack('<I',DATA+0xf00)+b'\xc3');uc.mem_write(DATA+0xf00,struct.pack('<i',-17))
    calls=[];indices=[];sample=[];numeric=[]
    def read(a):return struct.unpack('<I',uc.mem_read(a,4))[0]
    def ret(n):
        sp=uc.reg_read(UC_X86_REG_ESP);uc.reg_write(UC_X86_REG_EAX,n);uc.reg_write(UC_X86_REG_ESP,sp+4);uc.reg_write(UC_X86_REG_EIP,read(sp))
    def hook(u,a,size,data):
        sp=u.reg_read(UC_X86_REG_ESP)
        if a in BOUNDARIES:
            name=BOUNDARIES[a];calls.append(name)
            if name=='object':ret(DATA+0xf04);u.mem_write(DATA+0xf04,struct.pack('<H',c.get('object_id',7)));return
            if name=='override':
                for location,raw in c.get('mutation_writes',[]):u.mem_write(location,base64.b64decode(raw))
                ret(int(c['override']));return
            if name=='definition':ret(DEF);return
        if a==0x4a8983:indices.append(i32(u.reg_read(UC_X86_REG_EAX)-u.reg_read(UC_X86_REG_EDI)))
        if a==0x4a8993:sample.append(read(sp+0x28))
        if a==0x86facf:numeric.append(i32(read(u.reg_read(UC_X86_REG_EBP)-12)))
        allowed=(0x6b4df0<=a<=0x6b4f80 or 0x4a8760<=a<=0x4a89d4 or 0x686dd0<=a<=0x686e3b or 0x86fab0<=a<=0x86fad6 or a in (0x407c66,0x406528,0x40ade4,0x40adea))
        require(allowed,f'escaped terrain whitelist {a:x}')
    handle=uc.hook_add(UC_HOOK_CODE,hook)
    args=c['world'] if c['operation']=='cost' else c['cell']+[0]
    # Height operation continuation executes original FTOL with no binary64 spill.
    continuation=STACK+0xe000
    uc.mem_write(continuation,b'\xe8'+struct.pack('<i',0x86fab0-(continuation+5))+b'\xe9'+struct.pack('<i',STOP-(continuation+10)))
    sp=STACK+0x8000;uc.mem_write(sp,struct.pack('<'+'I'*(1+len(args)),STOP if c['operation']=='cost' else continuation,*[n&0xffffffff for n in args]))
    uc.reg_write(UC_X86_REG_ESP,sp);uc.reg_write(UC_X86_REG_FPCW,c['cw'])
    def fullhook(u,a,s,d):
        if continuation<=a<continuation+10:return
        hook(u,a,s,d)
    uc.hook_del(handle)
    uc.hook_add(UC_HOOK_CODE,fullhook)
    uc.emu_start(0x6b4df0 if c['operation']=='cost' else 0x4a8760,STOP,count=20000)
    require(uc.reg_read(UC_X86_REG_EIP)==STOP,'instruction cap')
    return dict(result=i32(uc.reg_read(UC_X86_REG_EAX)),calls=calls,indices=indices,samples=sample,conversions=numeric)

def native_capture(base, image, rows):
    """Run original helper instructions on hardware x87, not libm/Unicorn."""
    code=bytearray();payload=bytearray();results=0x6000000;source=0x5000000
    def emit(b):code.extend(b)
    def mov(reg,n):emit(bytes([0xb8+reg])+struct.pack('<I',n&0xffffffff))
    def copy(address,raw):
        offset=len(payload);payload.extend(raw)
        mov(6,source+offset);mov(7,address);mov(1,len(raw));emit(b'\xf3\xa4')
    def word(address,n):copy(address,struct.pack('<I',n&0xffffffff))
    for i,c in enumerate(rows):
        emit(b'\xdb\xe3') # FNINIT; explicit masked-nearest control word follows.
        word(DATA+0xf08,c['cw']);emit(b'\xd9\x2d'+struct.pack('<I',DATA+0xf08))
        mov(0,0);mov(7,DATA);mov(1,0x400000//4);emit(b'\xf3\xab')
        for a,b in c['patches']:copy(a,base64.b64decode(b))
        word(DATA+0xf04,c.get('object_id',7));word(DATA+0xf00,-17)
        copy(0x407036,b'\xb8'+struct.pack('<I',DATA+0xf04)+b'\xc3')
        stub=bytearray()
        for location,raw in c.get('mutation_writes',[]):
            raw=base64.b64decode(raw);require(len(raw)==4,'native mutation store width')
            stub.extend(b'\xc7\x05'+struct.pack('<I',location)+raw)
        stub.extend(b'\xb8'+struct.pack('<I',int(c['override']))+b'\xc3');copy(0x401357,stub)
        copy(0x4022f2,b'\xb8'+struct.pack('<I',DEF)+b'\xc3')
        copy(0x40ade4,b'\xdb\x05'+struct.pack('<I',DATA+0xf00)+b'\xc3')
        args=c['world'] if c['operation']=='cost' else c['cell']+[0]
        for n in reversed(args):emit(b'\x68'+struct.pack('<I',n&0xffffffff))
        mov(0,0x6b4df0 if c['operation']=='cost' else 0x4a8760);emit(b'\xff\xd0')
        emit(b'\x83\xc4'+bytes([len(args)*4]))
        if c['operation']=='height':mov(0,0x86fab0);emit(b'\xff\xd0')
        emit(b'\xa3'+struct.pack('<I',results+i*4))
    mov(0,4);mov(3,1);mov(1,results);mov(2,len(rows)*4);emit(b'\xcd\x80')
    mov(0,1);mov(3,0);emit(b'\xcd\x80')
    segments=[(base,bytes(image),7),(DATA,bytes(0x400000),6),(RUNNER,bytes(code),5),(source,bytes(payload),4),(results,bytes(len(rows)*4),6)]
    header=struct.pack('<16sHHIIIIIHHHHHH',b'\x7fELF\x01\x01\x01'+bytes(9),2,3,1,RUNNER,52,0,0,52,32,len(segments),0,0,0)
    ph=bytearray();body=bytearray();offset=4096
    for address,raw,flags in segments:
        ph.extend(struct.pack('<IIIIIIII',1,offset,address,address,len(raw),len(raw),flags,4096));body.extend(raw)
        pad=(-len(raw))%4096;body.extend(bytes(pad));offset+=len(raw)+pad
    elf=header+ph+bytes(4096-len(header)-len(ph))+body
    scratch=Path(os.environ.get('TMPDIR',str(Path.home()/'.hermes/cache/scratch')))
    with tempfile.TemporaryDirectory(prefix='opentpi-native-terrain-',dir=scratch) as directory:
        path=Path(directory)/'terrain.elf';path.write_bytes(elf);path.chmod(0o700)
        result=subprocess.run([str(path)],capture_output=True,check=True,timeout=30)
    require(len(result.stdout)==len(rows)*4,'native terrain capture length')
    values=list(struct.unpack('<'+'i'*len(rows),result.stdout))
    for c,v in zip(rows,values):require(v==c['expected']['result'],f"native x87 mismatch: {c['name']} {v} != {c['expected']}")
    return values

def main():
    ap=argparse.ArgumentParser();ap.add_argument('--json',action='store_true');ap.add_argument('--native-x87',action='store_true');ap.add_argument('--check',type=Path);ap.add_argument('--output',type=Path);args=ap.parse_args()
    base,image=load();rows=cases()
    for c in rows:c['expected']=capture(base,image,c)
    native = native_capture(base,image,rows) if args.native_x87 else None
    report=dict(exe_sha256=SHA,cases=rows,native_x87_count=len(native) if native is not None else 0)
    if args.check:
        require(args.native_x87,'--check requires native x87 corroboration')
        require(json.loads(args.check.read_text())==report,'terrain oracle snapshot mismatch')
    if args.output:
        with args.output.open('x') as f:json.dump(report,f)
    print(json.dumps(report if args.json else dict(exe_sha256=SHA,count=len(rows),native_x87_count=report['native_x87_count'])))

if __name__=='__main__':main()
