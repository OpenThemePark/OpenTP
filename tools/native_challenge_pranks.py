#!/usr/bin/env python3
"""Inc 7, 15, 19. Run from the project with optional path to Game.exe and CH pointing to Challenges.sam.
Uses the native_challenge_10.py image, call fixture and its stubs for dates and presentation.
"""
from pathlib import Path
import contextlib,io,os,re,runpy,struct
from unicorn import UC_HOOK_CODE
from unicorn.x86_const import UC_X86_REG_EDI as DI
helper=Path(__file__).with_name('native_challenge_10.py')
with contextlib.redirect_stdout(io.StringIO()):
    fixture=runpy.run_path(str(helper if helper.exists() else Path('tools') / helper.name))
f=fixture['execute'].__globals__
globals().update({k:f[k] for k in ('put','get','ref','word','qword','execute','call','u','jump','DAY',
    'world','board','slot','stats','campaign','SP','AX','IP','CX','stop','people','person','tiles','entities','outputs','mode')})
f['today'],f['follow_loss']=100,False
# ID, type, duration, trigger, minimum mission, maximum day, cash, tickets.
rules=[(7,40,20,0,13,9220,6000,2),(15,39,30,0,16,4975,5000,2),(19,38,30,50,2,6050,5000,1)]
if os.getenv('CH'):
    text=Path(os.environ['CH']).read_text(encoding='latin1')
    for num,*values in rules:
        cfg={k:int(v) for k,v in re.findall(r'(?im)^\s*Challenges\['+str(num)+r'\]\.(\w+)\s+(-?\d+)',text)}
        assert [cfg[k] for k in ('Type','TargetTime','TriggerData','MissionNeededToActivate','MaxDaysTilTrigger','CashPrize','GTPrize')]==values
        assert all(cfg.get(k,0)==0 for k in ('TargetVal','GracePeriodLimit','MinDaysTilTrigger','DaysDelay'))
        assert [cfg[k] for k in ('Independent','CheckAtEndOnly','SharePriceEffectWon','SharePriceEffectLost')]==[1,1,4,2]
    print('3 SAM definitions OK')
def reset():
    u.mem_write(board,bytes(0x600))
    f['configure']()
    put(stats+0x22824,0,0,0)
    put(stats+0x1f0d8,0)
    put(0xaa116c,0)
    put(campaign+0x105c,16)
def event(group,caught):
    # Execute both actual guard tails, including statistics lookup, cutoff before audio / release.
    put(ref(10),entities,10,0)
    put(entities+0x2a4,group)
    word(slot+0x5d2,10) # execute() places slot in ESI (used here as synthetic guard)
    pc=execute(0x5d4220 if caught else 0x5d42f4,slot)
    assert pc==(0x5d4248 if caught else 0x5d431f),hex(pc)
def end(uc,pc,size,user):
    uc.emu_stop()
for pc in (0x5d4248,0x5d431f):
    u.hook_add(UC_HOOK_CODE,end,begin=pc,end=pc)
for state in range(5):
    for group in (0,1,2,3):
        for caught in (False,True):
            reset()
            types=[40,39,38,48,42,38,39,40,39,38]
            for i,typ in enumerate(types):
                s=slot+i*0x90
                put(s,typ)
                word(s+0x10,1170) # native event carries a wildcard object
                put(s+0x88,state)
                put(s+0x70,24,7)
            event(group,caught)
            assert [get(stats+x) for x in (0x22824,0x22828,0x2282c)]==[1,int(not caught),1]
            for i,typ in enumerate(types):
                s=slot+i*0x90
                counted=state in (2,3) and typ in (38,48,40 if group==0 else 39)
                assert [get(s+0x70),get(s+0x74)]==[24+counted,7],(state,group,typ,i)
print('40 guard tails over 10 slots OK')
# End just before the notification. 005c4250 itself is a stop in the type 42 fixture.
u.hook_add(UC_HOOK_CODE,end,begin=0x5c4357,end=0x5c4357)
for num,typ,days,trigger,mission,maximum,cash,tickets in rules:
    reset()
    assert jump(typ-1,0x5c3c14,0x5c3bb8)=={40:0x5c380f,39:0x5c394a,38:0x5c39d8}[typ]
    assert jump(typ-9,0x5c5334,0x5c52dc)==0x5c52c3
    assert jump(typ-10,0x5c3ec0,0x5c3e90)==0x5c3e6d
    assert jump(typ,0x5c416c,0x5c4130)==0x5c4128
    put(slot,typ,days,0)
    put(slot+0x18,cash,tickets)
    put(slot+0x24,4,2)
    put(slot+0x30,1,0,trigger)
    put(slot+0x40,0,maximum,num,num)
    put(slot+0x54,mission)
    def offer(today,level,total,count,expected):
        f['today']=today
        put(campaign+0x105c,level)
        put(stats+0x2282c,total&0xffffffff)
        put(stats+0x1f0d8,0)
        people([person(1)]*count+[person(1,kind=3),person(1,tile=2)])
        pc=execute(0x5c36d0,slot)
        assert pc in (0x5c3b4c,0x5c3bb0) and (pc==0x5c3b4c)==expected,(num,today,level,total,count,hex(pc))
    offer(0,mission,1,50,False)
    offer(1,mission-1,1,50,False)
    offer(1,mission,1,50,True)
    offer(maximum,mission,0,49,typ==40)
    offer(maximum+1,mission,0,49,True)
    offer(maximum+1,mission-1,1,50,False)
    offer(1,mission,0,50,typ!=39)
    offer(1,mission,1,49,typ!=38)
    offer(1,mission,-1,50,typ!=40)
    if typ==39:
        put(slot+0x38,100)
        offer(1,mission,1,0,True)
        put(slot+0x38,trigger)
    f['today']=100
    put(campaign+0x105c,mission)
    for remaining,score,expected in [(2*DAY,1,0x5c47d0),(DAY,1,0x5c47d0),(DAY,0,0x5c7a39),
                                     (DAY,-1,0x5c7a39),(DAY-1,1,0x5c4250),(0,0,0x5c4250)]:
        put(slot+0x88,3)
        put(slot+0x70,score&0xffffffff)
        qword(slot+0x80,f['today']*DAY+remaining)
        pc=execute(0x5c7930,board)
        assert pc==expected and get(slot+0x70)==score&0xffffffff,(num,score,remaining,hex(pc))
    put(0xadf07c,0)
    put(0xbfc484,campaign)
    put(campaign,5)
    put(campaign+0x1074,7)
    put(0xaa012c,outputs)
    put(outputs,1000)
    put(0xa09728,mode)
    f['follow_loss']=True
    for losses in (1,2):
        put(slot+0x88,3)
        put(slot+0x70,0)
        qword(slot+0x80,110*DAY)
        event(1 if typ==39 else 0,losses==2)
        pc=execute(0x5c7930,board)
        assert pc==0x5c7a39 and get(slot+0x88)==1 and get(slot+0x5c)==losses,(hex(pc),get(slot+0x88),get(slot+0x5c))
        assert get(campaign)==4 and get(outputs)==980 and get(campaign+0x1074)==7
    f['follow_loss']=False
    # Real acceptance, zero grace, both counters reset and deadline read from the SAM duration.
    put(slot+0x70,9,8)
    word(world+0x1eab52,4)
    put(ref(4),outputs+0x1000,4,0)
    pc=execute(0x5c4ae0,slot)
    assert pc==stop and get(slot+0x88)==3 and get(slot+0x70)==get(slot+0x74)==0,hex(pc)
    assert struct.unpack('<Q',u.mem_read(slot+0x80,8))[0]==(100+days)*DAY
    f['today']=100+days
    assert execute(0x5c7930,board)==0x5c4250
    account=outputs+0x2000
    word(world+0x1eab5a,5)
    put(ref(5),account,5,0)
    put(account+0x14,1000)
    put(account+0x12c,10)
    put(stats+0x1fef8,20)
    u.reg_write(DI,slot)
    pc=execute(0x5c4285,slot)
    assert pc==0x5c4357 and get(slot+0x88)==4,hex(pc)
    assert [get(account+0x14),get(account+0x12c),get(stats+0x1fef8)]==[1000+cash,10+cash,20+cash]
    assert get(campaign+0x1074)==7+tickets and get(outputs)==1019,(get(campaign+0x1074),get(outputs))
    print(num,'triggers, deadline, repeated loss, acceptance, rewards OK')
print(f['SHA'])
