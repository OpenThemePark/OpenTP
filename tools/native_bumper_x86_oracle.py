#!/usr/bin/env python3
"""SHA-bound original-instruction oracle for the arena vehicle rides (bumper boats and cars):
creation (00694be0), the BUMP calls and the simulation tick (00696770). Every expected state
comes from Game.exe code; only sound, animation and model calls are stubbed.

Writes source/OpenTP.Simulation.Tests/Fixtures/native-bumper.json. --check compares without
rewriting; --seed and --output produce other corpora for fuzzing.
"""
from __future__ import annotations

import argparse
import json
import random
import struct
from pathlib import Path

from unicorn import UC_HOOK_CODE
from unicorn.x86_const import UC_X86_REG_EAX, UC_X86_REG_EIP, UC_X86_REG_ESP

from native_path_search_x86_oracle import EXE_SHA256, ROOT, Native

OUTPUT = ROOT / 'source/OpenTP.Simulation.Tests/Fixtures/native-bumper.json'
HEAP, PARKMAP, CONFIG, ASSET = 0x4000000, 0x4200000, 0x4500000, 0x4510000
RIDES, VEHICLES, AREAS, BUOYS, SEGMENTS, LINKS = (HEAP, HEAP + 0x4000, HEAP + 0x10000,
                                                  HEAP + 0x20000, HEAP + 0x28000, HEAP + 0x32000)
CREATE, OPEN, CLOSE, START, KILL_ALL, ADD, SEAT = 0x694be0, 0x693810, 0x693a20, 0x6940b0, 0x693b90, 0x69a3f0, 0x69a140
BOARD, LEAVER, REMOVE, BREAK, FIX, WEAR, SPEED, DURATION = (0x69b370, 0x69b450, 0x69b720, 0x693cf0, 0x693f20,
                                                            0x693c60, 0x694370, 0x694260)
TICK, DEMOLISH, SINE, FREE_LINKS = 0x696770, 0x6948d0, 0x6931c0, 0x693230
# Calls left out, with the bytes of arguments they pop themselves (0 for cdecl).
STUBS = {
    0x4d15a0: 0, 0x4d15c0: 0,  # logs
    0x43c700: 4,  # ride settings: CONFIG
    0x4c3710: 0, 0x4c46f0: 0,  # model made and freed
    0x49a3d0: 0, 0x49a700: 0, 0x49a820: 0,  # model nodes
    0x4df5d0: 0, 0x4df610: 0, 0x4e09a0: 0, 0x4e09f0: 0,  # animation
    0x65bd10: 0, 0x65b6e0: 0, 0x659270: 0, 0x659300: 0, 0x652d00: 0, 0x4d14b0: 0x10,  # sound, effects
    0x696d90: 0,  # the sounds of a tick
}


class Bumper(Native):
    def __init__(self):
        super().__init__()
        uc = self.uc
        for address in (HEAP, PARKMAP, CONFIG):
            uc.mem_map(address, 0x200000 if address != CONFIG else 0x20000)
        uc.hook_add(UC_HOOK_CODE, self._stub)
        self.stubs = {self._resolve(a): pop for a, pop in STUBS.items()}
        # The settings, and no seat or emitter node on any model.
        self.results = {self._resolve(0x43c700): CONFIG, self._resolve(0x49a3d0): 0xffffffff}
        uc.mem_write(CONFIG + 0x610, struct.pack('<8I', *range(1, 9)))
        uc.mem_write(0xa327a4, struct.pack('<64I', *[ASSET] * 64))
        self.reset(0)

    def _resolve(self, address):
        """The body behind an incremental-link thunk."""
        code = bytes(self.uc.mem_read(address, 5))
        return address + 5 + struct.unpack('<i', code[1:])[0] if code[0] == 0xe9 else address

    def _stub(self, uc, address, size, user):
        pop = self.stubs.get(address) if hasattr(self, 'stubs') else None
        if pop is None:
            return
        esp = uc.reg_read(UC_X86_REG_ESP)
        uc.reg_write(UC_X86_REG_EAX, self.results.get(address, 0))
        uc.reg_write(UC_X86_REG_EIP, struct.unpack('<I', uc.mem_read(esp, 4))[0])
        uc.reg_write(UC_X86_REG_ESP, esp + 4 + pop)

    def dword(self, address):
        return struct.unpack('<I', self.uc.mem_read(address, 4))[0]

    def signed(self, address):
        return struct.unpack('<i', self.uc.mem_read(address, 4))[0]

    def reset(self, seed):
        uc = self.uc
        uc.mem_write(HEAP, bytes(0x40000))
        # Magic, tick, the pools and their counts.
        uc.mem_write(0xb8a278, struct.pack('<15I', 0x4a454647, 0, RIDES, 0, VEHICLES, 0, AREAS, 0,
                                           BUOYS, 0, SEGMENTS, 0, LINKS, 0, 1))
        # A model with an empty root matrix, read for sound positions.
        for at, to in ((ASSET + 8, ASSET + 0x100), (ASSET + 0x104, ASSET + 0x200), (ASSET + 0x278, ASSET + 0x300)):
            uc.mem_write(at, struct.pack('<I', to))
        self.call(SINE)
        self.call(FREE_LINKS)
        uc.mem_write(0x00aa1484, struct.pack('<I', PARKMAP))
        uc.mem_write(PARKMAP + 0x1eab3c, struct.pack('<I', seed))

    def seed(self):
        return self.dword(PARKMAP + 0x1eab3c)

    def create(self, kind, x, y):
        return self.call(CREATE, kind, x, y, 0, 0, 0)

    def state(self):
        rides, vehicles = [], []
        for i in range(8):
            at = RIDES + 0xd0 * i
            if self.signed(at):
                rides.append([i, self.signed(at + 0x50), self.signed(at + 0x54), self.dword(at + 0x5c),
                              self.dword(at + 0x60)])
        for slot in range(64):
            at = VEHICLES + 0xac * slot
            flags = self.dword(at)
            if not flags & 1:
                continue
            # 0x200000 only paces the bump sounds, which are not ported.
            riders, node = [], self.dword(at + 0x30)
            while node:
                riders.append(self.dword(node))
                node = self.dword(node + 0x10)
            vehicles.append([slot, flags & ~0x200000] +
                            [self.signed(at + 4 * i) for i in
                             (0xd, 0xe, 0xf, 0x10, 0x13, 0x14, 0x15, 0x22)] + [len(riders), *riders])
        return {'seed': self.seed(), 'rides': rides, 'vehicles': vehicles}


def scenario(native, rng, every=10):
    seed = rng.getrandbits(32)
    native.reset(seed)
    steps, states = [], []
    kinds = []
    for i in range(rng.choice((1, 1, 1, 2, 3))):
        kind = rng.choice((-6, -6, -1, -3, -14, -15))
        # Apart, or near enough for the arenas to overlap.
        x, y = 0x3000 * 10 + i * rng.choice((0x2000, 0x8000)), 0x3000 * 10
        kinds.append(native.create(kind, x, y))
        steps.append(['create', kind, x, y])
    person = 100

    def act(name, ride, *arguments):
        calls = {'open': OPEN, 'close': CLOSE, 'start': START, 'killall': KILL_ALL, 'add': ADD, 'seat': SEAT,
                 'board': BOARD, 'leaver': LEAVER, 'removevehicle': REMOVE, 'break': BREAK, 'fix': FIX,
                 'wear': WEAR, 'speed': SPEED, 'duration': DURATION}
        extra = {'add': [0], 'removevehicle': [1]}.get(name, [])
        native.call(calls[name], kinds[ride], *arguments, *extra)
        steps.append([name, ride, *arguments])

    for ride in range(len(kinds)):
        act('open', ride)
        if rng.random() < 0.7:
            act('speed', ride, rng.choice((0, 25, 50, 80, 100)))
        for _ in range(rng.choice((1, 3, 5, 8))):
            act('add', ride)

    for round_ in range(rng.choice((2, 3))):
        for ride in range(len(kinds)):
            for _ in range(rng.choice((0, 2, 5))):
                person += 1
                act('board', ride, person)
                act('seat', ride)
            act('duration', ride, rng.choice((40, 150, 300)))
            act('start', ride)
        for tick in range(rng.choice((200, 350, 500))):
            native.call(TICK)
            steps.append(['tick'])
            roll = rng.random()
            ride = rng.randrange(len(kinds))
            if roll < 0.004:
                act(rng.choice(('break', 'fix', 'wear')), ride)
            elif roll < 0.012:
                act('leaver', ride)
            elif roll < 0.016:
                person += 1
                act('board', ride, person)
                act(rng.choice(('seat', 'add')), ride)
            elif roll < 0.018:
                act('removevehicle', ride)
            elif roll < 0.0185:
                act(rng.choice(('close', 'killall', 'open')), ride)
            if tick % every == every - 1:
                states.append([len(steps), native.state()])
    states.append([len(steps), native.state()])
    return {'seed': seed, 'steps': steps, 'states': states}


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--check', action='store_true')
    parser.add_argument('--seed', type=int, default=20261223)
    parser.add_argument('--count', type=int, default=24)
    parser.add_argument('--every', type=int, default=10, help='ticks between checkpoints')
    parser.add_argument('--output', type=Path, default=OUTPUT)
    args = parser.parse_args()
    native, rng = Bumper(), random.Random(args.seed)
    scenarios = [scenario(native, rng, args.every) for _ in range(args.count)]
    text = json.dumps({'executable_sha256': EXE_SHA256, 'scenarios': scenarios}, separators=(',', ':')) + '\n'
    if args.check:
        if args.output.read_text() != text:
            raise SystemExit('corpus differs from the original code')
    else:
        args.output.write_text(text)
    print(f'scenarios {len(scenarios)}, {len(text)} bytes')


if __name__ == '__main__':
    main()
