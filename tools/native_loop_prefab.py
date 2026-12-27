"""Inc. Native widget lookup, tool flags, generated coordinates and accepted-click dispatch.
Tool setup/refresh helpers and the two callees of the final placement dispatch
are replaced. The counter update runs independently. No UI, park,
cell permissions or track validity simulated. Run in a separate Python process.
"""
from native_loop_loft import (u, put, get, sp, ride, last, head, control, result,
    SP, IP, EXE_SHA256, STOP, UC_HOOK_CODE, skip_refresh, case)
from unicorn.x86_const import UC_X86_REG_EDX as D, UC_X86_REG_EAX as A, UC_X86_REG_FPCW
from math import hypot, trunc
import json

u.reg_write(UC_X86_REG_FPCW, 0x27f)
def run(start, end=STOP, *args):
    put(sp, 'I'*(1+len(args)), STOP, *args)
    u.reg_write(SP, sp)
    u.emu_start(start, end, count=1000)
    assert u.reg_read(IP) == end
    return u.reg_read(A)

def dispatch(cpu, pc, length, context):
    top = cpu.reg_read(SP)
    if pc == 0x474b60:
        assert get(top) in (0x660abb, 0x660b20)
        placed.append([get(top+4), get(top+8)])
    else:
        assert get(top) == 0x660ac9
    cpu.reg_write(A, 1)
    cpu.reg_write(SP, top+4)
    cpu.reg_write(IP, get(top))

for start in (0x474b60, 0x485b30):
    u.hook_add(UC_HOOK_CODE, dispatch, begin=start, end=start)
u.hook_add(UC_HOOK_CODE, skip_refresh, begin=0x4890b0, end=0x4890b0)
def bypass_setup(cpu, pc, length, context):
    top = cpu.reg_read(SP)
    cpu.reg_write(SP, top+(8 if pc == 0x41cd50 else 4))
    cpu.reg_write(IP, get(top))

for start in (0x486720,0x485690,0x48aff0,0x41cd50,0x4748c0):
    u.hook_add(UC_HOOK_CODE,bypass_setup,begin=start,end=start)

def count_one(remaining):
    run(0x474d3f,0x474e23 if remaining else 0x474d70)
    assert get(0xa25640) == remaining
    assert get(0xa25634) == (flags if remaining else 0)

def click():
    placed.clear()
    run(0x660a6b,0x660b2b)
    return placed.copy()

put(0xb13734, 'B', 1)
assert get(0x93abb4, 'f') == 4
commands, examples = [], []
for button, label, cmd, stop, fn, flags in (
    ('cb_loop',0x9bb170, 2,0x52e3d4,0x487830,0x40),
    ('cb_prefabloop',0x9bb300,0x400,0x52e3e1,0x4877f0,0x4040)):
    u.mem_write(result, button.encode('ascii')+bytes(1))
    value = run(0x84ffb6, STOP, result, 47)
    assert value == get(label)
    u.reg_write(D,cmd)
    run(0x52e3cd,stop)
    widget = get(sp-4)
    assert widget == get(label-26,'H')
    commands.append(dict(button=button, hash=hex(value), widget=hex(widget), command=hex(cmd),
                         start=hex(fn), flags=hex(flags)))
    for px, py in [(55,60),(65,60),(60,55),(60,65),(55,55),(65,65),(55,65),(65,55),(55,58)]:
        cx, cy = 60, 60
        put(0xa14c34,'I',ride)
        put(ride+4,'I',control)
        put(control,'I',2)
        put(ride+0x3c,'I',0)
        put(ride+0x58,'I',head)
        put(head+0x100,'I',last)
        put(last+0xc,'II',px,py)
        put(0xa25634,'I',0)
        put(0xa25640,'I',0)
        put(head+8,'I',0)
        run(0x48ab40, STOP, cmd)
        assert get(0xa25634)==flags and get(0xa25640)==2
        auto = run(0x48de00)
        assert auto == (cmd == 0x400)
        placed = []
        put(sp+0x28,'II',cx,cy)
        if auto:
            run(0x48de20, STOP, cx, cy, result, result+4)
            sx, sy = get(result), get(result+4)
            size = hypot(px-cx,py-cy)
            assert sx == trunc(cx + 4*(px-cx)/size) and sy == trunc(cy+4*(py-cy)/size)
            put(sp+8,'I',sx)
            put(sp+0x34,'I',sy)
        first = click()
        assert first == ([[cx,cy],[sx,sy]] if auto else [[cx,cy]])
        count_one(1)
        if not auto:
            put(sp+0x28,'II',56,60)
            assert click() == [[56,60]]
        count_one(0)
        put(head+8,'I',0xe0)
        run(0x48ab40, STOP, cmd)
        assert get(0xa25634)==0x40 and get(0xa25640)==1 and run(0x48de00)==0
        put(sp+0x28,'II',56,60)
        assert click() == [[56,60]]
        count_one(0)
        proposed = case(10*(sx-cx),10*(sy-cy),15)['requested'] if auto else None
        examples.append(dict(button=button, previous=[px,py], placed=first, height_if_base_15=proposed))
print(json.dumps(dict(sha256=EXE_SHA256, commands=commands, examples=examples),indent=2))
