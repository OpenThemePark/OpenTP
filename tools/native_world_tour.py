"""Jurassic Tours. No scene, no save, no modification of the executable.
E=original tp.exe; OPENTPI_WORLD=World data folder.
Stops at native attach and detach. No model rendering, station placement,
flight movement, landing or park simulation claimed by this oracle.
"""
import os, struct, hashlib, re
from pathlib import Path
import pefile
from unicorn import Uc, UC_ARCH_X86, UC_MODE_32, UC_HOOK_CODE
from unicorn.x86_const import (UC_X86_REG_EAX as AX, UC_X86_REG_EIP as IP,
    UC_X86_REG_ESP as SP, UC_X86_REG_ESI as SI, UC_X86_REG_EBP as BP,
    UC_X86_REG_FPCW as CONTROL)
src=Path(__file__).with_name('rse_native_context_registry_x86_oracle.py').read_text()
exec(src[src.index('def check'):src.index("raw=(ROOT/")])
world = Path(os.environ['OPENTPI_WORLD']) / 'levels/jungle'
wad = (world / 'rides/tourride.wad').read_bytes()
assets = {}
for i in range(u32(wad,72)):
    _,no,nl,do,dl,comp,ds,*_=struct.unpack_from('<10I',wad,88+i*40)
    name=wad[no:no+nl].rstrip(b'\0').decode('latin1').lower()
    if name not in ('tourride.rse','tourride.sam','bird.md2','tourride.md2'):continue
    z=wad[do:do+dl]
    assets[name]=refpack(z) if comp==4 else z

exe = Path(os.environ['E']).read_bytes()
assert hashlib.sha256(exe).hexdigest() == 'd0399acfc1bcbdcbe5836814b19e386486bfa06f057646ae7821bc25e9927ac9'
u=Uc(UC_ARCH_X86,UC_MODE_32)
u.mem_map(0x400000,0xc00000)
for segment in pefile.PE(data=exe,fast_load=True).sections:
    u.mem_write(0x400000+segment.VirtualAddress,segment.get_data())
u.mem_map(0x2000000,0x100000)
u.reg_write(CONTROL,0x027f)
ctx, stack, island, regs, script = 0x2000000,0x2008000,0x2010000,0x2020000,0x2030000
station,bird=0x2040000,0x2050000

# 00462392..00462508. Same clip suffix table as RseClips.
assert bytes(u.mem_read(0x6fe6bc,12*8))[::8]==b'CDILSMEUWBRO'
def put(p,x):
    u.mem_write(p,struct.pack('<I',x&0xffffffff))
def get(p):
    return struct.unpack('<I',u.mem_read(p,4))[0]
def run(start, end):
    u.emu_start(start,end,count=4000)
    assert u.reg_read(IP)==end, (hex(u.reg_read(IP)),hex(end))
def call(addr,*args):
    u.reg_write(SP,stack)
    for i,x in enumerate((0x20f0000,*args)):
        put(stack+i*4,x)
    run(addr,0x20f0000)
    return u.reg_read(AX)
def model(asset,p):
    put(p+8,p+0x100)
    put(p+0x104,p+0x200)
    u.mem_write(p+0x200,assets[asset])
    put(p+0x27c,p+0x200+get(p+0x27c))
model('tourride.md2',station)
model('bird.md2',bird)
assert call(0x44b220,station,0x800,99)==0
seats = [call(0x44b220,bird,0x80,i) for i in range(1,11)]
assert seats == [6,5,4,9,8,7,2,3,1,0xffffffff]
print('Station (0x800,99) part=0; seats (0x80,1..9) =',seats[:-1],'; seat 10 absent')
sam=assets['tourride.sam'].decode('latin1')
assert re.search(r'Info.Id\s+1170\b',sam)
assert re.findall(r'Upgrades\[\d+\].InitCapacity\s+(\d+)',sam)==['9','18','27']
assert re.search(r'Info.RunsContinuously\s+1\b',sam)
rse=assets['tourride.rse']
count=u32(rse,48)
assert count==183
u.mem_write(script,rse[52:52+4*count])
put(ctx+0x50,count)
put(ctx+0x18,script)
put(ctx+0x1c,regs)
put(ctx+0x9c,1)
put(0x8791fc,island)
put(0x7a4614,bird)
put(island+0x11c,1)
put(island+0xdc,1)
put(island+0xc,1)
def step(at):
    put(ctx+0x3c,at)
    call(0x551cb0,ctx)
    return get(ctx+0x3c)
for active in (0,1):
    for cap in range(1,28):
        put(regs+8,cap)
        put(island+0x38,active)
        put(island,0)
        pc=29
        for n in range(6):
            if pc==45:break
            pc=step(pc)
        assert pc==45
        assert get(island+4)==(cap+8)//9
        assert get(island)==active*((cap+8)//9)
print('TourRide.RSE 29..44 original x86: 54 active/closed cases, populations 1..9=1, 10..18=2, 19..27=3')
put(regs+12,40)
assert step(177)==180 and get(island+0x10)==625
print('TOUR 8 VAR_DURATION=40 -> 625')
# Initialise the seat modulus using World’s actual model loop.
u.reg_write(SI,island+0x5c)
u.reg_write(BP,1)
u.reg_write(SP,stack)
run(0x55aa29,0x55aa5d)
assert get(island+0x138)==9
attached, detached = [], []
def presentation(u,ip,size,_):
    sp=u.reg_read(SP)
    if ip==0x44b410:
        attached.append((get(sp+8),get(sp+12)))
    else:
        detached.append(get(sp+8))
    u.reg_write(IP,get(sp))
    u.reg_write(SP,sp+4)
for addr in (0x44b410,0x44b4c0):
    u.hook_add(UC_HOOK_CODE,presentation,begin=addr,end=addr)
for origin in range(9):
    attached.clear()
    detached.clear()
    put(island+0x134,origin)
    # A guest cannot be pushed until the first vehicle is in state 1.
    put(island+0xdc,4)
    put(regs,91)
    assert step(155)==158 and get(ctx+0x48)==0 and get(island+0x48)==0
    put(island+0xdc,1)
    for i in range(9):
        put(regs,91+i)
        assert step(155)==158 and get(ctx+0x48)==1 and get(island+0x48)==i+1
        assert attached[-1] == (seats[(origin+i+1)%9],91+i)
    assert step(119)==122 and get(regs+4)==0 and get(island+0x48)==9
    # Landing is external to this instruction oracle.
    put(island+0xe8,-9)
    for i in reversed(range(9)):
        assert step(119)==122 and get(regs+4)==91+i and get(island+0x48)==i
        assert detached[-1] == attached[i][0]
    assert step(119)==122 and get(regs+4)==0 and get(island+0x48)==0
print('9 seat origins, 81 paired board/remove: first state=1, phase sign, LIFO, balanced volume. Visual calls stubbed.')
