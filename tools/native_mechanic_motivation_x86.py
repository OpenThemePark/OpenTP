"""Use the project's SHA-bound Inc executable loader. Run with tools on PYTHONPATH."""
import struct
from native_path_search_x86_oracle import Native, BUFFER as PERSON, STACK, STOP
from unicorn.x86_const import (UC_X86_REG_ECX, UC_X86_REG_EIP, UC_X86_REG_EAX,
                               UC_X86_REG_ESP, UC_X86_REG_FPCW)

u = Native().uc

def store(addr, val):
    u.mem_write(addr, struct.pack('<f' if isinstance(val, float) else '<i', val))

def call(addr, stop=STOP):
    store(STACK + 0x8000, STOP)
    u.reg_write(UC_X86_REG_ESP, STACK + 0x8000)
    u.reg_write(UC_X86_REG_ECX, PERSON)
    u.reg_write(UC_X86_REG_FPCW, 0x37f)
    u.emu_start(addr, stop, count=2000)
    assert u.reg_read(UC_X86_REG_EIP) == stop
    return u.reg_read(UC_X86_REG_EAX)

def motivation():
    return struct.unpack('<f', u.mem_read(PERSON + 0x234, 4))[0]

# Data/levels/Standard.sam, AllStaffConstants, Mechanic and StaffAgencies.
for offset, value in [(0x60, 100000), (0x64, 5), (0x68, 2), (0x6c, 20),
                      (0x70, .2), (0x74, .75), (0x78, 1.), (0x7c, 3.),
                      (0x90, 25), (0x134, 80), (0x138, 20), (0x13c, 250)]:
    store(0xa02200 + offset, value)
for tier, mod in enumerate([10, 20, 30, 50]):
    for i, value in enumerate([6+tier, 6+tier, mod, mod, mod]):
        store(0xa02410 + tier*36 + i*4, value)

def set_staff(exp, wage, tier, value):
    u.mem_write(PERSON, bytes(0x600))
    u.mem_write(PERSON + 2, b'\x04')
    for offset, val in [(0x210, exp), (0x214, wage), (0x244, tier), (0x234, value)]:
        store(PERSON + offset, val)

for t, target in enumerate([130, 140, 150, 170]):
    for pay, m in [(target-1, 100.), (target, 50.25), (target+1, 98.), (target-1, 5.)]:
        set_staff(50000, pay, t, m)
        before = call(0x62e4c0)
        # Stop just before the separate strike branch, which calls the CRT RNG.
        call(0x62cda0, 0x62d016)
        print("pay", t, pay, m, motivation(), before, call(0x62e4c0))
    for exp in [0, 18321, 100000]:
        set_staff(exp, 50, t, 37.25)
        call(0x62a1c0)
        print("rest", t, exp, motivation())
for exp, wage, m in [(40000, 88, 100.), (1, 10, 0.), (100000, 9, 100.), (100001, 10, 100.)]:
    set_staff(exp, wage, 0, m)
    before = call(0x62e4c0)
    call(0x62cda0, 0x62d016)
    print("extra", exp, wage, m, motivation(), before, call(0x62e4c0))
