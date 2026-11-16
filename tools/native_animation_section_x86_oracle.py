#!/usr/bin/env python3
"""SHA-bound actual section writes; raw images, not rendering/queue advance.

Reuses the committed request oracle's PE qualification and fixture builders.
No section instructions are substituted. Only the first subsequent engine call
(the absolute clock) is supplied in connected execution.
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
from native_animation_request_x86_oracle import Oracle, BASE, SIZE, STACK, STOP, SHA, ROOT, pack, connected_cases
from unicorn import Uc, UC_ARCH_X86, UC_MODE_32, UC_HOOK_CODE
from unicorn.x86_const import UC_X86_REG_EAX, UC_X86_REG_ECX, UC_X86_REG_ESP, UC_X86_REG_EIP, UC_X86_REG_FPCW


def section_writes():
    # Resource owner is a raw allocation header, NOT a mapped HMP/MD2 asset.
    writes = [[0x300, 0], [0x304, BASE+0x400], [0x440, 3 << 16], [0x444, 2],
              [0x470, BASE+0xd000], [0x474, BASE+0xe000],
              [0xb004, 0x1000], [0xb03c, BASE+0xc000],
              [0xb044, 0x10289], [0xb07c, BASE+0xc004],
              [0xc100, 2 << 16], [0xc104, 1],
              [0xd000, 0x12340000], [0xd0a0, 0x80000008], [0xe000, 0x56780000],
              [0xd050, 17], [0xd0f0, 18], [0xe050, 19]]
    for a in range(12):
        for s in range(2):
            off=0x9000+a*0x100+s*0x60
            writes += [[0x2004+a*16+s*8, BASE+off], [off+4, 0xfffffff0],
                       [off+8, 14+s], [off+0x10, 2 << 16], [off+0x18, 3 << 16],
                       [off+0x2c, BASE+0xb000], [off+0x38, BASE+0xc100]]
    return writes


def cases():
    out=[]
    for flags in (0, 1, 8, 0x80, 0x200, 0x1000, 0x10000, 0x11289):
        for resource_flags in (0,4):
            c=dict(name=f'flags-{flags}-lookup-{resource_flags}',fill=19,
                   writes=section_writes()+[[0xb004,flags],[0x300,resource_flags]],
                   descriptor=BASE+0x9100,resource=BASE+0x300)
            if resource_flags:
                c['writes'] += [[0xc100,19 << 16 | 17],[0xc104,18]]
            out.append(c)
    for label,writes in (
        ('no-channel-records',[[0x9110,0]]),
        ('no-index-list',[[0x9138,0]]),
        ('empty-index-list',[[0x9118,0]]),
        ('duplicate-targets',[[0xb07c,BASE+0xc000]]),
        ('search-first-match',[[0x300,4],[0xc100,17 << 16 | 17],[0xc104,17]]),
        ('search-missing',[[0x300,4],[0xc100,65535 << 16 | 65535],[0xc104,65535]]),
        ('search-empty',[[0x300,4],[0x440,0],[0x444,0]]),
        ('index-upper-valid',[[0xc100,2 << 16 | 2],[0xc104,2]])):
        out.append(dict(name=label,fill=77,writes=section_writes()+writes,
                        descriptor=BASE+0x9100,resource=BASE+0x300))
    return out


def connections():
    out=[]
    for c in connected_cases():
        if c['name'] not in ('wait-equality-loop-cache','shared-two-vms','initial-zero-loop-cache','loop-first-callback-cache'):
            continue
        c['name']='actual-section-'+c['name']
        c['writes'] += section_writes()
        c['mutations']=[] # Old attachment substitutes are deliberately NOT reused.
        if 'shared-two-vms' in c['name']:
            # The first WAIT clock really executes. Replace live pointers there;
            # later requests must use the new allocations, not a captured snapshot.
            c['writes'] += [[0x320,0],[0x324,BASE+0x400]]
            for ch in range(3):
                c['writes'] += [[0x1400+ch*56,0],[0x1404+ch*56,12],[0x1424+ch*56,12]]
            c['operations'][0]['clock_mutations']=[[0x10,BASE+0x1400],
                [0x601c,BASE+0x8100],[0x6048,0xaabbccdd],
                [0x2004+16,BASE+0x9200],[8,BASE+0x320]]
        out.append(c)
    return out


def run(oracle,c,connected=False):
    u=Uc(UC_ARCH_X86,UC_MODE_32);u.mem_map(oracle.base,oracle.size);u.mem_write(oracle.base,oracle.mapped)
    u.mem_map(BASE,SIZE);u.mem_map(STACK,0x10000)
    image=bytearray((i*37+c['fill'])&255 for i in range(SIZE))
    for off,value in c['writes']:image[off:off+4]=pack(value)
    u.mem_write(BASE,bytes(image));calls=[];observations=[];returns=[];context=BASE+0x6000;current={}
    def read(a):return struct.unpack('<I',u.mem_read(a,4))[0]
    def put(a,v):u.mem_write(a,pack(v))
    def hook(uc,address,size,_):
        if returns and address==returns[-1]:
            returns.pop();calls.append(f'return:{u.reg_read(UC_X86_REG_EAX)}')
        if address==0x4022a7:
            sp=u.reg_read(UC_X86_REG_ESP);returns.append(read(sp))
            calls.append('request:'+':'.join(str(v) for v in [read(context+0x3c)]+[read(sp+4+i*4) for i in range(6)]))
        elif address==0x409b79:
            sp=u.reg_read(UC_X86_REG_ESP)
            calls.append(f'section:{read(sp+4)}:{read(sp+8)}') # Observe, execute real JMP/body.
        elif address==0x40519b and connected:
            if u.reg_read(UC_X86_REG_ECX)!=0xa03bc0:raise RuntimeError('Clock identity mismatch')
            calls.append(f'clock:{current["now"]}')
            for off,value in current.get('clock_mutations',[]):put(BASE+off,value)
            sp=u.reg_read(UC_X86_REG_ESP);u.reg_write(UC_X86_REG_EAX,current['now'])
            u.reg_write(UC_X86_REG_ESP,sp+4);u.reg_write(UC_X86_REG_EIP,read(sp))
        elif not (0x4defa0<=address<0x4df110 or (connected and (
            0x6a73a0<=address<0x6ab5ee or 0x6ad380<=address<0x6ad3c0 or
            0x4df610<=address<0x4df79e or 0x4df220<=address<0x4df504 or
            0x4decb0<=address<0x4ded4b or 0x86fab0<=address<0x86fb30 or address in (0x408576,0x40268f)))):
            raise RuntimeError(f'Unadmitted instruction {address:x}')
    u.hook_add(UC_HOOK_CODE,hook)
    if connected:put(0xa327c0,BASE);put(0xa327c4,BASE+0x5000)
    for current in c['operations'] if connected else [{}]:
        sp=STACK+0x8000;put(sp,STOP)
        if connected:
            context=BASE+0x6000+current['context']*0x200
            put(BASE+0xf000,current['now']);put(0xa485e0,read(BASE+0xf000));put(0xa485e8,read(BASE+0xf004))
            put(0xb8c5c8,context);put(0xb8c5b4,0);put(sp+4,context);entry=0x6a73a0
        else:
            put(sp+4,c['descriptor']);put(sp+8,c['resource']);entry=0x409b79
        u.reg_write(UC_X86_REG_ESP,sp);u.reg_write(UC_X86_REG_FPCW,0x27f)
        u.emu_start(entry,STOP,count=100000)
        if u.reg_read(UC_X86_REG_EIP)!=STOP:raise RuntimeError('Watchdog exhausted')
        observation=dict(calls=list(calls),image_sha256=hashlib.sha256(bytes(u.mem_read(BASE,SIZE))).hexdigest())
        if connected:observation['contexts']=[bytes(u.mem_read(BASE+off,0xf4)).hex() for off in (0x6000,0x6200)]
        observations.append(observation)
    return dict(c,observations=observations)


def main():
    p=argparse.ArgumentParser();p.add_argument('--output',type=Path,required=True);p.add_argument('--verify-fixture',action='store_true');p.add_argument('--connected',action='store_true');args=p.parse_args()
    oracle=Oracle()
    if oracle.mapped[0x9b79:0x9b7e]!=bytes.fromhex('e922540d00'):raise RuntimeError('Section thunk mismatch')
    for opcode,entry in ((17,0x6a7eee),(18,0x6a8045)):
        if struct.unpack_from('<I',oracle.mapped,0x6ab5f0-oracle.base+opcode*4)[0]!=entry:raise RuntimeError('Jump table mismatch')
    corpus=connections() if args.connected else cases()
    count=4 if args.connected else 24
    if len(corpus)!=count or len({c['name'] for c in corpus})!=count:raise RuntimeError('Corpus identity/count mismatch')
    hashes=dict(oracle.code_hashes);hashes['0x4defa0']=hashlib.sha256(oracle.mapped[0xdefa0:0xdf110]).hexdigest()
    hashes['0x6a73a0']=hashlib.sha256(oracle.mapped[0x6a73a0-oracle.base:0x6ab5ee-oracle.base]).hexdigest()
    result=dict(sha256=SHA,fixture_kind='actual-section-raw-image-not-rendering-or-queue-advance',code_hashes=hashes,cases=[run(oracle,c,args.connected) for c in corpus])
    if args.verify_fixture:
        path=ROOT/('source/OpenTP.Files.Tests/NativeAnimationSectionConnectionFixture.cs' if args.connected else 'source/OpenTP.Simulation.Tests/NativeAnimationSectionCoreTests.cs')
        match=re.search(r'// SECTION_ORACLE_BASE64\s*(?:private|internal) const string Fixture = "([^"]+)"',path.read_text())
        if not match:raise RuntimeError('Missing embedded section fixture')
        expected=json.loads(gzip.decompress(base64.b64decode(match[1])))
        if result!=expected:raise RuntimeError('Embedded fixture differs from original instructions')
    args.output.write_text(json.dumps(result,sort_keys=True,separators=(',',':'))+'\n')
    print(json.dumps(dict(cases=len(corpus),entries=sum(len(c.get('operations',[None])) for c in corpus),verified=args.verify_fixture)))

if __name__=='__main__':main()
