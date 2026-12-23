"""Execute the candidate filter only, from the last candidate load through both exits."""
import json, struct, sys
from unicorn import Uc, UC_ARCH_X86, UC_MODE_32, UC_HOOK_CODE
from unicorn.x86_const import (UC_X86_REG_EAX, UC_X86_REG_EBP, UC_X86_REG_EDI,
    UC_X86_REG_EDX, UC_X86_REG_EIP, UC_X86_REG_ESP)
from token45_reader_x86 import mapped_pe, BASE, STACK, require


def run(image, kind, skip, corners, points):
    cpu=Uc(UC_ARCH_X86,UC_MODE_32)
    cpu.mem_map(BASE,(len(image)+4095)&~4095)
    cpu.mem_write(BASE,image)
    cpu.mem_map(STACK,65536)
    sp=STACK+32768
    owner=bytearray(b'\xa5'*1024)
    struct.pack_into('<4I',owner,0x24c,*corners)
    owner[2]=kind
    cpu.mem_write(STACK,bytes(owner))
    cpu.mem_write(sp+44,struct.pack('<I',skip))
    ids=[x+128*y+1 if x>=0 else 0 for x,y in points]
    cpu.mem_write(sp+64,struct.pack('<4H',*ids[:3],0xdddd))
    cpu.mem_write(sp+30,struct.pack("<H",ids[3]))
    count=sum(bool(n) for n in ids)
    for reg,val in [(UC_X86_REG_EAX,sp+30),(UC_X86_REG_EDI,STACK),(UC_X86_REG_ESP,sp),
                    (UC_X86_REG_EBP,count),(UC_X86_REG_EDX,0xabcd0000)]:
        cpu.reg_write(reg,val)
    calls=[]
    def hook(u,pc,size,data):
        if pc==0x62c610:
            calls.append(struct.unpack('<I',u.mem_read(sp-4,4))[0])
        if pc in (0x60a213,0x60a401):
            u.emu_stop()
    cpu.hook_add(UC_HOOK_CODE,hook)
    cpu.emu_start(0x60a1ba,0,count=500)
    a,b,c,d=corners
    enabled=kind in (4,5,6,7,8,20) and not skip
    want=ids.copy()
    expected=[]
    for i,(x,y) in enumerate(points):
        if enabled and ids[i]:
            expected.append((0 if expected else 0xabcd0000)|ids[i])  # EDX overwritten by first decode
            if not (min(a,c)<=x<=max(a,c) and min(b,d)<=y<=max(b,d)):
                want[i]=0
                count-=1
                if not count: break
    got=list(struct.unpack('<4H',cpu.mem_read(sp+64,8)))
    require(got==want and calls==expected,str((got,want,calls,expected)))
    require(cpu.reg_read(UC_X86_REG_EBP)==count and cpu.reg_read(UC_X86_REG_ESP)==sp,'count/stack')
    require(cpu.reg_read(UC_X86_REG_EIP)==(0x60a213 if count else 0x60a401),'exit')
    require(cpu.mem_read(STACK,1024)==owner,'owner')
    return dict(kind=kind,skip=skip,corners=corners,before=ids,after=got,calls=calls)


if __name__=='__main__':
    digest,image=mapped_pe(sys.argv[1])
    points=[(3,7),(9,12),(2,7),(9,13)]
    cases=[run(image,k,0,(3,7,9,12),points) for k in (3,4,5,6,7,8,9,20)]
    cases.extend(run(image,4,0,b,points) for b in [(9,7,3,12),(3,12,9,7),(9,12,3,7)])
    cases.append(run(image,4,1,(3,7,9,12),points))
    cases.append(run(image,4,0,(3,7,3,7),[(3,7),(4,7),(-1,0),(3,8)]))
    cases.append(run(image,4,0,(3,7,9,12),[(10,7),(3,6),(-1,0),(-1,0)]))
    print(json.dumps(dict(sha256=digest,cases=cases)))
