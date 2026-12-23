"""Patrol fallback selection, not pathfinding or movement. See ride-speed-recorder.md."""
import json, struct, sys
from unicorn import Uc, UC_ARCH_X86, UC_MODE_32, UC_HOOK_CODE
from unicorn.x86_const import (UC_X86_REG_EAX, UC_X86_REG_ECX, UC_X86_REG_EDI,
    UC_X86_REG_EIP, UC_X86_REG_ESP)
from token45_reader_x86 import mapped_pe, BASE, STACK, require


def run(image, inside, tile, accept):
    cpu=Uc(UC_ARCH_X86,UC_MODE_32)
    cpu.mem_map(BASE,(len(image)+4095)&~4095)
    cpu.mem_write(BASE,image)
    cpu.mem_map(STACK,65536)
    grid,sp=0x5000000,STACK+32768
    cpu.mem_map(grid,0x130000)
    def put(a,n): cpu.mem_write(a,struct.pack('<I',n))
    def get(a): return struct.unpack('<I',cpu.mem_read(a,4))[0]
    put(0xade6b4,grid)
    cpu.mem_write(STACK+0x24c,struct.pack('<4I',3,7,9,12))
    cpu.mem_write(STACK+2,bytes([4,0,0,3 if inside else 2,0,7]))
    put(sp+44,0)
    for x,y in [(3,7),(9,12)]: put(grid+72*(128*y+x)+8,tile)
    cpu.reg_write(UC_X86_REG_ESP,sp)
    cpu.reg_write(UC_X86_REG_EDI,STACK)
    draws,paths,checks,fail=[],[],[],[]
    def hook(u,pc,size,data):
        top=u.reg_read(UC_X86_REG_ESP)
        def finish(result,clean=0):
            u.reg_write(UC_X86_REG_EAX,result)
            u.reg_write(UC_X86_REG_ESP,top+4+clean)
            u.reg_write(UC_X86_REG_EIP,get(top))
        if pc in (0x60a09d,0x60a40c): u.emu_stop()
        elif pc==0x40a92f:
            draws.append((0,0,6,5)[len(draws)%4]);finish(draws[-1])
        elif pc==0x67f5b0: checks.append(u.reg_read(UC_X86_REG_ECX))
        elif pc==0x62eb10:
            require(u.reg_read(UC_X86_REG_ECX)==STACK,'receiver')
            paths.append([get(top+4)&65535,get(top+8)&65535]);finish(int(len(paths)==accept),8)
        elif pc==0x401983:
            require(get(top+4)==0x9d2ad8,'patrol diagnostic');fail.append(pc);finish(0)
        elif pc==0x4071ee:
            require(u.reg_read(UC_X86_REG_ECX)==STACK+68 and [get(top+4),get(top+8)]==[30,0],'service 004071ee')
            fail.append(pc);finish(0,8)
    cpu.hook_add(UC_HOOK_CODE,hook)
    cpu.emu_start(0x60a01e,0,count=10000)
    success=not inside and tile==1 and accept>0
    n=0 if inside else accept if success else 30
    seq=[((3,7),(9,12))[i%2] for i in range(n)]
    require(len(draws)==2*n and checks==[grid+72*(128*y+x) for x,y in seq],'attempts')
    require(paths==([[x*256+128,y*256+128] for x,y in seq] if tile==1 else []),'paths')
    require(fail==([] if inside or success else [0x401983,0x4071ee]),'failure')
    require(cpu.reg_read(UC_X86_REG_EIP)==(0x60a40c if success else 0x60a09d),'exit')
    require(cpu.reg_read(UC_X86_REG_ESP)==sp and get(sp+44)==int(not inside and not success),'bypass')
    return dict(inside=inside,tile=tile,accept=accept,attempts=len(checks),paths=paths,bypass=get(sp+44))


if __name__=='__main__':
    digest,image=mapped_pe(sys.argv[1])
    print(json.dumps(dict(sha256=digest,simulated='RNG, path, diagnostic and service 004071ee',
        cases=[run(image,*k) for k in [(True,1,1),(False,1,1),(False,1,2),(False,1,30),(False,1,0),(False,2,0)]])))
