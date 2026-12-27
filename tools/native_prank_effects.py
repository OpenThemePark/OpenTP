#!/usr/bin/env python3
"""Inc. The pranks that outlast one decision: toilet trap, bin and plant fires, whingeing and rumours.
Executes the original instructions on the synthetic park of native_prank_events.py. The RSE
variables, animation resources, routes and region writes are supplied here.
"""
from pathlib import Path
import contextlib,io,runpy
from unicorn import UC_HOOK_CODE
from unicorn.x86_const import (UC_X86_REG_EAX as AX,UC_X86_REG_EBX as BX,UC_X86_REG_ECX as CX,UC_X86_REG_EBP as BP,
    UC_X86_REG_ESP as SP,UC_X86_REG_ESI as SI,UC_X86_REG_EDI as DI,UC_X86_REG_EIP as IP,UC_X86_REG_FPCW)
with contextlib.redirect_stdout(io.StringIO()):
    fixture=runpy.run_path(str(Path(__file__).with_name('native_prank_events.py')))
f=fixture['run'].__globals__
globals().update({k:f[k] for k in ('u','put','get','word','short','real','value','ref','pos','p','v','g','m','stats','world',
    'tiles','tile','stack','stop','sha','reset')})
script,ends,route_ok={},set(),True
def hook(uc,pc,size,user):
    sp=u.reg_read(SP)
    def supply(val=0,nargs=0):
        u.reg_write(AX,val);u.reg_write(SP,sp+4+4*nargs);u.reg_write(IP,get(sp))
    if pc in ends:u.emu_stop()
    elif pc==0x6b0740:supply(get(sp+4))            # script handle, caller cleans
    elif pc==0x6b0c90:supply(script.get((get(sp+4),get(sp+8)),0)) # read, caller cleans
    elif pc==0x6b0780:                             # write
        script[get(sp+4),get(sp+8)]=get(sp+12);f['log'].append(('var',get(sp+8),get(sp+12)));supply()
    elif pc==0x5d74d0:f['log'].append(('unregion',get(sp+4)));supply(0,2)
    elif pc==0x60b6e0:supply()                     # stop walking animation
    elif pc==0x60b3f0:supply(0,1)
    elif pc==0x60b700:supply(0,3)
    elif pc==0x5d0f90:supply(0,1)
    elif pc==0x5e78e0:f['log'].append(('dirt',get(sp+4)))
    elif pc==0x5e3990:supply(0)
    elif pc==0x5e1300:supply(0,2)
    elif pc==0x5e9320:                             # tile beside a plant
        word(get(sp+4),tile+1);supply(get(sp+4),2)
    elif pc==0x60b7f0:supply(1,1)                   # route to that tile
    elif pc==0x613af0:                             # reset of the handle +3c
        word(u.reg_read(CX)+0x3c,get(sp+4)&65535);supply(0,1)
for a in (0x6b0740,0x6b0c90,0x6b0780,0x5d74d0,0x60b6e0,0x60b3f0,0x60b700,0x5d0f90,0x5e78e0,0x5e3990,0x5e1300,0x5e9320,0x60b7f0,
          0x613af0,0x61326f,0x6132df):
    u.hook_add(UC_HOOK_CODE,hook,begin=a,end=a)
def go(pc,owner,*args,ret=0,end=(),**regs):
    global ends
    ends=set(end)
    f['log'].clear()
    put(stack,*([stop]*40))
    put(stack+4,*args) if args else None
    put(stack+ret,stop)
    for r,x in [(CX,owner),(SP,stack),(SI,owner),(DI,0),(BX,0),(BP,world),(UC_X86_REG_FPCW,0x027f)]:u.reg_write(r,x)
    for name,x in regs.items():u.reg_write({'bx':BX,'bp':BP}[name],x)
    try:u.emu_start(pc,stop,count=200000)
    except Exception:
        print(hex(pc),hex(u.reg_read(IP)),f['log']);raise
    return u.reg_read(IP)
def messages():return [x[1] for x in f['log'] if x[0]=='message']
def thoughts():return [x[1] for x in f['log'] if x[0]=='thought']

# 00614e56, the prolonged branches of the decision.
def decide(kind,roll=9,happy=14.9):
    put(p+0x1e4,kind);real(p+0x1bc,happy)
    f['log'].clear()
    put(stack,*([stop]*40));put(stack+0x1c,roll);put(stack+0x48,stop)
    for r,x in [(CX,p),(SP,stack),(SI,p),(BX,0),(BP,world),(UC_X86_REG_FPCW,0x027f)]:u.reg_write(r,x)
    u.emu_start(0x614e56,stop,count=200000)
    return u.reg_read(IP)
reset()
assert decide(2)==0x61523f and get(p+0x29c)==1 and value(p+0x1d0)==80 and not messages() and value(p+0x1bc)==f['value'](p+0x1bc)
for kind,state in ((7,25),(8,24)):
    reset()
    assert decide(kind)==stop and get(p+0x2c0)==state and get(p+0x1e8)==180 and thoughts()==[18] and not messages()
    assert u.mem_read(p+0x2b0,1)==b'\0' and abs(value(p+0x1bc)-14.9)<1e-5
print('3 prolonged decisions OK')

# 006161c0. Who listens, once a report, a thought every thirtieth turn.
def pair(kind):
    word(p+10,5)                          # chain of the tile: whinger then listener
    put(g,5+(kind<<16));put(g+0x1b4,1)
for kind in (1,4,5,6,7,8,0x14,2):
    reset();pair(kind)
    put(p+0x2c0,24);put(p+0x1e8,32)
    assert go(0x6161c0,p)==stop
    staff=kind in (4,5,6,7,8,0x14)
    assert (get(g+0x1b4),get(g+0x1b8),get(g+0xe0))==((14,1,10) if staff else (1,0,0)),(kind,f['log'])
    assert messages()==([8] if staff else []) and thoughts()==[] and get(p+0x1e8)==31
    put(g+0xe0,4) if staff else None
    assert go(0x6161c0,p)==stop
    assert messages()==[] and thoughts()==([18] if staff else []) and get(g+0xe0)==(4 if staff else 0)
    put(p+0x1e8,1)
    assert go(0x6161c0,p)==stop and get(p+0x2c0)==6 and not messages()
print('8 whingeing listeners OK')

# The block is two by two, starting one tile before the speaker.
for dx in range(-2,3):
    for dy in range(-2,3):
        for pc,state in ((0x6161c0,24),(0x616100,25)):
            reset()
            other=g if state==24 else v
            if state==24:put(g+0x1b4,0)
            else:put(v+0x2a4,1);put(v+0x2c0,6)
            at=20+dx+(20+dy)*128
            pos(other,20+dx,20+dy);word(tiles+72*tile+0x28,3)
            if at==tile:word(p+10,5 if state==24 else 4)
            else:word(tiles+72*at+0x28,5 if state==24 else 4)
            put(p+0x2c0,state);put(p+0x1e8,100)
            go(pc,p)
            hit=get(g+0x1b4)==14 if state==24 else get(v+0x2c0)==26
            if at!=tile:word(tiles+72*at+0x28,0)
            assert hit==(dx in (-1,0) and dy in (-1,0)),(dx,dy,state,hit)
print('50 block tiles OK')

# 00616280. Listener state and generation.
moved=[]
for generation in range(3):
    for state in range(31):
        reset();word(p+10,4)
        put(p+0x2c0,25);put(p+0x1e8,100);put(v+0x2a4,generation);put(v+0x2c0,state)
        put(v+0x2c4,14 if state==8 else 0)
        go(0x616100,p)
        if get(v+0x2c0)==26 and get(v+0xe0)==10:moved.append((generation,state))
        assert messages()==([7] if moved and moved[-1]==(generation,state) else [])
assert moved==[(a,s) for a in (1,2) for s in range(31) if s not in (8,14,15,16,17,22)],moved
print('93 rumour listeners OK')

# 0061a2c8 and 005d state 14: ten turns, nine of them unhappy.
reset();put(v+0x2c0,26);put(v+0x2c4,26);put(v+0xe0,10)
for i in range(10):go(0x61a2c8,v,ret=0x1c)
assert get(v+0x2c0)==6 and value(v+0x1bc)==36
print('10 upset turns OK')

# 00612fe1 and 0061326f. The victim of a trap, then the setting of one.
reset()
toilet=m;real(toilet+0x54,100);word(toilet+0x3c,3);real(v+0x1bc,45);put(0xa01a80,25)
assert go(0x612fe1,v,end=[0x61326f],bx=toilet,bp=0)==0x61326f
assert messages()==[2] and value(v+0x1bc)==20 and value(v+0x1d4)==95 and value(toilet+0x54)==0 and short(toilet+0x3c)==0,(f['log'],value(toilet+0x54))
assert ('dirt',2000) in f['log'] and short(g+0x5d2)==3 and get(g+0x1b4)==26
reset();put(v+0x29c,1);real(v+0x1bc,10)
assert go(0x61326f,v,end=[0x6132df],bx=toilet,bp=0)==0x6132df
assert short(toilet+0x3c)==4 and get(v+0x29c)==0 and value(v+0x1bc)==11 and thoughts()==[21] and not messages()
print('2 toilet cases OK')

# 00617140 and 00617440, arrival at a bin or plant.
for pc,state,written,refused,kind in ((0x617140,10,2,10,3),(0x617440,11,11,13,4)):
    for blocked in (0,1):
        reset();script.clear();word(p+0x204,6);put(m+0x2c,77);script[77,refused]=blocked;script[77,12]=5
        put(p+0x2c0,state);real(p+0x1bc,14)
        go(pc,p,ret=0)
        assert get(p+0x2c0)==6 and messages()==([] if blocked else [kind]) and value(p+0x1bc)==14+(not blocked),f['log']
        assert [x for x in f['log'] if x[0]=='var']==([] if blocked else [('var',written,1)])
        assert not [x for x in f['log'] if x[0]=='unregion']
print('4 fire arrivals OK')

# 00618d10 and 00618ef0: squared distance under 36, both script variables zero.
for pc,flag,blocks in ((0x618d10,0x40,(10,5)),(0x618ef0,0x1000,(13,12))):
    for dx,dy,block,expected in ((5,3,None,1),(6,0,None,0),(4,4,None,1),(5,4,None,0),(1,0,blocks[0],0),(1,0,blocks[1],0),(0,0,None,1)):
        reset();script.clear()
        word(world+0x1eab88,6);word(m+0x42,flag);word(m+0x14,0);put(m+0x2c,77);pos(m,20+dx,20+dy)
        if block is not None:script[77,block]=1
        out=world+0x4c0000;put(out,0)
        go(pc,p,out,6)
        assert short(out)==(6 if expected else 0),(hex(pc),dx,dy,block)
print('14 fire searches OK',sha)
