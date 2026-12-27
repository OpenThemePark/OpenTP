"""World FR. Car roles, limits, and relative positions from user-supplied MD2/SAM.
Run in the existing oracle environment alongside native_world_suspended.py.
The native code receives a per-car pose and the actual unanimated models.
This checks rigid frames and train composition, not the bending of two vehicles.
"""
from native_world_suspended import (fields, files, root, Model, Payload, struct, write, read,
                                    stage, u, put, CW, BP, SI, DI, BX, run, S)
from unicorn.x86_const import UC_X86_REG_ECX as CX, UC_X86_REG_EAX as AX
import math
import sys


def inspect(wad, members):
    spec = fields(members['coaster.sam'])
    ride = int(fields(members[wad.stem.lower()+'.sam'])['info.id'])
    count = int(spec['straintype.uimaxcars'])
    indices = [int(spec['straintype.ui'+role+'cartypeindex']) for role in ('front', 'centre', 'rear')]
    train, types, cars, context, handle, instance, md, frame, balance, kind = [0x1400000+j*0x10000 for j in range(10)]
    put(0x7a4610+4*42,handle)
    put(handle+8,instance)
    put(instance+4,md)
    write(balance+0x3a7c,'4I',count,*indices)
    put(S+0x20,kind)
    put(S+0x24,balance)
    u.reg_write(AX,types)
    stage(0x42f2b9,0x42f350)
    roles = tuple(types+i*52 for i in indices)
    assert read(kind+0x2fc,'3I') == roles and read(kind+0x2f4,'I') == (count,)
    sizes, models, heads = {}, {}, {}
    for i in sorted(set(indices)):
        ctrl = types + i*52
        pre = 'ascartypes[%d].'%i
        name = spec[pre+'pcmeshfilename'].lower()+'.md2'
        front, rear, dy = [float(spec.get(pre+key,0)) for key in ('ffrontdistanceadd','freardistanceadd','fyoffset')]
        model = Model(Payload(members[name]))
        saved = model.data
        assert len(saved) < 0x10000
        u.mem_write(md,saved)
        put(md+0x78,md+model.root)
        write(frame+8,'4f',front,rear,dy,0)
        u.reg_write(BP,frame)
        u.reg_write(BX,ctrl+8)
        stage(0x42f272,0x42f29a)
        u.reg_write(BP,ctrl)
        u.reg_write(BX,handle)
        stage(0x43017d,0x4301be)
        nose, tail = read(ctrl+0x24,'ff')
        box = model.read('6f',0x80)
        z = model.read('f',model.root+0x48)[0]
        assert abs(nose-(box[5]-z+front)) < .00001
        assert abs(tail-(z-box[2]+rear)) < .00001
        sizes[ctrl] = (nose,tail)
        # 0043d624 writes even the invisible parent of a caterpillar segment.
        put(cars+4,ctrl)
        put(cars+12,42)
        for yaw in (math.pi/2,0):
            u.reg_write(BP,frame+0x100)
            u.reg_write(SI,cars)
            u.reg_write(DI,context)
            write(frame+0x80,'3f',0,0,0)
            write(context+0x78,'4f',0,yaw,0,0)
            stage(0x43d624,0x43d6be)
            matrix = read(md+model.root+16,'16f')
            assert math.dist(matrix[12:15],(0,dy,0)) < .00001
            assert math.dist(matrix[8:11],(math.sin(yaw),0,math.cos(yaw))) < .00001
        model.data = saved[:model.root+16]+struct.pack('<16f',*matrix)+saved[model.root+80:]
        points = list(model.vertices())
        bounds = [tuple(map(f,zip(*[(x,y,-z) for x,y,z in points]))) for f in (min,max)]
        # Select a visible vertex which best detects a spurious 180° root turn.
        for n in range(model.meshes):
            count_v, _, faces, entries = model.read('4H',model.node(n)+88)
            order = model.read(f'{entries}H',model.read('I',model.node(n)+148)[0])
            ptr = model.read('I',model.node(n)+112)[0]
            seen = {order[j] for face in range(faces) for j in model.read('3H',ptr+2+8*face)}
            assert seen == set(range(count_v)),(ride,name,n,seen,count_v)
        witness = max(points,key=lambda v:min(math.dist((-v[0],v[1],-v[2]),p) for p in points))
        models[ctrl] = (name,bounds,(witness[0],witness[1],-witness[2]))
        heads[ctrl] = len(list(model.seats()))
        put(ctrl+0x30,heads[ctrl])
    u.reg_write(BX,roles[0])
    u.reg_write(DI,roles[1])
    u.reg_write(BP,roles[2])
    u.reg_write(SI,kind)
    stage(0x42fc10,0x42fc69)
    order = []
    put(S+0x10,count)
    for i in range(count):
        addr = cars+0x60*i
        u.reg_write(SI,addr)
        u.reg_write(BP,kind)
        u.reg_write(DI,i)
        u.reg_write(CX,0)
        stage(0x436de4,0x436e28)
        ctrl,index = read(addr+4,'2I')
        assert index == i and ctrl == roles[0 if i == 0 else 2 if i == count-1 else 1]
        order.append(ctrl)
    assert read(kind+0x2f8,'I')[0] == sum(heads[p] for p in order)
    if ride == 4185:
        assert [heads[p] for p in order] == [0,4,4,4,4,0]
        assert [models[p][0] for p in order] == ['caterhd.md2']+4*['caterbd.md2']+['catertl.md2']
    distances = [0.]
    for prev,cur in zip(order,order[1:]):
        distances.append(distances[-1]+sizes[prev][1]+sizes[cur][0])
    for step in (3,1):
        put(train+12,count)
        put(train+0x28,cars)
        write(train+0x30,'f',0)
        write(context+0xac,'f',step)
        u.reg_write(SI,train)
        u.reg_write(DI,context)
        u.reg_write(CX,0)
        stage(0x43cbda,0x43cc23)
        positions = [read(cars+0x60*i+0x40,'f')[0]*step for i in range(count)]
        assert all(abs(positions[0]-x-y) < .00002 for x,y in zip(positions,distances))
    print(ride, [models[p][0] for p in order], [round(x,6) for x in distances], 'seats', [heads[p] for p in order])
    return ride, [(*models[p],d) for p,d in zip(order,distances)]


def inventory():
    u.reg_write(CW,0x27f)
    run(0x4708d0,4096)
    result = {}
    for wad in sorted((root / 'data/levels').glob('*/rides/*')):
        if wad.suffix.lower() != '.wad':
            continue
        members = dict(files(wad))
        if 'coaster.sam' not in members:
            continue
        ride, cars = inspect(wad,members)
        assert ride not in result
        result[ride] = cars
    assert len(result) == 12 and 4185 in result
    print('WORLD_TRAIN_OK',len(result),'cars',sum(map(len,result.values())))
    return result


if __name__ == '__main__':
    result = inventory()
    if '--vectors' in sys.argv:
        def vec(p):
            return "Vector3(" + ",".join("%.6f"%v for v in p) + ")"
        print('const VEHICLES := {')
        for ride,records in sorted(result.items()):
            for name,bounds,witness,_ in dict.fromkeys((m,tuple(b),w,0) for m,b,w,d in records):
                print(f'\t"{ride}/{name}":[{vec(bounds[0])},{vec(bounds[1])},{vec(witness)}],')
        print('}\nconst TRAINS := {')
        for ride,records in sorted(result.items()):
            order = ','.join('["%s",%.6f]'%(name,d) for name,_,_,d in records)
            print(f'\t{ride}:[{order}],')
        print('}')
