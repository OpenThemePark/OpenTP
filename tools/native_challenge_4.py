"""Inc challenge 4, local executable plus existing fixture. Synthetic entities only."""
from pathlib import Path
import contextlib,io,runpy,struct
with contextlib.redirect_stdout(io.StringIO()):
    fixture=runpy.run_path(str(Path(__file__).with_name("native_challenge_10.py")))
f=fixture['execute'].__globals__
globals().update({k:f[k] for k in ('put','get','ref','word','qword','execute','call','u','jump','DAY','world','board','slot','shop','campaign','SP','AX','IP','CX','UC_HOOK_CODE','desc')})
f['today'],f['follow_loss']=100,False
assert jump(35-1,0x5c3c14,0x5c3bb8)==0x5c3764
assert jump(35-9,0x5c5334,0x5c52dc)==0x5c4e36
assert jump(35-10,0x5c3ec0,0x5c3e90)==0x5c3e5c
assert jump(35,0x5c416c,0x5c4130)==0x5c4128
u.mem_write(slot,bytes(0x98))
f['configure']()
put(slot,35,60,40)
put(slot+0x38,2)
put(slot+0x34,31)
put(slot+0x40,0,9050,4,4)
project=0x2570000
put(ref(4),project,4,0)
word(world+0x1eab56,4)
put(0xaa116c,0)
for today,mission,cat,progress,expected in [(1,2,2,9.999,False),(1,2,2,10,True),(1,1,2,10,False),(1,2,1,10,False),(1,2,4,10,False),(1,2,5,10,False),(9050,2,2,0,False),(9051,2,2,0,True)]:
    f['today']=today
    put(campaign+0x105c,mission)
    put(project+0x24e8,2)
    for i,category,value in [(0,2,10),(1,cat,progress)]:
        row=project+0x78+0x24*i
        put(row+8,category)
        for offset,amount in [(0x14,10),(0x1c,value)]:
            u.mem_write(row+offset,struct.pack('<f',amount))
    pc=execute(0x5c36d0,slot)
    assert pc in (0x5c3b4c,0x5c3bb0) and (pc==0x5c3b4c)==expected,(today,mission,cat,progress,hex(pc))
print('8 triggers OK')
f['today']=100
def values(uc,pc,size,user):
    sp=u.reg_read(SP)
    if pc in (0x401f37,0x406f6e):
        buf=get(sp+4)
        word(buf,1 if pc==0x401f37 else 0)
        val=buf
    elif pc==0x40c1d0: val=desc
    else: val={0x403bb6:age,0x40c68f:customers,0x406fc3:score}[pc]
    u.reg_write(AX,val)
    u.reg_write(SP,sp+4+{0x401f37:4,0x406f6e:8,0x40c1d0:4}.get(pc,0))
    u.reg_write(IP,get(sp))
for pc in [0x401f37,0x406f6e,0x40c1d0,0x403bb6,0x40c68f,0x406fc3]:
    u.hook_add(UC_HOOK_CODE,values,begin=pc,end=pc)
for age,customers,ui,score,expected in [(30,1,2,99,0),(31,1,2,99,99),(31,0,2,99,0),(31,1,1,99,0)]:
    put(desc+0x600,ui)
    got=call(0x5b69c0,0)
    assert got==expected,(age,customers,ui,got)
print('4 filters OK')
put(desc+0x600,2)
outcomes={0x5c7a39:'continue',0x5c5680:'start',0x5c47d0:'lose',0x5c4250:'win'}
for state,remaining,score,expected in [(2,DAY,0,'continue'),(2,0,0,'start'),(3,DAY*2,39,'lose'),(3,DAY,39,'lose'),(3,DAY,40,'continue'),(3,DAY-1,39,'win'),(3,0,40,'win')]:
    put(slot+0x88,state)
    qword(slot+0x80,f['today']*DAY+remaining)
    pc=execute(0x5c7930,board)
    assert outcomes.get(pc)==expected,(state,remaining,score,hex(pc),f['trace'])
    assert get(slot+0x70)==score
print('7 outcomes OK', f['SHA'])
# The two underlying history readers now run directly. Live day is set to
# 99 and must never affect either the 30-day count or the rating.
history=0x2580000
put(shop+0x130,history)
for total,vg,good,poor,vp,expected in [(2,1,0,0,0,75),(1,0,0,0,0,50),(5,0,0,0,1,40),(100,0,0,0,22,39)]:
    for offset,value in zip((0x110,0x2a8,0x330,0x3b8,0x440),(total,vg,good,poor,vp)):
        put(history+offset,99,value)
        put(history+offset+0x7c,0,30,0)
    assert call(0x5e9960,shop)==total
    rating=call(0x5e6d80,shop)
    assert rating==expected,(total,vg,good,poor,vp,rating)
print('4 native 30-day ratings OK')
