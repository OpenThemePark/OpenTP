"""Inc. Trace the type 19 dispatch through the original 005c7930 slot scan.
The control mode getter is supplied. Stop before a measurement or offer scan.
"""
import json
from struct import pack, unpack
from unicorn import UC_HOOK_CODE
from unicorn.x86_const import UC_X86_REG_EAX as AX, UC_X86_REG_ECX as CX, UC_X86_REG_EIP as IP, UC_X86_REG_ESP as SP
from native_path_search_x86_oracle import Native, EXE_SHA256, EXTRA, STACK, STOP

u = Native().uc
entity, mode, sp = EXTRA + 0x10000, EXTRA + 0x20000, STACK + 0x8000
def read(addr):
    return unpack('<I', u.mem_read(addr, 4))[0]

def supply_mode(uc, pc, size, data):
    top = uc.reg_read(SP)
    assert read(top) == 0x5c793d
    uc.reg_write(AX, mode)
    uc.reg_write(SP, top + 4)
    uc.reg_write(IP, read(top))

def stop(uc, pc, size, data):
    uc.emu_stop()

u.hook_add(UC_HOOK_CODE, supply_mode, begin=0x406221, end=0x406221)
for dest in (0x5c79ef, 0x5c7a57, 0x5c7b40):
    u.hook_add(UC_HOOK_CODE, stop, begin=dest, end=dest)
assert read(0x637850 + 18*4) == 0x63772a
u.mem_write(0xc64e59, b'\1')
u.mem_write(0xc65b80, pack('<I', 0))
u.mem_write(mode, pack('<I', 0))
cases = []
for slot in range(10):
    for state, target in enumerate([0x5c7b40, 0x5c7b40, 0x5c79ef, 0x5c7a57, 0x5c7b40]):
        u.mem_write(entity, bytes(0x600))
        u.mem_write(entity+2, bytes([19]))
        u.mem_write(entity+0x5c0, b'\1')
        address = entity + 0x18 + 0x90*slot
        u.mem_write(address + 0x88, pack('<I', state))
        for _ in range(3):
            u.mem_write(sp, pack('<I', STOP))
            u.reg_write(SP, sp)
            u.reg_write(CX, entity)
            u.emu_start(0x6375e0, STOP, count=1000)
            assert u.reg_read(IP) == target
            if state in (2, 3):
                assert u.reg_read(CX) == address
        cases.append([slot, state, hex(target)])
print(json.dumps(dict(sha256=EXE_SHA256, calls_per_case=3, cases=cases)))
