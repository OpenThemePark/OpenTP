"""Inc. Run 006fb8c0 down to 00707490 with the raw head option bit 0x80.
Use the dimensions, pivot and offsets of the shipped first GK head frame.
The projected marker remains (100,200), scales are chosen so one sprite
pixel equals one output unit. Only the sprite pointer and vertices are synthetic.
"""
from native_head_pose import call,u,sp,put,get,IP,SP,STOP,EXTRA,EXE_SHA256
from native_head_assets import heads
from unicorn.x86_const import UC_X86_REG_ECX
from math import sin,cos,tau,trunc,isclose
import struct,json
data=next(data for folder,name,data in heads() if folder=='Generic/Kidsheads' and name=='SPR_GK.TPC')
_,w,h,cx,cy,dx,dy=struct.unpack_from('<IHHhhii',data,1032)
entry,frame,quad=(EXTRA+0x1000*i for i in [3,4,5])
call(0x707440)
assert isclose(get(0xbeeb54+64*4,'f'),1)
put(entry+0x10,'I',0x80)
put(entry+0x28,'I',frame)
put(entry+0x2c,'f',get(0x9aeaa8,'f'))
put(frame+0xc,'4H2h',w,h,cx,cy,dx,dy)
def case(turns):
    put(entry+0x30,'f',turns)
    for i in range(4):put(quad+i*16,'ffff',100,200,0,1)
    put(sp,'IIff',STOP,quad,float(cx),float(cy))
    u.reg_write(SP,sp)
    u.reg_write(UC_X86_REG_ECX,entry)
    u.emu_start(0x6fb8c0,STOP,count=5000)
    assert u.reg_read(IP)==STOP,hex(u.reg_read(IP))
    xy=[(get(quad+i*16,'f'),get(quad+i*16+4,'f')) for i in range(4)]
    mid=[sum(e[j] for e in xy)*.25 for j in (0,1)]
    return dict(turns=turns,xy=xy,mid=mid)
cases=[case(a) for a in (0,.25,-.25,.125,-.125,.003,.004,.499,-.499)]
print(json.dumps(dict(sha256=EXE_SHA256,w=w,h=h,cx=cx,cy=cy,dx=dx,dy=dy,cases=cases),indent=2))
