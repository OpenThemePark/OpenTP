#!/usr/bin/env python3
"""SHA-bound original 006a73a0 and connected 006a6cf0 oracle.

uv run --with unicorn==2.1.4 --with pefile==2024.8.26 python tools/rse_native_instruction_x86_oracle.py --output /absolute/external/report.json
No handwritten handler supplies expected results. Engine clock/cleanup are labelled fixtures.
"""
import argparse
import hashlib
import json
import pathlib
import struct
from importlib.metadata import version
import pefile
from unicorn import Uc, UcError, UC_ARCH_X86, UC_MODE_32, UC_HOOK_CODE, UC_ERR_EXCEPTION
from unicorn.x86_const import UC_X86_REG_EAX, UC_X86_REG_ECX, UC_X86_REG_ESP, UC_X86_REG_EIP, UC_X86_REG_FPCW

SHA = '6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7'
CTX, CODE, VARS, STACK, STOP = 0x1000, 0x2000, 0x3000, 0x3000000, 0x3010000

def check(condition, message):
    if not condition:
        raise RuntimeError(message)

def run(pe, case):
    u = Uc(UC_ARCH_X86, UC_MODE_32)
    u.mem_map(0x400000, (pe.OPTIONAL_HEADER.SizeOfImage + 4095) & ~4095)
    u.mem_write(0x400000, pe.get_memory_mapped_image())
    u.mem_map(0x1000, 0x4000)
    u.mem_map(STACK, 0x20000)
    def put(address, value):
        u.mem_write(address, struct.pack('<I', value & 0xffffffff))
    def get(address):
        return struct.unpack('<I', u.mem_read(address, 4))[0]
    for i, word in enumerate(case['words']):
        put(CODE + i * 4, word)
    for address, value in [(CTX+0x18,CODE),(CTX+0x1c,VARS),(CTX+0x50,len(case['words'])),(CTX+0x8c,4),(CTX+0x94,case.get('budget',9)),(CTX+0x98,9),(CTX+0xc0,case.get('control',50)),(CTX+0xa0,case.get('deadline',0)),(CTX+0xc4,0x12345678),(CTX+0x48,0x34567),(CTX+8,case.get('serial',123)),(CTX+0xb8,case.get('turbo',1)),(VARS,300),(0xb8c5b8,1),(0xb8c5c8,CTX),(0xb8c5bc,case.get('counter',0)),(0xb8c5b4,case.get('global',0))]:
        put(address,value)
    events = []
    current = {}
    def hook(uc, address, size, data):
        if address == STOP:
            uc.emu_stop()
            return
        check(0x6a6cf0 <= address <= 0x6a70ff or 0x6a73a0 <= address < 0x6ab5ee or 0x86fab0 <= address < 0x86fb20 or address in [0x40519b,0x40bcd0], 'unadmitted address '+hex(address))
        if address == 0x6a73a0:
            events.append(['instruction',get(CTX+0x3c)])
        if address == 0x40519b:
            check(uc.reg_read(UC_X86_REG_ECX) == 0xa03bc0,'clock identity')
            events.append(['clock',current['now']])
            for offset,value in current.get('clock_mutations',{}).items():
                put(CTX+int(offset),value)
            for index,value in current.get('clock_variables',{}).items():
                put(get(CTX+0x1c)+int(index)*4,value)
            sp=uc.reg_read(UC_X86_REG_ESP)
            uc.reg_write(UC_X86_REG_EAX,current['now'])
            uc.reg_write(UC_X86_REG_ESP,sp+4)
            uc.reg_write(UC_X86_REG_EIP,get(sp))
        elif address == 0x40bcd0:
            sp=uc.reg_read(UC_X86_REG_ESP)
            check(get(sp+4) == case.get('serial',123) and get(sp+8) == 0,'cleanup arguments')
            events.append(['cleanup',get(sp+4),get(sp+8)])
            put(0xb8c5c8,0)
            uc.reg_write(UC_X86_REG_ESP,sp+4)
            uc.reg_write(UC_X86_REG_EIP,get(sp))
    u.hook_add(UC_HOOK_CODE,hook)
    rows=[]
    for spec in case['calls']:
        current=spec
        if not case.get('tick'):
            put(CTX+0x98,spec.get('budget',9))
            put(0xb8c5b4,spec.get('global',case.get('global',0)))
        for offset,value in spec.get('before',{}).items():
            put(CTX+int(offset),value)
        for index,value in spec.get('variables',{}).items():
            put(VARS+int(index)*4,value)
        for address,value in spec.get('memory',{}).items():
            put(int(address),value)
        events.clear()
        sp=STACK+0x10000
        put(sp,STOP)
        put(sp+4,CTX)
        u.reg_write(UC_X86_REG_ESP,sp)
        u.reg_write(UC_X86_REG_FPCW,0x27f)
        fault = None
        try:
            u.emu_start(0x6a6cf0 if case.get('tick') else 0x6a73a0,STOP+1,count=10000)
        except UcError as error:
            check(error.errno == UC_ERR_EXCEPTION, 'not an x86 arithmetic exception')
            fault = u.reg_read(UC_X86_REG_EIP)
            check(fault == case.get('fault'), 'unexpected native fault '+hex(fault))
        check(fault == case.get('fault'), 'expected native fault missing')
        # Count is an oracle watchdog, never an implicit scheduler yield.
        check(fault is not None or u.reg_read(UC_X86_REG_EIP) == STOP,'oracle watchdog exhausted')
        rows.append({'input':spec,'context':bytes(u.mem_read(CTX,0xf4)).hex(),'variables':bytes(u.mem_read(VARS,16)).hex(),'global':get(0xb8c5b4),'counter':get(0xb8c5bc),'head':get(0xb8c5c8),'events':list(events)})
        if case.get('arithmetic'):
            rows[-1]['replacement_variables'] = bytes(u.mem_read(0x4000,16)).hex()
            rows[-1]['fault'] = fault
    return dict(case,rows=rows)

def cases():
    result=[]
    def add(name,words,calls,**options):
        result.append(dict(name=name,words=words,calls=calls,**options))
    add('WAIT start pending equality',[0x8000002c,300,0x80000034],[{'now':1000},{'now':1299,'variables':{'0':999}},{'now':1300}])
    for control in [0,50,150,-49,-51,32767,-32768,1,49,51,149]:
        add('WAIT factor '+str(control),[0x8000002c,0x40000000,0x80000034],[{'now':1000,'clock_variables':{'0':900}},{'now':200000}],control=control)
    for op in [44,45]:
        for duration in [0,0xffffffff,0x80000000,0x8000,0x10000,0x41000001,0x40ffffff]:
            # 40ffffff is a deliberately invalid variable only on pending path.
            add('raw operand '+str(op)+' '+hex(duration),[0x80000000|op,duration,0x80000034],[{'now':1000},{'now':1000}],deadline=2000 if duration==0x40ffffff else 0)
        add('zero sentinel '+str(op),[0x80000000|op,0,0x80000034],[{'now':0},{'now':1},{'now':1}])
        add('unsigned pending '+str(op),[0x80000000|op,0x40ffffff,0x80000034],[{'now':0x7fffffff},{'now':0x80000000}],deadline=0x80000000)
        add('callback reload '+str(op),[0x80000000|op,300,0x80000034],[{'now':1000,'clock_mutations':{'60':4,'160':2000,'196':77,'72':88}},{'now':1300}],deadline=1500)
        add('first callback snapshot '+str(op),[0x80000000|op,0x40000000,0x80000034],[{'now':1000,'clock_variables':{'0':999},'clock_mutations':{'192':150,'160':9999}}])
    for op in [1,2,6,52]:
        for critical in [0,1]:
            add('control '+str(op)+' global '+str(critical),[0x80000000|op],[{'now':0}],**{'global':critical})
    add('tick WAIT END',[0x8000002c,300,0x80000034],[{'now':1000},{'now':1299},{'now':1300}],tick=True,budget=2)
    add('tick LOCK WAIT UNLOCK END',[0x80000001,0x8000002c,300,0x80000002,0x80000034],[{'now':1000},{'now':1300},{'now':1300}],tick=True,budget=1)
    for critical in [False,True]:
        add('tick ENDSLICE '+str(critical),([0x80000001] if critical else [])+[0x80000006,0x80000034],[{'now':0},{'now':0}],tick=True,budget=2)
    add('tick stagger',[0x8000002c,0,0x80000034],[{'now':1000} for _ in range(8)],tick=True,turbo=0,serial=7,budget=2)
    # Each output is obtained from the original dispatcher/handler, never a model.
    for op in [47,5,49,50]:
        def arithmetic(name,destination,left,right=None,**spec):
            words=[0x80000000|op,destination,left]+([] if op==47 else [right])+[0x80000034]
            options: dict[str, object] = {'arithmetic':True}
            if op in [49,50] and spec.get('variables',{}).get('1') == -2147483648 and right is not None and (right & 0xffff) == 0xffff:
                options['fault']=0x6a923d if op==49 else 0x6a9309
            add('arithmetic '+str(op)+' '+name,words,[dict(now=0,**spec)],**options)
        for value in [0,1,-1,300,32767,-32768,2147483647,-2147483648]:
            for raw in [0,1,0xffff,0x8000,0x10000,0xffffffff,0x80000000,0x4100ffff,0x20008000]:
                arithmetic('value '+str(value)+' raw '+hex(raw),0x40000000,raw if op==47 else 0x40000001,raw,
                           variables={'0':value,'1':value})
        if op in [49,50]:
            for left in [-301,301,-2147483648,2147483647]:
                for right in [-9,9,0,-2147483648,2147483647]:
                    arithmetic('signed variables '+str(left)+' '+str(right),0x40000001,0x40000000,0x40000001,
                               variables={'0':left,'1':right})
            arithmetic('untagged divzero',0xffffffff,300,0)
            arithmetic('lhs reads intermediate PC',0,0x40000000,1,before={'28':0x103c})
        arithmetic('variables aliases',0x40000000,0x40000000,0x40000000,variables={'0':-9})
        arithmetic('variable rhs',0x40000002,0x40000000,0x40000001,variables={'0':-301,'1':9,'2':17})
        for destination in [0,0xffffffff,0x80000000,0x41000000,0x20000000]:
            arithmetic('untagged destination '+hex(destination),destination,0x40ffffff if op==47 else 300,9)
        if op==47:
            arithmetic('count alias reload zero',0x40000000,0xfffc,before={'28':0x108c})
            arithmetic('pointer alias reload',0x40000000,0x2fe4,
                       before={'28':0x101c},memory={'16384':777})
        else:
            arithmetic('result alias',0x40000000,17,5,before={'28':0x1048})
        if op in [49,50]:
            for destination in [0,0x40000000]:
                add('arithmetic '+str(op)+' IDIV overflow '+str(destination),
                    [0x80000000|op,destination,0x40000001,0xffff,0x80000034],
                    [{'now':0,'variables':{'1':-2147483648}}],arithmetic=True,
                    fault=0x6a923d if op==49 else 0x6a9309)
    # Callback mutates operands before same-tick arithmetic; no arithmetic engine call.
    add('arithmetic callback WAIT expiry ADD SUB DIV MOD ENDSLICE',
        [0x8000002c,300,0x8000002f,0x40000000,0xffff,
         0x80000005,0x40000001,0x40000000,1,
         0x80000031,0x40000002,0x40000001,9,
         0x80000032,0,0x40000001,9,0x80000006],
        [{'now':1300,'clock_mutations':{'28':0x4000},'clock_variables':{'0':-300}}],
        deadline=1300,tick=True,budget=9,arithmetic=True)
    return result

def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--output',required=True,type=pathlib.Path)
    args=parser.parse_args()
    check(version('unicorn')=='2.1.4' and version('pefile')=='2024.8.26','dependency pins')
    root=pathlib.Path(__file__).resolve().parents[1]
    raw=(root/'OGData/Game.exe').read_bytes()
    check(hashlib.sha256(raw).hexdigest()==SHA,'PE pin')
    pe=pefile.PE(data=raw)
    inputs=cases()
    check(len(inputs)==417 and len({case['name'] for case in inputs})==417,'scenario corpus count/identity')
    rows=[run(pe,case) for case in inputs]
    check(sum(len(case['rows']) for case in rows)==465,'oracle entry count')
    check(sum(row.get('fault') is not None for case in rows for row in case['rows'])==10,'IDIV fault coverage')
    report={'sha256':SHA,'scope':'original dispatcher/tick/ftol PC53; injected clock and cleanup; no Windows runtime or Godot','cases':rows,'executions':sum(len(case['rows']) for case in rows)}
    args.output.parent.mkdir(parents=True,exist_ok=True)
    args.output.write_text(json.dumps(report,indent=2)+'\n')
    print(json.dumps({'status':'PASS','cases':len(rows),'executions':report['executions'],'output':str(args.output)}))

if __name__ == '__main__':
    main()
