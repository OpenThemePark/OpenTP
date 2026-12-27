#!/usr/bin/env python3
"""Replay Science's type -11 arena in the SHA-pinned Game.exe x86 harness.

Pass the extracted bumper.sam member of vict_hs.wad. The test corpus contains
only observations. --check compares it byte for byte without writing any files.
Uses the same Unicorn and pefile environment as native_bumper_x86_oracle.py.
"""
import argparse
import hashlib
import json
from pathlib import Path
import re
import struct

from native_bumper_x86_oracle import (
    ADD, AREAS, BOARD, Bumper, DEMOLISH, EXE_SHA256, LEAVER, OPEN, RIDES,
    ROOT, SEAT, START, TICK, VEHICLES,
)

OUTPUT = ROOT / 'source/OpenTP.Simulation.Tests/Fixtures/native-bumper-11.json'
# Hash the numeric assignments only, independent of comments and line endings.
SAM_FIELDS_SHA256 = '08e47aa36abfd1ce5d5c4edab44aa1e7389cc2e5f00b440097e8799ff6a9a753'


def settings(path):
    # Also accept an inspection dump that lists bumper.sam before vict_hs.sam.
    data = path.read_bytes().split(b'vict_hs.sam', 1)[0]
    fields = re.findall(rb'^([a-zA-Z0-9.\[\]]+)[ \t]+(-?\d+)', data, re.M)
    normalized = b'\n'.join(k + b'=' + v for k, v in sorted(fields))
    if hashlib.sha256(normalized).hexdigest() != SAM_FIELDS_SHA256:
        raise ValueError('Expected the Science vict_hs.wad bumper.sam numeric fields')
    return {k.decode('ascii'): int(v) for k, v in fields}


class Lake(Bumper):
    def words(self, address, count):
        return list(struct.unpack(f'<{count}i', self.uc.mem_read(address, count * 4)))

    def fill(self, address, words):
        self.uc.mem_write(address, struct.pack(f'<{len(words)}i', *words))

    def configure(self, values):
        # 00694caf reads the already loaded settings from these globals.
        names = ('PositionOverideX', 'PositionOverideY', 'StartX', 'StartY', 'StartRad', 'TotalRad')
        self.fill(0xb8a2cc, [values['Info.' + name] for name in names])
        for table, address, fields in [('ColObjects', 0xb8a2e4, 'X Y Rad'), ('Buoys', 0xb8a5e8, 'X Y')]:
            words = []
            for i in range(64):
                prefix = f'{table}[{i}].'
                if values[prefix + 'X'] == 512:
                    words.append(512)
                    break
                words.extend(values[prefix + field] for field in fields.split())
            else:
                raise ValueError(f'Missing end marker for {table}')
            self.fill(address, words)

    def geometry(self):
        area_count = self.dword(0xb8a294)
        buoy_count = self.dword(0xb8a29c)
        if (area_count, buoy_count) != (8, 12):
            raise ValueError('Unexpected circle or buoy count')

        buoys, node = [], self.dword(RIDES + 0xa8)
        for i in range(buoy_count):
            if not node or self.dword(node + 4) != i:
                raise ValueError('Unexpected buoy order')
            buoys.append(self.words(node + 4, 3))
            node = self.dword(node + 0x14)
        if node:
            raise ValueError('Unexpected buoy tail')

        areas, node = [], self.dword(RIDES + 0xc0)
        for i in reversed(range(area_count)):
            if node != AREAS + 32 * i:
                raise ValueError('Unexpected collision circle order')
            areas.append(i)
            node = self.dword(node + 0x14)
        if node:
            raise ValueError('Unexpected collision circle tail')

        return dict(rideType=-11, speed50=self.words(RIDES + 0x20, 4),
                    position=self.words(RIDES + 0xb4, 2), start=self.words(RIDES + 0x74, 2),
                    startCopy=self.words(RIDES + 0x90, 2),
                    circles=[self.words(AREAS + 32 * i, 5) for i in range(area_count)],
                    circleChain=areas, buoysInPathOrder=buoys, capacity=self.signed(RIDES + 0x64),
                    arrivalRadius=self.signed(RIDES + 0x68), duration=self.signed(RIDES + 4),
                    vehicleRadius=self.signed(RIDES + 8))

    def scenario(self, values, seed, anchor, count):
        self.reset(seed)
        self.configure(values)
        index = self.create(-11, *anchor)
        shape = self.geometry()
        steps, states, changes = [['create', -11, *anchor]], [], []

        def record():
            state = self.state()
            states.append([len(steps), state])
            areas = [(self.dword(VEHICLES + 0xac * row[0] + 0x98) - AREAS) // 32
                     for row in state['vehicles']]
            if not changes or changes[-1][1] != areas:
                changes.append([len(steps), areas])

        def op(name, address, *args):
            result = self.call(address, index, *args, *([0] if name == 'add' else []))
            steps.append([name, 0, *args])
            record()
            return result

        record()
        op('open', OPEN)
        for _ in range(count):
            op('add', ADD)
        for person in range(101, 101 + count):
            op('board', BOARD, person)
            op('seat', SEAT)
        op('start', START)
        for _ in range(151):
            self.call(TICK)
            steps.append(['tick'])
            record()
        exits = [op('leaver', LEAVER) for _ in range(count + 1)]
        if sorted(exits[:-1]) != list(range(101, 101 + count)) or exits[-1] != 0:
            raise ValueError(f'Unexpected passenger releases: {exits}')
        self.call(DEMOLISH, index)
        freed = [self.dword(address) for address in (0xb8a284, 0xb8a28c, 0xb8a294, 0xb8a29c)]
        if any(freed):
            raise ValueError(f'Nonempty pools after removal: {freed}')
        return shape, dict(seed=seed, steps=steps, states=states, areaChanges=changes,
                           leavers=exits, countsAfterRemoval=freed)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--sam', type=Path, required=True, help='local bumper.sam from Science vict_hs.wad')
    parser.add_argument('--output', type=Path, default=OUTPUT)
    parser.add_argument('--check', action='store_true', help='compare without rewriting the corpus')
    args = parser.parse_args()
    if args.output.resolve() in (args.sam.resolve(), (ROOT / 'OGData/Game.exe').resolve()):
        parser.error('Output must differ from the original inputs')
    values = settings(args.sam)
    native = Lake()
    data = dict(exeSha256=EXE_SHA256, source='vict_hs/bumper.sam', scenarios=[],
                scale=[struct.unpack('<f', native.uc.mem_read(a, 4))[0] for a in (0x93f07c, 0x93a238)])
    for seed, anchor, count in [(22, (0x3000, 0x4000), 1), (493, (0x30000, 0x30000), 4)]:
        shape, sample = native.scenario(values, seed, anchor, count)
        if 'geometry' in data and data['geometry'] != shape:
            raise ValueError('World geometry changed with the placement anchor')
        data['geometry'] = shape
        data['scenarios'].append(sample)
    corpus = (json.dumps(data, separators=(',', ':')) + '\n').encode('ascii')
    if args.check:
        if args.output.read_bytes() != corpus:
            raise SystemExit('Corpus differs from the original x86 observations')
    else:
        args.output.write_bytes(corpus)
    states = sum(len(s['states']) for s in data['scenarios'])
    print(f'2 scenarios, {states} states, SHA-256 {hashlib.sha256(corpus).hexdigest()}')


if __name__ == '__main__':
    main()
