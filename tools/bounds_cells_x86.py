"""Run both native scans through the first cell mask. Synthesize predicate and skip later filters."""
from unicorn.x86_const import UC_X86_REG_EAX, UC_X86_REG_ESI
from bounds_consumers_x86 import SITES
import json
import struct
import sys
from unicorn import Uc, UC_ARCH_X86, UC_MODE_32, UC_HOOK_CODE
from unicorn.x86_const import UC_X86_REG_EIP, UC_X86_REG_ESP, UC_X86_REG_ECX, UC_X86_REG_EDX
from token45_reader_x86 import mapped_pe, BASE, STACK, require

MAP = 0x5000000
CASES = [(3,7,6,9),(0,0,1,1),(127,127,128,128),(127,511,128,512)]

def run(image, site, bounds):
    start, debt, body, resume, offsets = site
    cpu = Uc(UC_ARCH_X86, UC_MODE_32)
    cpu.mem_map(BASE,(len(image)+4095)&~4095)
    cpu.mem_write(BASE,image)
    cpu.mem_map(STACK,65536)
    sp = STACK+0x8000
    cpu.mem_write(sp-64,b'\xa5'*256)
    cpu.reg_write(UC_X86_REG_ESP,sp-debt)
    for loc, v in zip((0xa183e4,0xa14c20,0xa14c94,0xa17ec0),bounds):
        cpu.mem_write(loc,struct.pack('<I',v))
    cpu.mem_map(MAP,0x490000)
    cpu.mem_write(0xaa1484,struct.pack('<I',MAP))
    x,y,xend,yend = bounds
    expected = []
    for row in range(y,yend):
        for col in range(x,xend):
            index = (128*row+col+1) % 65536
            cell = MAP+0x418+72*index
            flags = (0x40,0x8040,0x8020)[len(expected)%3]
            cpu.mem_write(cell+14,struct.pack('<H',flags))
            expected.append((col,row,cell))
    seen, masked, passed = [], [], []

    def hook(u,pc,size,data):
        stack = u.reg_read(UC_X86_REG_ESP)
        if pc == 0x473d60:
            ret,a,b,*rest = struct.unpack('<8I',u.mem_read(stack,32))
            require(rest==[0]*5 and stack==sp-32,'predicate arguments')
            seen.append((a,b,u.reg_read(UC_X86_REG_ESI)))
            u.reg_write(UC_X86_REG_EAX,int(len(seen)%3!=1))
            u.reg_write(UC_X86_REG_ESP,stack+4)
            u.reg_write(UC_X86_REG_EIP,ret)
        if pc == 0x67eca0:
            require(u.reg_read(UC_X86_REG_ECX)==seen[-1][2] and
                    struct.unpack('<I',u.mem_read(stack+4,4))[0]==64,'mask arguments')
            masked.append(len(seen))
        if pc == 0x40b109:
            require(stack==sp-4 and u.reg_read(UC_X86_REG_ECX)==seen[-1][2],'next filter')
            passed.append(len(seen))
            u.reg_write(UC_X86_REG_ESP,sp)
            u.reg_write(UC_X86_REG_EIP,resume)

    cpu.hook_add(UC_HOOK_CODE,hook)
    cpu.emu_start(start,0x65ec5e,count=1000)
    require(cpu.reg_read(UC_X86_REG_EIP)==0x65ec5e and cpu.reg_read(UC_X86_REG_ESP)==sp,'exit')
    require(seen==expected,'cell addresses')
    require(masked==[i+1 for i in range(len(expected)) if i%3!=0],'first predicate')
    require(passed==list(range(3,len(expected)+1,3)),'mask branch')
    return dict(start=hex(start),bounds=bounds,cells=seen,masked=masked,passed=passed)

if __name__ == '__main__':
    sha,image=mapped_pe(sys.argv[1])
    print(json.dumps(dict(sha256=sha,scope='synthetic map and 00473d60 result; skip from 0040b109',
                          cases=[run(image,s,b) for s in SITES for b in CASES]),sort_keys=True))
