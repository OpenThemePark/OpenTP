#!/usr/bin/env python3
"""SHA-bound original 006a73a0 and connected 006a6cf0 oracle.

uv run --with unicorn==2.1.4 --with pefile==2024.8.26 python tools/rse_native_instruction_x86_oracle.py --output /absolute/external/report.json
No handwritten handler supplies expected results. Engine clock/cleanup are labelled fixtures.
"""
import argparse
import subprocess
import sys
import base64
import gzip
import re
import hashlib
import json
import pathlib
import struct
from importlib.metadata import version
import pefile
from unicorn import Uc, UcError, UC_ARCH_X86, UC_MODE_32, UC_HOOK_CODE, UC_HOOK_MEM_READ, UC_ERR_EXCEPTION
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
    if case.get('clock_rng'):
        u.mem_map(0x2000000, 0x200000)
    def put(address, value):
        u.mem_write(address, struct.pack('<I', value & 0xffffffff))
    def get(address):
        return struct.unpack('<I', u.mem_read(address, 4))[0]
    for i, word in enumerate(case['words']):
        put(CODE + i * 4, word)
    for address, value in [(CTX+0x18,CODE),(CTX+0x1c,VARS),(CTX+0x50,len(case['words'])),(CTX+0x8c,4),(CTX+0x94,case.get('budget',9)),(CTX+0x98,9),(CTX+0xc0,case.get('control',50)),(CTX+0xa0,case.get('deadline',0)),(CTX+0xc4,0x12345678),(CTX+0x48,0x34567),(CTX+8,case.get('serial',123)),(CTX+0xb8,case.get('turbo',1)),(VARS,300),(0xb8c5b8,1),(0xb8c5c8,CTX),(0xb8c5bc,case.get('counter',0)),(0xb8c5b4,case.get('global',0))]:
        put(address,value)
    if case.get('clock_rng'):
        put(0xaa1484,0x2000000)
        put(0x21eab3c,case.get('seed',1))
    if case.get('shared_contexts'):
        u.mem_write(0x1100,bytes(u.mem_read(CTX,0xf4)))
        put(0x111c,0x3100)
        put(0x1108,124)
        u.mem_write(0x3100,bytes(u.mem_read(VARS,16)))
    active_ctx, active_vars = CTX, VARS
    events = []
    current = {}
    def hook(uc, address, size, data):
        if address == STOP:
            uc.emu_stop()
            return
        check(0x6a6cf0 <= address <= 0x6a70ff or 0x6a73a0 <= address < 0x6ab5ee or 0x86fab0 <= address < 0x86fb20 or 0x6ad380 <= address < 0x6ad3c0 or 0x6adb90 <= address < 0x6adbd0 or 0x6493e0 <= address < 0x649415 or address in [0x40519b,0x40bcd0,0x40a92f,0x40ceb9,0x40a3e4,0x4080a8], 'unadmitted address '+hex(address))
        if address in [0x40ceb9,0x40a3e4,0x4080a8]:
            sp=uc.reg_read(UC_X86_REG_ESP)
            count={0x40ceb9:2,0x40a3e4:1,0x4080a8:3}[address]
            events.append(['tour',address,get(active_ctx+0x3c)]+[get(sp+4+i*4) for i in range(count)])
            for offset,value in current.get('tour_mutations',{}).items():
                put(active_ctx+int(offset),value)
            for index,value in current.get('tour_variables',{}).items():
                put(get(active_ctx+0x1c)+int(index)*4,value)
            uc.reg_write(UC_X86_REG_EAX,0xffffffff if address==0x4080a8 else 17)
            uc.reg_write(UC_X86_REG_ESP,sp+4)
            uc.reg_write(UC_X86_REG_EIP,get(sp))
            return
        if address == 0x6a73a0:
            events.append(['instruction',get(active_ctx+0x3c)])
        if address == 0x40a92f:
            check(uc.reg_read(UC_X86_REG_ECX)==0x2000000,'shared map RNG identity')
            events.append(['rng',get(active_ctx+0x3c),get(0x21eab3c)])
            for offset,value in current.get('rng_mutations',{}).items():
                put(active_ctx+int(offset),value)
            for index,value in current.get('rng_words',{}).items():
                put(CODE+int(index)*4,value)
            for index,value in current.get('rng_variables',{}).items():
                put(get(active_ctx+0x1c)+int(index)*4,value)
        if address == 0x40519b:
            check(uc.reg_read(UC_X86_REG_ECX) == 0xa03bc0,'clock identity')
            events.append(['clock',current['now']])
            for offset,value in current.get('clock_mutations',{}).items():
                put(active_ctx+int(offset),value)
            for index,value in current.get('clock_words',{}).items():
                put(CODE+int(index)*4,value)
            for index,value in current.get('clock_variables',{}).items():
                put(get(active_ctx+0x1c)+int(index)*4,value)
            sp=uc.reg_read(UC_X86_REG_ESP)
            uc.reg_write(UC_X86_REG_EAX,current['now'])
            uc.reg_write(UC_X86_REG_ESP,sp+4)
            uc.reg_write(UC_X86_REG_EIP,get(sp))
        elif address == 0x40bcd0:
            sp=uc.reg_read(UC_X86_REG_ESP)
            check(get(sp+4) == get(active_ctx+8) and get(sp+8) == 0,'cleanup arguments')
            events.append(['cleanup',get(sp+4),get(sp+8)])
            put(0xb8c5c8,0)
            uc.reg_write(UC_X86_REG_ESP,sp+4)
            uc.reg_write(UC_X86_REG_EIP,get(sp))
    u.hook_add(UC_HOOK_CODE,hook)
    operand_reads=[]
    def read_hook(uc, access, address, size, value, data):
        if case['name'].startswith('branch ') and address == CODE+4:
            operand_reads.append([uc.reg_read(UC_X86_REG_EIP),address,size])
    u.hook_add(UC_HOOK_MEM_READ,read_hook)
    rows=[]
    for spec in case['calls']:
        current=spec
        active_ctx=0x1100 if spec.get('context')==1 else CTX
        active_vars=0x3100 if spec.get('context')==1 else VARS
        if case.get('shared_contexts') and case.get('tick'):
            put(0xb8c5c8,active_ctx)
        if not case.get('tick'):
            put(active_ctx+0x98,spec.get('budget',9))
            put(0xb8c5b4,spec.get('global',case.get('global',0)))
        for offset,value in spec.get('before',{}).items():
            put(active_ctx+int(offset),value)
        for index,value in spec.get('variables',{}).items():
            put(active_vars+int(index)*4,value)
        for address,value in spec.get('memory',{}).items():
            put(int(address),value)
        events.clear()
        operand_reads.clear()
        sp=STACK+0x10000
        put(sp,STOP)
        put(sp+4,active_ctx)
        u.reg_write(UC_X86_REG_ESP,sp)
        u.reg_write(UC_X86_REG_FPCW,0x27f)
        fault = None
        try:
            u.emu_start(0x6a6cf0 if case.get('tick') else 0x6a73a0,STOP+1,count=10000)
        except UcError as error:
            check(error.errno == UC_ERR_EXCEPTION, 'not an x86 arithmetic exception')
            fault = u.reg_read(UC_X86_REG_EIP)
            check(fault == spec.get('fault',case.get('fault')), 'unexpected native fault '+hex(fault))
        check(fault == spec.get('fault',case.get('fault')), 'expected native fault missing')
        # Count is an oracle watchdog, never an implicit scheduler yield.
        check(fault is not None or u.reg_read(UC_X86_REG_EIP) == STOP,'oracle watchdog exhausted')
        rows.append({'input':spec,'context':bytes(u.mem_read(active_ctx,0xf4)).hex(),'variables':bytes(u.mem_read(active_vars,16)).hex(),'global':get(0xb8c5b4),'counter':get(0xb8c5bc),'head':get(0xb8c5c8),'events':list(events)})
        if case['name'].startswith('branch '):
            check(len(operand_reads)==1 and operand_reads[0][2]==4,'branch must fetch operand even untaken')
            rows[-1]['operand_reads']=list(operand_reads)
        if case.get('shared_contexts'):
            rows[-1]['peer_context']=bytes(u.mem_read(CTX if active_ctx==0x1100 else 0x1100,0xf4)).hex()
            rows[-1]['peer_variables']=bytes(u.mem_read(VARS if active_vars==0x3100 else 0x3100,16)).hex()
        if case.get('clock_rng'):
            rows[-1]['rng_state']=get(0x21eab3c)
            rows[-1]['code_image']=bytes(u.mem_read(CODE,len(case['words'])*4)).hex()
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
    # Branch/producer extension: inputs only; every expected image is original x86.
    for op in [31,32,33,34,35]:
        for value in [0,1,-1,2147483647,-2147483648]:
            for target in [0x20000003,0xffffffff,0x21000003]:
                add(f'branch {op} result {value} target {target:x}',
                    [0x80000000|op,target,0x80000006,0x80000034],
                    [dict(now=0,before={'72':value})])
    for op in [3,38,39]:
        for value in [0,1,-1,2147483647,-2147483648]:
            for raw in [0,0xffff,0x8000,0xffffffff,0x80000000,0x4100ffff,0x40000001]:
                words=[0x80000000|op,0x40000000]+([] if op==38 else [raw])+[0x80000034]
                add(f'producer {op} value {value} raw {raw:x}',words,
                    [dict(now=0,variables={'0':value,'1':value})],arithmetic=True)
        if op != 3:
            add(f'producer {op} untagged', [0x80000000|op,0xffffffff]+([] if op==38 else [0x40000001])+[0x80000034],
                [dict(now=0,variables={'1':-9})],arithmetic=True)
        if op==3:
            add('COPY pointer alias reload',[0x80000003,0x40000000,0x2fe4,0x80000034],
                [dict(now=0,before={'28':0x101c},memory={'16384':777})],arithmetic=True)
            add('COPY count alias reload',[0x80000003,0x40000000,0,0x80000034],
                [dict(now=0,before={'28':0x108c})],arithmetic=True)
        add(f'producer {op} result alias',[0x80000000|op,0x40000000]+([] if op==38 else [0x40000000])+[0x80000034],
            [dict(now=0,before={'28':0x1048})],arithmetic=True)
        add(f'producer {op} PC alias',[0x80000000|op,0x40000000]+([] if op==38 else [1])+[0x80000034],
            [dict(now=0,before={'28':0x103c})],arithmetic=True) if op != 3 else None
    for left,right in [(-2147483648,1),(2147483647,-1),(-2147483648,2147483647),(2147483647,-2147483648)]:
        add(f'CMP overflow {left} {right}',[0x80000027,0x40000000,0x40000001,0x80000022,0x20000006,0x80000006,0x80000034],
            [dict(now=0,variables={'0':left,'1':right}),dict(now=0)],arithmetic=True)
    # One connected program traverses all producers/arithmetic/branch handlers.
    # Branch targets resolve labels in raw word units, never instruction indices.
    for value in [-1,0,1]:
        words=[]; labels={}; fixups=[]
        def emit(op,*args):
            words.append(0x80000000|op)
            for arg in args:
                if isinstance(arg,str):
                    fixups.append((len(words),arg)); words.append(0)
                else: words.append(arg)
        emit(44,300)
        emit(3,0x40000000,value & 0xffff)
        emit(32,'aftercopy')
        emit(3,0x40000002,99)
        labels['aftercopy']=len(words)
        emit(47,0x40000000,1)
        emit(5,0x40000001,0x40000000,1)
        emit(49,0x40000002,0x40000001,1)
        emit(50,0x40000003,0x40000002,2)
        emit(34,'aftermod')
        emit(3,0x40000002,98)
        labels['aftermod']=len(words)
        emit(38,0x40000003)
        for op in [32,33,34,35]:
            emit(38,0x40000003)
            emit(op,f'after{op}')
            emit(3,0x40000002,op)
            labels[f'after{op}']=len(words)
        emit(39,0x40000003,0)
        emit(32,'aftercmp')
        emit(3,0x40000002,97)
        labels['aftercmp']=len(words)
        emit(31,'yield')
        emit(3,0x40000002,999)
        labels['yield']=len(words)
        emit(6); emit(52)
        for offset,label in fixups: words[offset]=0x20000000|labels[label]
        add(f'connected WAIT arithmetic producers branches {value}',words,
            [{'now':1000},{'now':1299},{'now':1300},{'now':1300}],tick=True,budget=100,arithmetic=True)
    # Clock/RNG extension: real original shared-map generator, explicit seed only.
    for op in [7,95,96]:
        for raw in [0,0xffff,0x8000,0xffffffff,0x80000000,0x4100ffff,0x40000000]:
            for now in [0,1000,0x80000000,0xffffffff]:
                add(f'clock rng {op} raw {raw:x} now {now:x}',
                    [0x80000000|op,raw,0x80000034],[dict(now=now)],clock_rng=True,arithmetic=True)
        add(f'clock rng {op} callback reload',[0x80000000|op,0x40000000,0x80000034],
            [dict(now=1000,clock_mutations={'28':0x4000,'196':1700,'72':999},clock_variables={'0':999})],clock_rng=True,arithmetic=True)
        add(f'clock rng {op} result alias',[0x80000000|op,0x40000000,0x80000034],
            [dict(now=1000,before={'28':0x1048})],clock_rng=True,arithmetic=True)
    for seed in [0,1,0x80000000,0xffffffff,0x2b625fe5]:
        for bound in [0,1,0x7fff,0x8000,0xfffe,0xffff,0xffffffff,0x80000000,0x40000000,0x4100ffff]:
            for destination in [0x40000000,0xffffffff,0x80000000]:
                add(f'clock rng RAND seed {seed:x} bound {bound:x} dest {destination:x}',
                    [0x8000001c,destination,bound,0x80000034],[dict(now=0)],clock_rng=True,arithmetic=True,seed=seed,
                    **({'fault':0x6a8c93} if (bound & 0xffff)==0xffff else {}))
    add('clock rng RAND callback reload',[0x8000001c,0x40000000,0x80000000,0x80000034],
        [dict(now=0,rng_mutations={'28':0x4000,'72':999,'196':777},rng_variables={'0':999})],clock_rng=True,arithmetic=True)
    add('clock rng RAND callback fault preserves mutations',[0x8000001c,0x40000000,0xffffffff,0x80000034],
        [dict(now=0,rng_mutations={'28':0x4000,'72':999,'196':777},rng_variables={'0':999})],clock_rng=True,arithmetic=True,fault=0x6a8c93)
    for op in [7,96]:
        add(f'clock rng {op} callback count zero',[0x80000000|op,0x40000000,0x80000034],
            [dict(now=1000,clock_mutations={'140':0,'196':1700})],clock_rng=True,arithmetic=True)
    for initial in [0,1300]:
        add(f'connected WAIT clock RNG branch END {initial}',
            [0x8000002c,300,0x8000005f,0x40000000,0x8000001c,0x40000001,0x80000000,
             0x80000007,0x40000002,0x80000060,0x40000003,0x80000023,0x20000010,
             0x80000003,0x40000000,999,0x80000034],
            ([dict(now=1000),dict(now=1300)] if initial==0 else [dict(now=1300)]),
            deadline=initial,tick=True,budget=30,clock_rng=True,arithmetic=True)
    add('shared contexts zero bound then fault',
        [0x8000001c,0x40000000,0,0x8000001c,0x40000001,0xffffffff,0x80000034],
        [dict(now=0,context=0),dict(now=0,context=1),dict(now=0,context=0,fault=0x6a8c93)],
        clock_rng=True,arithmetic=True,shared_contexts=True,seed=1)
    add('connected two contexts WAIT clock RNG branch END',
        [0x8000002c,300,0x8000005f,0x40000000,0x8000001c,0x40000001,0x80000000,
         0x80000007,0x40000002,0x80000060,0x40000003,0x80000023,0x20000010,
         0x80000003,0x40000000,999,0x80000034],
        [dict(now=1000,context=0),dict(now=1000,context=1),dict(now=1300,context=0),dict(now=1300,context=1)],
        tick=True,budget=30,clock_rng=True,arithmetic=True,shared_contexts=True,seed=1)
    for op in [7,96]:
        add(f'clock rng {op} retains fetched destination',[0x80000000|op,0x40000000,0x80000034],
            [dict(now=1000,clock_words={'1':0xffffffff})],clock_rng=True,arithmetic=True)
    add('clock rng RAND retains both fetched words',[0x8000001c,0x40000000,5,0x80000034],
        [dict(now=0,rng_words={'1':0xffffffff,'2':0xffff})],clock_rng=True,arithmetic=True)
    for raw in [0x10000000,0x10000012,0x10ffffff,0xffffffff,0x80000000,0x40000000,0x11000012]:
        add('native host NAME '+hex(raw),[0x80000025,raw,0x80000034],[dict(now=0,before={'116':777})])
    for raw in [0xffffffff,0x80000000,0x40000000,0x11000012]:
        add('native host SPAWNSOUND ignored tag '+hex(raw),[0x80000040,raw,0x80000034],[dict(now=0)])
    for selector in [1,2,5]:
        operands=[0] if selector==2 else [0xffffffff,0x80000000,0x40000000,0x41008000]
        for raw in operands:
            for mutate in [False,True]:
                words=[0x80000035,selector]+([] if selector==2 else [raw])+[0x80000034]
                add(f'native host TOUR {selector} {raw:x} mutate {mutate}',words,
                    [dict(now=0,before={'156':7,'200':9},
                        **(dict(tour_mutations={'28':0x4000,'72':888,'156':19,'196':777,'200':99},tour_variables={'0':444}) if mutate else {}))],
                    native_host=True,arithmetic=True)
    return result

def registry_connections(pe, root, output):
    """Reuse approved corpus extraction, then execute actual loader/tick/dispatch.
    No bounded companion interpreter or synthetic opcode response is installed.
    """
    extracted = output.parent / ('registry-optimized' if sys.flags.optimize else 'registry-normal')
    command = [sys.executable] + (['-O'] if sys.flags.optimize else []) + [
        str(root/'tools/rse_native_context_registry_x86_oracle.py'), '--root', str(root),
        '--output', str(extracted), '--verify-fixture', str(root/'source/OpenTP.Files.Tests/RseNativeContextRegistryTests.cs')]
    subprocess.run(command, check=True, capture_output=True, text=True)
    corpus = json.loads((extracted/('observations-optimized.json' if sys.flags.optimize else 'observations-normal.json')).read_text())
    check(corpus['pe_sha256']==SHA and len(corpus['results'])==3, 'registry corpus identity')
    results=[]
    for source in corpus['results']:
        u=Uc(UC_ARCH_X86,UC_MODE_32)
        u.mem_map(0x400000,(pe.OPTIONAL_HEADER.SizeOfImage+4095)&~4095)
        u.mem_write(0x400000,pe.get_memory_mapped_image())
        u.mem_map(0x1000,0x100000)
        u.mem_map(STACK,0x20000)
        def put(a,v): u.mem_write(a,struct.pack('<I',v&0xffffffff))
        def get(a): return struct.unpack('<I',u.mem_read(a,4))[0]
        def string(a):
            b=bytearray()
            for i in range(256):
                c=bytes(u.mem_read(a+i,1))[0]
                if c==0: return b.decode('ascii')
                b.append(c)
            raise RuntimeError('unbounded path')
        sources={source[prefix+'_path'].lower():base64.b64decode(source[prefix+'_base64']) for prefix in ['main','event']}
        for prefix in ['main','event']:
            check(hashlib.sha256(sources[source[prefix+'_path'].lower()]).hexdigest()==source[prefix+'_sha256'],'original RSE hash')
        heap=0x5000
        allocations=[]; allocation_states=[]; opens=[]; events=[]; handles={}
        def ret(value=0):
            sp=u.reg_read(UC_X86_REG_ESP)
            u.reg_write(UC_X86_REG_EAX,value)
            u.reg_write(UC_X86_REG_ESP,sp+4)
            u.reg_write(UC_X86_REG_EIP,get(sp))
        def hook(uc,address,size,data):
            nonlocal heap
            if address==STOP: uc.emu_stop(); return
            if address==0x6a73a0:
                node=get(uc.reg_read(UC_X86_REG_ESP)+4)
                events.append([node,get(node+0x3c)])
            if address in [0x4038a0,0x407950,0x403e45,0x4052e0,0x405ef7]:
                sp=uc.reg_read(UC_X86_REG_ESP)
                args=[get(sp+4+i*4) for i in range(4)]
                if address==0x4038a0:
                    path=string(args[0]); opens.append(path)
                    check(path.lower() in sources,'unprovided native file')
                    handle=len(handles)+1; handles[handle]=[sources[path.lower()],0]; ret(handle)
                elif address==0x407950:
                    dest,width,count,handle=args
                    b,p=handles[handle]; length=width*count
                    check(p+length<=len(b),'file read bounds')
                    u.mem_write(dest,b[p:p+length]); handles[handle][1]+=length; ret(count)
                elif address==0x4052e0:
                    n=args[0]; check(0<n<0x10000 and heap+n<0x100000,'allocation bounds')
                    p=heap; heap=(heap+n+15)&~15
                    allocations.append([p,n]); allocation_states.append([get(0xb8c5c8),get(0xb8c5c4),get(0xb8c5c0)])
                    u.mem_write(p,b'\xa5'*n); ret(p)
                else: ret()
                return
            check(0x6aec50<=address<=0x6af34f or 0x6a6cf0<=address<=0x6a70ff or 0x6a73a0<=address<0x6ab5ee or 0x6ad380<=address<0x6ae100 or address in [0x403b70,0x40c1f3] or 0x4313d0<=address<=0x4313dc,'unadmitted registry connection address '+hex(address))
        u.hook_add(UC_HOOK_CODE,hook)
        def call(address,args):
            sp=STACK+0x10000
            put(sp,STOP)
            for i,v in enumerate(args):put(sp+4+i*4,v)
            u.reg_write(UC_X86_REG_ESP,sp); u.reg_write(UC_X86_REG_FPCW,0x27f)
            u.emu_start(address,STOP+1,count=100000)
            check(u.reg_read(UC_X86_REG_EIP)==STOP,'registry connection watchdog exhausted')
            return u.reg_read(UC_X86_REG_EAX)
        def snapshot():
            return dict(globals=[get(a) for a in [0xb8c5b4,0xb8c5b8,0xb8c5bc,0xb8c5c0,0xb8c5c4,0xb8c5c8]],
                blocks=[[a,n,bytes(u.mem_read(a,n)).hex()] for a,n in allocations],
                allocation_states=list(allocation_states),opens=list(opens),events=list(events))
        put(0xb8c5b8,1);put(0xb8c5c0,0x123456)
        u.mem_write(0x3000,source['main_path'].encode()+b'\0')
        check(call(0x6aec50,[0x3000,0,1])==0x123456,'main serial')
        main=get(0xb8c5c8);put(main+0x94,2);put(main+0xb8,1)
        events.clear();call(0x6a6cf0,[]); first=snapshot()
        check(get(main+0x3c)==4 and get(main+0x14)==0x123457,'actual tick NAME SPAWNSOUND prefix')
        child=get(0xb8c5c8);put(main+0xec,1);put(child+0xb8,1)
        events.clear();call(0x6a6cf0,[]); companion=snapshot()
        check(get(child+0x3c)==(1 if source['theme']=='science' else 34),'companion first yield')
        results.append(dict(theme=source['theme'],main_sha256=source['main_sha256'],event_sha256=source['event_sha256'],first=first,companion=companion,
            first_blocker=dict(word_pc=4,raw_opcode=get(get(main+0x18)+16))))
    return results

def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--output',required=True,type=pathlib.Path)
    parser.add_argument('--verify-fixture',action='store_true',help='compare the complete embedded managed corpus')
    parser.add_argument('--verify-prior',type=pathlib.Path,help='require all 613 retained scenario objects unchanged')
    args=parser.parse_args()
    check(version('unicorn')=='2.1.4' and version('pefile')=='2024.8.26','dependency pins')
    root=pathlib.Path(__file__).resolve().parents[1]
    raw=(root/'OGData/Game.exe').read_bytes()
    check(hashlib.sha256(raw).hexdigest()==SHA,'PE pin')
    pe=pefile.PE(data=raw)
    inputs=cases()
    check(len(inputs)==893 and len({case['name'] for case in inputs})==893,'scenario corpus count/identity')
    rows=[run(pe,case) for case in inputs]
    check(sum(len(case['rows']) for case in rows)==960,'oracle entry count')
    check(sum(row.get('fault') is not None for case in rows for row in case['rows'])==57,'IDIV fault coverage')
    report={'sha256':SHA,'scope':'original dispatcher/tick/ftol PC53 and shared map RNG; injected clock, mutations, registry selection and cleanup; no Windows runtime or Godot','cases':rows,'executions':sum(len(case['rows']) for case in rows)}
    report['registry_connections']=registry_connections(pe,root,args.output)
    if args.verify_prior:
        prior=json.loads(args.verify_prior.read_text())
        check(prior['sha256']==SHA and len(prior['cases']) in [613,864],'retained corpus identity')
        check(prior['cases']==rows[:len(prior['cases'])],'retained scenarios changed')
    if args.verify_fixture:
        source=(root/'source/OpenTP.Files.Tests/RseNativeInstructionTests.cs').read_text()
        match=re.search(r'private const string OriginalInstructionGoldens = "([^"]+)";',source)
        check(match is not None,'embedded fixture missing')
        embedded=json.loads(gzip.decompress(base64.b64decode(match.group(1),validate=True)))
        check(embedded==report,'embedded managed fixture differs from original execution')
    args.output.parent.mkdir(parents=True,exist_ok=True)
    args.output.write_text(json.dumps(report,indent=2)+'\n')
    print(json.dumps({'status':'PASS','cases':len(rows),'executions':report['executions'],'output':str(args.output)}))

if __name__ == '__main__':
    main()
