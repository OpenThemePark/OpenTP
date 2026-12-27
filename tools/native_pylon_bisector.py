"""Inc. Unlocked ordinary head between two known world markers. Exercise both
the tangent and the native yaw/pitch extraction, with the original trig table.
Run from the root with the same dependencies as native_loop_heading.py.
"""
import math
import random

from native_loop_loft import (u, put, get, sp, ride, last, control, station, first, before, SP, IP, EXE_SHA256, STOP)
from unicorn.x86_const import UC_X86_REG_FPCW, UC_X86_REG_ESI, UC_X86_REG_EBP


def initialise():
    u.reg_write(UC_X86_REG_FPCW, 0x27f)
    put(sp, '2I', STOP, 4096)
    u.reg_write(SP, sp)
    u.emu_start(0x4dc860, STOP, count=1000000)
    assert u.reg_read(IP) == STOP


def native(p, a, q, station_flags=0):
    u.mem_write(ride, bytes(0x4000))
    put(0xa14c2c, 'I', ride)
    put(ride + 0x18, 'I', before)
    for offset in (8, 12):
        put(ride + offset, 'I', get(0x46df86))
    put(control, 'I', get(0x46e0ed))
    put(control + 0xb0, 'I', get(0x46e0f7))
    assert get(control) == 4 and math.isclose(get(control + 0xb0, 'f'), -.999, abs_tol=1e-6)
    put(station + 0x18, 'I', control)
    for here, pos, prev, nxt in [(before, p, 0, first), (first, a, before, last), (last, q, first, 0)]:
        put(here + 0x100, 'I', station)
        put(here + 0x4c, '3f', *pos)
        put(here + 0x64, 'II', nxt, prev)
    if station_flags:
        # 00473420 maps the setup argument into the live head flags.
        put(sp + 0x34, 'I', station_flags)
        u.reg_write(SP, sp)
        u.reg_write(UC_X86_REG_ESI, first)
        u.emu_start(0x47376a, 0x4737ba, count=100)
        assert u.reg_read(IP) == 0x4737ba
        assert get(first + 8) & 0xc0000 == (0x80000 if station_flags == 0x274 else 0x40000)
    put(sp, '4I', STOP, first, ride, ride)
    u.reg_write(SP, sp)
    u.emu_start(0x46fdc0, STOP, count=10000)
    assert u.reg_read(IP) == STOP
    if station_flags:
        backward = [get(first + 0x28 + 4*i, 'f') for i in range(3)]
        forward = [get(first + 0x34 + 4*i, 'f') for i in range(3)]
        expected = direction(q, a) if station_flags == 0x274 else direction(a, p)
        assert math.dist(direction((0, 0, 0), backward), expected) < 1e-5
        assert math.dist(direction(forward, (0, 0, 0)), expected) < 1e-5
    u.reg_write(SP, sp)
    u.reg_write(UC_X86_REG_EBP, sp + 0x100)
    u.reg_write(UC_X86_REG_ESI, first)
    u.emu_start(0x46f5ae, 0x46f60c, count=10000)
    assert u.reg_read(IP) == 0x46f60c
    yaw, pitch = get(first + 0xe0, 'f'), get(first + 0xdc, 'f')
    return math.sin(yaw) * math.cos(pitch), -math.sin(pitch), math.cos(yaw) * math.cos(pitch)


def direction(a, b):
    length = math.dist(a, b)
    return [(x - y) / length for x, y in zip(a, b)]


def check(p, a, q):
    v, r = direction(q, a), direction(p, a)
    dot = sum(j*k for j, k in zip(r, v))
    expected = direction(v, r) if -.999 <= dot <= .999 else v
    result = native(p, a, q)
    error = math.dist(result, expected)
    assert error < .00001, (p, a, q, result, expected)
    return error, math.dist(result, direction(q, p))


def check_station():
    # 0046d890 sets bit 0x20, selecting keys 1, 2 and 3 in 00476e10.
    assert bytes(u.mem_read(0x46d890, 3)) == bytes.fromhex('80 ca a0')
    start, end = get(0x476f5d), get(0x476f69)
    assert (start, end) == (0x274, 0x28c)
    # From the Palace model and two external supports. Repeat in four
    # directions so a sign error cannot pass as a parallel station axis.
    markers = [(725, 30.505, 305), (775.2337, 29.17557, 284.99115),
               (800.2337, 29.17557, 284.99078), (825.2337, 29.17557, 284.99078), (865, 52.6774, 305)]
    for _ in range(4):
        p, a, mid, b, q = markers
        for triple, flags, expected in [((p, a, mid), start, direction(mid, a)),
                                        ((mid, b, q), end, direction(b, mid))]:
            assert math.dist(native(*triple, flags), expected) < 1e-5
            assert math.dist(native(*triple), expected) > .1
        markers = [(-z, y, x) for x, y, z in markers]
    # Log Mill's middle marker is above both ends. Test pitch and sign
    # against the on-disk spacing, with arbitrary external neighbours.
    a, mid, b = (-5, 16.537, 25), (30, 25.097, 25), (65, 16.537, 25)
    assert math.dist(native((-45, 20, 45), a, mid, start), direction(mid, a)) < 1e-5
    assert math.dist(native(mid, b, (100, 35, 65), end), direction(b, mid)) < 1e-5
    print('station entry and departure, 4 rotations, 8 unlocked controls, both Log Mill slopes')


if __name__ == '__main__':
    initialise()
    check_station()
    rng = random.Random(137)
    cases = [([rng.uniform(-100, 100) for _ in range(3)] for _ in range(3)) for _ in range(130)]
    results = [check(*case) for case in cases]
    for p, q in [((-30, 0, 0), (0, 0, 60)), ((-30, -40, 0), (30, 0, 0)),
                 ((-10, -40, 0), (0, 0, 60)), ((-30, 0, 0), (60, 0, 0)),
                 ((-30, 0, 0), (30, 0, 30)), ((-10, 0, 0), (30, 1, 0)), ((-10, 0, 0), (-30, 1, 0))]:
        results.append(check(p, (0, 0, 0), q))
        print(p, q, native(p, (0, 0, 0), q))
    print(EXE_SHA256, len(results), 'triples, worst bisector and chord error', *map(max, zip(*results)))
