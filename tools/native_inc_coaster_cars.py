#!/usr/bin/env python3
"""Inc suspended cars. Run python3 tools/native_inc_coaster_cars.py from the project root.

Requires the existing native oracle environment, OGData/Game.exe, the three Inc
park extractions under extracted/Data/levels and the original .cos files.
The track point, yaw and pitch are inputs. Game.exe writes the output transform
into the real MD2 root. No game, profile, save or generated file is opened for writing.
"""
import math
import re
import struct

from unicorn.x86_const import (
    UC_X86_REG_EBX as BX, UC_X86_REG_EBP as BP, UC_X86_REG_ESI as SI,
    UC_X86_REG_EDI as DI, UC_X86_REG_ESP as SP, UC_X86_REG_EIP as IP, UC_X86_REG_FPCW as CW,
)
from native_path_search_x86_oracle import Native, ROOT, STACK, TILES, EXE_SHA256


def vecmul(v, m):
    return tuple(sum(v[k] * m[4*k+j] for k in range(4)) for j in range(4))


class Model:
    """Raw MD2 model. In particular use the root at +78, not the first mesh."""
    def __init__(self, path):
        self.data = path.read_bytes()
        self.meshes, self.first, self.markers = self.read('3H', 0x44)
        self.mesh_list, self.nodes, self.root, self.table = self.read('4I', 0x70)

    def read(self, fmt, offset):
        return struct.unpack_from('<' + fmt, self.data, offset)

    def node(self, i):
        if i < self.meshes:
            return self.mesh_list + 160*i
        return self.nodes + 88*(i - self.meshes)

    def point(self, i, v):
        at = self.node(i)
        seen = set()
        while at:
            assert at not in seen
            seen.add(at)
            v = vecmul(v, self.read('16f', at+16))
            at, = self.read('I', at+4)
        assert self.root in seen
        return v[:3]

    def vertices(self):
        for i in range(self.meshes):
            count, = self.read('H', self.node(i)+88)
            vertices, = self.read('I', self.node(i)+96)
            for j in range(count):
                at = vertices + 48*(j//4) + 4*(j%4)
                yield self.point(i, (*self.read('f12xf12xf', at), 1))

    def seats(self):
        for i in range(self.markers):
            flags, number = self.read('2I', self.table+20*i)
            if flags & 0xb1 == 0xb1 and number > 0:
                yield self.point(self.first+i, (0, 0, 0, 1))


def fields(path):
    text = path.read_text(encoding="latin-1")
    return {k.lower(): v.strip('"') for k, v in re.findall(r'(?m)^([a-zA-Z][^ \t\n\r]*)[ \t]+(\S+)', text)}


def main():
    native = Native()
    uc = native.uc

    def put(at, fmt, *values):
        uc.mem_write(at, struct.pack('<' + fmt, *values))

    def get(at, fmt):
        return struct.unpack('<' + fmt, uc.mem_read(at, struct.calcsize('<'+fmt)))

    def run(start, end):
        uc.reg_write(SP, STACK+0x8000)
        uc.emu_start(start, end, count=10000)
        assert uc.reg_read(IP) == end

    car, control, sam, context, handle, instance, md, frame = [TILES + 0x10000*i for i in range(8)]
    uc.reg_write(CW, 0x27f)
    native.call(0x4dc860, 4096)  # sine/cosine tables
    put(car+4, 'I', control)
    put(car+12, 'I', 42)
    put(0xa327a4+42*4, 'I', handle)
    put(handle+8, 'I', instance)
    put(instance+4, 'I', md)
    assert bytes(uc.mem_read(0x993b5c, 8)) == b'fYOffset'
    assert bytes(uc.mem_read(0x9941b0, 19)) == b'bIsSuspendedCoaster'
    levels = ROOT / 'extracted/Data/levels'
    tested = {}
    placements = 0
    worst = 0.
    for folder in sorted(levels.glob('*/rides/*')):
        if not folder.is_dir():
            continue
        files = {f.name.lower(): f for f in folder.iterdir()}
        if 'coaster.sam' not in files:
            continue
        spec = fields(files['coaster.sam'])
        if spec.get('scoastertype.bissuspendedcoaster') != '1':
            continue
        ride = int(fields(files[folder.name.lower()+'.sam'])['info.id'])
        assert ride not in tested
        tested[ride] = folder.name
        assert int(spec['straintype.uimaxcars']) == 4
        for position in ('front', 'centre', 'rear'):
            assert int(spec['straintype.ui'+position+'cartypeindex']) == 0
        # The rendered-geometry check measures the section on the U=0 edge.
        assert [float(spec['ascrosssectionpoints1[0].f'+k]) for k in 'xyu'] == [0, -.4, 0]
        offset = float(spec.get('ascartypes[0].fyoffset', 0))
        assert offset == 0
        model = Model(files[spec['ascartypes[0].pcmeshfilename'].lower()+'.md2'])
        assert len(model.data) < 0x10000
        assert model.read('3f', model.root+0x40) == (0, 0, 0)
        heights = [v[1] for v in model.vertices()]
        seats = list(model.seats())
        low, high = min(heights), max(heights)
        assert low < 0 < high and seats and all(low < v[1] < 0 for v in seats)
        root = md + model.root
        uc.mem_write(md, model.data)
        put(md+0x78, 'I', root)
        for dy in (offset, 2.5):  # nonzero control exercises the rotated offset branch
            put(sam+8, '4f', .5, .5, dy, 0)
            uc.reg_write(BP, sam)
            uc.reg_write(BX, control+8)
            run(0x46d03a, 0x46d062)
            assert get(control+0x18, 'f') == (dy,)
            for yaw in (0, math.pi/2, math.pi, 3*math.pi/2):
                for pitch in (0, math.pi/2, math.pi, 3*math.pi/2):
                    uc.reg_write(BP, frame+0x100)
                    uc.reg_write(SI, car)
                    uc.reg_write(DI, context)
                    point = (132, 27, -59)
                    put(frame+0x80, '3f', *point)
                    put(context+0x78, '4f', 0, yaw, pitch, 0)
                    run(0x47fa20, 0x47faba)  # Includes 0047ffb0
                    m = get(root+0x10, '16f')
                    sy, cy = math.sin(yaw), math.cos(yaw)
                    sp, cp = math.sin(pitch), math.cos(pitch)
                    up = (sy*sp, cp, cy*sp)
                    forward = (sy*cp, -sp, cy*cp)
                    target = tuple(a + dy*b for a, b in zip(point, up))
                    error = max(math.dist(m[12:15], target), math.dist(m[4:7], up),
                                math.dist(m[8:11], forward))
                    assert error < .0001, (ride, dy, yaw, pitch, error)
                    worst = max(worst, error)
                    if dy == 0 and pitch in (0, math.pi):
                        for seat in seats:
                            delta = vecmul((*seat, 1), m)[1] - point[1]
                            assert delta < 0 if pitch == 0 else delta > 0
                    placements += 1
        print(ride, folder.name, 'local Y', round(low, 6), round(high, 6),
              'seats', [round(p[1], 6) for p in seats])
    assert tested == {3185: 'kingtut', 4208: 'miner', 4500: 'power'}
    designs, loops = 0, 0
    for source in (ROOT / 'OGData/Data').glob('*[Cc]oasters/*.cos'):
        data = source.read_bytes()
        if struct.unpack_from('<i', data, 140)[0] not in tested:
            continue
        designs += 1
        n, = struct.unpack_from('<I', data, 12964)
        at = 12968 + 10*n
        for _ in range(n):
            flags, links = struct.unpack_from('<I20xI', data, at)
            loops += int(flags & 0xc0 == 0xc0)
            at += 28 + 4*links
    assert (placements, designs, loops) == (96, 7, 15)
    print(EXE_SHA256, placements, 'native placements, maximum error', worst,
          designs, 'designs,', loops, 'loops')


if __name__ == '__main__':
    main()
