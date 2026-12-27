"""Inc 3180. Run with tools/ on PYTHONPATH and the existing x86 oracle environment.

Synthetic records, unmodified Game.exe instructions. Test isolated slices only.
No actual game, rendered UI, save, unlock, path, animation or chart side effects.
"""
import json
import struct
from unicorn import UC_HOOK_CODE
from unicorn.x86_const import (UC_X86_REG_EAX as A, UC_X86_REG_EBP as BP,
    UC_X86_REG_EBX as B, UC_X86_REG_ECX as C, UC_X86_REG_EDX as D,
    UC_X86_REG_EDI as DI, UC_X86_REG_ESI as SI, UC_X86_REG_EIP as IP,
    UC_X86_REG_ESP as SP, UC_X86_REG_FPCW as CW)
from native_path_search_x86_oracle import Native, EXE_SHA256, TILES, STACK, STOP

u = Native().uc
staff, ride, definition, finance, challenge = [STACK + i * 0x1000 for i in range(5)]
sp = STACK + 0x8000

def put(a, x, f='I'):
    u.mem_write(a, struct.pack('<' + f, x))

def get(a, f='I'):
    return struct.unpack('<' + f, u.mem_read(a, struct.calcsize('<' + f)))[0]

def hook(u, pc, size, data):
    if pc in (0x5d0f90, 0x43c700):  # sprite selection and type definition lookup
        top = u.reg_read(SP)
        if pc == 0x43c700:
            assert get(top+4, 'H') == 3180
            u.reg_write(A, definition)
        u.reg_write(SP, top + 8)
        u.reg_write(IP, get(top))
    elif pc in (0x5951b6, 0x5952b8, 0x5da813, 0x5da845, 0x5c52ac, 0x5c52bb, 0x5e2c02):
        u.emu_stop()

u.hook_add(UC_HOOK_CODE, hook)
u.reg_write(CW, 0x027f)

def run(start, end=STOP):
    u.reg_write(SP, sp)
    put(sp, STOP)
    u.emu_start(start, end, count=2000)
    return u.reg_read(IP)

put(0xade6b0, TILES)
put(TILES+0x1eab5a, 11, 'H')
put(0xaa18b0+11*20, finance)
put(0xaa18b0+7*20, ride)
put(ride+0x16, 3180, 'H')
put(staff+2, 4, 'B')
put(staff+0x5d8, 7, 'H')
put(0xa02260, 100000)
put(0xa02290, 25)
put(0xa02334, 80)
put(0xa02338, 20)
for level in (1, 2):
    put(definition+0x2ac+72*level, 250)
    put(definition+0x2b0+72*level, 2*level)

out = dict(sha256=EXE_SHA256, affordability=[], timers=[], finish=[], threshold=[])
for level in (1, 2):
    for cash in (249, 250, 251):
        u.reg_write(B, ride)
        u.reg_write(DI, cash)
        put(sp+0x20, -level, 'i')
        put(sp+0x28, 1)
        pc = run(0x595183)
        assert pc == (0x5951b6 if cash > 250 else 0x5952b8), hex(pc)
        out['affordability'].append([-level, cash, pc == 0x5951b6])
    for xp, motivation, wage in ((0,100,20), (18000,100,20), (18000,57.75,20),
                                 (50000,100,20), (100000,100,20), (100001,100,20), (50000,100,9),
                                 (50000,100,10), (50000,99.99,10), (50000,100,0xffffffff)):
        put(staff+0x210, xp)
        put(staff+0x214, wage)
        put(staff+0x234, motivation, 'f')
        put(ride+0x64, level-1, 'B')
        put(ride+0xa0, 2)
        u.reg_write(C, staff)
        put(sp+4, 0x16)
        assert run(0x5da150) == STOP
        effective = min(100000, max(1, xp - (100-int(motivation))*25))
        factor = 200 if wage < 10 else 80 - ((effective*16384//100000)*60//16384)
        assert get(staff+0x1b4) == 0x16
        assert get(staff+0x5d4) == 2*level*factor, (get(staff+0x5d4), factor)
        out['timers'].append([level, xp, motivation, wage, factor, get(staff+0x5d4)])
    for timer in (1, 0):
        put(staff+0x5d4, timer)
        u.reg_write(SI, staff)
        u.reg_write(DI, ride)
        assert run(0x5da7dd) == (0x5da845 if timer else 0x5da813)
        assert get(staff+0x5d4) == 0
    for state in (1, 2):
        put(ride+0xa0, state)
        put(ride+0x64, level-1, 'B')
        put(ride+0x72, 12, 'H')
        put(ride+0x78, 1)
        u.reg_write(SI, ride)
        u.reg_write(BP, 0)
        assert run(0x5e293d, 0x5e2944) == 0x5e2944  # skip script V8 write
        assert run(0x5e2949, 0x5e296f) == (0x5e296f if state == 2 else 0x5e2c02)
        new = get(ride+0x64, 'B')
        assert new == level - 1 + (state == 2)
        assert (get(ride+0x54, 'f'), get(ride+0x72, 'H'), get(ride+0x78)) == (100, 0, 0)
        price = 0
        if state == 2:
            u.reg_write(BP, definition)
            assert run(0x5e2a7c, 0x5c07b0) == 0x5c07b0
            assert u.reg_read(C) == finance
            price = get(u.reg_read(SP)+4)
            assert price == 250
        out['finish'].append([state, level-1, new, price])

for level in range(4):
    put(ride+0x64, level, 'B')
    u.reg_write(BP, 0)
    u.reg_write(D, ride)
    u.reg_write(SI, challenge)
    assert run(0x5c52a3) == (0x5c52bb if level >= 2 else 0x5c52ac)
    assert get(challenge+0x74) == int(level >= 2)
    out['threshold'].append([level, get(challenge+0x74)])
print(json.dumps(out, indent=2))
