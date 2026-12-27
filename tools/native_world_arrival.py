"""tp.exe World-only dry and rainy arrival measurements. Synthetic isolated park stats."""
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
 if a==0x519510:ret(val=stats)
 elif a==0x4c7fa0:ret(4,crowd)
 elif a==0x4c8240:ret(val=score)
 elif a==0x5da3c0:ret()
for a in (0x519510,0x4c7fa0,0x4c8240,0x5da3c0):uc.hook_add(UC_HOOK_CODE,hook,begin=a,end=a)
put(0x80239c,park);put(park+0x1da724,1);put(0x7cfb90+20,weather)
put(0x785310,1,150,15,20,6);put(0xfb34c2,1);put(0xfb3b7c,0)
assert run(0x519590,park)==weather
for score in [0,35,70,105,140,175,200,225,250,275,300,325,350,375,400]:
 crowd=0
 combined=[]
 for wet in (0,1):
  put(weather+0x30,wet)
  v=run(0x4cf5b0,0)
  combined.append(v)
  assert v==((score+20)*(4 if wet else 6))//30
 print('score',score,'dry/rain',*combined)
for online in (0,1,2):
 put(0xfb3b7c,online); put(weather+0x30,0)
 cap=500 if online==1 else 1500
 for crowd in (0,497,500,501,1497,1500,1501):
  actual=run(0x4cf5b0,0)
  assert actual==min(cap-crowd,84)&0xffffffff
 print('mode',online,'cap',cap,'including over-cap signed remainder OK')
crowd=0
for state in range(6):
 put(park+0x1da738,state)
 assert run(0x4cf5b0,0)==(0 if state==4 else 84)
print("winning sequence branch 4 only OK")
