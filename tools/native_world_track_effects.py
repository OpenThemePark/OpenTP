"""World FR. Track placement and effects from the original tp.exe with synthetic pool entries.
Set E to tp.exe and PYTHONPATH to the project's tools. No game state is opened.
"""
from native_world_addons import u, put, word, definition, entry, stack, SP, AX, DI, SI, BP, IP
from unicorn.x86_const import UC_X86_REG_EBX as BX, UC_X86_REG_ECX as CX, UC_X86_REG_EDX as DX
from itertools import product
import struct
def execute(start,end,n=512):
    u.reg_write(SP,stack)
    u.emu_start(start,end,count=n)
    assert u.reg_read(IP)==end,hex(u.reg_read(IP))
def stop_at(start,*targets):
    u.reg_write(SP,stack)
    pc=start
    for _ in range(150):
        if pc in targets:return pc
        u.emu_start(pc,targets[0],count=1)
        pc=u.reg_read(IP)
    raise AssertionError(hex(pc))
def reset(p,n=0x100):
    u.mem_write(p,bytes(n))

ground=definition
track=entry
land=0x2200000
u.mem_map(land,0x180000)
put(0x8023a0,land)
put(0x7cf83c,land-0x2d8)
put(0x8187f8,1)
put(0x818698,0x53)
put(0x785a2c,1)
# 004d0af0 maps terrain index 1 to offset 10ffd8+40 of the map.
track=land+0x110000
def allowed(proposed,existing,flags,track_type,mask,owner):
    reset(ground);reset(track)
    put(ground,1)
    put(ground+8,existing)
    put(ground+14,flags)
    put(track+8,track_type)
    put(track+12,mask)
    put(track+16,owner)
    put(0x816d50,0);put(0x816d58,0)
    put(stack,0x401000)
    put(stack+4,proposed);put(stack+8,0)
    u.reg_write(CX,ground)
    execute(0x535670,0x401000)
    return u.reg_read(AX)
n=0
for proposed,existing,flags,track_type,mask,owner in product(
        (11,16),(0,3),(0,16,64),(0,11,16),(5,0x41,0x50,0x14,0x11,0x44,0x55),(0x53,0x54)):
    expect=(existing==0 and flags==0 and track_type in (11,16) and mask in (0x11,0x44) and owner==0x53)
    result=allowed(proposed,existing,flags,track_type,mask,owner)
    assert result==(0 if expect else 1),(proposed,existing,flags,track_type,mask,owner,result,expect)
    n+=1
print(n,'track eligibility checks passed')
for terrain,flags,expected in [(0,0,0),(1,0,0),(1,0x20,1),(0,0x40,1),(3,0,1)]:
    result=allowed(4,terrain,flags,0,0,0)
    assert result==expected,(terrain,flags,result)
print('5 side checks passed (bare ground, ordinary path, protected path, restricted ground, queue)')
for glyph in (11,16):
    reset(ground);reset(track)
    put(stack+0x90,1); put(stack+0x4c,track)
    u.reg_write(SI,ground);u.reg_write(DX,glyph)
    execute(0x52915b,0x5296b5)
    assert word(ground+14)&0xffff==word(track+14)&0xffff==0x10
print('2 track+terrain marks passed')
for layer in (3,4):
    for flag in (0,0x10):
        reset(track)
        put(track+14,flag)
        put(track+20,layer)
        put(track+24,1)
        u.reg_write(SI,track);u.reg_write(BX,0)
        visible=0x522b90 if layer==3 else 0x522d50
        u.reg_write(AX,layer)
        assert stop_at(0x53b05f,0x53b198,visible)==(0x53b198 if flag else visible)
        u.reg_write(SI,track)
        assert stop_at(0x53b1d9,0x53b274,visible)==(0x53b274 if flag else visible)
print('8 geometry gates passed, build and restore')
ride,section,area,buoy,vehicle=[definition+i*0x200 for i in range(5)]
put(0x877b58,0x4a454647)
put(0x877b60,ride); put(0x877b70,area); put(0x877b78,buoy); put(0x877b80,section)
def piece(kind,id):
    for p in (ride,section,area,buoy,vehicle):reset(p)
    mode = {1502:-5,2500:-7,2501:-7,3500:-9,4500:-10,4501:-10}.get(id,-4)
    put(ride,mode & 0xffffffff)
    put(ride+8,0x384 if id!=1502 else 0x400)
    put(ride+12,0x800 if id!=1502 else 0x501)
    for i,v in enumerate((0x401000,(word(ride)<<8)&0xffffffff,0x10000,0x20000,kind,0,0,id)):
        put(stack+i*4,v)
    execute(0x54b2f0,0x401000)
    assert u.reg_read(AX)==1
    assert word(area+24)==section and word(section+16)==id and word(buoy+24)==area
    return tuple(word(p+o) for p in (area,buoy) for o in (0,4,8,12,16,20,24))
n=0
for id,kind in product((1500,1501,1502,2500,2501,3500,4500,4501),(9,10)):
    ordinary=piece(kind,id)
    addon=piece(kind+3,id)
    assert ordinary[0]==0x3f and addon[0]==0x13f and ordinary[1:]==addon[1:]
    put(vehicle+0x98,area)
    put(vehicle+0x34,word(area+4))
    put(vehicle+0x38,word(area+8))
    u.reg_write(SI,vehicle)
    result=stop_at(0x548c81,0x548e24,0x548e80)
    assert result==(0x548e80 if id==3500 else 0x548e24),(id,kind,hex(result))
    n+=1
print(n,'geometry and vehicle checks passed, special effect 3500 only')
