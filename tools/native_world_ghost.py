"""French World PC. Execute the nine-point ring builder with the authored station and rail.
Set TP to the supplied game's folder and PYTHONPATH to tools. No game state is opened.
"""
import math
import struct
from native_world_suspended import fields, files, root, Payload, Model, u, run, put, read, write, CW, sha
from native_world_land import S,SP,IP
from unicorn.x86_const import UC_X86_REG_ESI as SI,UC_X86_REG_EBX as BX,UC_X86_REG_EAX as AX

def fbits(value):
    return struct.unpack('<I',struct.pack('<f',value))[0]

def main():
    print('tp.exe',sha)
    wad = root/'data/levels/hallow/rides/coasta.wad'
    members = dict(files(wad))
    spec = fields(members['coaster.sam'])
    assert int(fields(members['coasta.sam'])['info.id']) == 2180
    m = Model(Payload(members['coasta.md2']))
    assert m.read('f',m.root+0x44) == (0.,)
    markers = {}
    for i in range(m.markers):
        flags,num = m.read('2I',m.table+20*i)
        if flags & 0x400000:
            markers[num] = m.point(m.first+i,(0,0,0,1))
    print('markers',markers)
    assert sorted(markers) == [1,2,3] and len({v[1] for v in markers.values()}) == 1
    section, row, obj, mesh, coords, normals, uv, point, lo, hi, brace = [0x1400000+i*0x10000 for i in range(11)]
    u.reg_write(CW,0x27f)
    run(0x4708d0,4096)
    put(0x79c600,0)
    put(0x792218,obj)
    put(obj+0x38,mesh)
    write(mesh+0x10,'3I',coords,normals,uv)
    write(section,'5I',9,0,row,0,0)
    for i in range(9):
        key='ascrosssectionpoints1[%d].'%i
        write(row+20*i,'5f',*(float(spec[key+k]) for k in ('fx','fy','fu','fnx','fny')))
    groups={}
    for profile in (1,2):
        i=0
        while (key:='ascrosssectionedges%d[%d].'%(profile,i))+'ustexture' in spec:
            a,b,c=(int(spec[key+k]) for k in ('ustexture','uscspoint1','uscspoint2'))
            groups.setdefault(spec['astexturedata[%d].pctexturefilename'%a],set()).update((b,c))
            i+=1
    print('groups',groups)
    assert groups == {'gt_Rail1.tga':{0,1,7,8},'gt_struts.tga':{2,3,4},'chain.tga':{5,6}}
    for texture,points in groups.items():
        umax=max(float(spec['ascrosssectionpoints1[%d].fu'%i]) for i in points)
        assert abs(umax-(.6 if texture=='gt_struts.tga' else 1)) < .00001
    # Station arguments 00436be9, 00436bf5 and 00436c64 map to the following flags.
    # A gap is requested separately during construction. These regular station flags
    # neither turn extrusion off nor turn it on again.
    put(brace+0x90,section); put(section,1)
    for flags in [0x274,0x28c,0x3c,0]:
        put(brace+8,0);put(S+0x34,flags)
        u.reg_write(SP,S);u.reg_write(SI,brace)
        u.emu_start(0x4343a2,0x4343f2,count=64)
        assert u.reg_read(IP)==0x4343f2
        mapped=read(brace+8,'I')[0]
        assert mapped & 0x30000 == 0
        for extra,mode,emit in ((0,1,1),(0x10000,1,0),(0x20000,0,1)):
            put(brace+8,mapped|extra)
            u.reg_write(BX,mode)
            u.emu_start(0x43eeff,0x43efa5,count=40)
            assert u.reg_read(IP)==0x43efa5 and u.reg_read(BX)==emit
    put(section,9)
    for index,p in markers.items():
        write(point,'3f',*p)
        for turn in range(4):
            write(lo,'3f',*([1e6]*3)); write(hi,'3f',*([-1e6]*3))
            run(0x43fd60,0,fbits(turn*math.pi/2),0,0,point,lo,hi,0,section,0)
            ys=[read(coords+48*(i//4)+16+4*(i%4),'f')[0] for i in range(9)]
            for i,y in enumerate(ys):
                assert abs(y-p[1]-float(spec['ascrosssectionpoints1[%d].fy'%i]))<.00001,(i,y,p)
    print('NATIVE_GHOST_OK rings=12 vertices=108 underside=%.6f running=%.6f'%(min(ys),ys[0]))

if __name__=='__main__':main()
