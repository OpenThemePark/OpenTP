"""Controlled 649450 -> 5d65e0 -> 6083d0 up to 7d91e0, not live calendar events.
Status 11h, empty lists/queue. 5bcb10/631b40 are fixture boundaries; the latter
can replace the global map to distinguish a reload from a captured Person tick.
"""
import hashlib
import json
from pathlib import Path
import struct
import pefile
from unicorn import Uc, UC_ARCH_X86, UC_MODE_32, UC_HOOK_CODE
from unicorn.x86_const import UC_X86_REG_ECX as CX, UC_X86_REG_ESP as SP, UC_X86_REG_EIP as IP

SHA = '6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7'
MAP, OTHER, STACK, END = 0x2000000, 0x2400000, 0x2808000, 0x2809000
TURN, CLOCK = 0x1eab40, MAP+0x428
MASK = 0xffffffff


def require(ok, detail):
    if not ok:
        raise ValueError(detail)


def observe(pe, tick, gate=0, scale=15000, start=125911584000000000, swap=False):
    u = Uc(UC_ARCH_X86, UC_MODE_32)
    for page in [0,0x404000,0x405000,0x406000,0x40b000,0x40c000,0x5bc000,
                 0x5be000,0x5d6000,0x608000,0x631000,0x649000,0x6a1000,
                 0x7d8000,0x7d9000,0x871000,0xa6e000,0xaa1000,0xad3000,
                 0xad4000,0xade000,0xb8b000,0xbfc000,MAP,OTHER,
                 MAP+0x1ea000,OTHER+0x1ea000,STACK-4096,STACK,END]:
        u.mem_map(page,4096)
        if 0x400000 <= page < 0x900000:
            u.mem_write(page,pe.get_data(page-0x400000,4096))

    def put(addr,value):
        u.mem_write(addr,struct.pack('<I',value))

    def get(addr,n=4):
        return int.from_bytes(u.mem_read(addr,n),'little')

    for a,v in [(MAP+TURN,tick),(0xade6b0,MAP),(OTHER+TURN,77),(0xb8b91c,17),
                (0xad42d4,tick>>2),(0xbfcc4c,MASK),(CLOCK+28,scale),(STACK,END)]:
        put(a,v)
    u.mem_write(0xa6e186,bytes([gate]))
    u.mem_write(CLOCK,struct.pack('<Q',start))
    u.reg_write(CX,MAP)
    u.reg_write(SP,STACK)
    calls = []
    def boundary(cpu,pc,size,data):
        calls.append((pc,cpu.reg_read(CX)))
        if pc == 0x6083d0:
            return
        if pc == 0x631b40 and swap:
            put(0xade6b0,OTHER)
        sp = cpu.reg_read(SP)
        cpu.reg_write(IP,get(sp))
        cpu.reg_write(SP,sp+4)

    for target in [0x5bcb10,0x631b40,0x6083d0]:
        u.hook_add(UC_HOOK_CODE,boundary,begin=target,end=target)
    stop = END if gate else 0x7d91e0
    u.emu_start(0x649450,stop,count=1500)
    after = (tick+1) & MASK
    require(u.reg_read(IP)==stop and get(MAP+TURN)==after, (tick,gate))
    require(get(0xad42d4)==after>>2 and get(0xbfcc4c)==(0 if after>>2 != tick>>2 else MASK),tick)
    require(calls==([] if gate else [(0x5bcb10,MAP+0x44c),(0x631b40,MAP),(0x6083d0,CLOCK)]),calls)
    if gate:
        require(u.reg_read(SP)==STACK+4,'alternate return')
    return dict(before=tick,after=after,gate=gate,scale=scale,start=start,swap=swap,
                source=get(get(0xade6b0)+TURN),filetime=None if gate else get(u.reg_read(CX),8))


if __name__ == '__main__':
    raw = (Path(__file__).resolve().parents[1]/'OGData/Game.exe').read_bytes()
    require(hashlib.sha256(raw).hexdigest()==SHA,'unexpected binary')
    image = pefile.PE(data=raw,fast_load=True)
    rows = [observe(image,t,g) for t in (0,3,22,23,99,0x7fffffff,MASK) for g in (0,1,255)]
    rows += [observe(image,3,swap=True),observe(image,0,scale=7,start=2**64-1),
             observe(image,MASK-1,scale=MASK),observe(image,3,scale=0)]
    require(rows[-4]['source']==77 and rows[-4]['filetime']!=rows[3]['filetime'],'map reload')
    print(json.dumps(rows))
