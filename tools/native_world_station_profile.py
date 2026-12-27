"""World FR. Minimum of the first SAM point block at the middle station marker.
This is a datum comparison on a level slab, not a terrain or a winch test.
"""
from native_world_suspended import fields,files,root,Payload,Model
rides={}
for wad in sorted((root / "data/levels").glob("*/rides/*")):
    if wad.suffix.lower()!='.wad':
        continue
    members=dict(files(wad))
    spec=fields(members.get("coaster.sam",b""))
    if not spec:
        continue
    m=Model(Payload(members[wad.stem.lower()+'.md2']))
    y=m.read('f',m.root+0x44)[0]
    ride=int(fields(members[wad.stem.lower()+'.sam'])['info.id'])
    markers={num:m.point(m.first+i,(0,0,0,1))[1]-y for i in range(m.markers)
             for fl,num in [m.read('2I',m.table+20*i)] if fl&0x400000}
    cross=min(float(v)for k,v in spec.items() if k.startswith('ascrosssectionpoints1[') and k.endswith('].fy'))
    rides[ride]=markers[2]+cross
    print(ride,wad.stem,round(markers[2],4),cross,'station',round(rides[ride],4))
    if ride==2180:
        slab=[p for p in m.vertices() if abs(p[1])<1.5]
        assert len(slab)==64 and max(abs(p[1]) for p in slab)<.00002
assert len(rides)==12 and [k for k,y in rides.items() if y<0]==[2180]
