"""Inc. Check the unmodified x86 loft/stack and incline calculations.
Use the same Python environment and working directory as native_loop_loft.py.
Inputs use the Science/Rocket markers from CoasterPylonMotionTests.
"""
from math import isclose, tau
from native_loop_loft import (EXE_SHA256, IP, SP, asset, before, control, first,
                              get, head, model, put, ride, sp, u)
from unicorn.x86_const import (UC_X86_REG_EAX as AX, UC_X86_REG_EBX as BX,
                               UC_X86_REG_ECX as CX, UC_X86_REG_EDX as DX,
                               UC_X86_REG_EDI as DI, UC_X86_REG_ESI as SI,
                               UC_X86_REG_FPCW as CW)


def run(start, end):
    u.reg_write(SP, sp)
    u.emu_start(start, end, count=128)
    assert u.reg_read(IP) == end


def marker(low, high, gap, loft, terrain, kind, earlier):
    put(control + 0xbc, '3f', low, high, gap)
    put(head + 4, 'I', kind)
    put(head + 0xe8, 'f', loft)
    put(first + 0x1c, '3f', 100, terrain, 200)
    put(first + 0x30 + kind*4, 'I', before)
    put(before + 0x50, 'f', earlier)
    u.reg_write(AX, head)
    u.reg_write(CX, control)
    u.reg_write(DX, first)
    run(0x46f4c8, 0x46f530)
    actual = get(head + 0x50, 'f')
    expected = low + loft*(high - low) + (gap + earlier if kind else terrain)
    assert isclose(actual, expected, abs_tol=.00003), (actual, expected)
    return actual


def incline(pitch, multiplier, duration):
    put(head + 0xf0, 'f', pitch/tau)
    put(control + 0xd0 + 0x20, '4f', 0, 1, multiplier, 0)
    put(0xa327a4 + 42*4, 'I', asset)
    put(asset + 0x10, 'I', model)
    put(model + 0x70 + 0x1c, 'f', duration)
    u.reg_write(DI, head)
    u.reg_write(SI, control + 0xd0)
    u.reg_write(BX, 42)
    run(0x46f2c6, 0x46f309)
    actual = get(model + 0x70 + 0x20, 'f')
    expected = duration * min(1, max(0, .5 + pitch*multiplier/tau))
    assert isclose(actual, expected, abs_tol=.00001), (actual, expected)
    return actual


if __name__ == '__main__':
    u.mem_write(ride, bytes(0x4000))
    u.reg_write(CW, 0x27f)
    for low, high, gap, minimum in [(5.641917, 95.641914, 1.9680805, .048427432775),
                                   (8.729181, 98.72918, 18.880816, .01412461698)]:
        for loft in (0, minimum, .25, .6, 1):
            for terrain in (-3, 0, 29):
                for kind in (0, 1, 2):
                    y = marker(low, high, gap, loft, terrain, kind, 42.375)
                    if loft == minimum and kind == 0:
                        assert isclose(y, terrain + 10, abs_tol=.0005)
    for multiplier in (1, 3, 4):
        for pitch in (-tau, -.48029178, 0, .5, tau):
            print('I', multiplier, pitch, incline(pitch, multiplier, 20))
    print(EXE_SHA256, '90 marker heights and 15 incline phases passed')
