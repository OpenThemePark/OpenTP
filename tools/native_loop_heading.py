"""Inc. Automatic heading with unlocked yaw, no explicit per-support override.
Inputs are synthetic rail markers AFTER the native placement step. Control
values are the default loop controller of 0046e203, normalized positions are in world units.
"""
from native_loop_loft import (u, put, get, sp, ride, last, head, control, result, station, first, before, asset,
    SP, IP, EXE_SHA256, STOP)
from unicorn.x86_const import UC_X86_REG_FPCW, UC_X86_REG_ESI as SI, UC_X86_REG_EBP as BP
from math import degrees, atan2, isclose
import json

u.reg_write(UC_X86_REG_FPCW, 0x27f)

def measure(p,a,b,q,active, locked=False, prev_flags=0, next_flags=0):
    u.mem_write(ride,bytes(0x4000))
    put(0xa14c2c,'I',ride)
    put(ride+0x18,'I',before)
    put(ride+0xc,'f',get(0x46df86,'f'))
    put(ride+8,'f',get(0x46df86,'f'))
    put(control,'I',get(0x46e209))
    put(control+0xb0,'I',get(0x46e213))
    assert get(control)==0x4004 and isclose(get(control+0xb0,'f'),-.8,abs_tol=1e-6)
    put(station+0x18,'I',control)
    for f,here,pos,prev,nxt in [(prev_flags,before,p,0,first),(0xe0,first,a,before,last),(0x60,last,b,first,head),(next_flags,head,q,last,0)]:
        if pos is None: continue
        if prev==before and p is None: prev=0
        if nxt==last and b is None: nxt=0
        if nxt==head and q is None: nxt=0
        put(here+8,'I',f | int(locked))
        put(here+0x100,'I',station)
        put(here+0x4c,'3f',*pos)
        put(here+0x64,'II',nxt,prev)
        put(here+0xe0,'f',.125)
    put(sp,'4I',STOP,active,ride,ride)
    u.reg_write(SP,sp)
    u.emu_start(0x46fdc0,STOP,count=10000)
    assert u.reg_read(IP)==STOP,hex(u.reg_read(IP))
    v=[get(active+o,'f') for o in (0x34,0x38,0x3c)]
    u.reg_write(SP,sp)
    u.reg_write(BP,sp+0x100)
    u.reg_write(SI,active)
    u.emu_start(0x46f5ae,0x46f5fd,count=10000)
    assert u.reg_read(IP)==0x46f5fd,hex(u.reg_read(IP))
    yaw=get(active+0xe0,'f')
    assert isclose(yaw,.125 if locked else atan2(v[0],v[2]),abs_tol=1e-5), (v,yaw)
    return dict(v=v,yaw_degrees=degrees(yaw))

def check_park(log):
    """Compare rendered loop mesh axes against Game.exe, using the same rail marker positions."""
    from math import radians, hypot, sin, cos
    import pathlib
    row, = [json.loads(line.split(' ', 1)[1]) for line in pathlib.Path(log).read_text().splitlines()
            if line.startswith("PALACEMARKERS ")]
    points = row["markers"]
    assert len(row["axes"]) == 6
    errors = []
    for i, kind, x, z in row["axes"]:
        a = i if kind == 1 else i-1
        args = [points[k % len(points)] for k in range(a-1, a+3)]
        state = measure(*args, first if kind == 1 else last,
                        prev_flags=0x60 if a>3 else 0, next_flags=0xe0 if a<7 else 0)
        angle = radians(state["yaw_degrees"])
        error = hypot(sin(angle)-x, cos(angle)-z)
        errors.append(error)
        print(i, "native", state["yaw_degrees"], "rendered", degrees(atan2(x,z)), "error", error)
    assert max(errors) < 1e-5, errors

if __name__ == "__main__":
    import sys
    for log in sys.argv[1:]:
        check_park(log)
    if len(sys.argv)>1: sys.exit(0)
    a,b=(60,35,60),(20,35,60)
    examples=[]
    for p,q in [((0,35,60),(80,35,60)),((0,15,60),(80,15,60)),((0,15,60),(50,15,90)),((0,35,60),(50,35,90)),((0,35,60),(20,35,100)),((0,35,60),(60,35,80))]:
        examples.append(dict(p=p,q=q,entry=measure(p,a,b,q,first),exit=measure(p,a,b,q,last),
            locked=measure(p,a,b,q,last,True)))
    print(json.dumps(dict(sha256=EXE_SHA256,a=a,b=b,examples=examples),indent=2))
