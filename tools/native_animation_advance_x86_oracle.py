#!/usr/bin/env python3
"""SHA-bound bounded 004dfa30, actual request/section/carry instructions.
Raw images only. Pose consumers are explicit scripted boundaries, NOT rendering.
"""
from __future__ import annotations
import argparse, base64, gzip, hashlib, json, re, struct
from pathlib import Path
from native_animation_request_x86_oracle import Oracle, BASE, SIZE, STACK, STOP, SHA, ROOT, pack, bits, fixture
from native_animation_section_x86_oracle import section_writes
from unicorn import Uc, UC_ARCH_X86, UC_MODE_32, UC_HOOK_CODE
from unicorn.x86_const import UC_X86_REG_EAX, UC_X86_REG_ECX, UC_X86_REG_ESP, UC_X86_REG_EIP, UC_X86_REG_FPCW


def cases():
    rows=[]
    for channel in range(3):
        for label,flag,speed in [('finish',0,1.),('loop',1,1.),('reverse',1,-1.),('zero',1,0.),('negative-zero',1,-0.)]:
            c=fixture(f'{label}-channel-{channel}',channel,1,flag)
            c['writes']+=section_writes()+[[0xfc,0],[0xf000,1000],[0xf004,4000],[0xf008,0]]
            # Poison metadata not consumed by this unit must not accidentally select other branches.
            for a in range(12):
                for s in range(2):c['writes'] += [[0x9000+a*0x100+s*0x60,0]]
            c['operations']=[dict(kind='request',channel=channel,animation=1,section=0,flags=flag,speed=bits(speed),now=1000)]
            c['operations'] += [dict(kind='advance',channel=channel,now=n) for n in (1000,1001,2000,2001,2500,6000,6001)]
            c['mutations']=[];rows.append(c)
    for label,extra,ops in [
        ('queued-replacement',[],[dict(kind='request',animation=2,section=1,flags=0,speed=bits(2.),now=1100),dict(kind='request',animation=3,section=0,flags=1,speed=bits(1.5),now=1200)]),
        ('alternate-clock',[[0x1000,0x40]],[]),
        ('pause-at-start',[[0x1000,2]],[]),
        ('pause-at-end',[[0x1000,4]],[]),
        ('uint-clock-wrap',[[0xf000,0xfffffff0]],[]),
        ('callback-live-state',[],[dict(kind='request',animation=2,section=1,flags=0,speed=bits(2.),now=1100)]),
        ('multichannel',[],[dict(kind='request',channel=1,animation=2,section=1,flags=1,speed=bits(2.),now=1000),dict(kind='request',channel=2,animation=3,section=0,flags=0,speed=bits(1.),now=1000)])]:
        c=fixture(label);c['writes']+=section_writes()+[[0xfc,0],[0xf000,1000],[0xf004,4000],[0xf008,0]]+extra
        for a in range(12):
            for s in range(2):c['writes'] += [[0x9000+a*0x100+s*0x60,0]]
        start=0xfffffff0 if label=='uint-clock-wrap' else 1000
        c['operations']=[dict(kind='request',channel=0,animation=1,section=0,flags=1,speed=bits(1.),now=start)]
        c['operations'] += [dict(channel=0,**o) if 'channel' not in o else o for o in ops]
        c['operations'] += [dict(kind='advance',channel=ch,now=n) for n in (start,2000,2001,10000) for ch in (range(3) if label=='multichannel' else [0])]
        # Mutate only at a section reached from advancement, not initial request.
        c['mutations']=[[0x1014,1300],[0x1010,1250],[0x100c,bits(3.)],[16,BASE+0x1400],[0x1000,0x40]] if label=='callback-live-state' else []
        rows.append(c)
    for label,extra in [
        ('zero-duration',[[0x9108,0xfffffff0]]),
        ('negative-elapsed',[]),
        ('consumer-mutations',[[4,0x400000],[0x9100,2]]),
        ('consumer-control-suppression',[[4,0x400000],[0x9100,2],[0xf008,8]])]:
        c=__import__('copy').deepcopy(rows[1]);c['name']=label;c['writes']+=extra
        if label=='negative-elapsed':c['operations'][1]['now']=999
        c['sample_mutations']=[[0x1014,1300],[0x1010,1250],[0x100c,bits(3.)],[16,BASE+0x1400],[0x1000,0x40]] if label=='consumer-mutations' else []
        rows.append(c)
    for label,times in [('catchup-large',[1000,6000]),('catchup-small',[1000,2001,3002,4003,5004,6000])]:
        c=__import__('copy').deepcopy(rows[1]);c['name']=label
        c['operations']=c['operations'][:1]+[dict(kind='advance',channel=0,now=n) for n in times]
        rows.append(c)
    for label,override in [('override-positive-zero',0),('override-negative-zero',0x80000000),('override-two',bits(2.))]:
        c=__import__('copy').deepcopy(rows[1]);c['name']=label
        c['writes'] += [[0x1030,override]]
        # Broadcast is an operation, not a hand-authored post-state.
        c['operations'].insert(1,dict(kind='broadcast',channel=0,now=1000,speed=override))
        rows.append(c)
    for label,hold in [('hold-start-high-speed',2),('hold-end-high-speed',4)]:
        c=__import__('copy').deepcopy(rows[0]);c['name']=label
        c['writes'] += [[0x1000,hold]]
        c['operations'][0]['speed']=0x7f7fffff
        rows.append(c)
    for label,mutations in [('consumer-owner-reload',[[8,BASE+0x320],[0x304,BASE+0x500],[0x324,BASE+0x600]]),('consumer-count-reload',[[0x9110,1<<16]])]:
        c=__import__('copy').deepcopy(next(c for c in rows if c['name']=='consumer-mutations'))
        c['name']=label;c['sample_mutations']=mutations;rows.append(c)
    for c in rows:
        c.setdefault('sample_mutations',[])
        c['writes'] += [[0x1000+56*ch+0x30,0] for ch in range(3)]
    # Review regression: special ID14 ORs hold-end without clearing hold-start.
    # Native 004df418 selects hold-start first, so zero speed never divides.
    for label,hold,span in [('hold-start-negative-span-zero-speed',2,-1.),
                            ('both-holds-negative-span-zero-speed',6,-1.),
                            ('both-holds-zero-speed',6,30.)]:
        c=__import__('copy').deepcopy(rows[0]);c['name']=label
        c['writes'] += [[0x1000,hold],[0x1004,1],[0x1008,0],[0x100c,0],
                        [0x1010,1000],[0x1014,1000],[0x1018,1000],
                        [0x101c,bits(span)],[0x1020,0],[0x1024,12]]
        c['operations']=[dict(kind='advance',channel=0,now=2001)]
        rows.append(c)
    return rows


def connections():
    rows=[]
    for label,queued in [('wait-finish',False),('wait-queued',True),('wait-loop-replacement',True)]:
        c=__import__('copy').deepcopy(cases()[0]);c['name']=label
        words=[0x80000011,1,0,0x80000034];c['vm_words']=words
        c['writes'] += [[o,0] for o in range(0x6000,0x60f4,4)]
        c['writes'] += [[0x6018,BASE+0x7000],[0x601c,BASE+0x8000],[0x6050,len(words)],[0x608c,4],[0x60c0,50],[0x60c8,7],[0x60a8,0xffffffff],[0x6048,0x34567]]
        c['writes'] += [[0x7000+i*4,w] for i,w in enumerate(words)]
        c['operations']=[dict(kind='vm',now=1000)]
        if queued:c['operations'].append(dict(kind='request',animation=2,section=1,flags=1 if 'loop' in label else 0,speed=bits(2.),channel=0,now=1100))
        c['operations'] += [dict(kind=k,now=n,channel=0) for k,n in [('advance',1500),('vm',1999),('advance',2000),('advance',2001),('vm',2001),('advance',3500),('advance',6000)]]
        rows.append(c)
    c=__import__('copy').deepcopy(rows[1]);c['name']='scheduler-wait-loop-shared-channels'
    c['vm_words']=[0x80000011,1,0,0x80000012,1,0,0x80000012,1,0,0x80000012,2,1,0x80000034]
    c['writes'] += [[0x6050,len(c['vm_words'])],[0x6094,1],[0x60b8,1],[0x60e4,1000]]
    c['writes'] += [[0x7000+i*4,w] for i,w in enumerate(c['vm_words'])]
    c['globals']=[[0xb8c5b4,0],[0xb8c5b8,1],[0xb8c5c0,0],[0xb8c5c4,0],[0xb8c5c8,BASE+0x6000],[0xb8c5bc,0],[0xb8c5cc,0x12345678],[0x93ad04,0x3c23d70a],[0x93aa78,0x3f000000],[0x93abe8,0x3a83126f]]
    c['operations']=[dict(kind='tick',now=1000),dict(kind='request',animation=2,section=1,flags=0,speed=bits(2.),channel=0,now=1100),dict(kind='request',animation=3,section=0,flags=1,speed=bits(1.5),channel=0,now=1200)]
    c['operations'] += [dict(kind=k,now=n,channel=0) for k,n in [('tick',1698),('tick',1699),('advance',2000),('advance',2001),('tick',2001),('tick',2002),('tick',2003),('advance',3500),('advance',6000),('vm',6001)]]
    rows.append(c)
    return rows


def carry_cases():
    """Native-only admission: actual 004de800; no managed carry implementation claim."""
    rows=[]
    for name in ('loop-channel-0','queued-replacement'):
        c=__import__('copy').deepcopy(next(c for c in cases() if c['name']==name))
        c['name']='native-carry-'+name;c['carry_admitted']=True
        c['globals']=[[0xa3cec4,BASE+0xc800]]
        c['writes'] += [[0,BASE+0x600],[0x608,BASE+0x320],[0x324,BASE+0x500],[0x544,2],[0x570,BASE+0xd400],[0x574,BASE+0xe400],[0xb004,0x289],[0xb044,0x289],[0xb014,0],[0xb054,1],[0x430,0]]
        for op in c['operations']:
            if op['kind']=='advance':op['apply_token']=1
        rows.append(c)
    c=__import__('copy').deepcopy(rows[1]);c['name']='native-carry-live-clock-table-and-pending-mutations'
    c['mutations']=[[0x1014,1300],[0x1010,1250],[0x100c,bits(3.)],[16,BASE+0x1400],[0x1000,0x40],[0x1024,11],[0x1028,1],[0x102c,0xdeadbeef],[0x1030,bits(4.)],[0xf000,4242],[0xf004,4343]]
    rows.append(c)
    return rows


def carry_connections():
    """Reuse payload-qualified carry fixture builders, not a handwritten layout.

    The carry CLI pins the previous Advance source. Extract only these pure
    builders from its SHA-qualified source; run them with THIS original-PE runner.
    This avoids changing the independently owned carry oracle or its source pin.
    """
    import ast, copy
    source=(ROOT/'tools/native_animation_carry_x86_oracle.py').read_bytes()
    if hashlib.sha256(source).hexdigest()!='f8e85810d535560c35ced4e73fb20eb8cad6ffdf0ce7b916c0543517d9374ad8':
        raise RuntimeError('Carry payload builder source identity mismatch')
    tree=ast.parse(source)
    names={'layout','connected_rows','qualify_payloads'}
    selected: list[ast.stmt]=[n for n in tree.body if isinstance(n,ast.FunctionDef) and n.name in names]
    if len(selected)!=3:raise RuntimeError('Carry builder shape mismatch')
    env=dict(globals(),copy=copy)
    exec(compile(ast.Module(body=selected,type_ignores=[]),'<SHA-bound carry builders>','exec'),env)
    rows=env['connected_rows']()+carry_cases()
    return rows,env['qualify_payloads']


def run(oracle,c):
    u=Uc(UC_ARCH_X86,UC_MODE_32);u.mem_map(oracle.base,oracle.size);u.mem_write(oracle.base,oracle.mapped)
    u.mem_map(BASE,SIZE);u.mem_map(STACK,0x10000)
    image=bytearray((i*37+c['fill'])&255 for i in range(SIZE))
    for off,value in c['writes']:image[off:off+4]=pack(value)
    u.mem_write(BASE,bytes(image));calls=[];observations=[];current={};pending=[]
    def read(a):return struct.unpack('<I',u.mem_read(a,4))[0]
    def put(a,v):u.mem_write(a,pack(v))
    def hook(uc,address,size,_):
        if pending and address==pending[-1]:
            pending.pop();calls.append(f'return:{u.reg_read(UC_X86_REG_EAX)}')
        sp=u.reg_read(UC_X86_REG_ESP)
        if address==0x6a73a0 and current['kind']=='tick':
            calls.append(f'dispatch:{read(sp+4)}')
        elif address==0x4e0a70:
            calls.append(f'broadcast:{read(sp+4)}:{read(sp+8)}')
        elif address==0x4022a7 and current['kind'] in ('vm','tick'):
            pending.append(read(sp))
            calls.append('request:'+':'.join(str(v) for v in [read(BASE+0x603c)]+[read(sp+4+i*4) for i in range(6)]))
        elif address==0x40519b:
            if u.reg_read(UC_X86_REG_ECX)!=0xa03bc0:raise RuntimeError('Clock identity mismatch')
            calls.append(f'clock:{current["now"]}')
            u.reg_write(UC_X86_REG_EAX,current['now']);u.reg_write(UC_X86_REG_ESP,sp+4);u.reg_write(UC_X86_REG_EIP,read(sp))
        elif address==0x40bbb8 and c.get('carry_admitted',False):
            calls.append('carry:'+':'.join(str(read(sp+4+i*4)) for i in range(3)))
        elif address==0x409b79:
            calls.append(f'section:{read(sp+4)}:{read(sp+8)}')
            if current['kind']=='advance':
                for off,value in c['mutations']:
                    put(BASE+off,value)
                    # Fixture clock cells alias these actual native globals.
                    if off in (0xf000,0xf004,0xf008):put({0xf000:0xa485e0,0xf004:0xa485e8,0xf008:0xa485f4}[off],value)
        elif address in (0x40a6c3,0x4097c8):
            count=5 if address==0x40a6c3 else 3
            calls.append(('sample:' if count==5 else 'secondary:')+':'.join(str(read(sp+4+i*4)) for i in range(count)))
            for off,value in c['sample_mutations']:put(BASE+off,value)
            u.reg_write(UC_X86_REG_ESP,sp+4);u.reg_write(UC_X86_REG_EIP,read(sp))
        elif not ((c.get('carry_admitted',False) and 0x4de800<=address<0x4debb3) or 0x6a73a0<=address<0x6ab5ee or 0x6ad380<=address<0x6ad3c0 or 0x4dfa30<=address<0x4dfe95 or 0x4df610<=address<0x4df79e or
                  0x4df220<=address<0x4df504 or 0x4decb0<=address<0x4ded4b or
                  0x6a6cf0<=address<0x6a70ff or 0x4e0a70<=address<0x4e0a9a or 0x4defa0<=address<0x4df110 or 0x86fab0<=address<0x86fb30 or
                  address in (0x4022a7,0x40268f,0x408576,0x4025e5,0x40299b)):
            raise RuntimeError(f'Unadmitted instruction {address:x}; case={c["name"]}; operation={current}; calls={calls[-8:]}')
    u.hook_add(UC_HOOK_CODE,hook)
    put(0xa327c0,BASE)
    for address,value in c.get('globals',[]):put(address,value)
    for current in c['operations']:
        put(BASE+0xf000,current['now'])
        for native,off in [(0xa485e0,0xf000),(0xa485e8,0xf004),(0xa485f4,0xf008)]:put(native,read(BASE+off))
        sp=STACK+0x8000;put(sp,STOP)
        if current['kind']=='tick':values=[];entry=0x6a6cf0
        elif current['kind']=='broadcast':values=[BASE,current['speed']];entry=0x4e0a70
        elif current['kind']=='vm':
            put(0xb8c5c8,BASE+0x6000);put(0xb8c5b4,0);values=[BASE+0x6000];entry=0x6a73a0
        elif current['kind']=='request':
            values=[BASE,current['animation'],current['section'],current['flags'],current['speed'],current['channel']];entry=0x4022a7
        elif current['kind']=='advance':values=[BASE,BASE+0x1000+56*current['channel'],current.get('apply_token',0)];entry=0x4025e5
        else:raise RuntimeError(f'Unknown operation {current}')
        for i,v in enumerate(values):put(sp+4+i*4,v)
        u.reg_write(UC_X86_REG_ESP,sp);u.reg_write(UC_X86_REG_FPCW,0x27f)
        u.emu_start(entry,STOP,count=100000)
        if u.reg_read(UC_X86_REG_EIP)!=STOP:raise RuntimeError('Instruction budget exhausted')
        observed=dict(calls=list(calls),image_sha256=hashlib.sha256(bytes(u.mem_read(BASE,SIZE))).hexdigest())
        if current['kind'] in ('request','broadcast','tick'):observed['result']=u.reg_read(UC_X86_REG_EAX)
        # Advance is void: incidental EAX is expressly not compared as a return contract.
        observed['arena_hex']=bytes(u.mem_read(BASE,SIZE)).hex()
        if any(address==0xb8c5b8 for address,_ in c.get('globals',[])):observed['scheduler_hex']=bytes(u.mem_read(0xb8c5b4,28)).hex()
        observations.append(observed)
    return dict(c,observations=observations)


def main():
    p=argparse.ArgumentParser();p.add_argument('--output',type=Path,required=True);p.add_argument('--verify-fixture',action='store_true');modes=p.add_mutually_exclusive_group();modes.add_argument('--connected',action='store_true');modes.add_argument('--carry-probe',action='store_true',help='native only; actual carry with explicit pose callbacks');modes.add_argument('--carry-connected',action='store_true',help='managed connected carry and retained callback-mutation probes');a=p.parse_args()
    if a.carry_probe and a.verify_fixture:p.error('--carry-probe is separate from managed fixture verification')
    oracle=Oracle();qualify=None
    if a.carry_connected:rows,qualify=carry_connections()
    else:rows=carry_cases() if a.carry_probe else connections() if a.connected else cases()
    count=4 if a.carry_connected else 3 if a.carry_probe else 4 if a.connected else 38
    if len(rows)!=count or len({c['name'] for c in rows})!=count:raise RuntimeError('Corpus count/identity')
    if oracle.mapped[0x25e5:0x25ea]!=bytes.fromhex('e946d40d00'):raise RuntimeError('Advance thunk mismatch')
    hashes=dict(oracle.code_hashes)
    if a.connected or a.carry_connected:
        for opcode,entry in [(17,0x6a7eee),(18,0x6a8045)]:
            if struct.unpack_from('<I',oracle.mapped,0x6ab5f0-oracle.base+opcode*4)[0]!=entry:raise RuntimeError('Native jump table mismatch')
        hashes['0x6a73a0']=hashlib.sha256(oracle.mapped[0x6a73a0-oracle.base:0x6ab5ee-oracle.base]).hexdigest()
    for start,end in [(0x4dfa30,0x4dfe95),(0x4defa0,0x4df110),(0x4e0a70,0x4e0a9a)]+([(0x6a6cf0,0x6a70ff)] if a.connected or a.carry_connected else [])+([(0x4de800,0x4debb3)] if a.carry_probe or a.carry_connected else []):hashes[hex(start)]=hashlib.sha256(oracle.mapped[start-oracle.base:end-oracle.base]).hexdigest()
    result=dict(sha256=SHA,kind='managed-connected-carry-explicit-pose-boundaries' if a.carry_connected else 'native-only-carry-explicit-pose-boundaries' if a.carry_probe else 'bounded-raw-advance-not-asset-or-rendering',code_hashes=hashes,cases=[run(oracle,c) for c in rows])
    if qualify:
        # Preserve the retained qualifier's connected-region selection exactly.
        qualify(dict(result,kind='native-only-connected-carry'))
    if a.verify_fixture:
        target='source/OpenTP.Files.Tests/NativeAnimationCarryIntegrationTests.cs' if a.carry_connected else 'source/OpenTP.Files.Tests/NativeAnimationAdvanceIntegrationTests.cs' if a.connected else 'source/OpenTP.Simulation.Tests/NativeAnimationAdvanceCoreTests.cs'
        text=(ROOT/target).read_text();m=re.search(r'// ADVANCE_ORACLE_BASE64\s*internal const string Fixture = "([^"]+)"',text)
        if not m or json.loads(gzip.decompress(base64.b64decode(m[1])))!=result:raise RuntimeError('Embedded advance observations differ')
    a.output.write_text(json.dumps(result,sort_keys=True,separators=(',',':'))+'\n')
    print(json.dumps(dict(cases=len(rows),operations=sum(len(c['operations']) for c in rows),verified=a.verify_fixture)))

if __name__=='__main__':main()
