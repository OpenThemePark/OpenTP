"""Inc type 34. Real code and relative month history, synthetic balances and sales."""
from pathlib import Path
import contextlib,io,runpy,struct
with contextlib.redirect_stdout(io.StringIO()):
    fixture=runpy.run_path(str(Path(__file__).with_name("native_challenge_10.py")))
f=fixture['execute'].__globals__
globals().update({k:f[k] for k in ('put','get','ref','word','qword','execute','call','u','jump','DAY','world','board','slot','stats','campaign','SP','AX','IP','CX','stop')})
f['today'],f['follow_loss']=100,False
from unicorn.x86_const import UC_X86_REG_FPCW
u.reg_write(UC_X86_REG_FPCW,0x027f)
assert jump(34-1,0x5c3c14,0x5c3bb8)==0x5c38df
assert jump(34-9,0x5c5334,0x5c52dc)==0x5c4e55
assert jump(34-10,0x5c3ec0,0x5c3e90)==0x5c3e4d
assert jump(34,0x5c416c,0x5c4130)==0x5c4128
u.mem_write(slot,bytes(0x98))
f['configure']()
put(slot,34,62,1000)
put(slot+0x38,550)
put(slot+0x34,31)
put(slot+0x40,5,7500,11,11)
put(0xaa116c,0)
def history(base,amount,idx=2,wrapped=0):
    p=stats+base
    put(p,1234567)
    put(p+0x244,idx&0xffffffff,144,wrapped)
    put(p+4+4*((idx-1)%144),35719)
    put(p+4+4*(idx%144),amount&0xffffffff)
for income,spent,expected in [(1782,783,999),(1783,783,1000),(0,0,0),(13,1100,-1087),(2147483647,4,2147483643),(2147483647,-1,-2147483648)]:
    history(0x1fef8,income)
    history(0x1f808,spent)
    pc=execute(0x5c4dd0,slot)
    value=struct.unpack('<i',u.mem_read(slot+0x70,4))[0]
    assert pc==stop and value==expected,(hex(pc),value,expected)
print('6 closed monthly balances OK')
for today,mission,gross,expected in [(100,2,549,False),(100,2,550,True),(100,1,550,False),(100,2,551,True),(7500,2,1,False),(7501,2,1,True)]:
    f['today']=today
    put(campaign+0x105c,mission)
    for i,base in enumerate([0x20148,0x20398,0x205e8,0x20838,0x20a88]):
        history(base,[gross-100,10,20,30,40][i])
    pc=execute(0x5c36d0,slot)
    assert pc in (0x5c3b4c,0x5c3bb0) and (pc==0x5c3b4c)==expected,(today,mission,gross,hex(pc))
print('6 triggers OK')
f['today']=100
outcomes={0x5c7a39:'continue',0x5c5680:'start',0x5c47d0:'lose',0x5c4250:'win'}
for state,remaining,score,expected in [(2,DAY,0,'continue'),(2,0,0,'start'),(3,DAY*2,999,'lose'),(3,DAY,999,'lose'),(3,DAY,1000,'continue'),(3,DAY-1,999,'win'),(3,0,1000,'win')]:
    history(0x1fef8,score+1)
    history(0x1f808,1)
    put(slot+0x88,state)
    qword(slot+0x80,f['today']*DAY+remaining)
    pc=execute(0x5c7930,board)
    assert outcomes.get(pc)==expected,(state,remaining,score,hex(pc),get(slot+0x70))
print('7 outcomes OK', f['SHA'])
