"""Inc. Run with tools and the pinned oracle modules in PYTHONPATH.

Unicorn runs Game.exe against relocated Inc MD2 data and an 8x8 z ramp.
Only the allocation between plate selection and conformation is supplied here.
Vertex bytes on visible descendants must remain unmodified.
"""
import os
import re
import struct
from pathlib import Path
from unicorn.x86_const import UC_X86_REG_EDI as DI, UC_X86_REG_EBX as BX
from native_loop_loft import EXTRA, IP, SP, STOP, asset, control, get, model, put, sp, u

project = Path(os.environ.get("P", Path(__file__).resolve().parents[1]))
source, copy = EXTRA + 0x10000, EXTRA + 0x40000
terrain, shape, entry, tgrid, corners, idx = [EXTRA + i * 0x1000 for i in range(0x70, 0x76)]


def run(address, end):
    u.emu_start(address, end, count=100000)
    assert u.reg_read(IP) == end, hex(u.reg_read(IP))


def test_pylon(path):
    raw = path.read_bytes()
    assert len(raw) < 0x30000
    for addr in [source, copy]:
        u.mem_write(addr, raw)
        for offset in [0x70, 0x74, 0x78, 0x7c]:
            if get(addr + offset):
                put(addr + offset, 'I', addr + get(addr + offset))
        count = get(addr + 0x44, 'H')
        for j in range(get(addr + 0x42, 'H')):
            node = get(addr + 0x70) + 160*j if j < count else get(addr + 0x74) + 88*(j-count)
            for field in [4, 8, 12] + ([0x60] if j < count else []):
                if get(node + field):
                    put(node + field, 'I', addr + get(node + field))
    put(copy + 0x9c, 'I', source)
    u.mem_write(model, bytes(0x100))
    put(asset + 8, 'I', model)
    put(model + 4, 'I', copy)
    put(terrain + 0x6c, 'I', tgrid)
    put(shape + 8, 'I', 4)
    put(tgrid + 0x10, '2f2I', 10., 10., 8, 8)
    put(tgrid + 0x28, 'I', corners)
    put(corners, '81f', *(float(i//9) for i in range(81)))
    put(0xa10238, 'B', 1)
    put(sp, '6I', STOP, asset, terrain, shape, 1, 1)
    u.reg_write(SP, sp)
    run(0x4cf450, 0x4cf72a)
    plate = get(copy + 0x78)
    assert get(model + 0x2c) == plate == get(copy + 0x70)
    assert get(model + 0xc, 'H') == 4
    indices = bytes(u.mem_read(u.reg_read(SP) + 0x78, 8))
    assert sorted(struct.unpack('<4H', indices)) == list(range(4))
    u.mem_write(idx, indices)
    put(model + 8, 'I', entry)
    put(entry + 0x14, 'I', idx)

    # Higher levels hide the plate. The lowest level re-enables it.
    u.reg_write(DI, asset)
    u.reg_write(BX, control)
    put(control, 'I', 0)
    run(0x471b16, 0x471b87)
    assert get(plate) & 0x10
    run(0x471b54, 0x471b6a)
    assert not get(plate) & 0x10

    def descendants():
        for i in range(1, count):
            mesh = plate + i * 160
            vertices = get(mesh + 0x58, 'H')
            if vertices:
                yield bytes(u.mem_read(get(mesh + 0x60), ((vertices + 3)//4)*48))

    before = list(descendants())
    assert before
    put(plate + 0x40, '3f', 30., 3.5, 30.)
    put(sp, 'III f I', STOP, model, terrain, 3.5, 0)
    u.reg_write(SP, sp)
    run(0x4ce470, STOP)
    assert before == list(descendants())
    values = get(plate + 0x60)
    for i in range(4):
        y, z = [get(values + 4*i + 16*j, 'f') for j in (1, 2)]
        assert abs(y - (.5 if z > 5 else -.5)) < .001, (path, i, y, z)


if __name__ == '__main__':
    tested = 0
    for park in ('science', 'water', 'arabian'):
        for folder in sorted((project / 'extracted/Data/levels' / park / 'rides').iterdir()):
            if not folder.is_dir():
                continue
            files = {f.name.lower(): f for f in folder.iterdir()}
            if 'coaster.sam' not in files or folder.name.lower() + '.sam' not in files:
                continue
            sam = files['coaster.sam'].read_text(encoding='latin-1')
            for name in re.findall(r'(?im)^\s*asPylonControls\[[01]\]\.pcMeshFilename\s+"([^"]+)"', sam):
                test_pylon(files[name.lower() + '.md2'])
                tested += 1
    assert tested == 33, tested
    print('INC_PYLON_GROUND', tested, 'models, four corners per plate, unchanged descendants')
