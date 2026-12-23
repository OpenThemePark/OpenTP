"""One synthetic dry plant: compare the patrol filter and reservation after a drop."""
import json, struct, sys
from unicorn import Uc, UC_ARCH_X86, UC_MODE_32, UC_HOOK_CODE
from unicorn.x86_const import (UC_X86_REG_EAX, UC_X86_REG_ECX, UC_X86_REG_ESI,
    UC_X86_REG_EBX, UC_X86_REG_EIP, UC_X86_REG_ESP)
from token45_reader_x86 import mapped_pe, BASE, STACK, require


def run(image,drop,inside,reachable):
    cpu=Uc(UC_ARCH_X86,UC_MODE_32)
    cpu.mem_map(BASE,(len(image)+4095)&~4095)
    cpu.mem_write(BASE,image)
    cpu.mem_map(STACK,65536)
    owner,sp,plant,grid=STACK,STACK+32768,STACK+4096,0x5000000
    cpu.mem_map(grid,0x200000)
    def put(a,n,fmt='I'): cpu.mem_write(a,struct.pack('<'+fmt,n))
    def get(a,fmt='I'): return struct.unpack('<'+fmt,cpu.mem_read(a,struct.calcsize('<'+fmt)))[0]
    old=(3,7,9,12)
    tile=900 if inside else 2601
    put(0xade6b0,grid);put(0xaa1484,grid);put(grid+0x1eab88,11,'H');put(grid+0x1eab40,1234)
    put(0xaa18b0+20*11,plant);put(grid+0x418+72*tile+8,1)
    put(owner,7,'H');put(owner+2,20,'B');put(owner+0x5d8,0xaaaa,'H')
    cpu.mem_write(owner+0x24c,struct.pack('<4I',*old))
    for obj in (owner,plant):
        put(obj+5,(tile-1)%128,'B');put(obj+7,(tile-1)//128,'B')
    put(plant+0x42,0x1000,'H');put(plant+0x78,1)
    for reg,val in [(UC_X86_REG_ESI,owner),(UC_X86_REG_ECX,owner),(UC_X86_REG_ESP,sp),(UC_X86_REG_EBX,tile)]:
        cpu.reg_write(reg,val)
    zones,paths,access=[],[],[]
    def hook(u,pc,size,data):
        top=u.reg_read(UC_X86_REG_ESP)
        def finish(result,clean=0):
            u.reg_write(UC_X86_REG_EAX,result)
            u.reg_write(UC_X86_REG_ESP,top+4+clean)
            u.reg_write(UC_X86_REG_EIP,get(top))
        if pc in (0x62bba0,0x62b3b0,0x62c900,0x403e45): finish(0)
        elif pc==0x62c6b0:
            require(get(top+4)==plant,'zone subject')
            zones.append(struct.unpack('<4I',u.mem_read(owner+0x24c,16)))
        elif pc==0x5e9320:
            require(u.reg_read(UC_X86_REG_ECX)==plant,'plant access')
            access.append(get(top+8,'H'))
            dest=get(top+4);put(dest,tile,'H');finish(dest,8)
        elif pc==0x62eac0:
            paths.append(get(top+4,'H'));finish(int(reachable),4)
        elif pc==0x60b3f0: finish(0,4)
        elif pc in (0x5d28eb,0x5d2971): u.emu_stop()
    cpu.hook_add(UC_HOOK_CODE,hook)
    cpu.emu_start(0x629bef if drop else 0x62d810,0,count=10000)
    eligible=inside or drop
    chosen=eligible and reachable
    require(zones==([(0,0,127,127)] if drop else [old]),'area')
    scan=[128*y+x+1 for x in range(3,10) for y in range(7,13)]
    require(access==([tile] if drop else [900,tile] if inside else scan),"zone search")
    require(paths==([tile] if eligible else []),'path boundary')
    require(cpu.reg_read(UC_X86_REG_EIP)==(0x5d2971 if chosen else 0x5d28eb),'work exit')
    observed=[get(owner+0x5d8,'H'),get(plant+0x72,'H'),get(plant+0x74),get(owner+0x1b4),get(owner+0x20)]
    require(observed==([11,7,1234,31,15] if chosen else [0]*5),'reservation and state')
    return dict(drop=drop,inside=inside,reachable=reachable,tile=tile,area=zones,access=access,paths=paths,observed=observed)


if __name__=='__main__':
    digest,image=mapped_pe(sys.argv[1])
    print(json.dumps(dict(sha256=digest,simulated='fatigue gates, range service, access tile, path result, diagnostic and service 0060b3f0; no walking',
        cases=[run(image,d,i,p) for d in (False,True) for i in (False,True) for p in (False,True)])))
