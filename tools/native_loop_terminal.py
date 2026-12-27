"""Inc. Terminal heading with unlocked yaw, no explicit per-support override.
Inputs are synthetic rail markers AFTER the native placement step. Control
values are the default loop controller of 0046e203, normalized positions are in world units.
"""
from native_loop_heading import measure, u, put, get, first, last, sp, SP, BP, SI, IP, STOP, result, EXE_SHA256
from math import atan2, isclose, degrees
import json
from math import cos,sin,radians

a,b=(60,35,60),(20,35,60)
examples=[]
for p,position in [((0,15,60),b),((0,15,60),(20,17,60)),((0,15,60),(20,35,80)),(None,b),((120,15,60),b),((60,15,0),b),((0,15,60),(20,180,60)),((0,15,60),None)]:
    at=last if position else first
    state=measure(p,a,position,None,at)
    if position:
        dot=sum((ai-pi)*(ai-bi) for ai,pi,bi in zip(a,p,position)) if p else None
        sign=-1 if dot is not None and dot<get(0x46e213,'f') else 1
        expected=[(bi-ai)*sign/1.25 for ai,bi in zip(a,position)]
    else:
        dot=None
        expected=[(ai-pi)/1.25 for ai,pi in zip(a,p)]
    assert all(isclose(x,y,abs_tol=1e-5) for x,y in zip(state['v'],expected)),(state,expected)
    examples.append(dict(p=p,a=a,b=position,dot=dot,**state))

zero_examples=[]
for x,z in [(0.,0.),(-0.,0.),(0.,-0.),(-0.,-0.)]:
    put(first+8,'I',0xe0)
    put(first+0x34,'fff',x,0,z)
    u.reg_write(SP,sp)
    u.reg_write(BP,sp+0x100)
    u.reg_write(SI,first)
    u.emu_start(0x46f5ae,0x46f5fd,count=10000)
    assert u.reg_read(IP)==0x46f5fd
    yaw=get(first+0xe0,'f')
    assert isclose(yaw,atan2(x,z),abs_tol=1e-5)
    put(result,'fff',0,0,1)
    put(sp,'IIff',STOP,result,cos(yaw),sin(yaw))
    u.reg_write(SP,sp)
    u.emu_start(0x46fbb0,0x46fbd9,count=100)
    assert u.reg_read(IP)==0x46fbd9
    axis=[get(result+4*i,'f') for i in range(3)]
    assert isclose(axis[0],0,abs_tol=1e-5) and isclose(axis[2],cos(yaw),abs_tol=1e-5),axis
    zero_examples.append(dict(x=x,z=z,yaw_degrees=degrees(yaw),rotated_Z=axis))

valid=[]
for p,b1,q in [((0,35,60),b,(80,35,60)),((120,35,60),(100,35,60),(40,35,60)),
    ((60,35,0),(60,35,20),(60,35,80)),((60,35,120),(60,35,100),(60,35,40)),
    ((0,35,0),(30,35,30),(90,35,90))]:
    valid.append(dict(p=p,a=a,b=b1,q=q,entry=measure(p,a,b1,q,first),exit=measure(p,a,b1,q,last)))
print(json.dumps(dict(sha256=EXE_SHA256, terminal=examples, zero_inputs=zero_examples, zero_pairs=valid),indent=2))
