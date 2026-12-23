#!/usr/bin/env python3
"""SHA-bound original-instruction oracle for the walking of a person: route setup
(0063e3a0), the movement step (0063dd20) with its three forces (avoid_walls 0063c630,
follow_path 0063d060, separation 0063c150) and the tile chains (00637b70). Maps are
synthetic; every expected state comes from Game.exe code.

Writes source/OpenTP.Simulation.Tests/Fixtures/native-walker.json. --check compares
without rewriting; --seed and --output produce other corpora for fuzzing.
"""
from __future__ import annotations

import argparse
import json
import random
import struct
from pathlib import Path

from unicorn import UC_HOOK_CODE
from unicorn.x86_const import UC_X86_REG_ECX, UC_X86_REG_EIP, UC_X86_REG_ESP

from native_path_search_x86_oracle import BUFFER, EXE_SHA256, ROOT, TILES, Native

OUTPUT = ROOT / 'source/OpenTP.Simulation.Tests/Fixtures/native-walker.json'
PEOPLE, PERSON_SIZE, LIST = 0x2800000, 0x400, 0x2900000
MOVER = 0xec
CONSTRUCTORS = {0x63a820: 0xaa0b60, 0x63a8e0: 0xaa0bc0, 0x63a9a0: 0xaa0be8,
                0x63aa60: 0xaa0e70, 0x63ab20: 0xaa0e48, 0x63abe0: 0xaa0b98, 0x63aca0: 0xaa0e18}
REGISTER, MOVER_INIT, ROUTE, STEP, MOVED = 0x63eaa0, 0x63ed10, 0x63e3a0, 0x63dd20, 0x637b70
LOG, PERSONS, SEQUENCE, CHECKPOINT = 0x4d15a0, 0xaa18b0, 0xa9d2e8, 8


class Walker(Native):
    def __init__(self):
        super().__init__()
        uc = self.uc
        uc.mem_map(0, 0x1000)  # FS:[0], the exception chain.
        # In the game the chain heads and object records reached through 00ade6b4 are those
        # of the same map, 0x460 bytes in.
        uc.mem_write(0x00ade6b4, struct.pack('<I', TILES + 0x460))
        uc.mem_map(PEOPLE, 0x10000)
        uc.mem_map(LIST, 0x1000)
        uc.hook_add(UC_HOOK_CODE, self._skip, begin=LOG, end=LOG)
        for constructor, behaviour in CONSTRUCTORS.items():
            self.method(constructor, behaviour)
        uc.mem_write(0xaa0b88, struct.pack('<III', LIST, LIST, LIST + 0x80))
        self.call(REGISTER)

    def _skip(self, uc, address, size, user):
        esp = uc.reg_read(UC_X86_REG_ESP)
        uc.reg_write(UC_X86_REG_EIP, self.dword(esp))
        uc.reg_write(UC_X86_REG_ESP, esp + 4)

    def method(self, address, this, *arguments):
        self.uc.reg_write(UC_X86_REG_ECX, this)
        return self.call(address, *arguments)

    def dword(self, address):
        return struct.unpack('<I', self.uc.mem_read(address, 4))[0]

    def signed(self, address):
        return struct.unpack('<i', self.uc.mem_read(address, 4))[0]

    def word(self, address):
        return struct.unpack('<H', self.uc.mem_read(address, 2))[0]

    def spawn(self, ident, x, y, mode):
        """A visitor (type 1) at a 16.16 position, at the head of its tile chain."""
        person = PEOPLE + PERSON_SIZE * ident
        self.uc.mem_write(person, bytes(PERSON_SIZE))
        self.uc.mem_write(person, struct.pack('<HB', ident, 1))
        self.uc.mem_write(person + 4, struct.pack('<HH', x >> 8 & 0xffff, y >> 8 & 0xffff))
        self.uc.mem_write(PERSONS + 20 * ident, struct.pack('<I', person))
        head = TILES + 0x440 + 0x48 * ((y >> 16) * 128 + (x >> 16) + 1)
        first = self.word(head)
        if first:
            self.uc.mem_write(PEOPLE + PERSON_SIZE * first + 8, struct.pack('<H', ident))
        self.uc.mem_write(person + 0xa, struct.pack('<H', first))
        self.uc.mem_write(head, struct.pack('<H', ident))
        self.method(MOVER_INIT, person + MOVER)
        self.uc.mem_write(person + MOVER + 8, struct.pack('<iiii', x, y, 0, 0))
        self.uc.mem_write(person + MOVER + 0xb4, struct.pack('<I', mode))
        return person

    def route(self, person, x, y):
        self.uc.mem_write(BUFFER + 0x800, struct.pack('<ii', x, y))
        return self.method(ROUTE, person + MOVER, BUFFER + 0x800, 0) & 0xff

    def tick(self, person):
        self.method(STEP, person + MOVER)
        x, y = self.signed(person + MOVER + 8), self.signed(person + MOVER + 0xc)
        self.method(MOVED, person, x >> 8 & 0xffff, y >> 8 & 0xffff)

    def state(self, person):
        m = person + MOVER
        return [self.signed(m + 8), self.signed(m + 0xc), self.signed(m + 0x10), self.signed(m + 0x14),
                self.signed(m + 0x54), self.signed(m + 0x5c), self.uc.mem_read(m + 0x60, 1)[0],
                self.dword(m + 0xb8), self.dword(m + 0xb0), self.signed(m + 0xac)]


def scenario(native, rng):
    size = rng.choice((5, 8, 10, 14))
    origin = 30
    mode = rng.choice((0, 0, 1))
    floor = 1 if mode == 0 else 0
    density = rng.choice((0.0, 0.1, 0.2, 0.3, 0.4))
    rows = [''.join('#' if rng.random() < density else '.' for _ in range(size)) for _ in range(size)]
    tiles = {}
    for y in range(-1, size + 1):
        for x in range(-1, size + 1):
            solid = not (0 <= x < size and 0 <= y < size) or rows[y][x] == '#'
            tiles[origin + x, origin + y] = (2 if solid else floor, 0, 0, 0, 0, 0, 0)
    free = [(origin + x, origin + y) for y in range(size) for x in range(size) if rows[y][x] == '.']
    if len(free) < 2:
        return None
    native.set_map(tiles)
    native.uc.mem_write(SEQUENCE, bytes(4))
    native.uc.mem_write(TILES + 0x460 + 0x1c0000, bytes(0x84 * 8))
    walkers, people = [], []
    crowd = rng.choice((1, 2, 4, 8, 12))
    for ident in range(1, crowd + 1):
        # A shared start tile makes the separation force and its limit of five apply.
        start = rng.choice(free[:3] if crowd > 4 else free)
        target = rng.choice(free)
        x = (start[0] << 16) + rng.randrange(0x3000, 0xd000)
        y = (start[1] << 16) + rng.randrange(0x3000, 0xd000)
        tx, ty = (target[0] << 16) + 0x8000, (target[1] << 16) + 0x8000
        person = native.spawn(ident, x, y, mode)
        people.append(person)
        walkers.append({'x': x, 'y': y, 'tx': tx, 'ty': ty})
    for walker, person in zip(walkers, people):
        walker['routed'] = native.route(person, walker['tx'], walker['ty'])
    ticks = rng.choice((60, 120, 240))
    changes = {}
    if rng.random() < 0.35:
        for _ in range(rng.choice((1, 3))):
            changes[rng.randrange(1, ticks)] = rng.choice(free)
    checkpoints = []
    for tick in range(ticks):
        if tick in changes:
            x, y = changes[tick]
            tiles[x, y] = (2, 0, 0, 0, 0, 0, 0)
            heads = [native.word(TILES + 0x440 + 0x48 * (ty * 128 + tx + 1)) for tx, ty in free]
            native.set_map(tiles)
            for (tx, ty), head in zip(free, heads):
                native.uc.mem_write(TILES + 0x440 + 0x48 * (ty * 128 + tx + 1), struct.pack('<H', head))
            stamp = native.dword(SEQUENCE) + 1
            native.uc.mem_write(TILES + 0x460 + 0x1c0000 + (x >> 4) * 4 + (y >> 4) * 0x84,
                                struct.pack('<I', stamp))
        for person in people:
            native.tick(person)
        if (tick + 1) % CHECKPOINT == 0 or tick + 1 == ticks:
            checkpoints.append([native.state(person) for person in people])
    return {'mode': mode, 'origin': origin, 'rows': rows, 'walkers': walkers, 'ticks': ticks,
            'changes': [[tick, *cell] for tick, cell in sorted(changes.items())],
            'checkpoints': checkpoints}


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--check', action='store_true')
    parser.add_argument('--seed', type=int, default=20261223)
    parser.add_argument('--count', type=int, default=90)
    parser.add_argument('--output', type=Path, default=OUTPUT)
    args = parser.parse_args()
    native, rng = Walker(), random.Random(args.seed)
    scenarios = []
    while len(scenarios) < args.count:
        made = scenario(native, rng)
        if made:
            scenarios.append(made)
    text = json.dumps({'executable_sha256': EXE_SHA256, 'checkpoint': CHECKPOINT, 'scenarios': scenarios},
                      separators=(',', ':')) + '\n'
    if args.check:
        if args.output.read_text() != text:
            raise SystemExit('corpus differs from the original code')
    else:
        args.output.write_text(text)
    print(f'scenarios {len(scenarios)}, {len(text)} bytes')


if __name__ == '__main__':
    main()
