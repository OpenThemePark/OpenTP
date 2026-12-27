"""tp.exe and original World WADs, no game launch. Set E to the PC executable.
Verify the remaining kart templates, supplemental model ranges, scripts,
attachment footprints and the actual height caller (including MD2 +0xa0).
"""
import re
import struct
from native_world_cryptkart import (u, stack, SP, IP, assets, station, faces_in_file, load, data,
    check_dispatch, offsets, attachment, sam, surface, turn, intersection)
from native_world_track_surfaces import mem


def caller(x, z):
    # 00546750 calls 004511a0. Unlike the inner 00451290, this includes
    # the MD2 +a0 bias even when the object has a tagged mesh.
    u.mem_write(stack, struct.pack('<IffI', mem+0x41000, x, z, mem+0x41020))
    u.reg_write(SP, stack)
    u.emu_start(0x4511a0, mem+0x41000, count=100000)
    assert u.reg_read(IP) == mem+0x41000
    return struct.unpack('<f', u.mem_read(mem+0x41020, 4))[0]


def marked(md, index):
    # Same packed MD2 layout as CryptKarts, but the jump bridge is a
    # child of a road node, and the two vertical caps cannot support a car.
    node = struct.unpack_from('<I', md, 0x70)[0]+160*index
    count = struct.unpack_from('<H', md, node+0x5c)[0]
    groups = struct.unpack_from('<H', md, node+0x5a)[0]
    table = struct.unpack_from('<I', md, node+0x6c)[0]
    faces = list(faces_in_file(md, node, count))
    for k in range(groups):
        start, size = struct.unpack_from('<HH', md, table+16*k+4)
        for face in faces[start:start+size]:
            (x, _, z), (x1, _, z1), (x2, _, z2) = face
            if (x1-x)*(z2-z)-(z1-z)*(x2-x) < 0:
                yield face


def road(name, raw, tags, bias):
    faces = [f for tag in tags for f in marked(raw, tag)]
    data[name] = raw
    max_error, misses = 0, 0
    for yaw in range(0, 360, 90):
        got, mode, delta = load(name, yaw)
        assert got == tags and mode == 2 and abs(delta-bias) < 1e-6
        for i in range(-6, 7):
            for j in range(40):
                x, z = 20+i+.131, j+.479
                if name == 'gokarts':
                    x, z = z, x
                native = caller(*turn(x, z, yaw))
                h = next((y for f in faces if (y := intersection([f], x, z)) > -100), -100)
                # Record raw misses too. These are not physical road heights.
                if h == -100:
                    misses += 1
                error = abs(native-h-bias)
                assert error < .01, (name, yaw, i, j, native, h, bias)
                max_error = max(max_error, error)
    print(name, '2080 PC probes, misses', misses, 'max error', max_error)


baseline = struct.unpack('<51I', check_dispatch(-4))
for park, parent, kind, count, height, extras in [
    ('fantasy', 4150, -10, 1, 5.005, [('beejump', 4500, 750), ('honeypot', 4501, 900)]),
    ('space', 3150, -9, 4, 5., [('teleport', 3500, 1250)]),
]:
    template = struct.unpack('<51I', check_dispatch(kind))
    assert template == baseline[:4]+(1, count)+baseline[6:]
    files, calls = station(park)
    values = sam(files['gokarts.sam'])
    assert tuple(int(values[k]) for k in ('Info.Id', 'Bumper.WhichTrackType', 'Bumper.BumperType')) == (parent, 1, kind)
    assert offsets(values) == [(-2,1), (1,4), (4,1), (1,-2)]
    names = re.findall(rb'(?mi)^SupplementalMeshes\[\d+\]\.FileName\s+"([^"]+)"', files['gokarts.sam'])
    assert names == [b'gk_shadow.md2', b'gk_blue.md2', b'gk_green.md2', b'gk_orange.md2', b'gk_purple.md2'][:count+1]
    assert all(n.decode() in files for n in names)
    assert [op for op, val in calls[:17]] == [5,7,5,10,10,7,1,4,14,3,5,10,6,2,7,8,8]
    assert calls[17:] == ([(17,1), (17,0)] if kind == -9 else [])
    for piece in ('gk_trcks', 'gk_trckb', 'gk_trckb2'):
        surface(piece, files[piece+'.md2'], height)
    if kind == -9:
        road('gokarts', files['gokarts.md2'], [10], 0.)
    else:
        surface('gokarts', files['gokarts.md2'], height)
    for name, item, price in extras:
        part = dict(assets(park, 'upgrades', name))
        spec = sam(part[name+'.sam'])
        assert (int(spec['Info.Id']), int(spec['AddOn.UpgradesId']), int(spec['AddOn.UpgradeType'])) == (item, parent, 1)
        assert re.search(rb'(?mi)^Upgrades\[0\]\.CostOfUpgrade\s+'+str(price).encode()+rb'\b', part[name+'.sam'])
        assert len(re.findall(rb'(?m)^\*\+\+\*\s*$', part[name+'.sam'])) == 4
        attachment(item, offsets(spec))
        raw = part[name+'.md2']
        if item == 4501:
            surface(name, raw, height)
        elif item == 4500:
            road(name, raw, [8, 9, 10, 11, 12], height)
        else:
            road(name, raw, [6], 0.)
    print(park, parent, 'base=1 count=', count, 'commands=', len(calls))
print('Space Racers and Bumble Buggies: 48 attachment orientations, 6240 road probes')
