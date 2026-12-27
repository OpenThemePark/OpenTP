"""Inc. Emulate 0049b140 and its matrix math on one attached passenger.
Only the three external sprite output functions are replaced with argument capture.
Matrices are row-major in native coordinates, with native +Z reflected by Godot.
"""
from native_loop_loft import u, put, get, sp, SP, IP, EXE_SHA256, STOP, UC_HOOK_CODE
from native_path_search_x86_oracle import EXTRA
from unicorn.x86_const import UC_X86_REG_FPCW,UC_X86_REG_EAX
from math import cos,sin,pi,hypot,sqrt,atan2
import struct,json
context,model,mesh,group,handle,desc,marker,eye=[EXTRA+0x400*i for i in range(8)]
u.reg_write(UC_X86_REG_FPCW,0x27f)

def call(fn,*args):
    put(sp,'I'*(1+len(args)),STOP,*args)
    u.reg_write(SP,sp)
    u.emu_start(fn,STOP,count=100000)
    assert u.reg_read(IP)==STOP,hex(u.reg_read(IP))
    return u.reg_read(UC_X86_REG_EAX)

def collect(cpu,pc,length,data):
    top=cpu.reg_read(SP)
    assert get(top+4)==99
    if pc==0x4e3d10:
        output['xyz']=[get(top+i,'f') for i in (8,12,16)]
    else:
        var=get(top+8)
        output[var]=get(top+12,'i' if pc==0x4e40e0 else 'f')
    cpu.reg_write(IP,get(top))
    cpu.reg_write(SP,top+4)

for fn in (0x4e3d10,0x4e40e0,0x4e4180):
    u.hook_add(UC_HOOK_CODE,collect,begin=fn,end=fn)
call(0x497380)
assert get(0xa43908)==4095
put(context,'I',model)
put(model+4,'I',mesh)
put(model+0x28,'I',group)
put(mesh+0x44,'3H',1,0,1)
put(mesh+0x70,'I',desc)
put(group,'3I',4,handle,1)
put(handle,'4I',2,marker,0,99)
put(0xa14640,'I',eye)

def mat(addr,rows,pos):
    for i,axis in enumerate([*rows,pos]):
        put(addr+16*i,'4f',*axis,float(i==3))

def probe(pos,yaw=0,flags=0x80,camera=None):
    global output
    output={}
    c,s=cos(yaw),sin(yaw)
    origin=(11,12,13)
    put(desc,'I',flags)
    mat(marker,[(c,0,-s),(0,1,0),(s,0,c)],origin)
    mat(eye,camera or [(1,0,0),(0,1,0),(0,0,1)],[p+o for p,o in zip(pos,origin)])
    call(0x49b140,context)
    if flags&0x8000:assert output[13]==-1
    else:assert output['xyz']==list(origin)
    return dict(pos=pos, yaw=yaw,flags=hex(flags),output=output)
if __name__=='__main__':
    entries=[]
    for p in [(0,10,0),(0,-10,0),(0,0,10),(-10,0,0),(0,0,-10),(10,0,0),(0,10,10),(0,5,10),(0,17,10),(0,-5,10)]:
        entries.append(probe(p))
    for angle in [pi/2,pi,-pi/2]:
        entries.append(probe((0,0,10),angle))
    for f in [0x480,0x8080]:
        entries.append(probe((0,0,10),flags=f))
    print(json.dumps(dict(sha256=EXE_SHA256,cases=entries),indent=2))
