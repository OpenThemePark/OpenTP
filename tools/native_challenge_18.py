"""Inc challenge 18 and real staff strike manager. Uses tools/native_challenge_10.py's
Unicorn fixture, synthetic employee lists, real code and Standard.sam. No save files.
Run from the root with python3 -B tools/native_challenge_18.py [path/to/Game.exe].
"""
import contextlib, io, runpy, os, re, struct, sys
from pathlib import Path
from unicorn.x86_const import UC_X86_REG_FPCW
exe = Path(sys.argv[1] if len(sys.argv)>1 else 'OGData/Game.exe')
with contextlib.redirect_stdout(io.StringIO()):
    fixture=runpy.run_path(str(Path(__file__).with_name('native_challenge_10.py')))
f=fixture['execute'].__globals__
globals().update({k:f[k] for k in ('put','get','ref','word','qword','execute','call','u','jump','DAY','world','board','slot','stats','campaign','SP','AX','IP','CX','stop','entities','UC_HOOK_CODE')})
f['today'],f['follow_loss']=100,False
u.reg_write(UC_X86_REG_FPCW,0x027f)
assert jump(41-1,0x5c3c14,0x5c3bb8)==0x5c39b4
assert jump(41-9,0x5c5334,0x5c52dc)==0x5c4f70
assert jump(41-10,0x5c3ec0,0x5c3e90)==0x5c3e7e
assert jump(41,0x5c416c,0x5c4130)==0x5c40fc
u.mem_write(slot,bytes(0x98))
f['configure']()
put(slot,41,90,0)
put(slot+0x38,3)
put(slot+0x34,31)
put(slot+0x40,0,8020,600,18)
manager=0x2570000
put(ref(4),manager,4,0)
word(world+0x1eab4c,4)
def roster(jobs):
    put(0xaa116c,ref(10) if jobs else 0)
    for i,job in enumerate(jobs):
        p=entities+0x800*i
        put(ref(i+10),p,i+10,ref(i+11) if i+1<len(jobs) else 0)
        put(p,(i+10)|(job<<16))
for kind in range(32):
    roster([kind]*4)
    assert call(0x5b2f40,stats)==(4 if kind in (4,5,6,7,8,20) else 0),kind
for day,mission,jobs,expected in [(0,2,[4,5,20],False),(1,2,[4,5,20],True),(1,1,[4,5,20],False),
        (120,2,[6,6,6],True),(120,2,[5,6,1],False),(8020,2,[],False),(8021,1,[],False),(8021,2,[],True)]:
    f['today']=day
    put(campaign+0x105c,mission)
    roster(jobs)
    pc=execute(0x5c36d0,slot)
    assert pc in (0x5c3b4c,0x5c3bb0) and (pc==0x5c3b4c)==expected,(day,mission,jobs,hex(pc))
print('32 entity types, 8 offer triggers OK')
f['today']=100
outcomes={0x5c7a39:'continue',0x5c5680:'start',0x5c47d0:'lose',0x5c4250:'win'}
for i in range(6):
    row=manager+0x15c+12*i
    for state,remaining,active,expected in [(2,DAY,1,'continue'),(2,DAY-1,1,'start'),
             (3,DAY*2,0,'continue'),(3,DAY,1,'lose'),(3,DAY,0,'continue'),
             (3,DAY-1,1,'lose'),(3,0,1,'lose'),(3,DAY-1,0,'win'),(3,0,0,'win')]:
        put(row,4,active,111)
        put(slot+0x88,state)
        qword(slot+0x80,f['today']*DAY+remaining)
        pc=execute(0x5c7930,board)
        assert outcomes.get(pc)==expected,(i,state,remaining,active,hex(pc),hex(get(slot+0x70)))
        assert get(slot+0x70)==active
    put(row,0,0,0)
print('54 board decisions OK, active flag distinct from stage and last turn')
# Stub diagnostics, deferred messages, candidate notifications. The entire
# 00632c20, 006330b0, 00633740, 006342b0 path runs with the true entity lists.
put(0xa09728,0x2580000)
def stub(uc,pc,size,user):
    sp=u.reg_read(SP)
    nargs={0x403e45:0,0x40a48e:3,0x40b76c:1,0x4078e7:0,0x40795f:1,0x40acea:0}[pc]
    u.reg_write(AX,0x2580000)
    u.reg_write(SP,sp+4+4*nargs)
    u.reg_write(IP,get(sp))
for pc in [0x403e45,0x40a48e,0x40b76c,0x4078e7,0x40795f,0x40acea]:
    u.hook_add(UC_HOOK_CODE,stub,begin=pc,end=pc)
sam=(exe.parent/'Data/levels/Standard.sam').read_bytes().decode('latin1')
settings=[int(re.search(r'(?m)^Strike\.'+name+r'\s+(\d+)',sam)[1]) for name in
          ('MinMonthsForStrike','MinStaffOfTypeForStrike','EnergyPercentToStrike','HappyPercentToStrike','MotivationPercentToStrike')]
assert settings==[12,3,20,30,30]
put(0xa022bc,*settings)
roles=(0x7c,0x80,0x82,0x86,0x84,0x7e)
# 00629076: each native class selects its own team list. Check the
# offsets themselves so relabelling two similarly sized groups cannot pass.
for index,job in enumerate((5,4,6,7,8,20)):
    addr=jump(job-4,0x6294b0,0x629494)
    assert struct.pack('<I',0x1eab00+roles[index]) in bytes(u.mem_read(addr,14))
    start=get(0x633fc0+index*4)
    assert struct.pack('<I',0x1eab00+roles[index]) in bytes(u.mem_read(start,20))
print('6 staff-list mappings OK')
def team(i,values):
    for k in roles: word(world+0x1eab00+k,0)
    word(world+0x1eab00+roles[i],10 if values else 0)
    for j,(e,h,m) in enumerate(values):
        p=entities+j*0x800
        put(ref(j+10),p,j+10,0)
        word(p+0x5d0,11+j if j+1<len(values) else 0)
        u.mem_write(p+0x230,struct.pack('<fff',h,m,e))
for i in range(6):
    for values,result in [([],0),([(0,0,0)]*2,0),([(20.999,0,0)]*3,4),([(21,30.99,0)]*3,2),
                          ([(21,31,30.5)]*3,3),([(21,31,31)]*3,0),([(21.8,100,100)]*2+[(20.5,100,100)],4),
                          ([(22,100,100),(21,100,100),(20,100,100)],0)]:
        team(i,values)
        got=call(0x633740,manager,i)
        assert got==result,(i,values,got,result)
    put(manager+0x1a8,1)
    assert call(0x633740,manager,i)==1
    put(manager+0x1a8,0)
print('54 group averages, priority and override checks OK')
for i in range(6):
    row=manager+0x15c+i*12
    put(row,0,0,0)
    team(i,[(20,100,100)]*3)
    for day,turn,stage,active in [(359,1,0,0),(360,2,1,0),(360,2,1,0),(390,3,2,1),(390,3,2,1),
                   (420,4,2,0),(450,5,3,1),(480,6,3,0),(510,7,4,1),(540,8,4,0),(570,9,2,1),
                   (600,10,2,0),(630,11,0,0)]:
        f['today']=day
        put(world+0x1eab40,turn)
        if turn==11:team(i,[(100,100,100)]*3)
        pc=execute(0x632c20,manager)
        assert pc==stop,hex(pc)
        actual=tuple(get(row+4*n)for n in range(3))
        assert actual==(stage,active,turn),(i,day,actual,(stage,active,turn))
        assert call(0x634240,manager)==active
print('78 monthly checkpoints OK',f['SHA'])
