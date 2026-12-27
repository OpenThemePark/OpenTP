#!/usr/bin/env python3
"""Synthetic Inc event 0xe, guard dispatch and one chase step. See native_challenge_pranks.py."""
from pathlib import Path
import contextlib,io,runpy,struct
from unicorn import UC_HOOK_CODE
from unicorn.x86_const import UC_X86_REG_EDI as DI, UC_X86_REG_FPCW
helper=Path(__file__).with_name('native_challenge_10.py')
with contextlib.redirect_stdout(io.StringIO()):
    fixture=runpy.run_path(str(helper if helper.exists() else Path('tools') / helper.name))
f=fixture['execute'].__globals__
globals().update({k:f[k] for k in ('put','get','ref','word','execute','u','jump','world','board','slot','stats',
    'SP','AX','IP','CX','stop','tiles','entities','outputs','mode','trace')})
u.reg_write(UC_X86_REG_FPCW,0x027f)
victim,guard,guard2,msg,manager=entities,entities+0x1000,entities+0x2000,outputs,outputs+0x1000
assert jump(2,0x6325e4,0x6325c8)==0x6323f9
assert jump(26,0x5d3dd8,0x5d3db4)==0x5d3c82
assert jump(26,0x5d3f94,0x5d3f7c)==0x5d3e90
def intercept(uc,pc,size,user):
    sp=u.reg_read(SP)
    def supply(val=0,nargs=0):
        u.reg_write(AX,val)
        u.reg_write(SP,sp+4+4*nargs)
        u.reg_write(IP,get(sp))
    if pc==0x6323cc: # supply message's virtual event ID
        u.reg_write(AX,14)
        u.reg_write(IP,0x6323d0)
    elif pc==0x60be90: # speech
        supply(0,2)
    elif pc==0x62eac0: # request path
        trace.append(('route',u.reg_read(CX),get(sp+4)&65535))
        supply(route,1)
    elif pc==0x62e4c0: # base service time
        supply(17)
    elif pc==0x62b4d0: # energy
        supply()
    elif pc==0x60b460: # walking status
        supply(walk)
    elif pc in (0x5d4248,0x5d431f): # after event, before release or patrol
        uc.emu_stop()
for pc in (0x6323cc,0x60be90,0x62eac0,0x62e4c0,0x62b4d0,0x60b460,0x5d4248,0x5d431f):
    u.hook_add(UC_HOOK_CODE,intercept,begin=pc,end=pc)
def position(entity,x,y):
    put(entity+4,(x<<8)+(y<<24))
def reset():
    u.mem_write(board,bytes(0x600))
    f['configure']()
    put(slot,38)
    put(slot+0x88,3)
    put(stats+0x22824,0,0,0)
    for i,addr in enumerate((victim,guard,guard2),10):
        u.mem_write(addr,bytes(0x700))
        put(addr,i+((1 if i==10 else 7)<<16))
        put(ref(i),addr,i,0)
    position(victim,20,20)
    position(manager,5,5)
    position(guard,5,8)
    position(guard2,20,19)
    put(msg+8,10)
    word(world+0x1eab86,11)
    word(guard+0x5d0,12)
    put(0xa02254,30)
    for g in (guard,guard2):
        u.mem_write(g+0x238,struct.pack('<f',30.0))
    word(tiles+0x1c1104+10*(20*128+20)+6,1)
def chase(pc):
    actual=execute(0x5d3c60,guard)
    assert actual==pc,(hex(actual),hex(pc),trace)
    counted=int(actual!=stop)
    assert get(slot+0x70)==get(stats+0x2282c)==counted
    assert get(stats+0x22828)==int(pc==0x5d431f)
for case in ('no_security','negative','no_guard','busy','first','tie','second','tired','no_path'):
    reset()
    route=int(case!='no_path')
    if case in ('no_security','negative'): word(tiles+0x1c1104+10*(20*128+20)+6,0 if case=='no_security' else 65535)
    if case=='no_guard': word(world+0x1eab86,0)
    if case in ('busy','second'): put(guard+0x1b4,26)
    if case=='busy': put(guard2+0x1b4,28)
    if case=='tie': position(guard2,8,5)
    if case=='tired': u.mem_write(guard+0x238,struct.pack('<f',29.9))
    pc=execute(0x6323c0,manager,msg)
    assert pc==stop,hex(pc)
    target=guard2 if case=='second' else guard if case in ('first','tie') else 0
    assert get(guard+0x5d2)&65535==(10 if target==guard else 0),(case,trace,get(guard+0x5d2))
    assert get(guard2+0x5d2)&65535==(10 if target==guard2 else 0),(case,trace)
    if target:
        assert get(target+0x1b4)==26 and get(target+0x5d8)==85,(case,trace)
    assert get(stats+0x2282c)==get(slot+0x70)==0
print('9 dispatch cases OK')
for case in ('reroute','no_route','failed','waiting','timeout','caught','uncatchable'):
    reset()
    put(guard+0x1b4,26)
    word(guard+0x5d2,10)
    put(guard+0x5d8,0 if case=='timeout' else 1)
    put(victim+0x2c0,0 if case=='uncatchable' else 6)
    if case in ('caught','uncatchable'):position(guard,20,20)
    walk=2 if case=='failed' else 1 if case=='waiting' else 0
    route=int(case!='no_route')
    chase(stop if case in ('reroute','waiting') else 0x5d4248 if case=='caught' else 0x5d431f)
    assert get(guard+0x5d8)==0
print('7 chase cases OK')
for state in range(32):
    reset()
    put(guard+0x1b4,26)
    word(guard+0x5d2,10)
    put(guard+0x5d8,1)
    put(victim+0x2c0,state)
    position(guard,20,20)
    walk=1
    chase(0x5d4248 if 6<=state<=13 or state==22 or state==31 else 0x5d431f)
    if get(stats+0x22828)==0:
        assert get(guard+0x20)==30
print('32 eligibility cases OK',f['SHA'])
