"""Inc. Run from the project with tools and the pinned oracle modules in PYTHONPATH.
The final rendering/track refresh at 004890b0 is the only substituted callee.
No installation, replay or profile is changed.
"""
import json
import math
import struct
from unicorn import UC_HOOK_CODE
from unicorn.x86_const import UC_X86_REG_EIP as IP, UC_X86_REG_ESP as SP
from native_path_search_x86_oracle import Native, EXE_SHA256, EXTRA, STACK, STOP

u = Native().uc
ride, control, station, first, last, before, head, result = [EXTRA + i * 0x400 for i in range(8)]
asset, model, nodes, handles, matrix = [EXTRA + i * 0x400 for i in range(8, 13)]
sp = STACK + 0x8000


def put(address, fmt, *values):
    u.mem_write(address, struct.pack('<' + fmt, *values))


def get(address, fmt='I'):
    return struct.unpack('<' + fmt, u.mem_read(address, struct.calcsize('<' + fmt)))[0]


def skip_refresh(cpu, pc, length, context):
    top = cpu.reg_read(SP)
    assert get(top) == 0x4896a7 and get(top + 8) == head
    cpu.reg_write(SP, top + 4)
    cpu.reg_write(IP, get(top))


def case(dx, dz, base, *, special=False, first_stage=False, loop=True, y1=11, y2=90, initial=15):
    # Synthetic local model limits +bc/+c0 deliberately separate from the
    # min/max SAM constraints at +68/+6c. They affect only normalized loft.
    u.mem_write(ride, bytes(0x4000))
    put(0xa14c34, 'I', ride)
    put(ride + 0x118, 'f', initial)
    put(ride + 0x3c + 0x18, 'I', head)
    put(control, 'I', 0x4004 if loop else 4)
    put(control + 0x68, 'ff', 10, 100)
    put(control + 0xbc, 'ff', 8, 108)
    put(first + 0x18, 'I', control)
    put(first + 0x1c, 'fff', 100, y1, 200)
    put(head + 0x100, 'I', first)
    put(head + 0xe8, 'f', -1234)
    put(last + 0x18, 'I', control)
    put(last + 0x1c, 'fff', 100 + dx, y2, 200 + dz)
    put(last + 0x2c, 'I', first)
    put(before + 0x100, 'I', station)
    put(station + 4, 'I', int(special))
    put(station + 0x18, 'I', control)
    put(before + 0x50, 'f', base if special else -111)
    put(before + 0x70, 'I', 42)
    put(0xa327a4 + 42*4, 'I', asset)
    put(asset + 8, 'I', model)
    put(model + 0x28, 'I', nodes)
    put(nodes + 4, 'I', handles)
    put(control + 0x2c, 'I', 3)
    put(handles + 3*20 + 4, 'I', matrix)
    put(matrix + 0x34, 'f', base if not special else -222)
    put(sp, '8I', STOP, last, control, head, before, int(first_stage), 0, result)
    u.reg_write(SP, sp)
    u.emu_start(0x472000, STOP, count=5000)
    assert u.reg_read(IP) == STOP
    proposed = get(result, 'f')
    written = get(head + 0xe8, 'f')
    pair = loop and not first_stage
    expected = base + .5 * math.hypot(dx, dz) if pair else initial
    assert math.isclose(proposed, expected, abs_tol=.00001)
    assert math.isclose(written, (proposed - 8)/100 if pair else -1234, abs_tol=.000001)
    # The unconsumed returned normalized float must be popped before the next case.
    u.mem_write(STOP, bytes.fromhex('dd d8'))
    u.emu_start(STOP, STOP + 2, count=1)
    return dict(dx=dx, dz=dz, base=base, initial=initial, y1=y1, y2=y2,
                special=special, loop=loop, first_stage=first_stage,
                requested=proposed, head=None if written == -1234 else written)


if __name__ == '__main__':
    u.hook_add(UC_HOOK_CODE, skip_refresh, begin=0x4890b0, end=0x4890b0)
    assert get(0x46e209) == 0x4004 and get(0x93aa78,'f') == .5 and get(0x93a238,'f') == 10
    print(json.dumps(dict(sha256=EXE_SHA256, cases=[
        case(30, 0, 15), case(-30, 0, 15, special=True),
        case(30, 0, 15, y1=91, y2=-7), case(-30, 20, 15), case(0, -30, 45),
        case(30, 0, 15, first_stage=True), case(30, 0, 15, loop=False),
        case(30, 0, 15, initial=47), case(30, 0, 93)
    ]), indent=2))
