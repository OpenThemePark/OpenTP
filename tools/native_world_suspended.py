"""Compare the two World suspended trains against the supplied French PC binary.
TP points to the player installation. PYTHONPATH needs tools/ and the oracle venv.
Rail point and Euler angles are inputs. Synthetic instances, real car, real
rotation, real root writes. This check does not simulate track dynamics.
"""
import math
import re
import struct
from native_world_land import u, put, run, root, S, SP, IP, sha
from native_world_land_surface import refpack
from native_inc_coaster_cars import Model, vecmul
from unicorn.x86_const import (UC_X86_REG_EBP as BP, UC_X86_REG_ESI as SI, UC_X86_REG_EBX as BX,
                               UC_X86_REG_EDI as DI, UC_X86_REG_FPCW as CW)


class Payload:
    def __init__(self, data):
        self.data = data

    def read_bytes(self):
        return self.data


def files(wad):
    raw = wad.read_bytes()
    for i in range(struct.unpack_from('<I', raw, 72)[0]):
        _, at, size, off, count, kind, *_ = struct.unpack_from('<10I', raw, 88 + 40*i)
        name = raw[at:at+size].rstrip(bytes(1)).decode('latin1').lower()
        if name.endswith(('.md2', '.sam')):
            data = raw[off:off+count]
            yield name, refpack(data) if kind == 4 else data


def fields(data):
    return {k.lower(): v.strip('"') for k, v in
            re.findall(r'(?m)^([a-zA-Z][^ \t\n\r]*)[ \t]+(\S+)', data.decode('latin1'))}


def write(addr, fmt, *values):
    u.mem_write(addr, struct.pack('<'+fmt, *values))


def read(addr, fmt):
    return struct.unpack('<'+fmt, u.mem_read(addr, struct.calcsize('<'+fmt)))


def stage(start, end):
    u.reg_write(SP, S)
    u.emu_start(start, end, count=10000)
    assert u.reg_read(IP) == end


def main():
    print('tp.exe', sha)
    u.reg_write(CW, 0x27f)
    run(0x4708d0, 4096)
    car, control, balance, context, handle, instance, md, frame = [0x1400000 + j*0x10000 for j in range(8)]
    put(car+4, control)
    put(car+12, 42)
    put(0x7a4610+4*42, handle)
    put(handle+8, instance)
    put(instance+4, md)
    roles, cases, worst = set(), 0, 0
    for wad in sorted((root/'data/levels').glob('*/rides/*')):
        if wad.suffix.lower() != '.wad':
            continue
        members = dict(files(wad))
        spec = fields(members.get('coaster.sam', b''))
        if spec.get('scoastertype.bissuspendedcoaster') != '1':
            continue
        ride = int(fields(members[wad.stem.lower()+'.sam'])['info.id'])
        assert ride not in roles
        roles.add(ride)
        for part in ('front', 'centre', 'rear'):
            assert int(spec['straintype.ui'+part+'cartypeindex']) == 0
        offset = float(spec.get('ascartypes[0].fyoffset', 0))
        assert offset == 0
        name = spec['ascartypes[0].pcmeshfilename'].lower() + '.md2'
        model = Model(Payload(members[name]))
        saved = model.data
        assert len(saved) < 0x10000
        origin = model.read('3f', model.root+0x40)
        assert (model.root == model.mesh_list) == (ride == 3180)
        assert (origin == (0,0,0)) == (ride == 1190)
        # Compare in car-local coordinates. Only the root's matrix is replaced.
        model.data = saved[:model.root+16] + struct.pack('<16f', *(float(i%5==0) for i in range(16))) + saved[model.root+80:]
        seats = list(model.seats())
        vertices = list(model.vertices())
        bounds = [tuple(map(f, zip(*vertices))) for f in (min,max)]
        assert bounds[0][1] < 0 < bounds[1][1] and all(s[1] < 0 for s in seats)
        assert len(seats) == {1190:2,3180:6}[ride]
        print(ride, name, 'cars', spec['straintype.uimaxcars'], 'root', origin, 'bounds', bounds, 'seatY', seats[0][1])
        for dy in (offset, 2.5):
            write(balance+8, '4f', .5, .5, dy, 0)
            u.reg_write(BP, balance)
            u.reg_write(BX, control+8)
            stage(0x42f272,0x42f29a)
            assert read(control+0x18,'f') == (dy,)
            angles = (0, math.pi/2, math.pi, 3*math.pi/2)
            for yaw in angles:
                for pitch in angles:
                    for bank in angles:
                        u.mem_write(md,saved)
                        where = md + model.root
                        put(md+0x78,where)
                        u.reg_write(BP,frame+0x100)
                        u.reg_write(SI,car)
                        u.reg_write(DI,context)
                        point = (135,27,84)
                        write(frame+0x80,'3f',*point)
                        write(context+0x78,'4f',0,yaw,pitch,bank)
                        stage(0x43d624,0x43d6be)
                        matrix = read(where+0x10,'16f')
                        sy,cy = math.sin(yaw),math.cos(yaw)
                        sp,cp = math.sin(pitch),math.cos(pitch)
                        sb,cb = math.sin(bank),math.cos(bank)
                        up = (-sb*cy+cb*sp*sy,cb*cp,sb*sy+cb*sp*cy)
                        forward = (sy*cp,-sp,cy*cp)
                        target = tuple(a + dy*b for a,b in zip(point,up))
                        error = max(math.dist(matrix[12:15],target),math.dist(matrix[4:7],up),math.dist(matrix[8:11],forward))
                        assert error < .0001,(ride,dy,yaw,pitch,bank,error)
                        for seat in seats:
                            disp = [a-b for a,b in zip(vecmul((*seat,1),matrix),target)]
                            projected = sum(a*b for a,b in zip(disp,up))
                            assert abs(projected-seat[1]) < .0001
                        worst = max(worst,error)
                        cases += 1
    assert roles == {1190,3180} and cases == 256
    print('WORLD_SUSPENDED_OK',cases,'max_error',worst)


if __name__ == '__main__':
    main()
