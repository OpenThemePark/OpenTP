"""tp.exe World. Real +0xe -> +0x10 queue release and three public survey loops.
Only UI tracing, attraction metadata, script slot reads and event sinks are stubbed.
"""
from pathlib import Path
import os,struct,hashlib,pefile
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
uc.mem_map(0x2000000,0x500000)
park,stats,who,ride,metadata,grid=0x2000000,0x2200000,0x2250000,0x2260000,0x2270000,0x2300000
stack,stop=0x24f5000,0x24f9000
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
 pop,val=skips[a]
 u.reg_write(AX,val)
 u.reg_write(SP,sp+4+pop)
 u.reg_write(IP,get(sp))
skips={0x5da3c0:(0,0),0x55a070:(0,0),0x55a390:(0,0),0x412e90:(4,metadata),
       0x475550:(0,0),0x519610:(0,0),0x4d27a0:(16,0)}
for a in skips:uc.hook_add(UC_HOOK_CODE,hook,begin=a,end=a)
# One active person. The next pointer in his slot is null. His ride is slot 2.
slot=0x7cfb90+20
put(0x80239c,park,grid);put(0x7cf56c,slot);put(0x7cfb90,park)
put(slot,who,1,0);put(slot+20,ride,2,0)
put(who,0x10001,0x1d802580);put(who+0x1dc,2);put(who+0x220,14)
uc.mem_write(who+0x19c,struct.pack('<f',91.75))
put(ride,2);put(ride+0x3c,1); put(ride+0xe,1100)
tile=grid+0x44*(29*128+37)+8
# FSTP into an isolated slot to inspect ST0.
uc.mem_write(stop,b'\xd9\x1d'+struct.pack('<I',stop+16))
def survey(t):
 put(tile,t)
 put(stats+0x1f0c0,0)
 count=run(0x4c7fa0,stats,20)
 assert run(0x4c9130,stats)==count
 run(0x4c7bb0,stats,20)
 uc.emu_start(stop,stop+6)
 happy=struct.unpack('<f',uc.mem_read(stop+16,4))[0]
 print('state',hex(get(who+0x220)),'tile',t,'count',count,'mean happiness',happy)
 return count,happy
assert survey(9)==(1,91)
# LetMeOn slot is empty. Do the real release, unlink and Aboard dispatch.
run(0x500870,who)
assert get(ride+0x3c)&65535==0 and get(who+0x220)==16
assert get(who+4)==0x1d802580 and get(slot)==who and get(0x7cf56c)==slot
assert get(who)>>16&255==1
for t in (9,3,1,0,10,4,7,30):
 count,happy=survey(t)
 assert count==(t in (0,1,3,9,10))
 if count:assert happy==91

# Only the arrival survey caches. A 20-period tolerance expires after 21 periods.
put(park+0x1da70c,0)
assert survey(9)==(1,91)
put(tile,4)
put(park+0x1da70c,83)
assert run(0x4c7fa0,stats,20)==1 and run(0x4c9130,stats)==0
put(park+0x1da70c,84)
assert run(0x4c7fa0,stats,20)==0
print("004c7fa0 cache in groups of four ticks, refresh at 84. 004c9130 immediate.")
