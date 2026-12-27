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
        assert branch(address, yes, no) == (no if kind in (-4,-7,-9,-10) else yes)
    u.reg_write(AX, definition)
    u.reg_write(SI, entry)
    put(definition, 0)
    branch(0x54b980, 0x54b9a1)
    assert word(definition) == (0 if kind in (-4,-7,-9,-10) else 0x80)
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
            previous = direction == 1 or (direction == 64 and obj in (3500, 4500, 4501))
            expected = {(x + (i-previous)*dx, y + (i-previous)*dy)
                        for x in range(2) for y in range(2) for i in range(2)}
            assert plus == expected, (obj, direction, parent, plus, expected)


from native_world_track_surfaces import sample, turn, intersection

def road(name,raw,n,faces):
    data[name]=raw
    # Native 00450ea0 transforms the relocated vertices before mode 2 calls
    # 00451290. A tagged surface with flags & 4 stops on its first hit.
    for yaw in range(0,360,90):
        assert load(name,yaw)==([n],2,0.)
        first=struct.unpack_from('<H',raw,0x46)[0]
        attrs=struct.unpack_from('<I',raw,0x7c)[0]
        flags=struct.unpack_from('<I',raw,attrs+20*(n-first))[0]
        assert flags==0x0f
        node=struct.unpack_from('<I',raw,0x70)[0]+160*n
        assert struct.unpack_from('<H',raw,node+0x5c)[0]==faces
        at=struct.unpack_from('<I',raw,node+0x70)[0]
        assert all(struct.unpack_from('<H',raw,at+8*j)[0]&0x8000 for j in range(faces))
        worst=0
        for i in range(-6,7):
            for j in range(40):
                x,z=20+i+.131,j+.479
                if name=='gokarts':x,z=z,x
                native=sample(*turn(x,z,yaw))
                expected=sample_grid[name][i,j]
                worst=max(worst,abs(native-expected))
                assert abs(native-expected)<.01,(name,yaw,x,z,native,expected)
        print(name,yaw,520,'samples, maximum error',worst)

assert check_dispatch(-4)==check_dispatch(-7)
def station(park):
    files=dict(assets(park,'rides','gokarts'))
    script=files['gokarts.rse']
    words=struct.unpack_from('<%dI' % struct.unpack_from('<I', script, 48)[0], script, 52)
    calls=[words[i+1:i+3] for i,op in enumerate(words) if op&0x80ffffff==0x80000036]
    return files,calls
original,base=station('jungle')
files,calls=station('hallow')
meta=sam(files['gokarts.sam'])
assert int(meta['Info.Id'])==2150 and int(meta['Bumper.BumperType'])==-7
assert int(meta['Bumper.WhichTrackType'])==1 and offsets(meta)==[(-2,1),(1,4),(4,1),(1,-2)]
assert calls==base[:8]+[(4,0)]+base[8:] and len(calls)==18
for name in ('gk_trckb','gk_trckb2','gk_trcks'):
    surface(name,files[name+'.md2'],5.)
models={'gokarts':files['gokarts.md2']}
for name,item in [('chopper',2500),('firepit',2501)]:
    extra=dict(assets('hallow','upgrades',name))
    fields=sam(extra[name+'.sam'])
    assert int(fields['Info.Id'])==item and int(fields['AddOn.UpgradesId'])==2150 and int(fields['AddOn.UpgradeType'])==1
    assert len(re.findall(rb'(?m)^\*\+\+\*\s*$',extra[name+'.sam']))==4
    attachment(item,offsets(fields))
    models[name]=extra[name+'.md2']
# These three World tags are direct children of an identity root.
# Decode the packed positions and each MD2 transform in asset coordinates.
def faces_in_file(b,node,count):
    vertices=struct.unpack_from('<I',b,node+0x60)[0]
    table=struct.unpack_from('<I',b,node+0x94)[0]
    at=struct.unpack_from('<I',b,node+0x70)[0]
    matrix=struct.unpack_from('<16f',b,node+0x10)
    root=struct.unpack_from('<I',b,node+4)[0]
    parents=[]
    while root:
        parents.append(struct.unpack_from('<16f',b,root+0x10))
        assert len(parents)<32
        root=struct.unpack_from('<I',b,root+4)[0]
    def apply(m,v):
        return tuple(sum(m[4*k+j]*t for k,t in enumerate((*v,1.))) for j in range(3))
    def vertex(tex):
        i=struct.unpack_from('<H',b,table+tex*2)[0]
        offset=vertices+48*(i//4)+4*(i%4)
        local=tuple(struct.unpack_from('<f',b,offset+k*16)[0] for k in range(3))
        point=apply(matrix,local)
        for parent in parents:
            point=apply(parent,point)
        return point
    for j in range(count):
        flags,p,q,r=struct.unpack_from('<4H',b,at+8*j)
        assert flags&0x8000
        yield vertex(p),vertex(q),vertex(r)

sample_grid={}
for name,n,count in [('gokarts',8,43),('chopper',6,43),('firepit',2,100)]:
    b=models[name]
    node=struct.unpack_from('<I',b,0x70)[0]+160*n
    triangles=list(faces_in_file(b,node,count))
    groups=struct.unpack_from('<H',b,node+0x5a)[0]
    table=struct.unpack_from('<I',b,node+0x6c)[0]
    order=[struct.unpack_from('<HH',b,table+i*16+4) for i in range(groups)]
    triangles=[triangles[index] for base,size in order for index in range(base,base+size)]
    assert len(triangles)==count
    def signed(f):
        (x,y,z),(x1,y1,z1),(x2,y2,z2)=f
        return (x1-x)*(z2-z)-(z1-z)*(x2-x)
    triangles=[f for f in triangles if signed(f)<0]
    grid=sample_grid[name]={}
    for i in range(-6,7):
        for j in range(40):
            x,z=20+i+.131,j+.479
            if name=='gokarts':x,z=z,x
            grid[i,j]=next((h for face in triangles if (h:=intersection([face],x,z)) > -100),-100)
    road(name,models[name],n,count)
    if name=='firepit':
        assert load(name,0)==([2],2,0.)
        ground=sample(20.3,19.5)
        top=intersection(triangles,20.3,19.5)
        assert abs(ground-8.019118)<.001 and abs(top-9.37185)<.001
        print('Firepit, first vs highest',ground,top)
print('CryptKarts: 18 RSE BUMP commands, 32 attachment orientations, 6240 probes')
