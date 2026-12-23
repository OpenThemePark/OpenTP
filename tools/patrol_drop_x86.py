"""Drop suffix: observe bounds at work entry and before rebuild. No job executed."""
import json, struct, sys
from unicorn import Uc, UC_ARCH_X86, UC_MODE_32, UC_HOOK_CODE
from unicorn.x86_const import (UC_X86_REG_EAX, UC_X86_REG_ECX, UC_X86_REG_ESI,
    UC_X86_REG_EBX, UC_X86_REG_EIP, UC_X86_REG_ESP)
from token45_reader_x86 import mapped_pe, BASE, STACK, require

FULL=(0,0,127,127)
WORK={4:0x5da3d0,5:0x5d52a0,20:0x5d28c0}


def run(image,kind,old):
    cpu=Uc(UC_ARCH_X86,UC_MODE_32)
    cpu.mem_map(BASE,(len(image)+4095)&~4095)
    cpu.mem_write(BASE,image)
    cpu.mem_map(STACK,65536)
    owner,sp,vec,end=STACK,STACK+32768,STACK+4096,0x401000
    def get(a): return struct.unpack('<I',cpu.mem_read(a,4))[0]
    def bounds(): return struct.unpack('<4I',cpu.mem_read(owner+0x24c,16))
    cpu.mem_write(owner+2,bytes([kind]))
    cpu.mem_write(owner+0x24c,struct.pack('<4I',*old))
    cpu.mem_write(owner+0x260,struct.pack('<III',vec,vec+6,vec+6))
    cpu.mem_write(vec,b'abcdef')
    cpu.mem_write(sp+24,struct.pack('<II',end,2601))
    for reg,val in [(UC_X86_REG_ESI,owner),(UC_X86_REG_ESP,sp),(UC_X86_REG_EBX,2601)]:
        cpu.reg_write(reg,val)
    cpu.mem_map(0x5000000,0x200000)
    cpu.mem_write(0xade6b0,struct.pack("<I",0x5000000))
    visits=[]
    def hook(u,pc,size,data):
        top=u.reg_read(UC_X86_REG_ESP)
        if pc==0x5dae10:
            require([get(top+4),get(top+8)]==[owner,2601],'drop arguments')
        if pc==0x62d810:
            require(u.reg_read(UC_X86_REG_ECX)==owner,'owner')
            visits.append((pc,bounds(),get(owner+0x264)-vec))
        if pc in WORK.values():
            visits.append((pc,bounds(),get(owner+0x264)-vec))
            require(top==sp-24 and u.reg_read(UC_X86_REG_ECX)==owner,'work frame')
            # Skip work and remaining dispatcher, restoring its saved ESI.
            u.reg_write(UC_X86_REG_ESI,get(top+4))
            u.reg_write(UC_X86_REG_ESP,sp)
            u.reg_write(UC_X86_REG_EIP,get(sp-4))
        if pc==0x624f70:
            require(u.reg_read(UC_X86_REG_ECX)==owner+0x24c,'rebuild owner')
            u.emu_stop()
    cpu.hook_add(UC_HOOK_CODE,hook)
    cpu.emu_start(0x629bef,end,count=800)
    require(visits==[(0x62d810,FULL,0),(WORK[kind],FULL,0)],'temporary limits')
    rebuild=old[:2]!=(0,0) and old[2:]!=(127,127)
    require(bounds()==(old if rebuild else FULL),'post-dispatch corners')
    require(cpu.reg_read(UC_X86_REG_EIP)==(0x624f70 if rebuild else end),'exit')
    require(cpu.reg_read(UC_X86_REG_ESP)==(sp-4 if rebuild else sp+32),'stack')
    return dict(kind=kind,initial=old,visits=visits,after=bounds(),at_rebuild=rebuild)


if __name__=='__main__':
    digest,image=mapped_pe(sys.argv[1])
    print(json.dumps(dict(sha256=digest,scope='suffix only; empty mechanic list; work simulated; stop before rebuild',
        cases=[run(image,k,b) for k in WORK for b in [(3,7,9,12),(0,0,9,12),(3,7,127,127),FULL]])))
