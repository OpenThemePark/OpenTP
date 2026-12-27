#!/usr/bin/env python3
"""Inc 5/6/7 from Game.exe with synthetic park records and shipped SAM values.
Uses the same pinned environment as native_advisor_staffing_x86.py.
Only the SAM binding allocations and unused Windows SYSTEMTIME conversion are
substituted. Clock arithmetic, staff and ride scans and all scores run natively.
"""
import json
import struct
from unicorn import UC_HOOK_CODE
from unicorn.x86_const import (UC_X86_REG_EAX as A, UC_X86_REG_EIP as IP,
                              UC_X86_REG_ECX as C, UC_X86_REG_ESP as SP)
from native_advisor_staffing_x86 import (
    u, sp, settings, put, get, bind, key, park, score, EXTRA, TILES, ROOT, EXE_SHA256,
)

ELAPSED = 0xbfcc4c
LAST = 0xad42d4
TURN = TILES + 0x1eab40
STATS = EXTRA + 0x50000


def sam(path):
    out = {}
    for line in (ROOT / 'OGData/Data' / path).read_text('latin1').splitlines():
        fields = line.split('#')[0].split()
        if len(fields) >= 2:
            out[fields[0]] = fields[1]
    return out


def configure():
    bind()
    raw = sam('Advisor/Advisor.sam')
    for index, group, offset in ((52, 54, 0x210), (53, 54, 0x214), (56, 57, 0x218),
                                 (59, 61, 0x21c), (60, 61, 0x220), (825, 827, 0x7bc)):
        target = get(EXTRA + 12 * index)
        assert target == settings + offset
        put(target, int(raw[key(group) + '.' + key(index)]))
    for table in (0x9e8eb4, 0x9e8ee8, 0x9e8f0c, 0x9e8f58, 0x9e8f6c, 0x9e8f98):
        while get(table):
            assert get(table) not in (5, 6, 7)
            table += 4

    def alloc(cpu, pc, size, arg):
        top = cpu.reg_read(SP)
        assert get(top) == 0x418f9a and get(top + 4) == 588 * 12
        cpu.reg_write(A, EXTRA)
        cpu.reg_write(SP, top + 4)
        cpu.reg_write(IP, get(top))

    hook = u.hook_add(UC_HOOK_CODE, alloc, begin=0x7cbb70, end=0x7cbb70)
    u.reg_write(SP, sp)
    u.emu_start(0x41b320, 0x419108, count=250000)
    assert u.reg_read(IP) == 0x419108
    u.hook_del(hook)
    for index, expected in ((583, b'Minutes'), (584, b'FirstHour')):
        name = bytes(u.mem_read(0x9966c0 + 60 * index + 4, 32)).split(b'\0')[0]
        assert name == expected
    assert get(EXTRA + 12 * 583) == 0xa034d4
    put(0xa034d4, int(sam('levels/Standard.sam')['FirstHour.Minutes']))
    assert get(0xa034d4) == 120
    assert bytes(u.mem_read(0x9e94fc, 15)) == b'mFirstHourTime\0'
    assert get(0x74e125) == get(0x74eb70) == ELAPSED


def clock():
    observations = []
    for seconds, last, before in ((0, 0, 0), (0, 0, 3), (7199, 7199, 28798),
                                  (7199, 7199, 28799), (7200, 7200, 0), (7201, 0, 125),
                                  (7202, 31, 126), (0xffffffff, 7, 0xffffffff)):
        put(ELAPSED, seconds)
        put(LAST, last)
        put(TURN, before)
        u.reg_write(SP, sp)
        u.reg_write(C, TILES)
        u.emu_start(0x649450, 0x649485, count=100)
        assert u.reg_read(IP) == 0x649485
        actual = get(ELAPSED)
        group = ((before + 1) & 0xffffffff) >> 2
        assert get(LAST) == group and actual == (seconds + int(last != group)) & 0xffffffff
        early = score(0x650890) & 255
        assert early == int(actual // 60 < 120)
        observations.append([seconds, last, before, actual, group, early])
    return observations


def unused_system_time(cpu, pc, size, arg):
    # 00608a42 always supplies eight null calendar field pointers on these paths.
    top = cpu.reg_read(SP)
    assert get(top) == 0x608a47 and all(get(top + i * 4) == 0 for i in range(2, 10))
    cpu.reg_write(SP, top + 40)
    cpu.reg_write(IP, get(top))


def case(conditions, broken=0, mechanics=0, seconds=7200, since=692, selected=0,
         enabled=1, active=1, candidate=1, closed=0):
    park(4, 0, 0, 0, closed)
    put(0xb20024, selected)
    put(settings + 0x28, enabled)
    put(ELAPSED, seconds)
    put(TILES + 31 * 32, candidate)
    put(TILES + 31 * 32 + 0x11, active, 'B')
    put(TILES + 31 * 32 + 0x12, 1, 'B')  # an active candidate held by the cursor
    put(TILES + 0x1eab54, 100, 'H')
    put(0xaa18b0 + 100 * 20, STATS)
    put(TILES + 0x428 + 28, 15000)
    put(TURN, 1000)
    u.reg_write(C, STATS)
    u.reg_write(SP, sp)
    u.emu_start(0x5af1b0, 0x5af1f1, count=1000)
    assert u.reg_read(IP) == 0x5af1f1
    assert struct.unpack('<Q', u.mem_read(STATS + 0x22860, 8))[0] == 1000 * 3750 * 10000000
    put(TURN, 1000 + since)
    # Include two broken, badly worn non-rides. Neither may affect the scores.
    all_entries = [(3, 0, wear, i < broken) for i, wear in enumerate(conditions)]
    all_entries += [(3, 1, 0, 1), (3, 2, 0, 1)] + [(4, 0, 0, 0)] * mechanics
    put(TILES + 0x1eab88, 1, 'H')
    for i, (role, category, wear, status) in enumerate(all_entries, 1):
        item = 0xaa18b0 + 20 * i
        at = EXTRA + 0x20000 + i * 0x300
        put(item, at)
        put(item + 4, i)
        put(item + 8, item + 20 if i < len(all_entries) else 0)
        put(at, i, 'H')
        put(at + 2, role, 'B')
        put(at + 3, 0, 'B')
        put(at + 0x14, i + 1 if i < len(conditions) + 2 else 0, 'H')
        put(at + 0x16, 1100 + category, 'H')
        put(at + 0x54, wear, 'f')
        put(at + 0xa0, status)
    scores = [score(address) for address in (0x71c6b0, 0x71c780, 0x71c820)]
    expected = [0, 0, 0]
    if seconds >= 7200 and active and candidate == 1:
        if not mechanics:
            expected[1] = 10 * broken
            if enabled and not selected:
                expected[0] = 5 * sum(i < broken or (int(w) & 255) < 25 for i, w in enumerate(conditions))
        if enabled and not selected and since >= 692:
            expected[2] = 10 * max(0, len(conditions) - 4 * mechanics)
    assert scores == expected, (conditions, broken, scores, expected)
    return scores


def samples():
    # 00708bf0 initializes two SP IDs per cue. Execute the assignments,
    # leaving out the separate 00636f70 calls configuring animation selection.
    for begin, end in ((0x7091ef, 0x709215), (0x709253, 0x709279), (0x7092b6, 0x7092e0),
                       (0x70931c, 0x709373), (0x7093bf, 0x7093e5), (0x709422, 0x70943c),
                       (0x709484, 0x7094a5), (0x7094e3, 0x709504)):
        u.reg_write(SP, sp)
        u.emu_start(begin, end, count=100)
        assert u.reg_read(IP) == end
    numbers = set()
    for i in range(9):
        entry = 0xbef3b0 + i * 32
        assert get(entry) == 14 + i
        speech = get(entry + 4)
        assert speech == get(entry + 8) == (13 + i if i < 6 else 14 + i)
        numbers.add('SP_%04d' % speech)
    found = {}
    with (ROOT / "OGData/Data/global/Speech/speechHD.SDT").open("rb") as f:
        n = struct.unpack("<I", f.read(4))[0]
        for offset in struct.unpack("<%dI" % n, f.read(4*n)):
            f.seek(offset)
            _, size, raw = struct.unpack("<2I16s", f.read(24))
            name = raw.split(b"\0")[0].decode("ascii", "ignore").split(".")[0].upper()
            if name in numbers and size:
                found[name] = size
    assert set(found) == numbers
    return found


def main():
    configure()
    times = clock()
    u.hook_add(UC_HOOK_CODE, unused_system_time, begin=0x7d91e0, end=0x7d91e0)
    states = []
    for variant in ({}, {'seconds': 7199}, {'seconds': 7200}, {'closed': 1}, {'selected': 1},
                    {'enabled': 0}, {'active': 0}, {'candidate': 0}, {'since': 691},
                    {'since': 692}, {'mechanics': 1}, {'mechanics': 2}):
        states.append([variant, case([80, 5, 24.99, 25, 30, 99], 2, **variant)])
    for values in ([24.999, 25], [0, 1, 2], [25, 26, 27], [100] * 5):
        states.append([values, case(values)])
    print(json.dumps(dict(sha256=EXE_SHA256, clock=times, scores=states, speech=samples())))


if __name__ == '__main__':
    main()
