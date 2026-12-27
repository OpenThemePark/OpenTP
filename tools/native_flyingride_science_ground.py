#!/usr/bin/env python3
"""Replay Inc 006b4df0 -> 004a8760 -> 004a8430 against Science's shipped corner grid.

The surface table is deliberately empty. This isolates the native no-owner branch,
not the set of occupied cells in any given park. No patched functions or callbacks.
"""
import hashlib
import struct
from pathlib import Path
from native_path_search_x86_oracle import Native, EXE_SHA256, TILES, EXTRA, STACK, STOP
from unicorn.x86_const import (UC_X86_REG_EAX, UC_X86_REG_EBP, UC_X86_REG_EIP,
                               UC_X86_REG_ESP, UC_X86_REG_FPCW)


def main(path, station):
    native = Native()
    u = native.uc
    data = path.read_bytes()
    print("Game.exe", EXE_SHA256)
    print("base.MD2", hashlib.sha256(data).hexdigest())

    def put(addr, *values):
        u.mem_write(addr, struct.pack("<" + "I" * len(values), *values))

    def read(offset):
        return struct.unpack_from("<I", data, offset)[0]

    grid = read(0x6c)
    corners = read(grid + 0x28)
    flags = read(grid + 0x2c)
    sx, sz, width, depth = struct.unpack_from("<ffII", data, grid + 0x10)
    assert (sx, sz, width, depth) == (10., 10., 96, 85)
    assert len(data) < 0x200000
    u.mem_write(EXTRA, data)
    put(0xa2b1e4, EXTRA)
    put(EXTRA + 0x6c, EXTRA + grid)
    put(EXTRA + grid + 0x28, EXTRA + corners, EXTRA + flags)
    # 006b4df0 accepts the in-bounds grid. No active islands or surface models.
    u.mem_write(TILES, bytes(0x200000))
    put(0xaa1484, TILES)
    put(0x9d94b4, width * 3000, 0, depth * 3000, 0)
    put(0xa2abe4, width)
    put(0xa2ac44, depth)
    u.mem_write(0xb8ec28, bytes(99 * 4))
    u.reg_write(UC_X86_REG_FPCW, 0x027f)
    sp = STACK + 0x8000
    observed = bytearray()
    for z in range(depth):
        for x in range(width):
            put(sp, STOP, x * 3000 + 1500, z * 3000 + 1500)
            u.reg_write(UC_X86_REG_ESP, sp)
            u.emu_start(0x6b4df0, STOP, count=5000)
            assert u.reg_read(UC_X86_REG_EIP) == STOP, hex(u.reg_read(UC_X86_REG_EIP))
            cost = u.reg_read(UC_X86_REG_EAX)
            height = struct.unpack_from("<f", data, corners + 4 * (z * (width + 1) + x))[0]
            assert cost == (int(height) * 300 & 0xffffffff), (x, z, height, cost)
            observed += struct.pack("<I", cost)
    print(width * depth, "cell costs, row-major SHA256", hashlib.sha256(observed).hexdigest())

    # Original TOUR 1, just after the operand read up to CreateIsland. Real MD2
    # marker directory, controlled runtime matrices only (not park placement).
    model = station.read_bytes()
    print("tourride.MD2", hashlib.sha256(model).hexdigest())
    assert len(model) < 0x200000
    u.mem_write(EXTRA, model)
    put(EXTRA + 0x7c, EXTRA + struct.unpack_from("<I", model, 0x7c)[0])
    ctx, owner, wrapper = TILES, TILES + 0x1000, TILES + 0x2000
    instance, parts, matrix = TILES + 0x3000, TILES + 0x4000, TILES + 0x5000
    put(ctx + 8, 6)
    put(ctx + 0xac, 19)
    put(ctx + 0xc8, 39)
    put(0xa327a4 + 39 * 4, owner)
    put(owner + 8, wrapper)
    put(wrapper + 4, EXTRA)
    put(wrapper + 0x10, 90)
    put(wrapper + 0x28, instance)
    put(instance + 4, parts)
    part = native.call(0x49a3d0, owner, 0x800, 99)
    assert part == 5, part
    u.mem_write(matrix + 0x30, struct.pack("<fff", 200.9, 3.9, 200.9))
    for pointer, expected in ((matrix, (60000, 900, 60000)), (0, (0, 0, 0))):
        put(parts + part * 20 + 4, pointer)
        u.reg_write(UC_X86_REG_EBP, ctx)
        u.reg_write(UC_X86_REG_EAX, 0)
        u.reg_write(UC_X86_REG_ESP, sp)
        u.emu_start(0x6a948b, 0x6a9548, count=5000)
        assert u.reg_read(UC_X86_REG_EIP) == 0x6a9548
        args = struct.unpack("<7I", u.mem_read(u.reg_read(UC_X86_REG_ESP), 28))
        assert args == (19, 6, *expected, 1024, 0), args
        print("station part", part, "synthetic matrix" if pointer else "null matrix", args)


if __name__ == "__main__":
    import argparse
    parser = argparse.ArgumentParser()
    parser.add_argument("--base", type=Path, default=Path("extracted/Data/levels/science/terrain/base.MD2"))
    parser.add_argument("--station", type=Path, default=Path("extracted/Data/levels/science/rides/tourride/tourride.MD2"))
    args = parser.parse_args()
    main(args.base, args.station)
