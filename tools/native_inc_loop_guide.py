"""Controlled x86 proof of the Inc loop guide used to orient the train and rail.

Run with the project's tools and native oracle dependencies on PYTHONPATH.
The raw R1/R2 track records and rest matrices are read from Inc model extracts.
The benchmark does not run the full asset loader, dispatch logic or renderer.
It checks five models, a reversible 30-unit span and the five pairs in Le roi.
"""
from native_inc_coaster_cars import Model, vecmul
from native_path_search_x86_oracle import Native, ROOT, EXE_SHA256, TILES, STACK, STOP
from unicorn.x86_const import (UC_X86_REG_EIP as IP, UC_X86_REG_ESP as SP, UC_X86_REG_EBP as BP,
    UC_X86_REG_ESI as SI, UC_X86_REG_EBX as BX, UC_X86_REG_EDI as DI, UC_X86_REG_FPCW as CW)
import math, struct, hashlib


native = Native()
u = native.uc
u.reg_write(CW, 0x27f)
native.call(0x4dc860, 4096)
sp = STACK+0x8000


def put(a, fmt, *args):u.mem_write(a, struct.pack('<'+fmt, *args))


def rd(a, fmt):return struct.unpack('<'+fmt, u.mem_read(a, struct.calcsize('<'+fmt)))


def run(a, b):
    u.emu_start(a, b, count = 100000)
    assert u.reg_read(IP) == b, hex(u.reg_read(IP))


def call(a, fmt, *args):
    put(sp, 'I'+fmt, STOP, *args)
    u.reg_write(SP, sp)
    run(a, STOP)
# 0046dd6d and 0046dde4 request 0x1013405 for the supports. 004c2f07..
# 0e converts bit 0x1000000 to 0x20000, thus 004c22e3 preserves mode 4.
# R1,R2 are 0046e09b..c9 defaults [0,1,1,0] in these five SAMs.


keys, rot, matrix, world, nd, pp, qq = [TILES+0x400*i for i in range(7)]


class Pylon:

    def __init__(self, name):
        folder, = list((ROOT/'extracted/Data/levels').glob('*/rides/'+name))
        files = {p.name.lower():p for p in folder.iterdir()}
        assert not any('rotateanim' in s.lower() and not s.lstrip().startswith('#') for s in files['coaster.sam'].read_text(encoding = 'latin1').splitlines())
        base, = [i for i in ['loopyl', 'looppylon', 'lppylon'] if i+'.md2' in files]
        m = Model(files[base+'.md2'])
        assert m.read('I', 0x30)[0]&4
        self.mode = m.read('I', 0x30)[0]
        mark, = [m.first+i for i in range(m.markers) if m.read('I', m.table+20*i)[0]&0x400000 and m.read('I', m.table+20*i+4)[0] == 1]
        self.clips = {}
        for k in (1, 2):
            b = files[base+'r'+str(k)+'.md2'].read_bytes()
            integer = lambda o:struct.unpack_from('<I', b, o)[0]
            d = integer(0x98)
            t = integer(d+0x2c)
            idx = integer(t+0x14)
            assert integer(t+4)&8 and integer(t+0x10)&0xffff == 5
            self.clips[idx] = (k, b, t)
        idxs = {m.node(i):i for i in range(m.read('H', 0x42)[0])}
        self.chain = []
        adr = m.node(mark)
        while adr:
            assert len(self.chain) < len(idxs)
            self.chain.append((idxs[adr], m.data[adr+16:adr+80]))
            adr, = m.read('I', adr+4)
        assert all(i in dict(self.chain) for i in self.clips)

    def axes(self, r1, r2):
        chain = []
        for idx, rest in self.chain:
            u.mem_write(matrix, rest)
            if idx in self.clips:
                k, b, t = self.clips[idx]
                data = keys+0x2000
                u.mem_write(data, b)
                for off in (0x1c, 0x34):
                    pos, = rd(data+t+off, 'I')
                    if pos:put(data+t+off, 'I', data+pos)
                put(rot+0x30, 'I', self.mode)
                duration = struct.unpack_from('<I', b, t+12)[0]
                put(qq+0x1c, 'ff', duration, ((r1 if k == 1 else r2)%1)*duration)
                put(sp, '6I', STOP, qq, rot, pp, matrix-16, data+t)
                u.reg_write(SP, sp)
                # Raw key signs and the easing table feed 004e14b0 via 004ddae0.
                run(0x4ddae0, 0x4ddff9)
            chain.append(rd(matrix, '16f'))
        def transform(v):
            for m in chain:v = vecmul(v, m)
            return v[:3]
        return tuple(transform(tuple(float(i == j) for j in range(4))) for i in range(4))


settings, config, ctrl, asset, model, nodes, handles, pos, angles, cell = [TILES+0x8000+0x200*i for i in range(10)]
pts = [TILES+0xa000+0x1000*i for i in range(4)]


def marker_at(n, flag, yaw, f8, x, y, z, axis):
    centre, guide, frame = n+0x300, n+0x400, n+0x500
    put(n+0x90, 'I', n+0x200)
    put(n+0x200, 'III', 1, centre, guide)
    put(n+0x100, 'I', cell)
    put(n+8, 'I', flag)
    put(n+0x4c, '3f', x, y, z)
    put(n+0xec, 'f', yaw)
    put(n+0xf8, 'f', f8)
    put(centre+0x10, 'I', n)
    put(guide+0x10, 'I', n)
    for i in range(3):put(frame+16*i, '3f', *axis[i])
    put(frame+0x30, '3f', x, y, z)
    put(sp+0x100-8, 'I', guide+0x44)
    for r, v in [(SP, sp), (BP, sp+0x100), (BX, centre+0x40), (DI, frame), (SI, n)]:u.reg_write(r, v)
    run(0x46f7e0, 0x46f989)
    for i in range(3):
        g = rd(guide+0x40, '3f')[i]
        assert abs(g-(rd(centre+0x40, '3f')[i]+2*axis[1][i])) < .00002


def install():
    put(0xa183e0, 'I', config)
    put(config+4, 'I', settings)
    put(settings+8, 'f', 1.25)
    put(cell+0x18, 'I', ctrl)
    put(ctrl, 'I', 0x4000)
    put(asset+8, 'I', model)
    put(model+0x28, 'I', nodes)
    put(nodes+4, 'I', handles)
    for a, b in zip(pts, pts[1:]):
        put(a+0x64, 'I', b)
        put(b+0x68, 'I', a)


def curve(a, b, t):
    p, q = a+0x300, b+0x300
    call(0x4814c0, '6If2I', settings, ctrl, p, q, p+0x100, q+0x100, t, pos, angles)
    centre = rd(pos, '3f')
    result = rd(angles, '7f')
    call(0x480d20, 'IIfI', p+0x100, q+0x100, t, pos)
    guide = rd(pos, '3f')
    return centre, guide, result


def stage(a, b):
    # Outer copies only supply adjacent entries to the tangent routine.
    for i, n in enumerate(pts):
        args = a if i < 2 else b
        marker_at(n, *args)
        put(n, 'I', i)
    for n in pts[1:3]:
        put(handles+4, 'I', n+0x500)
        call(0x470ad0, '2I', n, asset)
    return pts[1:3]


def phases(yaw, phase2):
    # 0046e09b R1, R2 initial settings for a loop support.
    user = keys+0x4000
    table = user+0x298
    u.reg_write(SI, user)
    from unicorn.x86_const import UC_X86_REG_EAX as AX
    u.reg_write(AX, 0x3f800000)
    u.reg_write(DI, 0)
    run(0x46e09b, 0x46e0cb)
    assert rd(table, '20f') == (0., 1., 1., 0.)*5
    support = keys+0x5000
    put(support+0xe0, 'f', yaw)
    put(support+0xf8, 'f', phase2)
    u.reg_write(SI, support)
    u.reg_write(BP, sp+0x100)
    u.reg_write(SP, sp)
    run(0x46f689, 0x46f6d4)
    u.reg_write(DI, support)
    u.reg_write(SP, sp)
    run(0x46f1ae, 0x46f1ee)
    put(0xa327a4+42*4, 'I', user)
    put(user+0x10, 'I', user+0x400)
    for slot in [1, 4]:
        put(user+0x400+0x38*slot+0x1c, 'f', 20)
    u.reg_write(SI, table)
    u.reg_write(BX, 42)
    u.reg_write(AX, 0)
    run(0x46f229, 0x46f2c6)
    return tuple(rd(user+0x400+0x38*j+0x20, 'f')[0]/20 for j in (1, 4))




def car_at(point, attitude):
    # Feed the exact output from 004814c0 into the real car placement
    # primitive. No simulation of dispatch, suspension, or segment clock.
    folder = ROOT/'extracted/Data/levels/arabian/rides/kingtut'
    body = Model(folder/'car.MD2')
    car, control, handle, instance, md, context, frame = [TILES+0x10000*i for i in range(1, 8)]
    put(car+4, 'I', control)
    put(car+12, 'I', 43)
    put(0xa327a4+43*4, 'I', handle)
    put(handle+8, 'I', instance)
    put(instance+4, 'I', md)
    root = md+body.root
    u.mem_write(md, body.data)
    put(md+0x78, 'I', root)
    u.reg_write(BP, frame+0x100)
    u.reg_write(SI, car)
    u.reg_write(DI, context)
    put(frame+0x80, '3f', *point)
    put(context+0x78, '7f', *attitude)
    u.reg_write(SP, sp)
    run(0x47fa20, 0x47faba)
    m = rd(root+0x10, '16f')
    assert math.dist(m[12:15], point) < .00001

    def height(v):return vecmul((*v, 1), m)[1]-point[1]
    return -m[5], height(min(body.vertices(), key = lambda v:v[1])), min(map(height, body.seats()))



def royal():
    p = (ROOT/'OGData/Data/my coasters/Le roi.cos').read_bytes()
    assert struct.unpack_from('<I', p, 140)[0] == 3185
    sha = hashlib.sha256(p).hexdigest()
    count, = struct.unpack_from('<I', p, 12964)
    pos = 12968+10*count
    ps = []
    king = Pylon('kingtut')
    for i in range(count):
        f, k, yaw, h, f8, dc, n = struct.unpack_from('<II4fI', p, pos)
        pos += 28+n*4
        if not f&64:continue
        assert not f&0x10000000 and not k
        x, y = struct.unpack_from('<2i', p, 12968+10*i)
        r1, r2 = phases(yaw, f8)
        assert abs(r1-(yaw/math.tau)%1) < 1e-6 and abs(r2-f8) < 1e-6
        axis = king.axes(r1, r2)
        dx, dy, dz = axis[3]
        # Controlled flat ground. Translation of L is from the two lift
        # endpoints, measured in CoasterPylonMotionTests. No scenery, tile
        # foundation, support auto-correction or SAM loading is emulated.
        ps.append((f, r1, r2, 10*x+dx-5, dy+h*(88.798325-18.797915), 10*y+dz-5, axis))
    assert len(ps) == 10
    for i in range(0, len(ps), 2):
        a, b = stage(*ps[i:i+2])
        # Max of 101 samples at equal parameter intervals. Godot instead
        # samples 101 positions at equal baked arc intervals.
        t, p, q, angles_at_max = max(((j*.01, *curve(a, b, j*.01)) for j in range(101)), key = lambda k:k[1][1])
        upside = -math.cos(angles_at_max[2])*math.cos(angles_at_max[3])
        under, hull, seat = car_at(p, angles_at_max)
        assert abs(under-upside) < .002 and under > .4 and seat > 0 and hull > 0, (i, under, upside, hull, seat)
        print('Le roi', i//2+1, 't', round(t, 2), 'P.y Q.y', round(p[1], 5), round(q[1], 5), 'underside.y', round(under, 5), 'hull,seat', round(hull, 5), round(seat, 5))
    print('Le roi.cos sha256', sha)



def main():
    print('Game.exe sha256', EXE_SHA256)
    install()
    e = (1, 0, 0)
    ne = (-1, 0, 0)
    s = (0, 0, 1)
    ns = (0, 0, -1)
    for name, y_offsets in dict(kingtut = (e, ns, ne, s), miner = (ne, ns, ne, ns), power = (s, ne, ns, e),
                               rocket = (ns, ne, ns, ne), apcoast = (ns, ne, ns, ne)).items():
        pylon = Pylon(name)
        for i, expected in enumerate(y_offsets):
            azimuth, rot2 = (i%2)/4, (i//2)/2
            x, y, z, p = pylon.axes(azimuth, rot2)
            assert math.dist(y, expected) < 1e-5 and math.dist(z, (0, 1 if i < 2 else -1, 0)) < 1e-5
        print(name, 'guide Y at (0,0),(.25,0),(0,.5),(.25,.5)', y_offsets)
    king = Pylon('kingtut')
    for r1 in (0, .5):
        for dy in (0, 10, -10):
            a, b = stage((0xc0, r1, 0, 0, 0, 0, king.axes(r1, 0)), (0x40, r1, .5, 30, dy, 0, king.axes(r1, .5)))
            p, q, ang = curve(a, b, .5)
            for o, span in ((0x300, 30), (0x400, 26 if r1 == 0 else 34)):
                lift = .7*math.hypot(span, dy*.7)
                assert abs(rd(a+o+0x50, 'f')[0]-lift) < .00001
                assert abs(rd(b+o+0x38, 'f')[0]-dy-lift) < .00001
            if dy == 0:
                underside = -math.cos(ang[2])*math.cos(ang[3])
                assert abs(p[1]-15.75) < .00001
                assert abs(q[1]-(13.65 if r1 == 0 else 17.85)) < .00001
                assert abs(underside-(1 if r1 == 0 else -1)) < .00001
                print('controlled span 30, R1', r1, 'P.y Q.y underside.y', p[1], q[1], underside)
    assert math.dist(king.axes(0, .05)[1], (.96043055, -.27851963, 0)) < .00001
    assert math.dist(king.axes(.125, 0)[1], (-.7071068, 0, .7071068)) < .00001
    print('controlled marker R1=0, R2=.05', king.axes(0, .05)[1:3])
    print('controlled marker R1=.125, R2=0', king.axes(.125, 0)[1:3])
    royal()



if __name__ == '__main__':main()
