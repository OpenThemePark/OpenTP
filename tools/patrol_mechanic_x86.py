"""Synthetic ride candidate, access neighbor and path response, native patrol decision."""
import json, struct, sys
from unicorn import Uc, UC_ARCH_X86, UC_MODE_32, UC_HOOK_CODE
from unicorn.x86_const import UC_X86_REG_EAX, UC_X86_REG_ECX, UC_X86_REG_ESI, UC_X86_REG_EBX, UC_X86_REG_EIP, UC_X86_REG_ESP
from token45_reader_x86 import mapped_pe, BASE, STACK, require


def run(image,drop,neighbor,ok):
    cpu=Uc(UC_ARCH_X86,UC_MODE_32)
    cpu.mem_map(BASE,(len(image)+4095)&~4095)
    cpu.mem_write(BASE,image)
    cpu.mem_map(STACK,65536)
    owner,sp,ride,grid=STACK,STACK+32768,STACK+4096,0x5000000
    cpu.mem_map(grid,0x200000)
    def put(a,n,fmt='I'): cpu.mem_write(a,struct.pack('<'+fmt,n))
    def get(a,fmt='I'): return struct.unpack('<'+fmt,cpu.mem_read(a,struct.calcsize('<'+fmt)))[0]
    put(0xade6b0,grid);put(0xaa1484,grid);put(0xaa18b0+20*11,ride)
    put(owner,7,'H');put(owner+2,4,'B');put(ride+0x46,1547,'H')
    cpu.mem_write(owner+0x24c,struct.pack('<4I',3,7,9,12))
    cell=grid+0x418+72*neighbor
    put(cell,neighbor,'H');put(cell+8,1)
    for reg,val in [(UC_X86_REG_ESI,owner),(UC_X86_REG_ECX,owner),(UC_X86_REG_ESP,sp),(UC_X86_REG_EBX,1547)]:
        cpu.reg_write(reg,val)
    events=[]
    def hook(u,pc,size,data):
        top=u.reg_read(UC_X86_REG_ESP)
        def finish(result,clean=0):
            u.reg_write(UC_X86_REG_EAX,result)
            u.reg_write(UC_X86_REG_ESP,top+4+clean)
            u.reg_write(UC_X86_REG_EIP,get(top))
        if pc in (0x62bba0,0x62b3b0): finish(0)
        elif pc==0x5daad0:
            require(get(top+8,'H')==7,'mechanic id')
            dest=get(top+4);put(dest,11,'H');finish(dest,8)
        elif pc==0x62c6b0:
            require(get(top+4)==ride and get(owner+0x5d8,'H')==11,'selected')
            events.append('zone')
        elif pc==0x67f7d0: finish(1)
        elif pc==0x5d92e0:
            events.append('neighbor');finish(cell,4)
        elif pc==0x403e45:
            events.append(hex(get(top+8)));finish(0)
        elif pc==0x62eac0:
            require(get(top+4,'H')==1547,'original tile')
            events.append('path');finish(int(ok),4)
        elif pc in (0x5da480,0x5da537): u.emu_stop()
    cpu.hook_add(UC_HOOK_CODE,hook)
    cpu.emu_start(0x629bef if drop else 0x62d810,0,count=5000)
    gate=drop or neighbor==1546
    expected=['zone']+([] if drop else ['neighbor'])
    if gate: expected+=['0x9ce834','path']+([] if ok else ['0x9ce804'])
    require(events==expected,'event order')
    require(cpu.reg_read(UC_X86_REG_EIP)==(0x5da480 if gate and ok else 0x5da537),'exit')
    return dict(drop=drop,neighbor=neighbor,ok=ok,events=events)


if __name__=='__main__':
    digest,image=mapped_pe(sys.argv[1])
    print(json.dumps(dict(sha256=digest,simulated='fatigue, candidate, direction, neighbor, diagnostic, path; no repair',
        cases=[run(image,d,n,p) for d,n in [(False,1546),(False,1548),(True,1548)] for p in (False,True)])))
