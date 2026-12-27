"""Synthetic records, SHA-bound native project creation, catalogue lookup and unlock.
Set PYTHONPATH to project/tools and the venv used by native_path_search_x86_oracle.
No gameplay, UI, accounting, event dispatch, or archive loading in this witness.
"""
import json
import struct
from native_path_search_x86_oracle import Native, EXE_SHA256, TILES, STACK, STOP
from unicorn.x86_const import (UC_X86_REG_EAX as A, UC_X86_REG_ECX as C,
    UC_X86_REG_ESI as SI, UC_X86_REG_EIP as IP, UC_X86_REG_ESP as SP, UC_X86_REG_FPCW as CW)

u = Native().uc
project, definition, catalogue, sp = STACK, STACK+0x1000, TILES+0x1e9618, STACK+0x8000

def put(a, x, f='I'):
    u.mem_write(a, struct.pack('<' + f, x))

def get(a, f='I'):
    return struct.unpack('<' + f, u.mem_read(a, struct.calcsize('<' + f)))[0]

def create(start):
    u.mem_write(project, bytes(36))
    u.reg_write(C, project)
    u.reg_write(SP, sp)
    put(sp, STOP)
    put(sp+4, definition)
    u.emu_start(start, STOP, count=500)
    assert u.reg_read(IP) == STOP
    if not u.reg_read(A) & 255:
        return None
    assert get(project+16, 'H') == 3180
    return [get(project+8), get(project+18, 'B'), get(project+19, 'B'), get(project+20, 'f')]

def finish():
    u.reg_write(SI, project)
    u.reg_write(SP, sp)
    put(project+28, get(project+20, 'f'), 'f')
    u.emu_start(0x620017, 0x620065, count=100)
    assert u.reg_read(IP) == 0x620065
    assert get(catalogue+16, 'B') == 1
    assert get(catalogue+20) == get(project+19, 'B')

u.reg_write(CW, 0x027f)
put(0xade6b0, TILES)
put(0xa02598, 1, 'f')  # Standard.sam Research.CostScaleUp
put(catalogue+0x1518, 1)
put(catalogue, 3180, 'H')
put(definition, 3180, 'H')
put(definition+0x250, 6, 'B')  # deliberately nonzero group on the base
for tier in range(3):
    put(definition+0x274+72*tier, 1)
out = dict(sha256=EXE_SHA256, cases=[])
for base, one, two, category, linked, expected in (
    (0, 100, 100, 0, 0, [1, 2]), (300, 200, 200, 0, 0, [0, 1, 2]),
    (300, 0, 100, 0, 0, [0, 2]), (0, -1, 100, 0, 0, [2]),
    (0, 0, 0, 0, 0, []), (0, 100, 0, 0, 0, [1]),
    (0, 100, 100, 4, 0, []), (0, 100, 100, 0, 5, [])):
    put(catalogue+16, 0)
    put(catalogue+20, 0)
    put(definition+0x24c, linked)
    put(definition+0x254, category)
    for tier, value in enumerate((base, one, two)):
        put(definition+0x270+72*tier, value, 'i')
    steps = []
    for n in range(4):
        state = create(0x61fd50 if n == 0 else 0x61fe70)
        steps.append([get(catalogue+16, 'B'), get(catalogue+20), state])
        if not state:
            break
        if state[2] > 0:
            assert state[:2] == [4, 0]
            assert state[2] == get(catalogue+20)+1
        finish()
    assert [s[2][2] for s in steps if s[2]] == expected
    assert steps[-1][1] == (0 if linked or category == 4 else 2)
    out['cases'].append(dict(costs=[base, one, two], category=category, linked=linked, steps=steps))
print(json.dumps(out, indent=2))
