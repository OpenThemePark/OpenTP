#!/usr/bin/env python3
"""SHA-bound original-instruction oracle for the tile edge test (005d7b60) and the path
search (00640c50). Maps are synthetic; every expected value comes from Game.exe code.

Writes source/OpenTP.Simulation.Tests/Fixtures/native-path-search.json. --check compares
without rewriting. Requires the pinned oracle venv (unicorn 2.1.4, pefile 2024.8.26).
"""
from __future__ import annotations

import argparse
import hashlib
import json
import random
import struct
from pathlib import Path

import pefile
from unicorn import Uc, UC_ARCH_X86, UC_MODE_32
from unicorn.x86_const import UC_X86_REG_EAX, UC_X86_REG_ESP

ROOT = Path(__file__).resolve().parents[1]
EXE_SHA256 = '6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7'
OUTPUT = ROOT / 'source/OpenTP.Simulation.Tests/Fixtures/native-path-search.json'
TILES, HOLDER, EXTRA, BUFFER = 0x2000000, 0x2200000, 0x2400000, 0x2700000
STACK, STOP = 0x3000000, 0x300f000
# Tile objects: none, a closed one, an open one, and one reached through a 0x0c descriptor.
OBJECTS = {0: 100, 1: 101, 2: 102, 3: 103}
BLOCKING = (1, 3)
EDGE, SEARCH = 0x5d7b60, 0x640c50


class Native:
    def __init__(self):
        data = (ROOT / 'OGData/Game.exe').read_bytes()
        if hashlib.sha256(data).hexdigest() != EXE_SHA256:
            raise ValueError('Game.exe SHA-256 mismatch')
        pe = pefile.PE(data=data)
        base = pe.OPTIONAL_HEADER.ImageBase
        self.uc = uc = Uc(UC_ARCH_X86, UC_MODE_32)
        uc.mem_map(base, (pe.OPTIONAL_HEADER.SizeOfImage + 0xfff) & ~0xfff)
        for section in pe.sections:
            uc.mem_write(base + section.VirtualAddress, section.get_data())
        for address, size in [(TILES, 0x200000), (HOLDER, 0x1000), (EXTRA, 0x200000),
                              (BUFFER, 0x1000), (STACK, 0x10000)]:
            uc.mem_map(address, size)
        uc.mem_write(0x00aa131c, struct.pack('<I', HOLDER))
        uc.mem_write(HOLDER, struct.pack('<I', TILES))
        uc.mem_write(0x00aa1484, struct.pack('<I', TILES))
        uc.mem_write(0x00ade6b4, struct.pack('<I', EXTRA))
        # Descriptor (type, link) and object (type, open flag) of each tile object.
        for index, kind, link, flag in [(101, 0x0b, 0, 0), (102, 0x0d, 0, 1), (103, 0x0c, 101, 0)]:
            descriptor = EXTRA + 0x11ffd8 + 0x28 * index
            uc.mem_write(descriptor + 8, struct.pack('<I', kind))
            uc.mem_write(descriptor + 0x10, struct.pack('<H', link))
            entity = TILES + 0x120438 + 0x28 * index
            uc.mem_write(entity + 8, struct.pack('<I', 0x10 if kind == 0x0c else kind))
            uc.mem_write(entity + 0xe, bytes((flag,)))

    def set_map(self, tiles):
        """tiles: {(x, y): (type, connections, exit, flags_e, flags_f, word24, object)}."""
        image = bytearray(0x48 * 16385)
        for y in range(128):
            for x in range(128):
                kind, conn, exit_, flags_e, flags_f, word24, thing = tiles.get((x, y), EMPTY)
                at = 0x48 * (y * 128 + x + 1)
                struct.pack_into('<H', image, at, OBJECTS[thing])
                struct.pack_into('<I', image, at + 8, kind)
                image[at + 0xc:at + 0x10] = bytes((conn, exit_, flags_e, flags_f))
                struct.pack_into('<I', image, at + 0x24, word24)
        self.uc.mem_write(TILES + 0x418, bytes(image))

    def call(self, address, *arguments):
        frame = struct.pack('<I', STOP) + b''.join(struct.pack('<I', a & 0xffffffff) for a in arguments)
        esp = STACK + 0x8000
        self.uc.mem_write(esp, frame)
        self.uc.reg_write(UC_X86_REG_ESP, esp)
        self.uc.emu_start(address, STOP, timeout=30_000_000)
        return self.uc.reg_read(UC_X86_REG_EAX)

    def closed(self, x, y, direction, mode):
        return self.call(EDGE, x, y, direction, mode) & 0xff

    def search(self, start, target, mode):
        self.uc.mem_write(BUFFER, bytes(0x400))
        self.uc.mem_write(BUFFER + 2, bytes((*start, *target)))
        if self.call(SEARCH, BUFFER, mode) == 0x70000000:
            return None
        count = self.uc.mem_read(BUFFER, 1)[0]
        return list(self.uc.mem_read(BUFFER + 6, 2 * count))


EMPTY = (0, 0, 0, 0, 0, 0, 0)
TYPES = (0, 0, 0, 1, 1, 1, 2, 3, 3, 4, 5, 7, 8, 9, 10, 0x0b, 0x0c, 0x0d, 0x10, 0x11,
         0x12, 0x19, 0x1e, 0x20)


def random_tile(rng):
    return (rng.choice(TYPES), rng.choice((0, 0x01, 0x04, 0x10, 0x40, 0x55, 0x14, 0x41)),
            rng.choice((0, 1, 4, 0x10, 0x40)), rng.choice((0, 0, 0x40)), rng.choice((0, 0, 4)),
            rng.choice((0, 0, 1)), rng.choice((0, 0, 0, 1, 2, 3)))


def exported(tile):
    return [*tile[:6], tile[6] in BLOCKING]


def edge_cases(native, rng, count=4000):
    cases = []
    while len(cases) < count:
        direction, mode = rng.randrange(4), rng.choice((0, 1, 2, 3))
        source, neighbour = random_tile(rng), random_tile(rng)
        # Mode 2 onto type 9 walks the object chain of the tile, which is not ported.
        if mode == 2 and neighbour[0] == 9:
            continue
        x, y = 20, 20
        dx, dy = ((0, -1), (1, 0), (0, 1), (-1, 0))[direction]
        native.set_map({(x, y): source, (x + dx, y + dy): neighbour})
        cases.append({'from': exported(source), 'to': exported(neighbour), 'direction': direction,
                      'mode': mode, 'closed': native.closed(x, y, direction, mode)})
    return cases


def path_cases(native, rng, count=600):
    """Random blocks in a small window; everything outside it is solid."""
    cases = []
    for _ in range(count):
        mode = rng.choice((0, 1))
        size = rng.choice((6, 10, 16, 24))
        origin = 30
        density = rng.choice((0.05, 0.15, 0.3, 0.4, 0.5))
        floor = 1 if mode == 0 else 0
        rows = []
        for y in range(size):
            rows.append(''.join('#' if rng.random() < density else '.' for _ in range(size)))
        tiles = {}
        for y in range(-1, size + 1):
            for x in range(-1, size + 1):
                solid = not (0 <= x < size and 0 <= y < size) or rows[y][x] == '#'
                tiles[origin + x, origin + y] = (2 if solid else floor, 0, 0, 0, 0, 0, 0)
        free = [(origin + x, origin + y) for y in range(size) for x in range(size) if rows[y][x] == '.']
        if len(free) < 2:
            continue
        native.set_map(tiles)
        for _ in range(4):
            start, target = rng.sample(free, 2)
            path = native.search(start, target, mode)
            cases.append({'mode': mode, 'origin': origin, 'rows': rows,
                          'start': list(start), 'target': list(target), 'path': path})
    return cases


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--check', action='store_true')
    args = parser.parse_args()
    native, rng = Native(), random.Random(20261223)
    corpus = {'executable_sha256': EXE_SHA256,
              'edges': edge_cases(native, rng), 'paths': path_cases(native, rng)}
    text = json.dumps(corpus, separators=(',', ':')) + '\n'
    if args.check:
        if OUTPUT.read_text() != text:
            raise SystemExit('corpus differs from the original code')
    else:
        OUTPUT.write_text(text)
    found = sum(1 for case in corpus['paths'] if case['path'] is not None)
    print(f"edges {len(corpus['edges'])}, paths {len(corpus['paths'])} ({found} found)")


if __name__ == '__main__':
    main()
