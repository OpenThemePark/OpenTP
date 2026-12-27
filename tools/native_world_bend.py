"""World FR. Read the PC's rigid and bending car geometry in the native oracle environment.
The car pose and sampled rail are inputs. Mapped models are private memory copies.
"""
import math
import json
from pathlib import Path
import sys
from native_world_suspended import (fields,files,root,Payload,Model,write,read,stage,u,put,run,S,CW,IP,SI,BP)
from native_world_land import skip
from unicorn import UC_HOOK_CODE

car, ctrl, track, kind, samples, handle, instance, master, live, balance = [0x1400000+i*0x10000 for i in range(10)]

def init():
    # CRT floating-point state used by its arc cosine. Stop before updating
    # embedded seats, after writing the last vertex of the shell.
    u.mem_map(0xfb1000,0x1000)
    u.reg_write(CW, 0x27f)
    run(0x4708d0,4096)
    u.hook_add(UC_HOOK_CODE,skip,begin=0x44ab30,end=0x44ab30)
    put(0x7a4610+4*42,handle)
    put(handle+8,instance)
    put(instance+4,live)
    put(car+4,ctrl)
    put(car+12,42)
    put(track+4,kind)
    put(track+0x9c,samples)
    write(track+0xac,'f',3)

def setup(wad):
    members=dict(files(wad))
    spec=fields(members['coaster.sam'])
    ride=int(fields(members[wad.stem.lower()+'.sam'])['info.id'])
    assert spec['ascartypes[0].bbendcar']=='1'
    assert spec['straintype.uimaxcars']=='1'
    name=spec['ascartypes[0].pcmeshfilename'].lower()+'.md2'
    model=Model(Payload(members[name]))
    assert model.meshes==1 and model.mesh_list!=model.root
    node=model.mesh_list
    vertices=model.read('I',node+0x60)[0]
    count=model.read('H',node+0x58)[0]
    for addr in [master,live]:
        u.mem_write(addr,model.data)
        put(addr+0x70,addr+node)
        put(addr+0x78,addr+model.root)
        put(addr+0x9c,master)
        put(addr+node+0x60,addr+vertices)
    _,_,low,_,_,high=model.read('6f',128)
    write(ctrl+0x20,'Iff',0,high,-low)
    levels=[float(spec['scoastertype.fbendelevation'+k]) for k in ('low','high')]
    write(balance+0x3b20,'ff',*levels)
    u.reg_write(SI,balance)
    u.reg_write(BP,kind)
    stage(0x42fa0f,0x42fa47)
    assert math.dist(read(kind+0x58,'ff'),levels)<.00001
    return ride,model,vertices,count,levels,float(spec['ascartypes[0].fyoffset'])

def points(addr,n):
    return [read(addr+48*(i//4)+4*(i%4),'f12xf12xf') for i in range(n)]

def measure(rows,at,forward,vertices,n):
    put(track+0xa4,len(rows)-1)
    write(car+0x40,'f',at)
    write(car+0x10,'3f',*forward)
    for i,(flags,x,y,z,yaw) in enumerate(rows):
        write(samples+56*i,'Iffff',flags,x,y,z,yaw)
    run(0x438800,track,car)
    return points(live+vertices,n)


def profile(turn,rise,start):
    rows=[]
    for i in range(34):
        s=(i-start)*3
        yaw=s*turn
        x=(1-math.cos(yaw))/turn if turn else 0
        z=math.sin(yaw)/turn if turn else s
        h=rise*s*s/2
        dh=rise*(s+1.5)
        rows.append((8 if dh/math.sqrt(1+dh*dh)>.01745 else 0,x,h,z,yaw))
    return rows


def compare(rows,at,v,n,levels):
    raw=measure(rows,at,(0,0,1),v,n)
    i=int(at)
    w=at-i
    def interp(r):
        a,b=rows[r],rows[r+1]
        return tuple(a[k]+(b[k]-a[k])*w for k in range(1,4))+(levels[bool(a[0])]*(1-w)+levels[bool(b[0])]*w,)
    c=interp(i)
    def bend(r):
        if r<0 or r>=len(rows)-1:
            return 0.,0.,0.
        p=interp(r)
        if i==r:
            return 0.,0.,p[3]
        x,y,z=[(p[k]-c[k])*(1 if r>i else -1) for k in range(3)]
        return math.atan2(x,max(0.,z)),-math.atan2(y,math.hypot(x,z)),p[3]
    def quantize(x):
        return round(x*4096/math.tau)*(math.tau/4096)
    def step(p):
        x,y,z=p
        d=z/3
        a=math.floor(d)
        j=i+a
        yaw,pitch,h=[g*(1-(d-a))+k*(d-a) for g,k in zip(bend(j),bend(j+1))]
        yaw,pitch=quantize(yaw),quantize(pitch)
        y+=h
        y,z=y*math.cos(pitch)-z*math.sin(pitch),y*math.sin(pitch)+z*math.cos(pitch)
        return x*math.cos(yaw)+z*math.sin(yaw),y,z*math.cos(yaw)-x*math.sin(yaw)
    return max(math.dist(step(a),b) for a,b in zip(points(master+v,n),raw))


def replay(frame,model,v,n,dy):
    # The log records Godot coordinates. Return to the game axes (forward +Z).
    path=frame['path']
    rows=[]
    for i,(x,y,z) in enumerate(path):
        delta=[b-a for a,b in zip(path[i],path[min(i+1,len(path)-1)])]
        flags=8 if i>0 and delta[1]>.01745*math.hypot(*delta) else 0
        rows.append((flags,x,y,-z,math.atan2(delta[0],-delta[2])))
    x,y,z=frame['forward']
    raw=measure(rows,frame['at']/3,(x,y,-z),v,n)
    matrix=model.read('16f',model.mesh_list+16)
    expected=[]
    for x,y,z in raw:
        xyz=[x*matrix[j]+y*matrix[4+j]+z*matrix[8+j]+matrix[12+j] for j in range(3)]
        expected.append((xyz[0],xyz[1]+dy,-xyz[2]))
    actual=frame['body']
    # Mesh upload can repeat vertices along UV seams. Test in both directions.
    def distance(a,b):
        return max(min(math.dist(p,q) for q in b) for p in a)
    return max(distance(actual,expected),distance(expected,actual))


def main():
    init()
    logs=[]
    for filename in sys.argv[1:]:
        data=[json.loads(line.split(' ',1)[1]) for line in Path(filename).read_text().splitlines()
              if line.startswith('WORLD_BEND_FRAME ')]
        assert data,filename
        logs.extend(data)
    roles=set()
    for wad in sorted((root / 'data/levels').glob('*/rides/*')):
        if wad.suffix.lower()!='.wad':
            continue
        spec=fields(dict(files(wad)).get('coaster.sam',b''))
        if spec.get('ascartypes[0].bbendcar')!='1':
            continue
        ride,model,v,n,levels,dy=setup(wad)
        roles.add(ride)
        worst=0
        for code in (0,8):
            rows=[(code,0,0,i*3,0) for i in range(34)]
            for at in (0.,14.25,32.5):
                worst=max(worst,compare(rows,at,v,n,levels))
        for turn,rise in [(.053,0),(-.06,0),(0,.021),(.023,-.037),(-.047,.042)]:
            worst=max(worst,compare(profile(turn,rise,15.25),15.25,v,n,levels))
        print('WORLD_BEND_SYNTHETIC',ride,n,'vertices 11 poses',levels,'max error',worst)
        assert worst<.00001
        errors=[]
        for frame in logs:
            if frame['id']!=ride:
                continue
            err=replay(frame,model,v,n,dy)
            errors.append(err)
            # One sine-table step plus float coordinate roundoff.
            limit=max(math.dist(p,(0,0,0)) for p in points(master+v,n))*math.tau/4096+.002
            if err>limit:
                print('WORLD_BEND_ERROR',ride,frame['at'],err,limit)
                raise AssertionError('rendered body differs from PC')
        if errors:
            print('WORLD_BEND_REPLAY',ride,len(errors),'poses, max error',max(errors))
    assert roles=={1185,2185} and all(f['id'] in roles for f in logs)
    print('WORLD_BEND_OK',len(logs),'rendered poses')


if __name__=='__main__':
    main()
