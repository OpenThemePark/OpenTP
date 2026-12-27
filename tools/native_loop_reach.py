"""Inc: track type initialization, then actual reach and angle guard only.
The world, collision, station position and finance checks remain outside this probe.
"""
from native_loop_loft import u, put, get, sp, ride, last, head, SP, IP, EXE_SHA256
from unicorn.x86_const import (UC_X86_REG_EDX as D, UC_X86_REG_EBX as B, UC_X86_REG_EBP as BP,
    UC_X86_REG_ESI as SI, UC_X86_REG_EDI as DI, UC_X86_REG_FPCW)
import json
from math import degrees
u.reg_write(UC_X86_REG_FPCW, 0x27f)
u.reg_write(SP, sp)
u.reg_write(SI, ride)
u.reg_write(DI, 0)  # 0046df49
u.reg_write(B, 1)   # 0046df44
u.emu_start(0x46e0cb, 0x46e25b, count=200)
assert u.reg_read(IP) == 0x46e25b
controls = ride + 0x1c8
assert get(controls) == 0x4004
assert get(controls + 0x9c) == 9 and get(controls + 0xa0) == 81


def test(dx, dz, station=False):
    put(head, 'I', 4)
    put(head + 0x100, 'I', last)
    put(last + 4, 'I', 2 if station else 0)
    put(0xa183e8, 'I', 0)
    put(sp + 0x10, 'I', 1)
    put(sp + 0x18, 'I', 55)
    put(sp + 0x58, 'I', 60)
    put(sp + 0x44, 'I', 60 + dz)
    put(sp + 0x4c, 'II', 60, 60)
    u.reg_write(SP, sp)
    u.reg_write(SI, controls)
    u.reg_write(BP, head)
    u.reg_write(B, 60 + dx)
    u.reg_write(D, 1)
    u.emu_start(0x473f8f, 0x474223, count=4000)
    assert u.reg_read(IP) == 0x474223, hex(u.reg_read(IP))
    return (dx, dz, station, get(sp+0x10), get(0xa183e8))


if __name__ == '__main__':
    states = [test(x,z) for x,z in [(3,0),(-3,0),(-3,1),(-3,2),(3,1),(3,2),(0,3),(-2,0),(-9,0),(-10,0)]]
    states += [test(x,z,True) for x,z in [(3,0),(-3,0),(3,1),(0,3)]]
    angles = [degrees(get(controls + 0x74 + i*4, 'f')) for i in range(8)]
    print(json.dumps(dict(sha256=EXE_SHA256, angles=angles, reach=states)))
