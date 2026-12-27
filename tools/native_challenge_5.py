"""Inc type 25. Synthetic staff records. Use the original challenge and iterator code."""
from pathlib import Path
import contextlib,io,runpy,struct
with contextlib.redirect_stdout(io.StringIO()):
    fixture=runpy.run_path(str(Path(__file__).with_name("native_challenge_10.py")))
f=fixture['execute'].__globals__
globals().update({k:f[k] for k in ('put','get','ref','word','qword','execute','call','u','jump','DAY','world','board','slot','stats','campaign','SP','AX','IP','CX','stop','entities')})
f['today'],f['follow_loss']=100,False
from unicorn.x86_const import UC_X86_REG_FPCW
u.reg_write(UC_X86_REG_FPCW,0x027f)
assert jump(25-1,0x5c3c14,0x5c3bb8)==0x5c378a
assert jump(25-9,0x5c5334,0x5c52dc)==0x5c50c6
assert jump(25-10,0x5c3ec0,0x5c3e90)==0x5c3e5c
assert jump(25,0x5c416c,0x5c4130)==0x5c4128
u.mem_write(slot,bytes(0x98))
f['configure']()
put(slot,25,30,30)
put(slot+0x38,3)
put(slot+0x34,10)
put(slot+0x40,5,9150,5,5)
def staff(rows):
    put(0xaa116c,ref(10) if rows else 0)
    for i,(job,xp,h) in enumerate(rows):
        p=entities+0x800*i
        put(ref(i+10),p,i+10,ref(i+11) if i+1<len(rows) else 0)
        put(p,(i+10)|(job<<16))
        put(p+0x210,xp)
        u.mem_write(p+0x230,struct.pack('<fff',h,12,97))
for day,mission,job,xp,expected in [(100,2,6,2,False),(100,2,6,3,True),(100,1,6,3,False),(100,2,6,4,True),(100,2,5,10000,False),(9150,2,7,500,False),(9151,2,7,500,True)]:
    f['today']=day
    put(campaign+0x105c,mission)
    staff([(job,xp,30.50)])
    pc=execute(0x5c36d0,slot)
    assert pc in (0x5c3b4c,0x5c3bb0) and (pc==0x5c3b4c)==expected,(day,mission,job,xp,hex(pc))
print('7 triggers OK')
for job in (4,5,6,7,8,20,9):
    staff([(job,0,29.99),(6,3,30.1)])
    pc=execute(0x5c4dd0,slot)
    assert pc==stop and get(slot+0x70)==(30 if job==9 else 29)
staff([])
assert execute(0x5c4dd0,slot)==stop and get(slot+0x70)==100
print('8 employee filters OK')
f['today']=100
outcomes={0x5c7a39:'continue',0x5c5680:'start',0x5c47d0:'lose',0x5c4250:'win'}
for state,remaining,score,expected in [(2,DAY,0,'continue'),(2,0,0,'start'),(3,DAY*2,29.99,'lose'),(3,DAY,29.99,'lose'),(3,DAY,30,'continue'),(3,DAY-1,29.99,'win'),(3,0,30,'win')]:
    staff([(6,3,score)])
    put(slot+0x88,state)
    qword(slot+0x80,f['today']*DAY+remaining)
    pc=execute(0x5c7930,board)
    assert outcomes.get(pc)==expected,(state,remaining,score,hex(pc),get(slot+0x70))
print('7 outcomes OK', f['SHA'])
