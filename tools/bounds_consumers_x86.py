"""Bound copying and loop control only. Skip each cell body; do not model its effects."""
import json
import struct
import sys
from unicorn import Uc, UC_ARCH_X86, UC_MODE_32, UC_HOOK_CODE
from unicorn.x86_const import UC_X86_REG_EIP, UC_X86_REG_ESP, UC_X86_REG_ECX, UC_X86_REG_EDX
from token45_reader_x86 import mapped_pe, BASE, STACK, require

SITES = [(0x65f7ec,20,0x65f836,0x65f944,(0x1c,0x30,0x20,0x24)),
         (0x65fa2a,0,0x65fa74,0x65fb7d,(0x20,0x30,0x24,0x1c))]
CASES = [(3,7,6,9),(3,7,4,8),(3,7,3,9),(3,7,6,7),(6,7,3,9),(3,9,6,7),
         (0xffffffff,7,2,9),(3,0xffffffff,6,9),(0xfffffffd,7,0xffffffff,9)]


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
    path, cells = [], []

    def hook(u, pc, size, data):
        if pc in (0x40bc17,0x473c90):
            path.append(pc)
        if pc == body:
            require(u.reg_read(UC_X86_REG_ESP)==sp,'stack at body')
            cells.append((u.reg_read(UC_X86_REG_ECX),u.reg_read(UC_X86_REG_EDX)))
            u.reg_write(UC_X86_REG_EIP,resume)

    cpu.hook_add(UC_HOOK_CODE,hook)
    cpu.emu_start(start,0x65ec5e,count=500)
    require(cpu.reg_read(UC_X86_REG_EIP)==0x65ec5e and cpu.reg_read(UC_X86_REG_ESP)==sp,'exit')
    require(path==[0x40bc17,0x473c90],'getter')
    require(tuple(struct.unpack('<I',cpu.mem_read(sp+off,4))[0] for off in offsets)==bounds,'order')
    x,y,xend,yend=bounds
    expected=[(i,j) for j in range(y,yend) for i in range(x,xend)]
    require(cells==expected,f'loop {cells} vs {expected}')
    return dict(start=hex(start),offsets=offsets,bounds=bounds,cells=cells)


if __name__ == '__main__':
    sha,image=mapped_pe(sys.argv[1])
    print(json.dumps(dict(sha256=sha,scope='synthetic bounds, cell bodies skipped',
                          cases=[run(image,s,b) for s in SITES for b in CASES]),sort_keys=True))
