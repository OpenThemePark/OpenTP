#!/usr/bin/env python3
"""Inc challenge 10, type 42. A synthetic entity list in the SHA-checked Game.exe.
Run with python3 -B native_challenge_10_full.py [path/to/Game.exe]. No task-specific imports.
Requires pefile and Unicorn, as used by the other original-instruction probes.
"""
from pathlib import Path
import hashlib, json, struct, sys
import pefile
from unicorn import Uc, UC_ARCH_X86, UC_MODE_32, UC_HOOK_CODE
from unicorn.x86_const import (UC_X86_REG_EAX as AX, UC_X86_REG_ECX as CX, UC_X86_REG_ESI as SI,
                               UC_X86_REG_ESP as SP, UC_X86_REG_EIP as IP)
SHA='6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7'
data=Path(sys.argv[1] if len(sys.argv)>1 else 'OGData/Game.exe').read_bytes()
if hashlib.sha256(data).hexdigest()!=SHA:
    raise SystemExit('Wrong Inc executable')
pe=pefile.PE(data=data)
u=Uc(UC_ARCH_X86,UC_MODE_32)
base=pe.OPTIONAL_HEADER.ImageBase
u.mem_map(base,(pe.OPTIONAL_HEADER.SizeOfImage+0xfff)&~0xfff)
for section in pe.sections:
    u.mem_write(base+section.VirtualAddress,section.get_data())
world,tiles,entities=0x2000000,0x2200000,0x2400000
board,stats,shop,desc=0x2500000,0x2510000,0x2520000,0x2521000
mode,campaign,holder,outputs=0x2530000,0x2540000,0x2550000,0x2560000
stack,stop=0x2608000,0x260f000
u.mem_map(world,0x610000)
slot=board+0x18
DAY=864000000000
today=100
trace=[]
follow_loss=False
def put(a,*values):
    u.mem_write(a,struct.pack('<'+'I'*len(values),*values))
def get(a):
    return struct.unpack('<I',u.mem_read(a,4))[0]
def byte(a):
    return u.mem_read(a,1)[0]
def word(a,v):
    u.mem_write(a,struct.pack('<H',v))
def qword(a,v):
    u.mem_write(a,struct.pack('<Q',v))
def ref(index):
    return 0xaa18b0+20*index
def jump(x,table,targets):
    return get(targets+4*byte(table+x))
assert jump(42-1,0x5c3c14,0x5c3bb8)==0x5c38bd
assert jump(42-9,0x5c5334,0x5c52dc)==0x5c50a0
assert jump(42-10,0x5c3ec0,0x5c3e90)==0x5c3e7e
assert jump(42,0x5c416c,0x5c4130)==0x5c4128

def hook(uc,pc,size,user):
    sp=u.reg_read(SP)
    after=get(sp)
    def supply(val=0,nargs=0):
        u.reg_write(AX,val)
        u.reg_write(SP,sp+4+4*nargs)
        u.reg_write(IP,after)
    if pc==0x5c47d0 and follow_loss:
        trace.append('loss')
        return
    if pc==0x436dd0:
        # Receipt of the notification, not its later consumption.
        msg=get(sp+4)
        assert get(msg+8)==slot and get(msg+12)==3
        trace.append('loss_notification')
        supply(0,1)
    elif pc==0x5022a0:
        # No independent objection to the shop by the final advisory check.
        assert after==0x5e211f
        trace.append('other_checks_clear')
        supply()
    elif pc in (0x608c70,0x6089c0):
        # Supply only the current date. Subtraction and whole-day division execute natively.
        buf=get(sp+4)
        qword(buf,today*DAY)
        supply(buf,1 if pc==0x608c70 else 9)
    elif pc==0x42a3b0:
        supply(campaign)
    elif pc==0x570f40:
        supply(mode)
    elif pc==0x4d15a0:
        supply()
    elif pc==0x5c2150:
        # The expiry notification is outside this probe.
        supply(0,1)
    elif pc==0x5e07b0:
        # Connected shop. Its path lookup is irrelevant to the challenge interlock.
        supply(1)
    elif pc in (0x5e1ed9,0x5e1d4c):
        # Both requested state writes executed. Skip only the presentation/queue tail.
        assert u.reg_read(SI)==shop
        trace.append('opened' if pc==0x5e1ed9 else 'closed')
        if pc==0x5e1ed9:
            u.reg_write(SP,sp+4)
            u.reg_write(IP,0x5e1f63)
        else:
            u.reg_write(IP,0x5e1d89)
    elif pc in (0x5c8bad,0x5e1ec0,0x5c73d0,0x5c3db0,0x5c3f60):
        trace.append(hex(pc))
    else:
        u.emu_stop()
for address in (0x436dd0,0x5022a0,0x608c70,0x6089c0,0x42a3b0,0x570f40,0x4d15a0,0x5c2150,0x5e07b0,0x5e1ed9,0x5e1d4c,
                0x5c8bad,0x5e1ec0,0x5c73d0,0x5c3db0,0x5c3f60,
                0x5c3b4c,0x5c3bb0,0x5c4250,0x5c47d0,0x5c7a39,0x5c5680,0x5c57d0):
    u.hook_add(UC_HOOK_CODE,hook,begin=address,end=address)
def execute(entry,this,*args):
    trace.clear()
    put(stack,stop,*args)
    u.reg_write(SP,stack)
    u.reg_write(CX,this)
    u.reg_write(SI,slot)
    u.emu_start(entry,stop,count=200000)
    return u.reg_read(IP)
def call(entry,this,*args):
    end=execute(entry,this,*args)
    assert end==stop,(hex(entry),hex(end))
    return u.reg_read(AX)&255
def configure():
    put(0xaa131c,holder)
    put(holder,world)
    put(0xaa1484,world)
    put(0xade6b0,world,tiles)
    put(ref(1),shop,1,0)
    put(ref(2),stats,2,0)
    put(ref(3),board,3,0)
    word(world+0x1eab54,2)
    word(world+0x1eab6a,3)
    word(world+0x1eab88,1)
    put(shop,1+(3<<16))
    word(shop+0x16,3207)
    put(0xa09ac8+0x938,3207,desc)
    put(desc+0x218,1)
    put(0xa9b894,0)
    put(board+0x5c0,1)
    put(slot,42,30)
    put(slot+0x30,1,30)
    put(slot+0x40,0,8000,10,10)
    put(slot+0x54,2)
    put(campaign+0x105c,2)
configure()
def people(entries):
    # row: thought ID, tile type, entity type, group (+2a4), shown flag (+c8)
    put(0xaa116c,ref(10) if entries else 0)
    for n,entry in enumerate(entries):
        x,y=n+5,9
        index=10+n
        addr=entities+0x400*n
        thought,tile,kind,group,shown=entry
        put(ref(index),addr,index,ref(index+1) if n+1<len(entries) else 0)
        put(addr,index+(kind<<16),(x<<8)+(y<<24))
        put(addr+0xc4,thought,shown)
        put(addr+0x2a4,group)
        put(tiles+72*(x+128*y)+8,tile)
def person(thought,tile=1,kind=1,group=0,shown=1):
    return (thought,tile,kind,group,shown)
def top_three(entries,group=-1):
    people(entries)
    call(0x5b0830,stats,outputs,outputs+1,outputs+2,group&0xffffffff)
    return list(u.mem_read(outputs,3))
def measure(entries,name):
    top=top_three(entries)
    put(slot+0x70,0xeeee)
    call(0x5c4dd0,slot)
    value=get(slot+0x70)
    assert value==int(1 in top)
    return dict(name=name,entities=entries,top=top,value=value)

results={'sha256':SHA}
triggers=[]
for today,mission,ingredient,expected in [(0,2,1,False),(1,1,1,False),(1,2,1,True),(1,2,2,False),
                                          (1,2,None,False),(8000,2,None,False),(8001,2,None,True)]:
    put(0xaa116c,ref(1) if ingredient else 0)
    put(campaign+0x105c,mission)
    put(desc+0x218,ingredient or 0)
    end=execute(0x5c36d0,slot)
    assert end in (0x5c3b4c,0x5c3bb0)
    assert (end==0x5c3b4c)==expected
    triggers.append([today,mission,ingredient,expected])
results['triggers']=triggers
put(desc+0x218,1)
today=100
results['tiles']=[]
for tile in range(32):
    v=measure([person(1,tile)],'tile')
    assert v['value']==int(tile in (0,1,3,9,10))
    results['tiles'].append([tile,v['value']])
results['entities']=[]
for kind in (0,1,2,3,19):
    v=measure([person(1,kind=kind)],'kind')
    assert v['value']==int(kind==1)
    results['entities'].append([kind,v['value']])
cases=[]
for name,seq in [('empty',[]),('zero',[0,0]),('single',[1]),('second',[2]),
                 ('first_three',[1,2,3]),('ties_reverse',[4,3,2,1]),
                 ('ties_forward',[1,2,3,4]),('replace_first_minimum',[1,2,3,4,4]),
                 ('hungry_replaced',[1,2,2,3,3,4,4]),('zero_reset',[0,0,0,1,2,3]),
                 ('highest_id',[30,30,30]),('no_hunger',[3,4,5,7,9]),('all_ids',list(range(31)))]:
    cases.append(measure([person(t) for t in seq],name))
cases.append(measure([person(1,shown=0)],'expired_bubble'))
cases.append(measure([person(1,tile=2),person(1,kind=3),person(9)],'false_positive_if_unfiltered'))
cases.append(measure([person(9,group=5),person(1,group=6)],'all_groups'))
assert cases[4]['top']==cases[5]['top']==cases[6]['top']==[3,1,2]
assert cases[7]['top']==[4,1,2]
assert cases[8]['top']==[3,4,2]
assert cases[9]['top']==[3,1,2]
assert cases[10]['top']==[30,31,31]
assert cases[-3]['value']==1 and cases[-2]['value']==0
assert top_three(cases[-1]['entities'],5)==[9,31,31]
assert top_three(cases[-1]['entities'],6)==[31,1,31]
results['measurements']=cases
locks=[]
for state in range(5):
    for ingredient in (1,3):
        put(slot+0x88,state)
        put(desc+0x218,ingredient)
        lock=call(0x5c8b70,board,shop)
        assert lock==int(state==3 and ingredient==1)
        locks.append([state,ingredient,lock])
results['opening_interlock']=locks
put(desc+0x218,1)
put(slot+0x88,3)
put(shop+0x7c,1)
# Site pass from the Running transition. ESI names the slot before the pop.
assert execute(0x5c57b8,slot)==0x5c57d0
assert trace==['closed'] and get(shop+0x7c)==0
results['started']=trace.copy()
outcomes={0x5c7a39:'continue',0x5c5680:'start',0x5c47d0:'lose',0x5c4250:'win'}
decisions=[]
for state,remaining,thought,expected in [
    (2,DAY,1,'continue'),(2,0,1,'start'),
    (3,DAY*2,0,'continue'),(3,DAY,1,'lose'),(3,DAY,0,'continue'),
    (3,DAY-1,1,'win'),(3,0,1,'win'),(3,0,0,'win')]:
    put(slot+0x88,state)
    qword(slot+0x80,today*DAY+remaining)
    put(shop+0x7c,0)
    people([person(thought)])
    pc=execute(0x5c7930,board)
    assert outcomes.get(pc)==expected,(state,remaining,thought,hex(pc),trace)
    assert get(slot+0x70)==int(thought==1)
    assert get(shop+0x7c)==int(expected=='win'),(hex(pc),get(shop+0x7c),trace)
    decisions.append(dict(state=state,remaining_ticks=remaining,thought=thought,branch=outcomes[pc],
        target=hex(pc),shop_open=get(shop+0x7c),trace=trace.copy()))
results['decisions']=decisions

# Independent check of the panel predicates, with a working connected counter.
word(world+0x1eab58,2)
put(shop+0x7c,0)
results['panel']=[]
for state in (1,2,3,4):
    for ingredient in (1,2):
        put(slot+0x88,state)
        put(desc+0x218,ingredient)
        can_open=call(0x5e1a50,shop)
        command=call(0x5e1ff0,shop)
        assert can_open==command==int(state!=3 or ingredient!=1),(state,ingredient,can_open,command,trace)
        results['panel'].append([state,ingredient,can_open,command])

# Follow the early loss branch including the first-loss decrement and the message emission.
# No stub for 005c47d0, 00621d30, 005c8b70, 005e1a50 or 005e1ff0.
follow_loss=True
u.mem_map(0,0x1000) # SEH chain FS:[0]
put(0xadf07c,0)
put(0xbfc484,campaign)
put(campaign,5)
put(campaign+0x1074,7)
put(0xaa0128+4,outputs)
put(outputs,1000)
put(0xa09728,mode)
put(slot+0x28,2)
put(slot+0x5c,0)
put(desc+0x218,1)
results['losses']=[]
for losses in (1,2):
    put(slot+0x88,3)
    put(shop+0x7c,0)
    qword(slot+0x80,(today+10)*DAY)
    people([person(1)])
    pc=execute(0x5c7930,board)
    assert pc==0x5c7a39,(hex(pc),trace)
    events=trace.copy()
    assert events==['0x5c3db0','loss','loss_notification'],events
    assert (get(slot+0x88),get(slot+0x5c),get(shop+0x7c))==(1,losses,0)
    assert (get(campaign),get(outputs),get(campaign+0x1074))==(4,980,7)
    assert call(0x5e1a50,shop)==1
    assert call(0x5e1ff0,shop)==1
    results['losses'].append(dict(losses=losses,state=get(slot+0x88),shop_open=get(shop+0x7c),
        can_reopen=True,events=events,campaign_offset_0=get(campaign),share_price=get(outputs),tickets=get(campaign+0x1074)))
print(json.dumps(results,indent=2))
