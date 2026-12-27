"""tp.exe World FR. Check the original exterior door validation on a synthetic tile.
Set E to tp.exe. No game process, game data writes, live profiles or rendering."""
from pathlib import Path
import os,hashlib,struct
import pefile
from unicorn import Uc, UC_ARCH_X86, UC_MODE_32
from unicorn.x86_const import (UC_X86_REG_EAX as AX, UC_X86_REG_EDI as DI,
                               UC_X86_REG_ESI as SI, UC_X86_REG_EBP as BP,
                               UC_X86_REG_EIP as IP, UC_X86_REG_ESP as SP,
                               UC_X86_REG_ECX as CX, UC_X86_REG_EDX as DX, UC_X86_REG_EBX as BX)
exe=Path(os.environ['E']).read_bytes()
assert hashlib.sha256(exe).hexdigest()=='d0399acfc1bcbdcbe5836814b19e386486bfa06f057646ae7821bc25e9927ac9'
u=Uc(UC_ARCH_X86, UC_MODE_32)
u.mem_map(0x400000,0xc00000)
for segment in pefile.PE(data=exe, fast_load=True).sections:
    u.mem_write(0x400000+segment.VirtualAddress,segment.get_data())
u.mem_map(0,0x1000)
world,stack,until=0x2000000,0x2400000,0x900000
u.mem_map(world,0x600000)
def put(addr,v,fmt='I'):
    u.mem_write(addr,struct.pack('<'+fmt,v))
def get(addr,fmt='I'):
    return struct.unpack('<'+fmt,u.mem_read(addr,struct.calcsize('<'+fmt)))[0]
def go(a,b):
    try:u.emu_start(a,b,count=10000)
    except Exception:
        print(hex(u.reg_read(IP)))
        raise
    assert u.reg_read(IP)==b,hex(u.reg_read(IP))
put(0x7cf83c,world)
put(0x80239c,world)
put(0x8023a0,world+0x2d8)
put(0x81b0cc,1)
put(0x81ecac,0)
put(0x8187f8,0)
for start,end in ((0x4d9b00,0x4d9b19),(0x4d9b50,0x4d9b64),(0x4d9b90,0x4d9ba9)):
    u.reg_write(SP,stack)
    go(start,end)
def tile(x,y):return 1+x+128*y
def high(t):return world+40*(0x6cde+t)
def lower(t):return world+0x294+68*t
def probe(x,y,ground=0,over=0,flags=0,entrance=False):
    u.reg_write(SP,stack)
    u.mem_write(stack,bytes(256))
    t=tile(x,y)
    put(lower(t),t,'H')
    put(lower(t)+8,ground)
    put(lower(t)+14,flags,'H')
    put(high(t),t,'H')
    put(high(t)+8,over)
    put(high(t)+16,t+1,'H')
    put(high(t+1)+8,25)
    for a in (0x816d50,0x816d58,0x816d4c):put(a,0)
    put(stack+0x7c,until)
    put(stack+0x94,1)
    if entrance:
        put(stack+0x20,1)
        put(stack+0x28,x)
        put(stack+0x24,y)
        go(0x52973a,0x5298c5)
        return bool(u.reg_read(AX)),get(0x816d50)
    put(stack+0x2c,16)
    put(stack+0x38,x)
    put(stack+0x34,y)
    go(0x5299cb,until)
    return bool(u.reg_read(AX)),get(0x816d50)

def neighbour(kind, row):
    # The SAM decoder emits 9 for an entrance ('2') and 10 for an exit ('S').
    # Both use mask 0x10 before rotation. Let the original dispatch decide
    # which side of the door the visitor approaches.
    u.mem_write(stack,bytes(256))
    put(stack+0x14,1)
    put(stack+0x78,kind)
    put(stack+0x10c,16,'B')
    u.reg_write(SP,stack)
    u.reg_write(BX,0)
    u.reg_write(CX,stack+0x100)
    u.reg_write(DI,8)
    u.reg_write(BP,row)
    if kind==9:
        go(0x529157,0x52938d)
        return get(stack+0x28),get(stack+0x24)
    go(0x529157,0x52928c)
    return get(stack+0x38),get(stack+0x34)

def handoff():
    # 005015dc: types 3 and 9 never reach SetDest. Other types still
    # need SetDest to succeed. Its input and return are tested separately.
    t=tile(8,32)
    for ground in (0,1,3,9):
        put(lower(t)+8,ground)
        u.reg_write(SP,stack)
        u.reg_write(CX,lower(t))
        go(0x5015dc,0x5015e1)
        assert bool(u.reg_read(AX))==(ground in (3,9))
    for success in (0,1):
        u.reg_write(SP,stack)
        u.reg_write(AX,success)
        go(0x5015ed,0x5015f1 if success else 0x50160e)
        # 004e14ba..004e14cb clears LETMEOFF only on successful delivery.
        u.reg_write(SP,stack)
        u.reg_write(AX,success)
        u.reg_write(BX,0x12345678)
        go(0x4e14ba,0x4e14c3 if success else 0x4e14cb)
        if success:
            assert tuple(get(stack+i) for i in (-12,-8,-4))==(0x12345678,1,0)
        else:
            assert u.reg_read(SP)==stack
    # States 1, 2 and 4 still run the handoff. State 3 returns immediately.
    for state,branch in enumerate((0x4e0e15,0x4e0e1e,0x4e0e1e,0x4e0e3d,0x4e0e1e)):
        assert get(0x4e0e40+4*state)==branch

if __name__=='__main__':
    cases=[
        # lower / upper / flags / can place exit / can place queue
        (0,0,0,True,True), (1,0,0,True,True), (3,0,0,False,False),
        (4,0,0,False,False), (9,0,0,False,False), (0,25,0,False,False),
        (0,12,0,False,False), (0,17,0,False,False), (0,0,64,False,False),
        (0,0,32,True,False), (7,0,0,False,False), (30,0,0,False,False)]
    for ground,over,flags,exit_ok,queue_ok in cases:
        args=(8,33,ground,over,flags)
        assert probe(*args)[0]==exit_ok,args
        assert probe(*args,entrance=True)[0]==queue_ok,args
    for row in (29,28):
        front=neighbour(9,row)
        back=neighbour(10,row+3)
        assert front==(8,row-1) and back==(8,row+4),(front,back)
        assert probe(*front,entrance=True)[0]
        accepted=probe(*back,over=25 if back[1]==33 else 0)[0]
        assert accepted==(row==28)
        print("Ghost Ship",front,back,"accepted",accepted)
    handoff()
    print("WORLD_DOORS_OK",len(cases),"pairs and both handoff outcomes")
