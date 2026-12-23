"""Original 89d710/89d850/89d7b0 -> 89d8e0. Only heap 86fed9 is supplied.
Zeroed owner and poison-filled heap are fixtures, not production construction.
"""
import hashlib
import json
import sys
import pefile
from unicorn import Uc, UC_ARCH_X86, UC_MODE_32, UC_HOOK_CODE
from unicorn.x86_const import UC_X86_REG_EAX as AX, UC_X86_REG_ECX as CX
from unicorn.x86_const import UC_X86_REG_ESP as SP, UC_X86_REG_EIP as IP
from receiver_slot24_x86_probe import ROOT, SHA, OWNER, FIRST, check, words

HEAP, STOP, STACK, OUT = 0x86fed9, OWNER+0x100, OWNER+0x2000, OWNER+0x200


def main(n):
    check(n in (1, 2, 3, 655, 656), 'unplanned size')
    raw = (ROOT/'OGData/Game.exe').read_bytes()
    check(hashlib.sha256(raw).hexdigest() == SHA, 'Game.exe')
    pe = pefile.PE(data=raw, fast_load=True)
    u = Uc(UC_ARCH_X86, UC_MODE_32)
    u.mem_map(OWNER, FIRST-OWNER+n*0x2000)
    u.mem_map(0x89d000, 4096)
    u.mem_write(0x89d000, pe.get_data(0x49d000, 4096))
    u.mem_map(HEAP & ~4095, 4096)
    allocations = []

    def get(a):
        return int.from_bytes(u.mem_read(a, 4), 'little')

    def heap(cpu, pc, size, data):
        sp = cpu.reg_read(SP)
        check(get(sp+4) == 8012 and get(sp) == 0x89d86d, 'allocation')
        addr = FIRST+len(allocations)*8192 if len(allocations) < n else 0
        allocations.append(addr)
        if addr:
            cpu.mem_write(addr, b'\xa5'*8012)
        cpu.reg_write(AX, addr)
        cpu.reg_write(SP, sp+4)
        cpu.reg_write(IP, get(sp))

    u.hook_add(UC_HOOK_CODE, heap, begin=HEAP, end=HEAP)

    def call(pc, arg):
        u.mem_write(STACK, words(STOP, arg))
        u.reg_write(SP, STACK)
        u.reg_write(CX, OWNER)
        u.emu_start(pc, STOP, count=20000)
        check(u.reg_read(IP) == STOP and u.reg_read(SP) == STACK+8, (pc, arg))
        return u.reg_read(AX)

    for i in range(n):
        u.mem_write(OUT, words(0xdeadbeef))
        check(call(0x89d710, OUT) == OUT and get(OUT) == 0, i)
    check(len(allocations) == n and get(OWNER+28) == FIRST, 'head')
    total = n*100
    def entry(i):
        return allocations[i//100]+12+80*(i%100) if 0 <= i < total else 0

    check(get(OWNER+32) == entry(total-1) and get(OWNER+40) == n and
          get(OWNER+44) == total, 'owner counters')
    for i, block in enumerate(allocations):
        expected = bytearray(words(0x948cb0,8000,allocations[i+1] if i+1<n else 0))
        for j in range(i*100, (i+1)*100):
            expected += b'\xa5'*44 + words(j,0,entry(j-1),entry(j+1)) + b'\xa5'*20
        check(u.mem_read(block,8012) == expected, ('block',i))
    selectors = range(65536) if n == 2 else sorted({0,99,100,199,200,65535,min(total-1,65535),min(total,65535)})
    for key in selectors:
        check(call(0x89d8e0,key) == entry(key), key)
    for key in (0x80000064,0xffffffff):
        check(call(0x89d8e0,key) == entry(key & 65535), key)
    def image():
        return u.mem_read(OWNER,128) + u.mem_read(FIRST,n*8192)
    before = image()
    check(call(0x89d710,OUT) == OUT and get(OUT) == 0xffffffff, 'failure result')
    check(len(allocations) == n+1 and not allocations[-1] and image() == before, 'failed allocation mutated state')
    print(json.dumps(dict(blocks=n,entries=total,lookups=len(selectors)+2,failed_allocation_preserved=True,sha=SHA)))


if __name__ == '__main__':
    main(int(sys.argv[1]))
