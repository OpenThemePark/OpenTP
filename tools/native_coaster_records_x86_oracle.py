#!/usr/bin/env python3
"""Reproduce the Inc track records with Game.exe's interpolator and full rating pass.

Uses synthetic rail samples, no ride or park data. The SHA-bound PE loader and pinned
oracle environment are the same as for native_path_search_x86_oracle.py.
"""
import struct
from native_path_search_x86_oracle import Native, EXE_SHA256, TILES, EXTRA, STACK, STOP, BUFFER
from unicorn.x86_const import UC_X86_REG_EAX, UC_X86_REG_EIP, UC_X86_REG_ESP, UC_X86_REG_FPCW


def main():
    print("Game.exe", EXE_SHA256)
    native = Native()
    cpu = native.uc
    track, config, samples = EXTRA, EXTRA + 0x1000, EXTRA + 0x4000
    brace, segment = EXTRA + 0x2000, EXTRA + 0x3000

    def store(addr, val):
        cpu.mem_write(addr, struct.pack("<f" if isinstance(val, float) else "<I", val))

    def read(addr):
        return struct.unpack("<f", cpu.mem_read(addr, 4))[0]

    def run(start, until, *args):
        sp = STACK + 0x8000
        cpu.mem_write(sp, struct.pack("<I" + "I" * len(args), STOP, *args))
        cpu.reg_write(UC_X86_REG_ESP, sp)
        cpu.reg_write(UC_X86_REG_FPCW, 0x37f)
        cpu.emu_start(start, until, count=500000)
        assert cpu.reg_read(UC_X86_REG_EIP) == until

    # One synthetic brace, no banking or vehicles. All speed and height instructions run.
    for offset, val in [(4, config), (0x58, brace), (0x9c, samples), (0xac, 3.)]:
        store(track + offset, val)
    store(brace + 0xfc, 1)
    store(segment + 0x10, brace)

    def measure(ys, setting, trough=False, uphill=1., downhill=1., accel=1.5, friction=.8):
        for offset, val in [(0, 0x100 if trough else 0), (0x24, accel), (0x28, uphill),
                            (0x2c, downhill), (0x44, 5.), (0x48, 9.),
                            (0x4c, 6.), (0x50, 130.), (0x54, friction)]:
            store(config + offset, val)
        for i, y in enumerate(ys):
            point = samples + i * 0x38
            cpu.mem_write(point, bytes(0x38))
            store(point + 4, i * 3.)
            store(point + 8, float(y))
            store(point + 0x2c, segment)
        store(track + 0xa4, len(ys))
        # Stop just before the rebuild notification. Feed the track to its consumer.
        run(0x47e520, 0x47e577, track, setting, 1)
        run(0x47e5c0, STOP, track)
        return read(track + 0x34), read(track + 0x110), read(track + 0x114)

    # 005b7380 follows the object list, the config table and the rail handle.
    entity, definition = TILES + 0x1000, TILES + 0x2000
    slot = 0xaa18b0 + 20
    store(0xaa116c, slot)
    store(slot, entity)
    store(slot + 4, 1)
    store(slot + 8, 0)
    store(entity + 0x16, 3180)
    store(entity + 0x28, 23)
    store(0xa09ac8, definition)
    store(0xa09ac8 + 0x528, 1)
    store(0xa09ac8 + 0x938, 0)
    store(definition, 3180)
    store(0xa14c28, track)
    store(track + 0x10, 23)
    store(0xa028c0, 100)

    def scan(kind=3, track_type=3, can_load=1, edited=1, month=1):
        store(entity, 1 | (kind << 16))
        store(definition + 0x14c, track_type)
        store(entity + 0x7c, can_load)
        cpu.mem_write(entity + 0x3f, bytes((edited, month)))
        speed = native.call(0x5b7380, BUFFER, 0)
        winner = struct.unpack("<H", cpu.mem_read(BUFFER, 2))[0]
        cpu.reg_write(UC_X86_REG_EAX, speed)
        cpu.emu_start(0x606c3e, 0x606c46, count=2)
        pc = cpu.reg_read(UC_X86_REG_EIP)
        assert pc in (0x606c46, 0x606c61)
        return speed, winner, pc == 0x606c46

    for setting, expected in [(0, 6), (60, 80), (75, 99), (76, 100), (90, 117), (100, 130)]:
        values = measure([500, *range(120, 29, -1)], setting)
        result = scan()
        print("drop", setting, values, result)
        assert result == (expected, 1, expected >= 100)
    for key in ("kind", "track_type", "can_load", "edited", "month"):
        result = scan(**{key: 0})
        print("without", key, result)
        assert result == (0, 0, False)
    for case, expected in [([500, 35, 40], 5.), ([0, 20, 10, 5, 33, 7], 60.875),
                           ([20, 10, 30, 11, 700], 40.625)]:
        values = measure(case, 90, uphill=.5, downhill=1.25)
        print("mixed", case, values)
        assert values[2] == expected
    for trough in (False, True):
        values = measure([1, 50, 35, 36, 31, 31.01, 30], 75, trough, accel=.6, friction=.9)
        print("trough", trough, values)
        assert values[2] == (15.659998893737793 if trough else 17.)


if __name__ == "__main__":
    main()
