"""World FR. Compare the PC x86 pylon placement to corners in actual World maps.
Use the local tools via PYTHONPATH and TP pointing at the World installation.
No executable is launched. The emulated instance and stack are synthetic.
"""
from native_world_land_surface import terr
from native_world_land import u, put, S, SP, IP, sha
from unicorn.x86_const import UC_X86_REG_ESI as SI,UC_X86_REG_EBP as BP,UC_X86_REG_FPCW as CW
import struct
mesh,hfield,pylon,heights=0x1410000,0x1411000,0x1412000,0x1420000
def native(x,z):
    put(S+0x1c,x);put(S+0x20,z)
    for r,v in [(SP,S),(BP,0),(SI,pylon),(CW,0x27f)]:u.reg_write(r,v)
    u.emu_start(0x432cd1,0x432d31,count=5000)
    assert u.reg_read(IP)==0x432d31,hex(u.reg_read(IP))
    a,y,b=struct.unpack('<3f',u.mem_read(pylon+0x1c,12))
    assert a==x*10 and b==z*10
    return y
def park(name):
    raw=dict(terr(name))['base.md2']
    hf,=struct.unpack_from('<I',raw,0x6c)
    w,h=struct.unpack_from('<II',raw,hf+0x18)
    pos,flags=struct.unpack_from('<II',raw,hf+0x28)
    grid=raw[pos:flags];points=struct.unpack('<%df'%((w+1)*(h+1)),grid)
    put(0x7a0854,mesh);put(mesh+0x6c,hfield);u.mem_write(hfield,raw[hf:hf+0x40]);put(hfield+0x28,heights);u.mem_write(heights,grid)
    rows=[]
    for z in range(h):
        for x in range(w):
            if raw[flags+4*(z*w+x)]&1:continue
            i=z*(w+1)+x
            corners=[points[i+k] for k in (0,1,w+1,w+2)]
            middle=(min(corners)+max(corners))*.5
            old=sum(corners)*.25
            rows.append((abs(old-middle),x,z,middle,old))
    rows.sort(reverse=True)
    tested=rows[:64]+rows[-4:]
    for d,x,z,y,old in tested:
        actual=native(x,z)
        assert abs(actual-y)<.00001,(x,z,y,old,actual)
    print(name,len(rows),'unmasked, >1e-4',sum(r[0]>.0001 for r in rows),'max delta, native x z, expected y, mean y',rows[0],'tested',len(tested))
print(sha)
for name in ('jungle','hallow','space','fantasy'):park(name)
print('WORLD_COASTER_FOOT_OK')
