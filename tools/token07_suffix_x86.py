"""Bounded suffix dispatch: compare two explicitly synthetic initial table states."""
import json
from pathlib import Path
import struct
import sys
from unicorn import Uc, UC_ARCH_X86, UC_MODE_32, UC_HOOK_CODE, UC_HOOK_MEM_WRITE
from unicorn.x86_const import UC_X86_REG_EIP, UC_X86_REG_EAX, UC_X86_REG_ECX, UC_X86_REG_ESP
from token45_reader_x86 import BASE, STREAM, STACK, STUB, VT, initialize_class, mapped_pe, require


def probe(image, payload, seed):
    owner, sp, end = STREAM, STACK+0x8000, STUB+0x1000
    u = Uc(UC_ARCH_X86, UC_MODE_32)
    u.mem_map(BASE, (len(image)+4095) & ~4095)
    u.mem_write(BASE, image)
    for page in (STREAM, STACK, STUB):
        u.mem_map(page, 65536)
    cell = owner + 0x34 + 7*4
    writes = []
    def preset(cpu, pc, size, data):
        cpu.mem_write(cell, struct.pack('<I', seed))
    def observe(cpu, access, addr, size, value, data):
        writes.append(value)
    h = u.hook_add(UC_HOOK_CODE, preset, begin=0x4097aa, end=0x4097aa)
    u.hook_add(UC_HOOK_MEM_WRITE, observe, begin=cell, end=cell+3)
    initialize_class(u, owner)
    u.hook_del(h)
    require(u.mem_read(cell, 4) == struct.pack('<I', seed) and not writes, 'class 7 overwritten')
    u.mem_write(owner+12, struct.pack('<I', VT))
    u.mem_write(VT+8, struct.pack('<I', STUB))
    u.mem_write(sp, struct.pack('<I', end))
    u.reg_write(UC_X86_REG_ECX, owner)
    u.reg_write(UC_X86_REG_ESP, sp)
    reads, diagnostics = [], []
    def hook(cpu, pc, size, data):
        if pc not in (STUB, 0x403e45):
            require(0x41ddd0 <= pc <= 0x41de17 or 0x41df77 <= pc <= 0x41dfe5 or
                    0x41e52f <= pc <= 0x41e54d, f'unexpected branch {pc:x}')
            return
        top = cpu.reg_read(UC_X86_REG_ESP)
        ret, arg, n = struct.unpack('<III', cpu.mem_read(top, 12))
        if pc == STUB:
            require(cpu.reg_read(UC_X86_REG_ECX) == owner+12 and n == 1, 'read ABI')
            require(len(reads) < 3 and arg == sp-0xb8+(0x30,0x14,0x24)[len(reads)], 'destination')
            chunk = payload[len(reads):len(reads)+1]
            cpu.mem_write(arg, chunk)
            reads.append(chunk.hex())
            cpu.reg_write(UC_X86_REG_EAX, len(chunk))
        else:
            require(arg == 2, 'diagnostic level')
            diagnostics.append(n)
            if n == 0x9a7764:
                require(struct.unpack('<III', cpu.mem_read(top+12,12)) == (7,0,0x34), 'fields')
        cpu.reg_write(UC_X86_REG_ESP, top+(12 if pc == STUB else 4))
        cpu.reg_write(UC_X86_REG_EIP, ret)
    u.hook_add(UC_HOOK_CODE, hook)
    u.emu_start(0x41ddd0, end, count=250)
    require(u.reg_read(UC_X86_REG_EIP)==end and u.reg_read(UC_X86_REG_ESP)==sp+4, 'exit')
    eax = u.reg_read(UC_X86_REG_EAX)
    require(eax==1 and not writes, 'dispatch result')
    require(diagnostics == ([0x9a7764] if not seed else [])+[0x9a7698], 'diagnostics')
    require(reads == (['07'] if seed else ['07','00','34']), 'consumption')
    return dict(seed=seed, reads=reads, diagnostics=diagnostics, eax=eax, remaining=payload[len(reads):].hex())


if __name__ == '__main__':
    digest, image = mapped_pe(sys.argv[1])
    source = Path(__file__).parent/'rea/token45-sequence-20261217-r1.json'
    d = json.loads(source.read_text())
    require(d['sha256']==digest, 'PE identity')
    tails = {row['short_at']:row['suffix'] for row in d['cases'] if row['short_at']}
    require(tails == {2:'07003412',3:'07003412'}, 'unexpected suffix')
    print(json.dumps(dict(sha256=digest, source=source.name, cases=[probe(image,bytes.fromhex(tails[2]),s)
          for s in (0,0xa5a5a5a5)], scope='synthetic cell, one dispatch only'),sort_keys=True))
