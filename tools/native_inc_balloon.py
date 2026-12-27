"""Inc. Emulate the actual default, colour/life assignment, active tick and expiry.
External sprite, counters, RNG source and tile query are intercepted, never the rule."""
import hashlib,struct,json,sys
if not __debug__: sys.exit("Run the oracle without Python optimisation")
from unicorn import Uc,UC_ARCH_X86,UC_MODE_32,UC_HOOK_CODE
from unicorn.x86_const import *
from pathlib import Path
import re, argparse
ap=argparse.ArgumentParser(description=__doc__)
ap.add_argument("--root", type=Path, default=Path(__file__).resolve().parents[1], help="Inc project root with OGData/Game.exe and OGData/Data")
args=ap.parse_args()
data=(args.root/'OGData/Game.exe').read_bytes()

def check(x,m):
 if not x:raise RuntimeError(m)
def refpack(b):
 check(b[:2]==b'\x10\xfb','refpack magic');expected=int.from_bytes(b[2:5],'big');o=bytearray();p=5
 while p<len(b):
  c=b[p];p+=1;dist=ln=0;stop=False
  if c<0x80:
   d=b[p];p+=1;lit=c&3;ln=((c&0x1c)>>2)+3;dist=((c&0x60)<<3)+d+1
  elif c<0xc0:
   a,d=b[p:p+2];p+=2;lit=a>>6;ln=(c&0x3f)+4;dist=((a&0x3f)<<8)+d+1
  elif c<0xe0:
   a,d,e=b[p:p+3];p+=3;lit=c&3;ln=((c&12)<<6)+e+5;dist=((c&16)<<12)+(a<<8)+d+1
  elif c<0xfc:lit=((c&31)+1)*4
  else:lit=c&3;stop=True
  check(p+lit<=len(b),'literal bounds');o.extend(b[p:p+lit]);p+=lit
  check(not ln or 0<dist<=len(o),'copy bounds')
  for _ in range(ln):o.append(o[-dist])
  if stop:break
 check(len(o)==expected,'decompressed size');return bytes(o)

def files(path,pat):
 wb=(args.root/'OGData/Data'/path).read_bytes()
 check(wb[:4]==b'DWFB','archive magic')
 directory=''
 for i in range(struct.unpack_from('<I',wb,72)[0]):
  _,no,nl,off,size,comp,decoded,*_=struct.unpack_from('<10I',wb,88+i*40)
  name=wb[no:no+nl].rstrip(b'\0').decode('latin1').replace('\\','/')
  if '/' in name:directory,leaf=name.rsplit('/',1)
  else:leaf=name
  file=(directory+'/' if directory else '')+leaf
  if re.search(pat,file,re.I):
   check(comp in (0,4) and off+size<=len(wb),'entry')
   b=wb[off:off+size]
   b=refpack(b) if comp==4 else b
   check(not decoded or len(b)==decoded,'decoded size')
   yield file.lower(),b
assert hashlib.sha256(data).hexdigest()=='6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7'
u=Uc(UC_ARCH_X86,UC_MODE_32);u.mem_map(0x400000,0x900000);u.mem_write(0x400000,data)
u.mem_map(0x2000000,0x100000)
person,shop,stack,sheet,definition=0x2001000,0x2002000,0x2020000,0x2030000,0x2040000
def put(a,v):u.mem_write(a,struct.pack('<I',v))
def get(a):return struct.unpack('<I',u.mem_read(a,4))[0]
def fget(a):return struct.unpack('<f',u.mem_read(a,4))[0]
def run(a,b):
 u.reg_write(UC_X86_REG_ESP,stack);u.reg_write(UC_X86_REG_EBP,0);u.reg_write(UC_X86_REG_ESI,person);u.reg_write(UC_X86_REG_EBX,shop)
 u.emu_start(a,b,count=1000)
 assert u.reg_read(UC_X86_REG_EIP)==b,(hex(a),hex(u.reg_read(UC_X86_REG_EIP)))
trace=[]
def hook(u,a,size,user):
 sp=u.reg_read(UC_X86_REG_ESP)
 def ret(v=0):
  u.reg_write(UC_X86_REG_EAX,v);u.reg_write(UC_X86_REG_ESP,sp+4);u.reg_write(UC_X86_REG_EIP,get(sp))
 if a==0x409fed:
  # Zero raw excitement bonus, then leave all native additions active.
  ret(0);u.reg_write(UC_X86_REG_ESP,sp+8)
 elif a==0x40a92f:
  n=draws.pop(0);trace.append(['rand',n]);ret(n)
 elif a==0x404a61:
  args=[get(sp+4*i) for i in range(1,8)]
  assert args[0:3]==[0x9b0f14,14,0]
  trace.append(['new',args[3]]);ret(77)
 elif a in (0x40144c,0x408f5d):ret()
 elif a==0x40c126:ret(eligible)
 elif a==0x40c8ce:
  assert get(sp+4)==77 and get(sp+8)==0x9b0f50
  trace.append(['release']);ret()
 elif a==0x4022f2:ret(definition)
u.hook_add(UC_HOOK_CODE,hook)
u.reg_write(UC_X86_REG_ESI,shop);u.emu_start(0x5db569,0x5db574,count=8)
quality=get(shop+0x8c);assert quality==50
raw=dict(files('esprites.wad',r'spr_bl\.(esp|tpc)'))
esp=next(b for n,b in raw.items() if n.endswith('esp'))
tpc=next(b for n,b in raw.items() if n.endswith('tpc'))
seq=[struct.unpack_from('<HBB',esp,i)for i in range(270,len(esp),4) if esp[i+2]!=0]
assert seq==[(4,2,0),(2,2,0),(0,2,0),(6,2,0)]
assert struct.unpack_from('<I',tpc,4)[0]==8
put(0xb88aec+get(0x9d7004+14*12)*4,sheet);put(sheet+0x21e,len(seq))
put(0xa01b44,20);put(0xa01a7c,15)
evidence=[]
for q,n in [(0,0),(9,5),(10,9),(11,12),(50,19),(99,15),(100,7),(255,2)]:
 trace.clear();draws=[n,7]
 put(shop+0x8c,q);run(0x6130b2,0x61315c if q<27 else 0x613194)
 state=(get(person+0x294),get(person+0x298),get(person+0x2a0))
 assert state==(77,min(255,max(25,q*255//100)),(n>>2)%4),state
 assert not draws
 evidence.append(dict(quality=q,life=state[1],colour=state[2],trace=list(trace)))
# Replay a neutral use of Arabian 3206 with an unmodified shop.
# No thirst or hunger relief, so neither random food nor drink feedback.
sam=next(b for _,b in files('levels/arabian/shops/balloon.wad',r'balloon\.sam$')).decode('latin1')
def value(name):
 return int(re.search(r'^UsageInfo\.'+name+r'\s+(-?\d+)',sam,re.M).group(1))
assert (value('ShopType'),value('AppearanceEffect'))==(6,1)
put(definition+0x600,1)
for off,name in [(0x200,'ThirstEffect'),(0x204,'HungerEffect'),(0x208,'VomitEffect'),(0x20c,'HappinessEffect'),(0x210,'LitterEffect'),(0x21c,'AppearanceEffect')]:
 put(definition+off,value(name))
u.reg_write(UC_X86_REG_ESI,shop)
u.emu_start(0x5db29e,0x5db2a8,count=4)
u.emu_start(0x5db569,0x5db574,count=4)
u.emu_start(0x5db593,0x5db599,count=3)
assert get(shop+0x8c)==get(shop+0x98)==get(shop+0x9c)==50
settlement=[]
for q,amount,portion,initial in [(50,50,50,10),(50,50,50,75),(50,0,50,10),(50,0,0,10),(19,50,50,10),(100,50,50,10)]:
 put(shop+0x8c,q);put(shop+0x9c,amount);put(shop+0x98,portion)
 u.mem_write(person+0x1bc,struct.pack('<f',initial));put(person+0x1d4,0)
 u.mem_write(person+0x2d8,struct.pack('<f',40));put(person+0x1d8,0)
 u.reg_write(UC_X86_REG_EDI,definition)
 trace.clear();draws=[12,7]
 run(0x6127f5,0x612fd7)
 settlement.append(dict(quality=q,amount=amount,portion=portion,initial=initial,happiness=fget(person+0x1bc),nausea=fget(person+0x1d4),litter=fget(person+0x1d8),msBought=fget(person+0x2d8),trace=list(trace)))
 assert not draws
assert [(v['happiness'],v['nausea'],v['litter'],v['msBought']) for v in settlement]==[
 (90,50,70,7),(100,50,70,7),(40,0,20,7),(30,0,20,7),(90,50,70,73),(90,50,70,7)]
ticks=[]
for s,eligible,life,result in [(20,1,127,127),(21,1,127,127),(19,0,127,127),(19,1,127,126),(6,1,2,1),(6,1,1,0)]:
 trace.clear();draws=[1];put(person+0x2c0,s);put(person+0x298,life);put(person+0x294,77)
 u.mem_write(person+0x1bc,struct.pack('<f',63))
 run(0x619e63,0x619ebb)
 assert get(person+0x298)==result and get(person+0x294)==(77 if result else 0)
 assert fget(person+0x1bc)==(63 if result else 48)
 ticks.append(dict(state=s,eligible=eligible,life=life,result=result,happiness=fget(person+0x1bc),trace=list(trace)))
print(json.dumps(dict(sha256=hashlib.sha256(data).hexdigest(),quality=quality,animations=seq,assignment=evidence,ticks=ticks,settlement=settlement),indent=2))
