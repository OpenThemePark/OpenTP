"""Inc. Station clips and initial construction use different height bounds.
Use tools + the same pinned environment as native_loop_loft.py. The register
and stack fixtures begin at the support attachment after allocation. Stop
before 00472974 schedules the visual update. No hooks or modified code.
"""
from math import isclose
from native_loop_loft import (EXE_SHA256, IP, SP, control, first, head, put, get, ride, sp, u)
from unicorn.x86_const import (UC_X86_REG_EAX as AX, UC_X86_REG_EBX as BX,
                               UC_X86_REG_ECX as CX, UC_X86_REG_EDX as DX,
                               UC_X86_REG_ESI as SI, UC_X86_REG_FPCW as CW)

# Object, Y of station's 0x400000 markers, pylon clip L at t=0/t=end, SAM bounds.
cases = [(1185, 17, 8.729181, 98.72918, 10, 70),
         (1190, 11.99961, 8.729181, 98.72918, 10, 100),
         (2123, 11.07796, 10, 100, 15, 80),
         (2180, 11.07796, 10, 100, 10, 100),
         (2190, 11.07796, 8.729181, 98.72918, 10, 70),
         (3185, 25.49479, 17.194809, 87.27318, 10, 70),
         (3190, 10, 11, 101, 10, 80),
         (4105, 11.12299, 8.729181, 98.72918, 20, 100),
         (4110, 11.07796, 10, 100, 10, 90),
         (4112, 13.28679, 8.729181, 98.72918, 10, 100),
         (4150, 13.65898, 11, 101.014183, 10, 80),
         (4160, 5.42792, 8.729181, 98.72918, 10, 90),
         (4170, 22.99517, 8.729181, 98.72918, 10, 80),
         (4185, 11.07796, 8.729181, 98.72918, 10, 100),
         (4201, 21.71023, 8.729181, 98.72918, 10, 80),
         (4208, 14.82654, 23, 96, 10, 80),
         (4300, 13.98345, 8.729181, 98.72918, 10, 100),
         (4500, 20, 19.73225, 89.732254, 10, 90)]


def native(flags, raw, low, high, minimum, maximum, ground):
    u.mem_write(ride, bytes(0x4000))
    u.mem_write(sp - 512, bytes(1024))
    put(0xa14c34, 'I', ride)
    put(first + 0x18, 'I', control)
    put(first + 0x1c, 'fff', 100, ground, 200)
    put(control + 0x68, 'ff', minimum, maximum)
    put(control + 0xbc, 'ff', low, high)
    put(sp + 0x30, 'f', raw)
    u.reg_write(SP, sp)
    u.reg_write(SI, head)
    u.reg_write(BX, first)
    u.reg_write(AX, flags)
    u.emu_start(0x4737e6, 0x472974, count=400)
    assert u.reg_read(IP) == 0x472974 and get(head + 0x100) == first
    loft = get(head + 0xe8, 'f')
    u.reg_write(AX, head)
    u.reg_write(CX, control)
    u.reg_write(DX, first)
    u.emu_start(0x46f4c8, 0x46f530, count=64)
    assert u.reg_read(IP) == 0x46f530
    return loft, get(head + 0x50, 'f')


if __name__ == '__main__':
    u.reg_write(CW, 0x27f)
    flags = get(0x476f5d), get(0x476f69)
    assert flags == (0x274, 0x28c)
    print(EXE_SHA256)
    n = 0
    for kind, requested, lo, hi, minimum, maximum in cases:
        for x in [requested, lo - 1, lo, hi, hi + 1]:
            for ground in [-3.5, 0.0, 7.25]:
                for f in (*flags, 0):
                    loft, y = native(f, x, lo, hi, minimum, maximum, ground)
                    desired = x if f else min(maximum, max(minimum, x))
                    expected = min(hi, max(lo, desired))
                    assert isclose(y, ground + expected, abs_tol=.00004), (kind, f, x, loft, y, expected)
                    if ground == 0 and x == requested and f != flags[1]:
                        print(kind, hex(f), 'request', x, 'loft', round(loft, 7), 'rail marker', round(y, 5))
                    n += 1
    print('STATION_LOFT_OK', n)
