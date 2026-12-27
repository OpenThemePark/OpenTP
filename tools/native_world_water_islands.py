"""Retail tp.exe and its data, E as for native_world_track_surfaces.
No game launch. Real templates, dispatch, SAM adjustments, RSE and MD2.
The station parity input is synthetic, as in native_world_jungle_addons.
"""
import os
import re
import struct
from pathlib import Path
from native_world_addons import (u, definition, entry, stack, put, word, branch,
                                 AX, BP, DI, SI, SP, IP)
from unicorn.x86_const import UC_X86_REG_EBX as BX
from native_world_track_surfaces import refpack, load, data

levels = Path(os.environ["E"]).parent / 'data/levels'


def assets(park, folder, name):
    wad = next(p for p in (levels / park / folder).iterdir() if p.name.lower() == name + '.wad').read_bytes()
    for i in range(struct.unpack_from('<I', wad, 72)[0]):
        _, no, nl, offset, size, comp, *_ = struct.unpack_from('<10I', wad, 88+i*40)
        file = wad[no:no+nl].rstrip(bytes(1)).decode('latin1').lower()
        if not file.endswith(('.md2', '.rse', '.sam')):
            continue
        chunk = wad[offset:offset+size]
        yield file, refpack(chunk) if comp == 4 else chunk


def sam(source):
    return dict(re.findall(r'(?im)^([a-z0-9._]+)\s+(-?\d+)\b', source.decode('latin1')))


def offsets(fields):
    return [(int(fields['Bumper.'+d+'XAdjust']), int(fields['Bumper.'+d+'YAdjust']))
            for d in ('North', 'East', 'South', 'West')]


def surface(name, md2, height):
    data[name] = md2
    for angle in range(0, 360, 90):
        tags, mode, actual = load(name, angle)
        assert not tags and mode == 1 and abs(actual-height) < 1e-6, (name, tags, mode, actual)


def check_dispatch(kind):
    put(stack + 0x1c, kind & 0xffffffff)
    u.reg_write(BX, entry)
    u.reg_write(SP, stack)
    u.emu_start(0x5458f9, 0x54591d, count=100)
    assert u.reg_read(IP) == 0x54591d and word(entry) == kind & 0xffffffff
    template = bytes(u.mem_read(entry+4, 0xcc))
    for address, yes, no in ((0x549701, 0x549715, 0x54978a), (0x549abf, 0x549ad3, 0x549b45)):
        u.reg_write(AX, kind & 0xffffffff)
        assert branch(address, yes, no) == (no if kind == -4 else yes)
    u.reg_write(AX, definition)
    u.reg_write(SI, entry)
    put(definition, 0)
    branch(0x54b980, 0x54b9a1)
    assert word(definition) == (0 if kind == -4 else 0x80)
    return template


def attachment(obj, settings):
    put(definition + 0x18, entry)
    put(entry, 4)
    put(entry + 4, 4)
    for i, (x, y) in enumerate(settings):
        put(definition + 0xa4 + 8*i, x & 0xffffffff)
        put(definition + 0xa8 + 8*i, y & 0xffffffff)
    for k, (dx, dy) in enumerate([(0, -2), (2, 0), (0, 2), (-2, 0)]):
        direction = 1 << (2*k)
        u.reg_write(AX, direction)
        u.reg_write(SP, stack)
        u.emu_start(0x5237bd, 0x5237f4, count=20)
        angle = u.reg_read(AX)
        assert angle == (-90*k) % 360
        for parent in range(0, 360, 90):
            put(0x8186a4, 40 + (parent in [90, 180]))
            put(0x8186a8, 40 + (parent in [0, 90]))
            put(0x8186ac, entry + 0x100)
            put(entry + 0x110, parent)
            u.reg_write(BP, definition)
            u.reg_write(AX, angle)
            u.emu_start(0x523804, 0x5238dd, count=64)
            assert u.reg_read(IP) == 0x5238dd
            put(stack + 0x80, word(0x8186a4))
            put(stack + 0x84, word(0x8186a8))
            put(stack + 0x8c, angle)
            put(stack + 0x90, 1)
            u.reg_write(DI, 0xffffffff)
            u.reg_write(AX, definition)
            u.emu_start(0x528af7, 0x528ce1, count=300)
            assert u.reg_read(IP) == 0x528ce1
            ax, ay = u.reg_read(DI) - 40, u.reg_read(SI) - 40
            plus = set()
            for col in (1, 2):
                for row in range(4):
                    x, y = col, row
                    for _ in range(k):
                        x, y = -y, x
                    plus.add((ax + x, ay + y))
            previous = direction == 1 or (direction == 64 and obj != 2502)
            expected = {(x + (i-previous)*dx, y + (i-previous)*dy)
                        for x in range(2) for y in range(2) for i in range(2)}
            assert plus == expected, (obj, direction, parent, plus, expected)


template = check_dispatch(-5)
assert check_dispatch(-4) != template
commands = None
for park, parent, kind, station, road, item, name in [
    ('jungle', 1160, -5, 3.254, 3.254, 1502, 'watertun'),
    ('hallow', 2160, -8, 3.254, 3.254, 2502, 'ogre'),
    ('space', 3160, -12, 4.072, 4.161, 3501, 'meteor'),
    ('fantasy', 4160, -13, 3.254, 3.254, None, None),
]:
    ride = dict(assets(park, 'rides', 'wateride'))
    meta = sam(ride['wateride.sam'])
    assert int(meta['Info.Id']) == parent and int(meta['Bumper.BumperType']) == kind
    assert int(meta['Bumper.WhichTrackType']) == 2 and 'wr_ring.md2' in ride
    assert offsets(meta) == [(-2, 1), (1, 4), (4, 1), (1, -2)]
    assert check_dispatch(kind) == template
    script = ride['wateride.rse']
    words = struct.unpack_from('<%dI' % struct.unpack_from('<I', script, 48)[0], script, 52)
    calls = [words[i+1:i+3] for i, op in enumerate(words) if op & 0x80ffffff == 0x80000036]
    if commands is None:
        commands = calls
    assert len(calls) == 20 and calls == commands
    for stem in ('wateride', 'wr_trcks', 'wr_trckb', 'wr_trckb2'):
        surface(stem, ride[stem + '.md2'], station if stem == 'wateride' else road)
    if name:
        extra = dict(assets(park, 'upgrades', name))
        params = sam(extra[name + '.sam'])
        assert int(params['Info.Id']) == item and int(params['AddOn.UpgradesId']) == parent
        assert int(params['AddOn.UpgradeType']) == 1
        assert len(re.findall(rb'(?m)^\*\+\+\*\s*$', extra[name + '.sam'])) == 4
        attachment(item, offsets(params))
        surface(name, extra[name + '.md2'], road)
    print('WATER_ISLAND', park, parent, kind, len(calls), station, road, item)
print('4 equal templates excluding ID, 20 BUMP calls each, 19 MD2 models, 48 attachment rotations')
