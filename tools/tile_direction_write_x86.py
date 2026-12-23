"""Synthetic winning pair at 005e9582; native direction store then independent getter."""
import json, struct, sys
from itertools import product
from unicorn import Uc, UC_ARCH_X86, UC_MODE_32, UC_HOOK_CODE
from unicorn.x86_const import UC_X86_REG_EAX, UC_X86_REG_ECX, UC_X86_REG_EIP, UC_X86_REG_ESP
from token45_reader_x86 import mapped_pe, BASE, STACK, require


def run(image):
    cpu=Uc(UC_ARCH_X86,UC_MODE_32)
    cpu.mem_map(BASE,(len(image)+4095)&~4095)
    cpu.mem_write(BASE,image)
    cpu.mem_map(STACK,65536)
    grid,sp,end=0x5000000,STACK+32768,0x401000
    cpu.mem_map(grid,0x130000)
    cpu.mem_write(0xaa1484,struct.pack('<I',grid))
    target=1547
    cell=grid+0x418+72*target
    path=[]
    def hook(u,pc,size,data):
        if pc==0x65cba0:
            require(u.reg_read(UC_X86_REG_ECX)==cell,'receiver')
            path.append(u.mem_read(u.reg_read(UC_X86_REG_ESP)+4,1)[0])
    cpu.hook_add(UC_HOOK_CODE,hook)
    rows=[]
    for dx,dy in [*product(range(-3,4),repeat=2),(None,None)]:
        path.clear()
        selected=target if dx is not None else 0
        src=target+(dx or 0)+128*(dy or 0)
        cpu.mem_write(cell,b'\xa5'*72)
        cpu.mem_write(sp,b'\xcc'*128)
        cpu.mem_write(sp+32,struct.pack('<H',selected))
        cpu.mem_write(sp+76,struct.pack('<H',src))
        cpu.mem_write(sp+100,struct.pack('<II',end,STACK))
        cpu.mem_write(STACK,b'\xdd'*4)
        cpu.reg_write(UC_X86_REG_ESP,sp)
        cpu.emu_start(0x5e9582,end,count=200)
        require(cpu.reg_read(UC_X86_REG_EIP)==end and cpu.reg_read(UC_X86_REG_ESP)==sp+112,'exit')
        require(cpu.mem_read(STACK,4)==struct.pack('<HH',selected,0xdddd),'tile result')
        if selected:
            x=(dx>0)-(dx<0); y=(dy>0)-(dy<0)
            if abs(dx)>2*abs(dy): y=0
            if abs(dy)>2*abs(dx): x=0
            want={(0,-1):1,(1,-1):2,(1,0):4,(1,1):8,(0,1):16,(-1,1):32,(-1,0):64,(-1,-1):128,(0,0):128}[x,y]
        else: want=0xa5
        require(path==([want] if selected else []),'sector')
        require(cpu.mem_read(cell,72)==b'\xa5'*13+bytes([want])+b'\xa5'*58,'cell bytes')
        cpu.reg_write(UC_X86_REG_ESP,sp);cpu.reg_write(UC_X86_REG_ECX,cell)
        cpu.reg_write(UC_X86_REG_EAX,0x12345600);cpu.mem_write(sp,struct.pack('<I',end))
        cpu.emu_start(0x408779,end,count=5)
        val=cpu.reg_read(UC_X86_REG_EAX)
        require(cpu.reg_read(UC_X86_REG_EIP)==end and cpu.reg_read(UC_X86_REG_ESP)==sp+4 and val==0x12345600|want,'getter')
        rows.append((dx,dy,selected,val&255))
    return rows


if __name__=='__main__':
    sha,image=mapped_pe(sys.argv[1])
    print(json.dumps(dict(sha256=sha,scope='synthetic local pair, no selection or construction',cases=run(image))))
