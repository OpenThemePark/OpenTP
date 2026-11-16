#!/usr/bin/env python3
"""Execute SHA-bound 004022a7 -> 004df610, 004df220 and 004decb0.

Raw image fixtures, NOT HMP/MD2 asset parity. Only 00409b79 (model-section
attachment) is substituted, with declared ordered arguments and live mutations.
No frame advance, queue consumption, rendering or game process is supplied.
"""
from __future__ import annotations
import argparse
import base64
import gzip
import hashlib
import importlib.metadata
import json
import re
import struct
from pathlib import Path
import pefile
from unicorn import Uc, UC_ARCH_X86, UC_MODE_32, UC_HOOK_CODE
from unicorn.x86_const import UC_X86_REG_EAX, UC_X86_REG_ESP, UC_X86_REG_EIP, UC_X86_REG_FPCW, UC_X86_REG_ECX

ROOT = Path(__file__).resolve().parents[1]
SHA = '6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7'
BASE, SIZE, STACK, STOP = 0x2000000, 0x10000, 0x3000000, 0x300f000
TEST = ROOT / 'source/OpenTP.Simulation.Tests/NativeAnimationRequestCoreTests.cs'

def pack(n):
    return struct.pack('<I', n & 0xffffffff)

def bits(f):
    return struct.unpack('<I', struct.pack('<f', f))[0]

def fixture(name, channel=0, animation=1, flags=0, delta=30):
    writes = [[4, 0], [8, BASE+0x300], [12, 3 << 16], [16, BASE+0x1000],
              [20, 0xabcdef], [0x304, BASE+0x400], [0x430, 0x12345678],
              [0xf000, 1234567], [0xf004, 0xfedcba98]]
    for a in range(12):
        writes += [[0x18+a*12, 3], [0x1c+a*12, 2], [0x20+a*12, BASE+0x2000+a*16]]
        for section in range(2):
            desc = 0x3000+a*0x40+section*0x10
            writes += [[0x2004+a*16+section*8, BASE+desc],
                       [desc+4, 0xfffffff0], [desc+8, (0xfffffff0+delta+section)&0xffffffff]]
    for ch in range(3):
        off=0x1000+ch*56
        writes += [[off, 0x80808080], [off+4,12], [off+8,1], [off+0x24,12]]
    return dict(name=name, fill=19, writes=writes, mutations=[],
                operations=[['request', BASE, animation, 0, flags, bits(1), channel]])

def cases():
    out=[]
    for ch in range(3):
        for a in (0,1,11):
            for flag in (0,1,4,8,0x80000001):
                c=fixture(f'first-repeat-{ch}-{a}-{flag}',ch,a,flag)
                c['operations'] += [['request',BASE,a,1,flag,bits(-2.5),ch],
                                    ['request',BASE,12,0xffffffff,flag,0x80000000,ch]]
                out.append(c)
    for delta in (0,1,3,30,0x7fffffff,0x80000000,0xffffffff):
        c=fixture(f'fullwidth-duration-{delta}',delta=delta);out.append(c)
    for flag in (0,1,2,3,6,10,0xffffffff):
        c=fixture(f'flags-{flag}',flags=flag);out.append(c)
    for control in (0,0x40):
        c=fixture(f'clock-selector-{control}');c['writes'] += [[0x1000,control]];out.append(c)
    for progress,end in ((0.,30.),(30.,30.),(-20.,30.),(-0.,0.),(1e8,1e9)):
        c=fixture(f'queue-progress-{progress}-{end}')
        c['writes'] += [[0x1004,0],[0x1008,0],[0x101c,bits(end)],[0x1020,bits(progress)]]
        c['operations']=[['request',BASE,1,1,1,bits(3.25),0],['request',BASE,0,0xffffffff,0,0xffffffff,0]]
        out.append(c)
    c=fixture('shared-model-distinct-channels');c['operations'] += [['request',BASE,11,1,1,bits(2),1],['request',BASE,0,0,0,bits(-1),2],['request',BASE,1,1,1,bits(4),0]];out.append(c)
    for label,mutations in (
        ('retained-channel',[[16,BASE+0x1080],[0x1004,11],[0x1008,1],[0x1014,0xffffffff]]),
        ('live-duration-and-count',[[0x3008,14],[0x3048,0xfffffff1],[0x1004,1],[0x1008,0],[0x103c,0],[0x3004,0]]),
        ('skip-count-after-callback',[[4,0x1000000],[20,0xdeadbeef],[0x430,0xffffffff]]),
        ('invalidate-final-section',[[0x1008,0xffffffff]])):
        c=fixture(label);c['mutations']=mutations;out.append(c)
    return out

class Oracle:
    def __init__(self):
        for name,version in [('unicorn','2.1.4'),('pefile','2024.8.26')]:
            if importlib.metadata.version(name)!=version:
                raise RuntimeError(f'{name} must be {version}')
        raw=(ROOT/'OGData/Game.exe').read_bytes()
        if hashlib.sha256(raw).hexdigest()!=SHA:
            raise RuntimeError('Game.exe SHA mismatch')
        pe=pefile.PE(data=raw); self.base=pe.OPTIONAL_HEADER.ImageBase
        self.size=(pe.OPTIONAL_HEADER.SizeOfImage+4095)&~4095
        self.mapped=pe.get_memory_mapped_image()
        if self.mapped[0x22a7:0x22ac] != bytes.fromhex('e964d30d00'):
            raise RuntimeError('Request thunk mismatch')
        self.code_hashes={hex(a):hashlib.sha256(self.mapped[a-self.base:b-self.base]).hexdigest()
                          for a,b in [(0x4df610,0x4df79e),(0x4df220,0x4df504),(0x4decb0,0x4ded4b),(0x86fab0,0x86fb30)]}

    def run(self,c):
        u=Uc(UC_ARCH_X86,UC_MODE_32);u.mem_map(self.base,self.size);u.mem_write(self.base,self.mapped)
        u.mem_map(BASE,SIZE);u.mem_map(STACK,0x10000)
        image=bytearray((i*37+c['fill'])&255 for i in range(SIZE))
        for off,value in c['writes']:image[off:off+4]=pack(value)
        u.mem_write(BASE,bytes(image));calls=[];results=[]
        def read(a):return struct.unpack('<I',u.mem_read(a,4))[0]
        def hook(uc,address,size,_):
            if address==0x409b79:
                sp=read_reg(UC_X86_REG_ESP)
                calls.append(f'attach:{read(sp+4)}:{read(sp+8)}')
                for off,value in c['mutations']:uc.mem_write(BASE+off,pack(value))
                uc.reg_write(UC_X86_REG_ESP,sp+4);uc.reg_write(UC_X86_REG_EIP,read(sp))
            elif address in (0x40bbb8,0x40b186):
                raise RuntimeError(f'Unexpected unsupported boundary {address:x}')
        def read_reg(reg):return u.reg_read(reg)
        u.hook_add(UC_HOOK_CODE,hook)
        for op in c['operations']:
            if op[0]!='request':raise RuntimeError('Unknown fixture operation')
            for native,off in [(0xa485e0,0xf000),(0xa485e8,0xf004)]:u.mem_write(native,bytes(u.mem_read(BASE+off,4)))
            sp=STACK+0x8000;u.mem_write(sp,pack(STOP)+b''.join(pack(v) for v in op[1:]))
            u.reg_write(UC_X86_REG_ESP,sp);u.reg_write(UC_X86_REG_FPCW,0x27f)
            u.emu_start(0x4022a7,STOP,count=100000)
            if u.reg_read(UC_X86_REG_EIP)!=STOP:raise RuntimeError('Instruction budget exhausted')
            results.append(dict(result=u.reg_read(UC_X86_REG_EAX),calls=list(calls),
                                image_sha256=hashlib.sha256(bytes(u.mem_read(BASE,SIZE))).hexdigest()))
        return dict(c,observations=results)

def connected_cases():
    """Small connected programs; section application is a declared fixture only."""
    words=[0x80000011,1,0,0x80000012,1,1,0x80000012,1,1,
           0x80000012,2,0,0x80000012,2,0,0x80000034]
    out=[]
    for label in ('wait-equality-loop-cache','wait-strict-expiry','attach-live-mutations','clock-live-deadline','shared-two-vms'):
        c=fixture(label)
        c['vm_words']=words
        c['operations']=[dict(context=0,now=n) for n in (1000,1001,1698,1699,1700,1701,1702,1703)]
        if label in ('wait-strict-expiry','attach-live-mutations'):
            c['operations'][3]['now']=0xffffffff
        for off in range(0x6000,0x60f4,4):c['writes'].append([off,0])
        c['writes'] += [[0x6018,BASE+0x7000],[0x601c,BASE+0x8000],[0x6050,len(words)],
                        [0x608c,4],[0x6094,9],[0x6098,9],[0x60c0,50],[0x60c8,7],
                        [0x60a8,0xffffffff],[0x6048,0x34567],[0x60e4,0xabcd0199]]
        c['writes'] += [[0x7000+i*4,v] for i,v in enumerate(words)]
        if label=='attach-live-mutations':
            # Descriptor/live VM mutations, not section application implementation.
            c['mutations']=[[0x3048,44],[0x6048,0x99887766],[0x60a0,77],
                            [0x601c,BASE+0x8100],[0x8100,0xfedcba98],[0x60c0,100]]
        if label=='clock-live-deadline':
            c['operations'][0]['clock_mutations']=[[0x60a0,7],[0x6048,0x12345678]]
            c['operations'][2]['now']=1006;c['operations'][3]['now']=1007
        if label=='shared-two-vms':
            # Second header aliases the same descriptors/resource and channel array,
            # selecting channel1 via its own base. Both native handlers request channel0.
            initial={off:value for off,value in c['writes']}
            c['writes'] += [[0x5000+off,initial[off]] for off in range(4,0xa8,4)]
            c['writes'] += [[0x5010,BASE+0x1000+56],[0x500c,2<<16]]
            c['writes'] += [[0x6200+off,initial.get(0x6000+off,0)] for off in range(0,0xf4,4)]
            c['writes'] += [[0x621c,BASE+0x8200],[0x62c8,8],[0x6248,0x76543]]
            c['operations']=[dict(context=ch,now=n) for n in (1000,1001,1699,1700,1701,1702,1703) for ch in (0,1)]
        out.append(c)
    # Native initial-zero LOOP cache suppresses the request before any model lookup.
    c=fixture('initial-zero-loop-cache');c['vm_words']=[0x80000012,0,0,0x80000034]
    c['writes'] += [[off,0] for off in range(0x6000,0x60f4,4)]
    c['writes'] += [[0x6018,BASE+0x7000],[0x601c,BASE+0x8000],[0x6050,4],[0x608c,4],[0x60c0,50],[0x60c8,7]]
    c['writes'] += [[0x7000+i*4,v] for i,v in enumerate(c['vm_words'])]
    c['operations']=[dict(context=0,now=1000)];out.append(c)
    # First LOOP invokes attachment; its cache key/a4 writes occur after callback.
    c=fixture('loop-first-callback-cache')
    c['vm_words']=[0x80000012,1,0,0x80000012,1,0,0x80000012,2,0,0x80000034]
    c['writes'] += [[off,0] for off in range(0x6000,0x60f4,4)]
    c['writes'] += [[0x6018,BASE+0x7000],[0x601c,BASE+0x8000],[0x6050,10],[0x608c,4],[0x60c0,50],[0x60c8,7],[0x60a8,0xffffffff]]
    c['writes'] += [[0x7000+i*4,v] for i,v in enumerate(c['vm_words'])]
    c['mutations']=[[0x60a8,0xdeadbeef],[0x60a4,77],[0x60a0,0x11223344],[0x6048,0xaabbccdd],
                    [0x10,BASE+0x1080],[0x1004,11],[0x1008,1]]
    c['operations']=[dict(context=0,now=n) for n in (1000,1001)];out.append(c)
    return out


def run_connected(oracle,c):
    u=Uc(UC_ARCH_X86,UC_MODE_32);u.mem_map(oracle.base,oracle.size);u.mem_write(oracle.base,oracle.mapped)
    u.mem_map(BASE,SIZE);u.mem_map(STACK,0x10000)
    image=bytearray((i*37+c['fill'])&255 for i in range(SIZE))
    for off,value in c['writes']:image[off:off+4]=pack(value)
    u.mem_write(BASE,bytes(image));calls=[];observations=[];current={};context=BASE+0x6000
    def read(a):return struct.unpack('<I',u.mem_read(a,4))[0]
    def put(a,v):u.mem_write(a,pack(v))
    def return_from_boundary(value=None):
        sp=u.reg_read(UC_X86_REG_ESP)
        if value is not None:u.reg_write(UC_X86_REG_EAX,value)
        u.reg_write(UC_X86_REG_ESP,sp+4);u.reg_write(UC_X86_REG_EIP,read(sp))
    request_return=[]
    def hook(uc,address,size,_):
        if request_return and address==request_return[-1]:
            request_return.pop();calls.append(f'return:{u.reg_read(UC_X86_REG_EAX)}')
        if address==0x4022a7:
            sp=u.reg_read(UC_X86_REG_ESP);request_return.append(read(sp))
            calls.append('request:'+':'.join(str(v) for v in [read(context+0x3c)]+[read(sp+4+i*4) for i in range(6)]))
            # Observe the real request thunk; DO NOT substitute its return value.
        elif address==0x409b79:
            sp=u.reg_read(UC_X86_REG_ESP);calls.append(f'attach:{read(sp+4)}:{read(sp+8)}')
            for off,value in c['mutations']:put(BASE+off,value)
            return_from_boundary()
        elif address==0x40519b:
            if u.reg_read(UC_X86_REG_ECX)!=0xa03bc0:raise RuntimeError('Clock identity mismatch')
            calls.append(f'clock:{current["now"]}')
            for off,value in current.get('clock_mutations',[]):put(BASE+off,value)
            return_from_boundary(current['now'])
        elif not (0x6a73a0<=address<0x6ab5ee or 0x6ad380<=address<0x6ad3c0 or
                  0x4df610<=address<0x4df79e or 0x4df220<=address<0x4df504 or
                  0x4decb0<=address<0x4ded4b or 0x86fab0<=address<0x86fb30 or address in (0x408576,0x40268f)):
            raise RuntimeError(f'Unadmitted connected instruction {address:x}')
    u.hook_add(UC_HOOK_CODE,hook)
    put(0xa327c0,BASE);put(0xa327c4,BASE+0x5000)
    for current in c['operations']:
        context=BASE+0x6000+current['context']*0x200
        put(BASE+0xf000,current['now']) # one shared absolute clock admission
        put(0xa485e0,read(BASE+0xf000));put(0xa485e8,read(BASE+0xf004))
        put(0xb8c5c8,context);put(0xb8c5b4,0)
        sp=STACK+0x8000;put(sp,STOP);put(sp+4,context)
        u.reg_write(UC_X86_REG_ESP,sp);u.reg_write(UC_X86_REG_FPCW,0x27f)
        u.emu_start(0x6a73a0,STOP,count=100000)
        if u.reg_read(UC_X86_REG_EIP)!=STOP:raise RuntimeError('Connected watchdog exhausted')
        result=bytes(u.mem_read(BASE,SIZE))
        observations.append(dict(calls=list(calls),image_sha256=hashlib.sha256(result).hexdigest(),
                                 contexts=[bytes(u.mem_read(BASE+off,0xf4)).hex() for off in (0x6000,0x6200)]))
    return dict(c,observations=observations)


def main():
    p=argparse.ArgumentParser();p.add_argument('--output',type=Path,required=True);p.add_argument('--verify-fixture',action='store_true');p.add_argument('--connected',action='store_true');args=p.parse_args()
    oracle=Oracle()
    if args.connected:
        corpus=connected_cases()
        if len(corpus)!=7 or len({c['name'] for c in corpus})!=7 or sum(len(c['operations']) for c in corpus)!=49:
            raise RuntimeError('Connected corpus count/identity mismatch')
        for opcode,entry in ((17,0x6a7eee),(18,0x6a8045)):
            actual=struct.unpack_from('<I',oracle.mapped,0x6ab5f0-oracle.base+opcode*4)[0]
            if actual!=entry:raise RuntimeError('Original animation handler jump-table mismatch')
        if oracle.mapped[0x268f:0x2694]!=bytes.fromhex('e98ccb0d00'):
            raise RuntimeError('Immediate request thunk mismatch')
        hashes=dict(oracle.code_hashes)
        hashes['0x6a73a0']=hashlib.sha256(oracle.mapped[0x6a73a0-oracle.base:0x6ab5ee-oracle.base]).hexdigest()
        result=dict(sha256=SHA,fixture_kind='connected-raw-image-section-application-fixture',code_hashes=hashes,
                    cases=[run_connected(oracle,c) for c in corpus])
        if args.verify_fixture:
            text=(ROOT/'source/OpenTP.Files.Tests/RseNativeAnimationIntegrationTests.cs').read_text()
            match=re.search(r'// CONNECTION_ORACLE_BASE64\s*private const string Fixture = "([^"]+)"',text)
            if not match:raise RuntimeError('Missing connected fixture')
            expected=json.loads(gzip.decompress(base64.b64decode(match[1])))
            if expected!=result:raise RuntimeError('Connected fixture differs from original instructions')
        args.output.write_text(json.dumps(result,sort_keys=True,separators=(',',':'))+'\n')
        print(json.dumps(dict(cases=len(corpus),instructions=sum(len(c['operations']) for c in corpus),verified=args.verify_fixture)))
        return
    corpus=cases()
    if len({c['name'] for c in corpus})!=len(corpus):raise RuntimeError('Duplicate case names')
    result=dict(sha256=SHA,fixture_kind='raw-images-not-whole-asset-parity',code_hashes=oracle.code_hashes,cases=[oracle.run(c) for c in corpus])
    if args.verify_fixture:
        text=TEST.read_text();m=re.search(r'// REQUEST_ORACLE_BASE64\s*"([^"]+)"',text)
        if not m:raise RuntimeError('Missing managed fixture')
        expected=json.loads(gzip.decompress(base64.b64decode(m[1])))
        if expected!=result:raise RuntimeError('Managed fixture differs from original-instruction observations')
    args.output.write_text(json.dumps(result,sort_keys=True,separators=(',',':'))+'\n')
    print(json.dumps(dict(cases=len(corpus),requests=sum(len(c['operations']) for c in corpus),verified=args.verify_fixture)))

if __name__=='__main__':main()
