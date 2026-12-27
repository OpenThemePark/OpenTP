"""Read-only native control. Needs OpenTPI tools and unicorn on PYTHONPATH."""
import struct
from native_path_search_x86_oracle import Native, EXE_SHA256, STACK, TILES, EXTRA
from unicorn.x86_const import UC_X86_REG_ECX, UC_X86_REG_EBX, UC_X86_REG_ESI, UC_X86_REG_ESP, UC_X86_REG_EIP
n=Native()
u=n.uc
ride=TILES+0x10000
stats=EXTRA+0x10000
sp=STACK+0x8000
def i32(addr,x):u.mem_write(addr,struct.pack('<i',x))
def get(addr):return struct.unpack('<i',u.mem_read(addr,4))[0]
def init():
    u.mem_write(stats,bytes(0x1400))
    i32(ride+0x130,stats)
    for off in range(0,0x661,0x88):
        i32(stats+off+0x7c,-1)
        i32(stats+off+0x80,30)
def score():
    u.reg_write(UC_X86_REG_ECX,ride)
    return n.call(0x5e6d80)
def close():
    u.reg_write(UC_X86_REG_EBX,0)
    u.reg_write(UC_X86_REG_ESI,ride)
    u.reg_write(UC_X86_REG_ESP,sp)
    u.emu_start(0x5df19f,0x5df4c5,count=500)
    assert u.reg_read(UC_X86_REG_EIP)==0x5df4c5
def change(delta):
    u.reg_write(UC_X86_REG_ECX,ride)
    n.call(0x5e5da0)
    u.mem_write(sp+0x14,struct.pack('<fI',delta,stats))
    u.reg_write(UC_X86_REG_ESP,sp)
    # Stop immediately after increment, before the next thought/sound call.
    for _ in range(60):
        pc=u.reg_read(UC_X86_REG_EIP) if _ else 0x61356e
        if pc in [0x613594,0x613657,0x613690,0x6136c1,0x613623]: return
        u.emu_start(pc,0,count=1)
    raise RuntimeError(hex(pc))
print('Game.exe',EXE_SHA256)
u.mem_write(0xa01b1c,struct.pack('<4i',24,14,5,1))
for delta in (-5,0,1,4,5,14,15,24,25,100):
    init()
    change(delta)
    fields=[get(stats+t) for t in (0x110,0x2a8,0x330,0x3b8,0x440)]
    today=score()
    close()
    print('change',delta,'today',fields,'score unclosed',today,'closed',score())
init()
change(25)
close()
print('first',score())
for _ in range(29):close()
print('30 days later including first',score())
close()
print('31 days',score())
for days in ([[25,15,5]],[[0,1,5]],[[25],[5]*5],[[0],[5]*5],[[25,5],[0,1,15,5,5]],[[25,15,5,4,0]]):
    init()
    for day in days:
        for delta in day:change(delta)
        close()
    print('completed',days,'score',score())
init()
change(25)
close()
change(15)
close()
for _ in range(28):close()
change(0)
a=score()
close()
b=score()
close()
c=score()
print('two days, 28 empty days, very poor today; successive scores',a,b,c)
assert (a,b,c)==(87,38,0)
