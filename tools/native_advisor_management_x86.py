"""Replay Inc management advice on synthetic records and verify the speech bank.
Use project/tools plus the native oracle environment on PYTHONPATH. No game launch.
Controls are injected at the staff-count and two map-survey function boundaries.
Park gate, 32-slot candidate scan, finance, loan scan and all four scores run natively.
"""
import json
import struct
from unicorn import UC_HOOK_CODE
from unicorn.x86_const import (UC_X86_REG_EAX as A, UC_X86_REG_ECX as C,
    UC_X86_REG_ESP as SP, UC_X86_REG_EIP as IP)
from native_path_search_x86_oracle import Native, EXE_SHA256, TILES, STACK, STOP, ROOT

u = Native().uc
settings, account, sp = STACK, STACK+0x1000, STACK+0x8000
def put(a, x, f='I'):
    u.mem_write(a, struct.pack('<' + f, x))
def get(a):
    return struct.unpack('<I', u.mem_read(a, 4))[0]

def standin(u, pc, size, data):
    top = u.reg_read(SP)
    if pc == 0x5b2db0:
        assert get(top+4) == 5
    elif pc == 0x5b0520:
        assert get(top+4) == 0
    u.reg_write(A, {0x5b2db0: staff, 0x5b80d0: dirty, 0x5b0520: cells}[pc])
    u.reg_write(SP, top + (4 if pc == 0x5b80d0 else 8))
    u.reg_write(IP, get(top))

for function in (0x5b2db0, 0x5b80d0, 0x5b0520):
    u.hook_add(UC_HOOK_CODE, standin, begin=function, end=function)
def run(entry):
    put(sp, STOP)
    u.reg_write(SP, sp)
    u.reg_write(C, settings)
    u.emu_start(entry, STOP, count=2000)
    assert u.reg_read(IP) == STOP
    return struct.unpack('<i', struct.pack('<I', u.reg_read(A)))[0]

sam = {}
for line in (ROOT/'OGData/Data/Advisor/Advisor.sam').read_text('latin1').splitlines():
    fields = line.split('#')[0].split()
    if len(fields) >= 2:
        sam[fields[0]] = fields[1]
put(0xade6b0, TILES)
put(TILES+0x1eab5a, 11, 'H')
put(0xaa18b0+11*20, account)
put(0xb20024, 0)
put(settings+0x28, 1)
for i, key in enumerate(('1.ScorePerLitterPoint','1.LitterPointCutoffLow','1.LitterPointCutoffHigh',
        '2.ScorePerLitterPoint','2.LitterPointCutoffLow','3.IdealDevelopedCellsPerHandyman',
        '3.ScorePerExtra10Cells','3.MinCellsForConsideration')):
    put(settings+0x224+4*i, int(sam['StaffHireHandymen'+key]))
put(settings+0x4a4, int(sam['WealthHigh.MoreMoneyThan']))
put(settings+0x4a8, int(sam['WealthHigh.Score']))
out = dict(sha256=EXE_SHA256, cleaners=[], cash=[], speech={})
for staff, dirty, cells, closed, candidate, selection in (
    (0,0,0,0,1,1),(0,4,0,0,1,1),(0,5,0,0,1,1),(0,25,0,0,1,1),
    (0,26,0,0,1,1),(0,100,0,0,1,1),(0,25,0,0,1,0),(0,26,0,0,1,0),
    (0,26,0,1,1,1),(0,26,0,0,0,1),(0,26,1000,0,1,1),(1,26,405,0,1,1),
    (1,26,406,0,1,1),(2,26,806,0,1,1),(1,26,406,0,0,1),(1,26,406,0,1,0)):
    put(TILES+0x1eab44, closed)
    put(TILES+31*32+0x11, candidate, 'B')
    put(TILES+31*32+0x12, 1, 'B')  # held; active is sufficient
    put(settings+0x28, selection)
    scores = [run(a) for a in (0x71c930,0x71ca20,0x71cae0)]
    expected = [0,0,0]
    if candidate and not closed:
        if staff == 0 and selection and dirty <= 25: expected[0] = 3*dirty-3
        if staff == 0 and dirty >= 26: expected[1] = 3*dirty-26
        if staff and selection and cells >= 300: expected[2] = max(0, 2*(cells-400*staff))
    assert scores == expected, (scores, expected)
    out['cleaners'].append([staff, dirty, cells, closed, candidate, selection, scores])
for balance, loans, selection in ((-1,0,1),(200000,0,1),(200001,0,1),(200001,1,1),(200001,0,0)):
    put(settings+0x28, selection)
    put(account+0x14, balance, 'i')
    put(account+0x30+7*32, loans)
    score = run(0x71fef0)
    assert score == (40 if selection and balance > 200000 and not loans else 0)
    out['cash'].append([balance, loans, selection, score])
with (ROOT/'OGData/Data/global/Speech/speechHD.SDT').open('rb') as f:
    n = struct.unpack('<I',f.read(4))[0]
    offsets = struct.unpack('<%dI'%n,f.read(4*n))
    for offset in offsets:
        f.seek(offset)
        _, size, raw = struct.unpack('<2I16s', f.read(24))
        name = raw.split(b'\0')[0].decode('ascii','ignore').split('.')[0].upper()
        if name in [f'SP_{s:04d}' for s in (*range(23,32),296,297)] and size > 0:
            out['speech'][name] = size
assert len(out['speech']) == 11
print(json.dumps(out, indent=2))
