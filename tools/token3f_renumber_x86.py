"""SHA-pinned Unicorn oracle for token-3f suffix renumbering."""
import hashlib
import json
from pathlib import Path
import struct
import sys

import pefile
import unicorn as u
from unicorn.x86_const import UC_X86_REG_FPCW, UC_X86_REG_EBP, UC_X86_REG_EDI, UC_X86_REG_EIP, UC_X86_REG_ESP
from decompilation_progress import EXPECTED_SHA256

BASE = 0x400000
STACK = 0x3000000
STACK_SIZE = 0x10000
END = 0x500000
LIMIT = 500
CASES = (("empty", 0, None), ("no_previous", 3, None), ("previous_7", 3, 7),
         ("previous_fffe", 3, 0xfffe), ("previous_fffffffe", 3, 0xfffffffe))


def require(ok, message):
    if not ok:
        raise RuntimeError(message)


def run(pe, mode, label, count, previous):
    m = u.Uc(u.UC_ARCH_X86, u.UC_MODE_32)
    m.mem_map(0x489000, 0x2000, u.UC_PROT_READ | u.UC_PROT_EXEC)
    m.mem_write(0x489000, pe.get_data(0x489000 - BASE, 0x2000))
    m.mem_map(STACK, STACK_SIZE, u.UC_PROT_READ | u.UC_PROT_WRITE)
    pool = 0x2100000
    m.mem_map(pool, 0x5000, u.UC_PROT_READ | u.UC_PROT_WRITE)
    m.mem_write(pool, b'\xcc' * 0x5000)
    m.reg_write(UC_X86_REG_FPCW, 0x37f)
    nodes = (pool, pool+0x2000, pool+0x1000)
    ptrs = nodes[:count]
    for i, node in enumerate(ptrs):
        nxt = ptrs[i+1] if i+1 < count else 0
        prv = ptrs[i-1] if i else (0 if previous is None else pool + 0x3000)
        m.mem_write(node + 0x64, struct.pack('<I', nxt))
        m.mem_write(node + 0x68, struct.pack('<I', prv))
    if count and previous is not None:
        m.mem_write(pool + 0x3000, struct.pack('<I', previous))
    removed = pool + 0x4000
    m.mem_write(removed + 0x64, struct.pack('<I', ptrs[0] if count else 0))
    expected = bytearray(m.mem_read(pool, 0x5000))
    writes = []
    def observe(cpu, access, addr, size, value, data):
        writes.append((addr-pool, size, value & 0xffffffff))
    m.hook_add(u.UC_HOOK_MEM_WRITE, observe, begin=pool, end=pool+0x4fff)
    # Stack argument is the first suffix node; the separately integrated body
    # receives EDI=removed node and reads suffix from [EDI+64].
    sp = STACK + STACK_SIZE - 0x100
    m.mem_write(sp, struct.pack('<II', END, ptrs[0] if count else 0))
    m.reg_write(UC_X86_REG_ESP, sp)
    m.reg_write(UC_X86_REG_EBP, 0)
    m.reg_write(UC_X86_REG_EDI, 0)
    if mode == 'function':
        start = 0x489dd0
    else:
        m.reg_write(UC_X86_REG_EDI, removed)
        start = 0x48a5e5
    error = []
    def invalid(_uc, access, address, size, value, _data):
        error.append((access, address, size))
        return False
    m.hook_add(u.UC_HOOK_MEM_INVALID, invalid)
    try:
        m.emu_start(start, 0x48a613 if mode == 'inline' else END, count=LIMIT)
    except u.UcError as exc:
        if not error:
            raise RuntimeError(f'{label}/{mode}: Unicorn fault: {exc}') from exc
    require(not error, f'{label}/{mode}: invalid memory access {error}')
    require(m.reg_read(UC_X86_REG_EIP) == (0x48a613 if mode == 'inline' else END),
            f'{label}/{mode}: instruction limit or wrong exit at {m.reg_read(UC_X86_REG_EIP):08x}')
    require(m.reg_read(UC_X86_REG_ESP) == sp + (4 if mode == 'function' else 0), 'stack imbalance')
    stores = []
    n = 0 if previous is None else (previous + 1) & 0xffffffff
    for node in ptrs:
        for off, data in ((0, struct.pack('<I', n)), (0x6c, struct.pack('<f', n))):
            pos = node - pool + off
            expected[pos:pos+4] = data
            stores.append((pos, 4, int.from_bytes(data, 'little')))
        n = (n+1)&0xffffffff
    require(writes == stores, f'{label}/{mode}: unexpected writes {writes} vs {stores}')
    require(m.mem_read(pool, 0x5000) == expected, f'{label}/{mode}: changed pool')
    return dict(case=label, mode=mode, nodes=count, previous=previous, writes=writes)


def main():
    require(len(sys.argv) == 2, 'usage: token3f_renumber_x86.py /path/to/Game.exe')
    path = Path(sys.argv[1])
    raw = path.read_bytes()
    require(hashlib.sha256(raw).hexdigest() == EXPECTED_SHA256, 'Game.exe SHA-256 mismatch')
    pe = pefile.PE(data=raw, fast_load=True)
    require(pe.OPTIONAL_HEADER.ImageBase == BASE, 'unexpected PE image base')
    results = [run(pe, mode, label, count, prev)
               for label, count, prev in CASES for mode in ('function','inline')]
    print(json.dumps({'binary_sha256':EXPECTED_SHA256,'unicorn':u.__version__,
                      'entry':'00489dd0','inline_range':'0048a5e5..0048a613',
                      'cases':results}, sort_keys=True, separators=(',',':')))

if __name__ == '__main__':
    main()
