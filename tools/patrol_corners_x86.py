"""Patrol corner readers on synthetic staff storage; reset only with empty vector."""
import json, struct, sys
from unicorn import Uc, UC_ARCH_X86, UC_MODE_32
from unicorn.x86_const import UC_X86_REG_ECX, UC_X86_REG_ESP, UC_X86_REG_EIP
from token45_reader_x86 import mapped_pe, BASE, STACK, require


def run(image, reset):
    cpu = Uc(UC_ARCH_X86, UC_MODE_32)
    cpu.mem_map(BASE, (len(image)+4095)&~4095)
    cpu.mem_write(BASE,image)
    cpu.mem_map(STACK,65536)
    obj,sp,out,end = STACK,STACK+32768,STACK+4096,0x401000
    original = bytearray(b'\xa5'*1024)
    struct.pack_into('<4I',original,0x24c,3,7,9,12)
    original[0x25c:0x26c] = bytes(16)
    cpu.mem_write(obj,bytes(original))

    def call(pc,*args):
        cpu.mem_write(sp,struct.pack('<'+'I'*(1+len(args)),end,*args))
        cpu.reg_write(UC_X86_REG_ECX,obj)
        cpu.reg_write(UC_X86_REG_ESP,sp)
        cpu.emu_start(pc,end,count=100)
        require(cpu.reg_read(UC_X86_REG_EIP)==end and cpu.reg_read(UC_X86_REG_ESP)==sp+4+4*len(args),'return')

    if reset:
        call(0x62c540)
        struct.pack_into('<4I',original,0x24c,0,0,127,127)
    cpu.mem_write(out,b'\xcc'*16)
    call(0x62c490,out,out+4)
    call(0x62c4e0,out+8)
    call(0x62c510,out+12)
    require(cpu.mem_read(obj,1024)==original,'owner')
    a,b,c,d=struct.unpack_from('<4I',original,0x24c)
    pair=(a+128*b+1,c+128*d+1)
    data=cpu.mem_read(out,16)
    require(data==b''.join(struct.pack('<H',x)+b'\xcc\xcc' for x in pair*2),'corner order')
    return dict(reset=reset,fields=[a,b,c,d],observed=struct.unpack('<H2xH2xH2xH2x',data))


if __name__=='__main__':
    digest,image=mapped_pe(sys.argv[1])
    print(json.dumps(dict(sha256=digest,cases=[run(image,k) for k in (False,True)])))
