"""Execute native transport dispatch with controlled script phases. Set E to the path of the original World executable."""
from pathlib import Path
import os,struct,hashlib
import pefile
from unicorn import Uc,UC_ARCH_X86,UC_MODE_32,UC_HOOK_CODE
from unicorn.x86_const import UC_X86_REG_EAX as AX,UC_X86_REG_ECX as CX,UC_X86_REG_EIP as IP,UC_X86_REG_ESP as SP
blob=Path(os.environ['E']).read_bytes()
sha=hashlib.sha256(blob).hexdigest()
assert sha=='d0399acfc1bcbdcbe5836814b19e386486bfa06f057646ae7821bc25e9927ac9'
print('tp.exe',sha)
pe=pefile.PE(data=blob,fast_load=True)
uc=Uc(UC_ARCH_X86,UC_MODE_32)
uc.mem_map(0x400000,0xc00000)
for segment in pe.sections:uc.mem_write(0x400000+segment.VirtualAddress,segment.get_data())
uc.mem_map(0x2000000,0x240000)
park,stats,weather=0x2000000,0x2201000,0x2202000
stack,stop=0x2235000,0x2239000
def put(a,*v):uc.mem_write(a,struct.pack('<%dI'%len(v),*v))
def get(a):return struct.unpack('<I',uc.mem_read(a,4))[0]
def run(addr,this,*args):
 put(stack,stop,*args)
 uc.reg_write(SP,stack);uc.reg_write(CX,this)
 uc.emu_start(addr,stop,count=500000)
 assert uc.reg_read(IP)==stop,hex(uc.reg_read(IP))
 return uc.reg_read(AX)
def hook(u,a,size,_):
 sp=u.reg_read(SP)
 def ret(n=0,val=0):
  u.reg_write(AX,val)
  u.reg_write(SP,sp+4+n)
  u.reg_write(IP,get(sp))
 global phase,spawn
 if a==0x519510:ret(val=stats)
 elif a==0x4cf5b0:ret(val=load)
 elif a==0x51a690:reads.append(phase);ret(val=phase&0xffffffff)
 elif a==0x51a9d0:ret(val=int(wait))
 elif a==0x4cf720:spawn+=1;ret()
 elif a==0x51a2f0:
  command=get(sp+8);commands.append(command)
  if phase==-1:phase=1
  ret(8)
 elif a==0x5da3c0:ret()
for a in (0x519510,0x4cf5b0,0x51a690,0x51a9d0,0x4cf720,0x51a2f0,0x5da3c0):uc.hook_add(UC_HOOK_CODE,hook,begin=a,end=a)
put(0x80239c,park);put(0x785314,150)
obj=0x21f0000
def tick(turn):
 reads.clear()
 put(park+0x1da70c,turn)
 run(0x4cf3e0,obj)
for load,expected in [(35,1),(36,2),(45,2),(60,2),(61,3),(67,3)]:
 reads=[]; commands=[];phase=-1; spawn=0; wait=False
 put(obj,0,10000,0,0,0);put(stats+0x20cc0,0)
 tick(10603)
 assert commands==[] and not get(obj+16)
 wait=True
 tick(10604)
 assert reads==[-1,1] and commands==[expected] and get(obj+12)==load and get(obj+16)==1
 wait=False
 phase=2
 for i in range(1,load+1):
  tick(10604+i)
  assert get(obj+12)==load-i and spawn==i==get(stats+0x20cc0) and commands==[expected]
 tick(10605+load)
 assert commands==[expected,0] and not get(obj+16) and get(obj+4)==10605+load
 phase=4;wait=True
 tick(10606+load)
 assert commands==[expected,0]
 wait=False
 tick(10607+load)
 assert commands==[expected,0,0]
 print(f'load {load}, kind {expected}, called 10604 (-1 -> 1), spawn {spawn}, clock reset {get(obj+4)}, commands {commands}')
# Fresh, sleeping, active. Capture arguments just before tp.exe's real variable setter.
from unicorn.x86_const import UC_X86_REG_EBX as BX, UC_X86_REG_EDI as DI, UC_X86_REG_EBP as BP, UC_X86_REG_ESI as SI
def getter(u,a,size,_):
 sp=u.reg_read(SP)
 u.reg_write(AX,0x1234)
 u.reg_write(SP,sp+4);u.reg_write(IP,get(sp))
uc.hook_add(UC_HOOK_CODE,getter,begin=0x55a070,end=0x55a070)
for start,finish,expected in [(0x51a59b,0x51a5ed,1),(0x51a5a8,0x51a5ed,0),(0x51a622,0x51a663,0)]:
 put(park+0x1da72a,1);put(0x7cfb90+20,obj);put(obj+0x24,0xabcd)
 for r,v in [(SP,stack),(BX,obj if expected==1 else 0),(DI,park+0x1da72a),(SI,park),(BP,stack+0x500),(CX,1),(AX,1)]:uc.reg_write(r,v)
 uc.emu_start(start,finish,count=96)
 sp=uc.reg_read(SP);args=[get(sp+i) for i in [0,4,8]]
 assert args==[0x1234,expected,1],args
 print(hex(start),'0055a0b0(context, index, value):',args)
