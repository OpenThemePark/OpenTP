"""tp.exe World. Read-only 3190 cross-section converter. Game binary and WAD supplied locally.
Emulation begins at 0042d5a0 with decoded SAM fields at their original offsets.
Only malloc/free are substituted. No game launch, no 3D rendering.
"""
from pathlib import Path
import math,argparse,struct,re,hashlib,json
from unicorn import Uc, UC_ARCH_X86, UC_MODE_32, UC_HOOK_CODE
from unicorn.x86_const import UC_X86_REG_EAX,UC_X86_REG_EIP,UC_X86_REG_ESP

# Same bounded RefPack reader as tools/rse_native_context_registry_x86_oracle.py.
def check(x,m):
 if not x:raise RuntimeError(m)
def sha(b):return hashlib.sha256(b).hexdigest()
def u32(b,p):return struct.unpack_from('<I',b,p)[0]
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
def sam(file):
 data=file.read_bytes()
 for i in range(u32(data,72)):
  _,at,l,d,size,c,*_=struct.unpack_from('<10I',data,88+40*i)
  fn=data[at:at+l].rstrip(b'\0').lower().decode('latin1')
  if fn!='coaster.sam':continue
  raw=data[d:d+size];a=refpack(raw)if c==4 else raw
  return a.decode('latin1')

parser=argparse.ArgumentParser(description=__doc__)
parser.add_argument('--exe',type=Path,required=True,help='World tp.exe')
parser.add_argument('--wad',type=Path,required=True,help='Space rides/megacost.wad')
args=parser.parse_args()
binary=args.exe.read_bytes()
assert hashlib.sha256(binary).hexdigest()=='d0399acfc1bcbdcbe5836814b19e386486bfa06f057646ae7821bc25e9927ac9'
text=sam(args.wad)
assert hashlib.sha256(text.encode('latin1')).hexdigest()=='95425fbadf51550e05affe23aa61c04780fad2f495d92cd9a1485fd769a6c879'
vals={k:float(v)for k,v in re.findall(r'(?m)^([a-zA-Z0-9.\[\]]+)\s+([-\d.]+)',text)}
def val(k):return int(vals.get(k,0))
def block(keys,fields):
 rows=[]
 for n in range(20):
  base=keys+'['+str(n)+'].'
  if base+fields[0] not in vals:break
  rows.append([vals[base+key]for key in fields])
 return rows
u=Uc(UC_ARCH_X86,UC_MODE_32)
u.mem_map(0x400000,0x400000)
# Map the original code and floating-point literal sections at their PE addresses.
header=u32(binary,60)
table=header+24+struct.unpack_from('<H',binary,header+20)[0]
for k in range(struct.unpack_from('<H',binary,header+6)[0]):
 off=table+40*k
 if binary[off:off+8].rstrip(bytes(1)) in (b'.text',b'.rdata',b'.data'):
  va,size,file_off=struct.unpack_from('<III',binary,off+12)
  u.mem_write(0x400000+va,binary[file_off:file_off+size])
u.mem_map(0x900000,0x100000)
cfg=0x900000;obj=0x910000;heap=0x920000;stack=0x9f0000;finish=0x9ff000
def write(addr,*words):u.mem_write(addr,struct.pack('<%dI'%len(words),*words))
def read(addr):return struct.unpack('<I',u.mem_read(addr,4))[0]
def hook(cpu,pc,size,_):
 global heap
 sp=u.reg_read(UC_X86_REG_ESP)
 if pc==0x45b9d0:
  n=read(sp+4);assert n<10000
  u.reg_write(UC_X86_REG_EAX,heap)
  heap+=((n+15)//16+1)*16
 u.reg_write(UC_X86_REG_ESP,sp+4)
 u.reg_write(UC_X86_REG_EIP,read(sp))
for pc in [0x45b9d0,0x45ba00]:u.hook_add(UC_HOOK_CODE,hook,begin=pc,end=pc)
# 0042d95b, 0042d9c4, 0042e476 and 0042e4cb read two raw blocks.
# Section associations are independent, 0042e16e and 0042eb04.
for i in range(2):
 ps=block(f'asCrossSectionPoints{i+1}',['fX','fY','fU','fNx','fNy'])
 es=block(f'asCrossSectionEdges{i+1}',['usTexture','usCSPoint1','usCSPoint2'])
 for k,p in enumerate(ps):u.mem_write(cfg+0x100+i*0x194+k*20,struct.pack('<5f',*p))
 for k,e in enumerate(es):write(cfg+0x2090+i*0xf4+k*12,*map(int,e))
 write(cfg+0x290+i*0x194,len(ps));write(cfg+0x2180+i*0xf4,len(es))
 write(cfg+0x33a0+i*20,*[val(f'asCrossSections[{i}].'+f)for f in ['usCSPointBlockIndex','usCSEdgeBlockIndex','usTrackEdge','usBlendToCSPointBlockIndex']])
# Each section is 20 bytes in parsed SAM, 24 in the native object.
write(cfg+0x3530,2)
write(cfg+0x3534+0x20,val('asCrossSectionSelects[0].usCrossSectionIndex'))
write(cfg+0x38a4,1)
write(cfg+0x3b00,val('sCoasterType.uiInvalidCrossSection'),val('sCoasterType.uiWinchCrossSection'))
write(stack,finish,obj,cfg)
u.reg_write(UC_X86_REG_ESP,stack)
u.emu_start(0x42d5a0,finish,count=100000)
assert u.reg_read(UC_X86_REG_EIP)==finish and u.reg_read(UC_X86_REG_EAX)==1
base=read(obj+0x88)
assert read(obj+0x8c)==2
# The first selector (+78->+20) and winch (+84), 0042d13f and 0042d328.
normal=read(read(obj+0x78)+0x20);lift=read(obj+0x84)
assert normal==base and lift==base+24
out={}
for i,(section,n) in enumerate([(normal,8),(lift,10)]):
 pcount,ecount,pts,edges=struct.unpack('<4I',u.mem_read(section,16))
 assert (pcount,ecount)==(n,6)
 ps=[struct.unpack('<5f',u.mem_read(pts+20*j,20)) for j in range(pcount)]
 es=[struct.unpack('<3H',u.mem_read(edges+12*j+4,6))for j in range(ecount)]
 expected=block(f'asCrossSectionEdges{i+1}',['usTexture','usCSPoint1','usCSPoint2'])
 assert es==list(map(tuple,expected))
 assert {v for _,a,b in es for v in [a,b]}==set(range(pcount))
 for xy,src in zip(ps,block(f'asCrossSectionPoints{i+1}',['fX','fY','fU','fNx','fNy'])):
  assert all(math.isclose(a,b,abs_tol=1e-6) for a,b in zip(xy,src))
 out[['standard','winch'][i]]={'points':n,'edges':es,'chain_vertices':[[ps[a][:3],ps[b][:3]] for t,a,b in es if t==1]}
assert es[-1]==(1,8,9)
print(json.dumps(out,indent=2))
