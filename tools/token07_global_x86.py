"""Map the pinned PE then run only the global replay initializer prefix."""
import json
import struct
import sys
import pefile
from unicorn import Uc, UC_ARCH_X86, UC_MODE_32, UC_HOOK_CODE, UC_HOOK_MEM_WRITE
from unicorn.x86_const import UC_X86_REG_ECX, UC_X86_REG_EIP, UC_X86_REG_ESP
from token45_reader_x86 import mapped_pe, require, BASE, STACK


def check(path):
    digest, image = mapped_pe(path)
    pe = pefile.PE(path)
    owner = 0xa03c70
    cell = owner + 0x34 + 7*4
    rva = cell - BASE
    section = pe.get_section_by_rva(rva)
    offset = rva - section.VirtualAddress
    require(section.Name.rstrip(b'\0') == b'.data' and
            section.SizeOfRawData <= offset and offset+4 <= section.Misc_VirtualSize, 'not zero-fill')
    require(not any(e.type and rva-3 <= e.rva < rva+4 for b in pe.DIRECTORY_ENTRY_BASERELOC
                    for e in b.entries), 'overlapping relocation')
    require(not any(cell-3 <= e.address < cell+4 for d in pe.DIRECTORY_ENTRY_IMPORT
                    for e in d.imports), 'overlapping import')
    cpu = Uc(UC_ARCH_X86, UC_MODE_32)
    cpu.mem_map(BASE, (len(image)+4095) & ~4095)
    cpu.mem_write(BASE, image)
    cpu.mem_map(STACK, 65536)
    cpu.mem_map(0, 4096)
    cpu.mem_write(0, b'\xff'*4)
    cpu.reg_write(UC_X86_REG_ESP, STACK+0x8000)
    cpu.reg_write(UC_X86_REG_ECX, 0xcccccccc)
    entries, writes = [], []

    def hook(u, pc, size, data):
        if pc in (0x4097aa, 0x41c2a0):
            require(u.reg_read(UC_X86_REG_ECX)==owner, 'receiver')
            entries.append(pc)
        if pc == 0x403e45:
            sp = u.reg_read(UC_X86_REG_ESP)
            ret, level, msg = struct.unpack('<III', u.mem_read(sp,12))
            require((ret,level,msg)==(0x41c327,2,0x9a7074),'diagnostic')
            u.reg_write(UC_X86_REG_ESP,sp+4)
            u.reg_write(UC_X86_REG_EIP,ret)

    def observe(u, access, addr, size, value, data):
        require(not (addr < cell+4 and addr+size > cell), 'cell overwritten')
        if addr == owner+0x148:
            writes.append([u.reg_read(UC_X86_REG_EIP),size,value])

    cpu.hook_add(UC_HOOK_CODE,hook)
    cpu.hook_add(UC_HOOK_MEM_WRITE,observe)
    require(cpu.mem_read(cell,4)==bytes(4), 'mapped cell')
    cpu.emu_start(0x41c250,0x41c419,count=500)
    require(cpu.reg_read(UC_X86_REG_EIP)==0x41c419 and entries==[0x4097aa,0x41c2a0], 'prefix')
    require(writes==[[0x41c407,4,6]] and cpu.mem_read(cell,4)==bytes(4), 'table')
    return dict(sha256=digest, cell=hex(cell), section_offset=hex(offset), raw=hex(section.SizeOfRawData),
                virtual=hex(section.Misc_VirtualSize), class07=0, class45_store=writes,
                scope='PE mapping then 0041c250..0041c419 exclusive; no other startup or later writes modeled')


if __name__ == '__main__':
    print(json.dumps(check(sys.argv[1]),sort_keys=True))
