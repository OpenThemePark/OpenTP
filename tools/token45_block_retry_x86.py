"""Two native 0x45 writes on one block backend; fail only allocator call 2.
Adapted from person_replay_write_x86_probe. Synthetic capacity and CRT services.
"""
import json, struct, sys
from unicorn import Uc, UC_ARCH_X86, UC_MODE_32, UC_HOOK_CODE
from unicorn.x86_const import UC_X86_REG_EAX, UC_X86_REG_ECX, UC_X86_REG_ESP, UC_X86_REG_EIP
from token45_reader_x86 import mapped_pe, require, BASE

W, B, HEAP, SRC, DST = 0x2000000, 0x2000100, 0x2000200, 0x2001000, 0x2001200
STACK, STOP, CAP = 0x3000000, 0x2001f00, 8


def run(image, prefix, fail_at):
    base = BASE
    owner = 0xa03c70
    wrapper = owner + 12
    u = Uc(UC_ARCH_X86, UC_MODE_32)
    u.mem_map(base, (len(image)+4095) & ~4095)
    u.mem_write(base, image)
    u.mem_map(W, 0x2000)
    u.mem_map(STACK, 0x10000)
    u.mem_write(W, b'\xa5'*0x2000)
    def put(a, v):
        u.mem_write(a, struct.pack('<I', v & 0xffffffff))
    def get(a):
        return struct.unpack('<I', u.mem_read(a, 4))[0]
    put(owner, 1)
    put(owner+0x24, 0)
    put(wrapper, 0x93a0f0)
    put(wrapper+4, B)
    put(W+0x14, 7)
    put(B, 0x941a10)
    for off in range(0xc, 0x24, 4):
        put(B+off, 0)
    put(B+0x24, CAP)
    payload = bytes(range(65, 65+prefix))
    u.mem_write(SRC, payload or b'\xa5')
    statuses, diagnostics = [], []
    events, allocated, freed = [], [], []
    attempts = 0
    def hook(uc, address, length, user):
        nonlocal attempts
        if address in (0x41cf68, 0x41cf76, 0x41cf84):
            statuses.append(uc.reg_read(UC_X86_REG_EAX))
        if address == 0x403e45:
            sp = uc.reg_read(UC_X86_REG_ESP)
            diagnostics.append([get(sp+i) for i in range(4, 24, 4)])
            uc.reg_write(UC_X86_REG_EIP, get(sp))
            uc.reg_write(UC_X86_REG_ESP, sp+4)
            return
        if address not in (0x86fed9, 0x86fece):
            return
        sp = uc.reg_read(UC_X86_REG_ESP)
        arg = get(sp+4)
        if address == 0x86fed9:
            attempts += 1
            require(arg == CAP+0x14, 'allocation size')
            result = 0 if attempts == fail_at else HEAP+len(allocated)*0x40
            events.append(['allocate', arg, result, get(B+0xc), get(B+0x10), get(B+0x1c), get(B+0x20)])
            if result:
                allocated.append(result)
            uc.reg_write(UC_X86_REG_EAX, result)
        else:
            require(arg in allocated and arg not in freed, 'exactly-once block free')
            freed.append(arg)
            events.append(['free', arg])
            # Poison freed allocations; native cleanup must have cached next first.
            uc.mem_write(arg, b'\xdd'*(CAP+0x14))
        uc.reg_write(UC_X86_REG_EIP, get(sp))
        uc.reg_write(UC_X86_REG_ESP, sp+4)
    u.hook_add(UC_HOOK_CODE, hook)
    def invoke(entry, receiver, *args):
        sp = STACK+0x8000
        for i, v in enumerate((STOP,)+args):
            put(sp+4*i, v)
        u.reg_write(UC_X86_REG_ESP, sp)
        u.reg_write(UC_X86_REG_ECX, receiver)
        u.emu_start(entry, STOP, count=20000)
        require(u.reg_read(UC_X86_REG_EIP) == STOP, 'bounded return')
        require(u.reg_read(UC_X86_REG_ESP) == sp+4*(1 if entry == 0x48dd90 else len(args)+1), 'stack cleanup')
        return u.reg_read(UC_X86_REG_EAX)
    require(invoke(0x40704a, wrapper, SRC, prefix) == prefix, 'alignment prefix')
    for value in (0x5600, 0x1234):
        invoke(0x48dd90, 0, W, value)
    require(diagnostics == [[2, 0x9a70e8, 69, 7, v] for v in (0x5600, 0x1234)], 'diagnostics')
    expected = [1, 2, 2, 1, 2, 2]
    if fail_at:
        expected[1 if prefix == 6 else 2] = 1
    require(statuses == expected, f'counts {statuses} expected {expected}')
    require(attempts == (3 if fail_at else 2) and len(allocated) == 2, 'retry attempts')
    require(invoke(0x7ce6d0, wrapper, 0, 0) == 0, 'rewind')
    n = invoke(0x4026c1, wrapper, DST, 20)
    data = bytes(u.mem_read(DST, n))
    first = '4507000056' if not fail_at else ('45070056' if prefix == 6 else '45070000')
    require(data == payload + bytes.fromhex(first + '4507003412'), f'bytes {data.hex()}')
    require(get(B+28) == n == get(B+32), 'cursor')
    invoke(get(0x941a10+0x24), B)
    require(freed == allocated, 'release')
    return dict(prefix=prefix, fail_at=fail_at, statuses=statuses, events=events,
                diagnostics=diagnostics, readback=data[prefix:].hex())


if __name__ == '__main__':
    digest, image = mapped_pe(sys.argv[1])
    print(json.dumps(dict(sha256=digest, capacity=CAP, cases=[run(image, p, f)
          for p in (4, 6) for f in (None, 2)]), sort_keys=True, separators=(',', ':')))
