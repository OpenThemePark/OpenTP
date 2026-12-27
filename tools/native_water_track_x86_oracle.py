#!/usr/bin/env python3
"""Inc 1160. Execute the real flat track walk, build, opening and one trip on a synthetic map.
Run from tools with the same environment as native_bumper_x86_oracle.py and --check.
"""
import argparse
import json
import struct
from pathlib import Path

from native_bumper_x86_oracle import Bumper, CONFIG, PARKMAP, RIDES, OPEN, BOARD, ADD, TICK, LEAVER
from native_path_search_x86_oracle import EXE_SHA256, EXTRA, STACK
from unicorn.x86_const import UC_X86_REG_EAX, UC_X86_REG_EIP, UC_X86_REG_ESP

OUTPUT = Path(__file__).resolve().parents[1] / 'source/OpenTP.Simulation.Tests/Fixtures/native-water-track.json'
ANCHOR = (20, 20)
UNIT = 0xc00


class Water(Bumper):
    def put(self, address, fmt, *values):
        self.uc.mem_write(address, struct.pack('<' + fmt, *values))

    def station(self, angle):
        # Enter after the original settings lookup. 1160 wateride.sam +0x150..+0x170.
        self.put(CONFIG + 0x150, '9i', -5, -2, 1, 1, 4, 4, 1, 1, -2)
        self.put(0xb17e90, 'HH', 1160, 1 + ANCHOR[0] + 128 * ANCHOR[1])
        esp = STACK + 0x8000
        self.put(esp + 0x28, 'I', angle)
        self.uc.reg_write(UC_X86_REG_EAX, CONFIG)
        self.uc.reg_write(UC_X86_REG_ESP, esp)
        self.uc.emu_start(0x669acf, 0x669c0c, count=200000)
        assert self.uc.reg_read(UC_X86_REG_EIP) == 0x669c0c
        handle = self.uc.reg_read(UC_X86_REG_EAX)
        assert handle == 0xfffffb00
        # 00661168..006611bc. Global edit state followed by both arrow helpers.
        self.put(0x9d6894, '4I', *ANCHOR, *ANCHOR)
        self.put(0x9d678c, 'I', angle)
        heading = self.call(0x66a210, 0x9d6894, 0x9d6898, angle) & 255
        self.put(0xb17ea4, 'B', heading)
        back = self.call(0x66a2b0, 0x9d689c, 0x9d68a0, angle) & 255
        return handle, [self.signed(a) for a in range(0x9d6894, 0x9d68a4, 4)] + [heading, back]

    def cell(self, x, y, mask, direction, station):
        index = 1 + x + 128 * y
        cell = PARKMAP + 0x120438 + index * 40
        self.put(cell, 'H', index)
        self.put(cell + 4, 'IIBBH', 1, 0x12 if station else 0x10, mask, direction, 0)
        self.put(cell + 0x10, 'H', index)
        self.put(EXTRA + (index - 1) * 72 + 0x28, 'H', 1)

    def chain(self, start, link):
        ptr = self.dword(start)
        while ptr:
            yield ptr
            ptr = self.dword(ptr + link)

    def scenario(self, angle, side, gap, trip=True):
        self.reset(22)
        self.uc.mem_write(PARKMAP + 0x120438, bytes(40 * 16385))
        handle, arrows = self.station(angle)
        self.put(0xaa18b0 + 20, 'I', CONFIG + 0x1000)
        self.put(CONFIG + 0x1002, 'B', 3)
        self.put(CONFIG + 0x1030, 'I', handle)
        # 00685a70 refreshes meshes. Connections and travel directions are real map inputs.
        self.stubs[0x685a70] = 0
        heading = arrows[4]
        directions = {1:(0,-1), 4:(1,0), 16:(0,1), 64:(-1,0)}
        dx, dy = directions[heading]
        corner = [(0,0),(1,0),(2,0),(3,0),(3,1),(3,2),(2,2),(1,2),(0,2),(-1,2),(-1,1),(-1,0)]
        points = [(arrows[0] + 2 * ((x-2)*dx - y*side*dy), arrows[1] + 2 * ((x-2)*dy + y*side*dx))
                  for x,y in corner]
        tiles = []
        for i, (x, y) in enumerate(points):
            def towards(pair):
                return next(k for k, (vx,vy) in directions.items() if pair == (x+2*vx,y+2*vy))
            out = towards(points[(i+1) % len(points)])
            mask = out | towards(points[i-1])
            if i != gap:
                self.cell(x, y, mask, out, i < 2)
                tiles.append([x, y, mask])
        complete = self.call(0x66a9e0, 0)
        assert complete == int(gap is None)
        route = {'angle': angle, 'arrows': arrows, 'tiles': tiles, 'complete': complete}
        if not complete:
            return route
        route['spawn'] = [self.signed(RIDES + k) for k in (0x74, 0x78, 0x90, 0x94)]
        sections = []
        for seg in self.chain(RIDES + 0xbc, 0x24):
            x, y = self.signed(seg + 20) // UNIT, self.signed(seg + 24) // UNIT
            cell = PARKMAP + 0x120438 + (1 + x + y*128) * 40
            direction = self.uc.mem_read(cell + 13, 1)[0]
            walls = [[self.signed(a + k) for k in range(0,20,4)] for a in self.chain(seg+28, 20)]
            sections.append([x,y,self.dword(seg+4),direction,walls])
        route['sections'] = sections
        route['buoys'] = [[self.dword(p),self.signed(p+8),self.signed(p+12)]
                          for p in self.chain(RIDES+0xa8, 20)]
        self.call(OPEN, handle)
        assert self.dword(RIDES + 0x50) == 2
        assert self.dword(RIDES + 0xa4) == self.dword(self.dword(RIDES + 0xa8)+20)
        if trip and angle == 0 and side == 1:
            for person in (67,68,69):
                assert self.call(BOARD, handle, person) == 1
            assert self.call(ADD, handle, 0)
            assert self.state()['vehicles'][0][-4:] == [3,69,68,67]
            left = []
            for tick in range(1, 851):
                self.call(TICK)
                person = self.call(LEAVER, handle)
                if person:
                    left.append([tick,person])
            assert left == [[828,67],[829,68],[830,69]], left
            route['leavers'] = left
        return route


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--check', action='store_true')
    args = parser.parse_args()
    native = Water()
    routes = [native.scenario(a,s,g) for a in (0,90,180,270) for s in (1,-1) for g in (None,5)]
    text = json.dumps({'sha256': EXE_SHA256,'anchor': ANCHOR,'routes': routes}, separators=(',',':')) + '\n'
    if args.check:
        assert OUTPUT.read_text() == text
    else:
        OUTPUT.write_text(text)
    print(f'{len(routes)} routes, 8 loops, 8 gaps, 3 actual disembarkations in the native simulation')


if __name__ == '__main__':
    main()
