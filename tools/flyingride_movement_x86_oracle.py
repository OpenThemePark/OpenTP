#!/usr/bin/env python3
"""Verify movement goldens against admitted x86 instructions, not a handwritten tick.
Engine, terrain, RNG and sine-table boundaries are explicit fixtures.
Actual x87 angles and original helper instructions execute; no Windows API runs.
Requires pinned dependencies enforced by flyingride_x86_oracle.Oracle.
"""
import sys, json, struct, hashlib, random, re
from pathlib import Path
from flyingride_x86_oracle import Oracle, ISLAND, STACK, STOP, SAMPLE, SIZE, put, signed
from unicorn import Uc, UC_ARCH_X86, UC_MODE_32, UC_HOOK_MEM_READ, UC_HOOK_CODE
from unicorn.x86_const import UC_X86_REG_ESP, UC_X86_REG_EAX, UC_X86_REG_EIP, UC_X86_REG_FPCW
ROOT=Path(__file__).resolve().parents[1]
o=Oracle(ROOT/'OGData/Game.exe')
TABLE=ISLAND+0x3000

def run(c):
 u=Uc(UC_ARCH_X86,UC_MODE_32);u.mem_map(o.base,o.image_size);u.mem_write(o.base,o.mapped)
 u.mem_map(ISLAND,0x8000);u.mem_map(STACK,0x10000)
 before=bytearray(SIZE)
 for a,v in c['initial']:put(before,a,v)
 u.mem_write(ISLAND,bytes(before));u.mem_write(0xb8ec24,bytes(400));u.mem_write(0xb8ec28,struct.pack('<I',ISLAND))
 u.mem_write(0xb8ebf4,struct.pack('<I',TABLE));u.mem_write(TABLE,struct.pack('<4096i',*[1024 if 'table_seed' not in c else ((i*37+c['table_seed'])&2047)-1024 for i in range(4096)]))
 for a,v in [(0x9d94b8,0),(0x9d94b4,300000),(0x9d94c0,0),(0x9d94bc,300000),(0xa2abe4,100),(0xa2ac44,100)]:u.mem_write(a,struct.pack('<i',v))
 u.mem_write(0x407c66,b'\xdb\x05'+struct.pack('<I',SAMPLE)+b'\xc3');u.mem_write(SAMPLE,struct.pack('<i',0))
 calls=[]; math_calls=[]; atan=[];returns={}; rng=iter(c.get('rng',[1]*20)); atan_inputs=[]
 # REA-observed FSQRT sites and stack-local offsets; admitted PE is SHA-bound.
 sqrt_sites={7022468:24,7023027:24,7024621:24,7025198:24,7025433:24,
             7025950:24,7026600:28,7026871:28,7027209:32,7027304:32}
 def read(a):return struct.unpack('<i',u.mem_read(a,4))[0]
 def ret(v):
  sp=u.reg_read(UC_X86_REG_ESP);target=read(sp)&0xffffffff;u.reg_write(UC_X86_REG_EAX,v&0xffffffff);u.reg_write(UC_X86_REG_ESP,sp+4);u.reg_write(UC_X86_REG_EIP,target)
 def hook(m,a,n,d):
  sp=u.reg_read(UC_X86_REG_ESP)
  if a in sqrt_sites:math_calls.append(f'sqrt:{read(sp+sqrt_sites[a])}')
  if a in (0x6b2864,0x6b286e):atan_inputs.append(read(sp+0x18))
  if a in (0x6b3947,0x6b3951):atan_inputs.append(read(sp+0x20))
  if a in (0x6b2872,0x6b3955):
   z,x=atan_inputs[-2:];math_calls.append(f'atan:{z}:{x}:{0x93f280 if a==0x6b2872 else 0x93f270:x}')
  if a in returns:
   kind=returns.pop(a)
   if kind=='atan':atan.append(signed(u.reg_read(UC_X86_REG_EAX)))
  if a==0x86fab0:
   target=read(sp)&0xffffffff
   if target in (0x6b287f,0x6b3962):returns[target]='atan'
  if a==0x6b2080:
   calls.append('populate:1')
   if c.get('populate_mutation'):
    u.mem_write(ISLAND+0xc,struct.pack('<i',2));u.mem_write(ISLAND+0x5c+19*0xe4,struct.pack('<i',1));u.mem_write(ISLAND+0x5c+19*0xe4+0x80,struct.pack('<i',1))
   ret(0);return
  if a==0x6b2470:
   own,slot,anim,p0,p1=[read(sp+i*4) for i in range(1,6)];calls.append(f'animation:{slot}:{anim}:{p0}:{p1}')
   if c.get('animation_mutation'):u.mem_write(ISLAND+0x5c+slot*0xe4+0xb8,struct.pack('<i',1))
   ret(0);return
  if a==0x409db3:
   typ,selector=read(sp+4),read(sp+8);calls.append(f'resource:{typ}:{selector}');ret(123);return
  if a==0x40881e:
   h,r,amt=[read(sp+i*4) for i in range(1,4)];calls.append(f'adjust:{h}:{r}:{amt}');ret(h+1);return
  if a==0x40c63a:
   h,x,y,z=[read(sp+i*4) for i in range(1,5)];calls.append(f'move:{h}:{x}:{y}:{z}');ret(h+1);return
  if a==0x40a92f:
   calls.append('rng');ret(next(rng));return
  if a==0x6b4df0:
   calls.append(f'cost:{read(sp+4)}:{read(sp+8)}');ret(0);return
  if a==0x407c66:
   calls.append(f'height:{read(sp+4)}:{read(sp+8)}');heights=c.get('heights',[0]);u.mem_write(SAMPLE,struct.pack('<i',heights[sum(t.startswith('height:') for t in calls)%len(heights)-1]))
  if a==0x6b5000:calls.append(f'remove:{read(sp+8)}');ret(0);return
  if not (0x6b25f0<=a<=0x6b3c23 or 0x6b41f0<=a<=0x6b42c7 or 0x6b4310<=a<=0x6b4bb2 or 0x469ee0<=a<=0x469f80 or 0x86fab0<=a<=0x86fad6 or a in (0x40377e,0x407c66,0x407c6c)):
   raise RuntimeError(hex(a))
 def mem_hook(m,access,address,size,value,data):math_calls.append(f'sine:{(address-TABLE)//4}')
 u.hook_add(UC_HOOK_MEM_READ,mem_hook,begin=TABLE,end=TABLE+4096*4-1)
 u.hook_add(UC_HOOK_CODE,hook)
 sp=STACK+0x8000;u.mem_write(sp,struct.pack('<I',STOP));u.reg_write(UC_X86_REG_ESP,sp);u.reg_write(UC_X86_REG_FPCW,0x37f)
 u.emu_start(0x6b25f0,STOP,count=150000)
 if u.reg_read(UC_X86_REG_EIP)!=STOP:raise RuntimeError('Native tick exhausted instruction budget')
 after=bytes(u.mem_read(ISLAND,SIZE));return dict(c,hash=hashlib.sha256(after).hexdigest(),calls=calls,math_calls=math_calls,atan=atan,writes=[[i,struct.unpack_from('<i',after,i)[0]] for i in range(0,SIZE,4) if before[i:i+4]!=after[i:i+4]])

cases=[]
for state in range(1,10):
 for k in range(8):
  b=0x5c;initial=[[0,1],[0xc,1],[0x10,6],[0x14,60000],[0x18,1000],[0x1c,60000],[0x20,1024],[0x24,1024],[0x28,1000],[0x30,2000],[0x44,k%2],[0x40,256],[0x4c,k%2],[0x50,2],[0x54,7],
   [b,1],[b+4,60000],[b+8,1000 if k%2==0 else 20000],[b+12,60000],[b+0x10,700],[b+0x14,-111],[b+0x18,4000],[b+0x4c,60000+(0 if k<4 else 20000)],[b+0x50,14000],[b+0x54,60000],[b+0x58,40000],[b+0x70,-33],[b+0x74,15],[b+0x78,100],[b+0x7c,1000],[b+0x80,state],[b+0x84,0 if k%3==0 else 8],[b+0x8c,1 if k%3==1 else 0],[b+0xb4,1 if k%3==2 else 0],[b+0xb8,k%2],[b+0xbc,512],[b+0xe0,40 if k%2 else 0], [0x2c,1 if k%3 else 0]]
  # state 1 transition gate, or remain idle
  initial += [[0x38,1],[0x3c,1 if k==0 else 0]]
  c={'name':f's{state}-{k}','state':state,'initial':initial,'rng':[k,1000+k,k,1,1,1]}
  cases.append(run(c))
# Cross-slot collision fixture, original visits each unordered pair once before steering.
for k in range(4):
 c=dict(cases[5*8]);c={key:c[key] for key in ('name','state','initial','rng')};c['name']=f'pair-{k}';c['initial']=[row[:] for row in c['initial']]
 b=0x5c+0xe4;c['initial'] += [[b,1],[b+4,60000],[b+8,1000+(k%2)*100],[b+12,60000],[b+0x80,7 if k<2 else 6],[b+0x78,50],[b+0x4c,60000],[b+0x50,14000],[b+0x54,60000]]
 cases.append(run(c))
# Numeric/branch stress beyond the baseline dispatcher matrix.
r=random.Random(0x6b25f0)
for state in range(1,10):
 for k in range(4):
  base=cases[(state-1)*8+k]
  c={key:base[key] for key in ('name','state','initial','rng')};c['initial']=[row[:] for row in c['initial']];c['name']=f'edge-{state}-{k}'
  slot=[0,19,3,12][k];shift=slot*0xe4
  c['initial']=[[a+shift if a>=0x5c else a,v] for a,v in c['initial']]
  b=0x5c+shift
  c['initial'] += [[0xc,3 if k==3 else 1],[0,1],[0x18,20000 if k==2 else 1000],[0x34,3 if k==1 else 0],
   [b+4,-20000 if k==0 else 60000],[b+8,1000 if k%2==0 else 30000],[b+12,-40000 if k==0 else 60000],
   [b+0x10,[-2147483648,-1,4095,2048][k]],[b+0x14,61],[b+0x18,-1],[b+0x70,[-2147483648,2147483647,-2048,2048][k]],
   [b+0x78,[-2147483648,2147483647,-1000,1200][k]],[b+0x74,-512],
   [b+0x4c,[-20000,-40000,60001,60000][k]],[b+0x54,[-40000,-20000,60001,60000][k]],
   [b+0xb4,0 if k<3 else 1],[b+0xb8,0],[0x44,1 if k%2 else 0],[0x2c,0],[b+0x84,9],[b+0x8c,0],[0x3c,0],[0x38,1]]
  c['table_seed']=k*73;c['heights']=[100,101,102,103];c['rng']=[-2147483648,-123456789,-1,1,1,1]
  cases.append(run(c))
for state in (3,4,5,6,7,8,9):
 base=cases[(state-1)*8]
 c={key:base[key] for key in ('name','state','initial','rng')};c['initial']=[row[:] for row in c['initial']];c['name']=f'callback-mutation-{state}';c['animation_mutation']=True;c['initial'] += [[0x5c+0xe0,40],[0x5c+8,20000]]
 cases.append(run(c))
for mutation in (False,True):
 base=cases[0]
 c={key:base[key] for key in ('name','state','initial','rng')};c['initial']=[row[:] for row in c['initial']];c['name']=f'populate-{mutation}';c['populate_mutation']=mutation;c['initial'] += [[0,2],[0xc,1]]
 cases.append(run(c))
base=cases[17]
c={key:base[key] for key in ('name','state','initial','rng')};c['initial']=[row[:] for row in c['initial']];c['name']='mode3-expiry';c['initial'] += [[0x34,3]];cases.append(run(c))
for parity in (0,1):
 base=cases[26]
 c={key:base[key] for key in ('name','state','initial','rng')};c['initial']=[row[:] for row in c['initial']];c['name']=f'escape-z-{parity}';c['rng']=[1,22,parity];cases.append(run(c))
for k in range(8):
 base=cases[72+k%4]
 c={key:base[key] for key in ('name','state','initial','rng')};c['initial']=[row[:] for row in c['initial']];c['name']=f'pair-cruise-{k}'
 b=0x5c+0xe4
 c['initial'] += [[0x5c+0x4c,80000],[b+0x4c,80000],[b+0x80,7 if k<2 else 6],[b+8,900 if k%2 else 1100],[b+0x78,2000 if k%4<2 else 10]]
 cases.append(run(c))
test=ROOT/'source/OpenTP.Simulation.Tests/FlyingRideMovementCoreTests.cs'
result=[{key:value for key,value in case.items() if key!='writes'} for case in cases]
if '--check' not in sys.argv:
 raise SystemExit('Verification-only tool: pass --check; embedded goldens are never overwritten')
match=re.search(r'Goldens = """\s*(.*?)\s*""";',test.read_text(),re.S)
if match is None:raise RuntimeError('Cannot locate embedded movement goldens')
if json.loads(match.group(1))!=result:raise RuntimeError('Original-instruction movement fixtures changed')
print(json.dumps({'cases':len(cases),'path':str(test),'verified':True}))
