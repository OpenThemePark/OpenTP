"""Inc Arabian challenge 1, type 43, original instructions, synthetic research and visitors.
Reuses the engine fixture from the sausage challenge. Pass the original Game.exe path optionally.
"""
import contextlib, io, json, runpy, struct
from pathlib import Path
with contextlib.redirect_stdout(io.StringIO()):
    fixture = runpy.run_path(str(Path(__file__).with_name('native_challenge_10.py')))
f = fixture['execute'].__globals__
f['today'], f['follow_loss'] = 100, False
put, get, ref, word, qword = (f[n] for n in ('put', 'get', 'ref', 'word', 'qword'))
execute, call, u, jump, DAY = (f[n] for n in ('execute', 'call', 'u', 'jump', 'DAY'))
world, board, slot, shop, campaign = (f[n] for n in ('world','board','slot','shop','campaign'))
assert jump(43-1,0x5c3c14,0x5c3bb8)==0x5c3701
assert jump(43-9,0x5c5334,0x5c52dc)==0x5c507a
assert jump(43-10,0x5c3ec0,0x5c3e90)==0x5c3e7e
assert jump(43,0x5c416c,0x5c4130)==0x5c4128
u.mem_write(slot, bytes(0x98))
f['configure']()
put(slot,43,30)
put(slot+0x38,1)
put(slot+0x34,31)
put(slot+0x40,0,8500,3,3)
project=0x2570000
put(ref(4),project,4,0)
word(world+0x1eab56,4)
put(0xaa116c,0)
results={'sha256': f['SHA'], 'triggers':[], 'outcomes':[]}
for today,mission,category,progress,expected in [(1,2,1,0,False),(1,2,1,9.999,False),
        (1,2,1,10,True),(1,2,1,11,True),(1,2,2,10,False),(1,2,4,10,False),
        (1,2,5,10,False),(1,1,1,10,False),(8500,2,1,1,False),(8501,2,1,1,True)]:
    f['today']=today
    put(campaign+0x105c,mission)
    put(project+0x24e8,1)
    put(project+0x78+8,category)
    for offset, amount in [(0x14,10),(0x1c,progress)]:
        u.mem_write(project+0x78+offset,struct.pack('<f',amount))
    pc=execute(0x5c36d0,slot)
    assert pc in (0x5c3b4c,0x5c3bb0) and (pc==0x5c3b4c)==expected,(today,mission,category,progress,hex(pc))
    results['triggers'].append([today,mission,category,progress,expected])
f['today']=100
outcomes={0x5c7a39:'continue',0x5c5680:'start',0x5c47d0:'lose',0x5c4250:'win'}
for state,remaining,thoughts,expected in [
    (2,DAY,[7],'continue'),(2,0,[7],'start'),(3,DAY*2,[],'continue'),
    (3,DAY,[7],'lose'),(3,DAY,[1],'continue'),(3,DAY,[2,3,7],'lose'),
    (3,DAY,[7,1,1,2,2,3,3],'continue'),(3,DAY-1,[7],'win'),(3,0,[7],'win'),(3,0,[],'win')]:
    put(slot+0x88,state)
    qword(slot+0x80,f['today']*DAY+remaining)
    people=[f['person'](x) for x in thoughts]
    top=f['top_three'](people)
    put(shop+0x7c,0)
    pc=execute(0x5c7930,board)
    assert outcomes.get(pc)==expected,(state,remaining,thoughts,top,hex(pc),f['trace'])
    assert get(slot+0x70)==int(7 in top)
    assert get(shop+0x7c)==0
    results['outcomes'].append([state,remaining,thoughts,top,expected])
print(json.dumps(results,indent=2))
