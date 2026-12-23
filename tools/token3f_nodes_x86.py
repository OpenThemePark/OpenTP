"""Validate the two 00481120 calls in 0048d7b0. Only 00487270 is a fixture."""
import hashlib
import json
from pathlib import Path
import struct
import sys
import pefile
import unicorn as u
from unicorn.x86_const import UC_X86_REG_EIP, UC_X86_REG_ESP, UC_X86_REG_EAX
from decompilation_progress import EXPECTED_SHA256

raw = Path(sys.argv[1] if len(sys.argv)>1 else 'OGData/Game.exe').read_bytes()
if hashlib.sha256(raw).hexdigest() != EXPECTED_SHA256:
    raise ValueError('wrong Game.exe')
pe = pefile.PE(data=raw, fast_load=True)
from itertools import product

OWNER, CURRENT = 0xa14c34, 0xa255b0
STACK, END = 0x3000800, 0x48dff0
ROOTS = (0x2000000, 0x2001000)


def run(i, j, swap):
    m = u.Uc(u.UC_ARCH_X86, u.UC_MODE_32)
    for page in (0x404000, 0x407000, 0x481000, 0x487000, 0x48d000):
        m.mem_map(page, 4096, u.UC_PROT_READ | u.UC_PROT_EXEC)
        m.mem_write(page, pe.get_data(page - pe.OPTIONAL_HEADER.ImageBase, 4096))
    for page in (*ROOTS, 0xa14000, 0xa25000, STACK & ~4095):
        m.mem_map(page, 4096, u.UC_PROT_READ | u.UC_PROT_WRITE)

    def put(a, *values):
        m.mem_write(a, struct.pack('<' + 'I'*len(values), *values))

    def get(a):
        return struct.unpack('<I', m.mem_read(a, 4))[0]

    chains = {}
    for root in ROOTS:
        nodes = [root + x for x in (0x400, 0x900, 0x200)] + [0]
        chains[root] = nodes
        put(root + 0x54, nodes[0])
        for a,b in zip(nodes, nodes[1:]):
            put(a + 0x64, b)
    put(OWNER, ROOTS[0])
    put(CURRENT, 0xdeadbeef)
    put(STACK, END, 0xaaaa0000 | i, 0xbbbb0000 | j)
    m.reg_write(UC_X86_REG_ESP, STACK)
    calls, reads, stores = [], [], []

    def data(cpu, kind, a, n, value, _):
        if kind == u.UC_MEM_READ:
            reads.append((a,n))
        else:
            stores.append((a,n,value))

    def boundary(cpu, pc, size, _):
        sp = cpu.reg_read(UC_X86_REG_ESP)
        calls.append((get(sp), get(sp+4), get(CURRENT)))
        if swap and len(calls) == 1:
            put(OWNER, ROOTS[1])
        cpu.reg_write(UC_X86_REG_EAX, 0xdeadbeef)
        cpu.reg_write(UC_X86_REG_ESP, sp+4)
        cpu.reg_write(UC_X86_REG_EIP, get(sp))

    for lo,hi in ((ROOTS[0], ROOTS[1]+4095), (OWNER,OWNER+3), (CURRENT,CURRENT+3)):
        m.hook_add(u.UC_HOOK_MEM_READ | u.UC_HOOK_MEM_WRITE, data, begin=lo, end=hi)
    m.hook_add(u.UC_HOOK_CODE, boundary, begin=0x487270, end=0x487270)
    m.emu_start(0x48d7b0, END, count=160)
    expected_reads, expected_calls = [], []
    for root, index, ret in ((ROOTS[0],i,0x48d7d5), (ROOTS[int(swap)],j,0x48d7fa)):
        expected_reads.extend([(OWNER,4), (root+0x54,4)])
        expected_reads.extend((node+0x64,4) for node in chains[root][:index])
        expected_calls.append((ret,1,chains[root][index]))
    expected_stores = [(CURRENT,4,x[2]) for x in expected_calls]
    if (calls, reads, stores) != (expected_calls, expected_reads, expected_stores):
        raise ValueError(('trace mismatch',i,j,swap,calls,reads,stores))
    if m.reg_read(UC_X86_REG_EIP)!=END or m.reg_read(UC_X86_REG_ESP)!=STACK+4:
        raise ValueError('bad return')
    return dict(indices=[i,j], swap=swap, calls=calls, reads=reads, stores=stores)


cases = [run(*args) for args in product(range(4), range(4), (False,True))]
print(json.dumps(dict(binary=EXPECTED_SHA256, unicorn=u.__version__, entry='0048d7b0',
                      stub='00487270', cases=cases), separators=(',',':')))
