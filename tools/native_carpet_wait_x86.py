"""Inc: execute original WAITANIM word 92 while the Magic Carpet loading loop runs."""
from native_animation_request_x86_oracle import Oracle,run_connected,connected_cases,bits,ROOT
import re,struct,json
folder=ROOT/'extracted/Data/levels/arabian/rides/carpet'
wad=(ROOT/'OGData/Data/levels/arabian/rides/carpet.wad').read_bytes().lower()
assert b'carpetl.md2' in wad and not re.search(rb'carpeti\d*\.md2',wad)
clip=(folder/'carpetl.MD2').read_bytes()
dword=lambda b,at:struct.unpack_from('<I',b,at)[0]
header=dword(clip,0x98)
assert dword(clip,header+4)==0 and dword(clip,header+8)==100
blob=(folder/'carpet.RSE').read_bytes()
words=struct.unpack_from('<284I',blob,52)
assert words[38:41]==(0x80000012,3,0) and words[92:95]==(0x80000011,2,0)
native=Oracle()
for speed in (60,80,100):
 for progress in (None,0,31.2,91,100):
    case=connected_cases()[0]
    # Channel 0, missing slot 2, native 100-tick loading section, WAITANIM at word 92.
    case['writes'] += [[0x30,0],[0x34,0],[0x38,0],[0x603c,92],[0x6050,len(words)],[0x60c0,speed],
        [0x30c4,0],[0x30c8,100],[0x1000,1],[0x1004,12 if progress is None else 3],
        [0x1008,0],[0x101c,bits(100)],[0x1020,bits(progress or 0)],[0x1024,12]]
    case['writes'] += [[0x7000+i*4,w] for i,w in enumerate(words)]
    case['operations']=[dict(context=0,now=10000)]
    def ctx(o,off):return dword(bytes.fromhex(o['contexts'][0]),off)
    first=run_connected(native,case)['observations'][0]
    deadline=ctx(first,0xa0)
    case['operations'] += [dict(context=0,now=n) for n in (deadline-1,deadline)]
    obs=run_connected(native,case)['observations']
    request=int(next(s.split(':')[1] for s in first['calls'] if s.startswith('return:')))
    pcs=[ctx(o,0x3c) for o in obs]
    assert pcs==[92,92,95] and ctx(obs[-1],0xa0)==0
    print(json.dumps(dict(speed=speed,progress=progress,request=request,deadline=deadline,pcs=pcs)))
