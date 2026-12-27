"""Check 004cd720 on the real terrain, not the visitor map. No game is launched.
Requires native_world_land_surface.py in PYTHONPATH and TP pointing at the game.
"""
from native_world_land_surface import load, terr, tile, u, run, put, get, CX, SP, IP, S, sha, struct
from native_world_land import P, HALT
import json
from pathlib import Path
from collections import Counter

from unicorn import UC_HOOK_CODE
totals=[]
def capture(uc,addr,size,user):
    sp=uc.reg_read(SP)
    totals.append((get(sp+0x14),get(sp+0x18)))
u.hook_add(UC_HOOK_CODE,capture,begin=0x4cd7bc,end=0x4cd7bc)
def measure():
    totals.clear()
    result=run(0x4cd720)
    assert len(totals)==1
    n,a=totals[0]
    assert result==a*100//n
    return n,a

print('tp.exe',sha,flush=True)
for park in ('jungle','fantasy','hallow','space'):
    details=load(park)
    raw=dict(terr(park))['base.map']
    for y in range(128):
        for x in range(128):
            if x<96 and y<85:continue
            u.reg_write(CX,tile(x,y))
            run(0x536490,0)
    # Reset security region without changing land records.
    fx=tile(0,0)+0x1b1104
    u.mem_write(fx,bytes(16384*10))
    def cells():
        return {(x,y) for y in range(128) for x in range(128) if get(tile(x,y)+8) not in (2,7,30)}
    eligible=cells()
    num=sum(n for a,blocked,t,f,n in details['classes'] if t not in (2,7,30))
    before=measure()
    print(park,'initial',before,'terrain',num,'extra',len(eligible)-num,flush=True)
    assert before==(len(eligible),0) and len(eligible)==num
    # Compare one camera at a real open entrance-adjacent spot to the
    # game's clipped square. 004d8440 expects a 1-based map index.
    x,y=42,24
    root=tile(0,0)
    region=root+0x1d9104+4*12
    u.mem_write(region+10,b'\x05'); u.mem_write(region+6,struct.pack('<h',20))
    u.reg_write(CX,root); run(0x4d8440,4,x+128*y+1)
    after=measure()
    wanted=sum(abs(xx-x)<=5 and abs(yy-y)<=5 for xx,yy in eligible)
    print(park,'single camera',after,'expected protected',wanted,flush=True)
    assert after==(num,wanted)
    if park=='jungle':
        run(0x531040,1);run(0x5311c0);run(0x531040,0);run(0x532960)
        assert cells()==eligible and measure()==after
        print(park,'after fencing',after,flush=True)
    if park=='fantasy':
        u.reg_write(CX,root); run(0x4d8460,4,x+128*y+1)
        assert measure()==(num,0)
        plan=json.loads((Path(__file__).resolve().parents[1]/'source/OpenTP.Simulation.Tests/Fixtures/world-security-layout.json').read_text())
        for n,(x,y) in enumerate(plan['cameras'],1):
            u.reg_write(CX,root); run(0x4d8440,4,x+y*128+1)
            if n==len(plan['cameras'])-1:
                almost=measure()
                print('Fantasy penultimate',almost,flush=True)
                assert almost==(7416,7410)
        complete=measure()
        print('Fantasy final',complete,flush=True)
        assert complete==(num,num)
