"""Read-only World x86 evaluator, French tp.exe. E must name the supplied executable.
Synthetic one-ride scene, catalogue lookup, ride rating, list iteration and UI sinks.
Native measurement, field effects, comparisons, profile mutations and key counting.
"""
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
uc.mem_map(0x2000000,0x400000)
profile,head,entry,theme,meta,entity,definition,train,pool,parts=range(0x2000000,0x20a0000,0x10000)
stack=0x20fd000
stop=0x20ff000
park=0x2100000
tiles=park+0x2d8
def put(a,*v):uc.mem_write(a,struct.pack('<%dI'%len(v),*v))
def get(a):return struct.unpack('<I',uc.mem_read(a,4))[0]
def small(a,v):uc.mem_write(a,bytes([v]))
def run(addr,this,*args):
 put(stack,stop,*args)
 uc.reg_write(SP,stack);uc.reg_write(CX,this)
 uc.emu_start(addr,stop,count=5000000)
 assert uc.reg_read(IP)==stop,hex(uc.reg_read(IP))
 return uc.reg_read(AX)
events=[]
next_entry={entry:head}
def hook(u,a,size,_):
 sp=u.reg_read(SP)
 def ret(n=0,val=0):
  u.reg_write(AX,val)
  u.reg_write(SP,sp+4+n)
  u.reg_write(IP,get(sp))
 if a==0x409410:ret(val=profile)
 elif a==0x519510:ret(val=park)
 elif a==0x4d4bc0:ret() # local event covered separately
 elif a in (0x4d5270,0x4d5870):
  events.append([hex(a),get(sp+4),get(sp+8)]);ret(8)
 elif a==0x5da3c0:ret()
 elif a==0x5b11c0:ret(val=1)
 elif a==0x5b2480:put(u.reg_read(CX),next_entry[get(u.reg_read(CX))]);ret()
 elif a==0x516130:
  dest=get(sp+4);put(dest,1);ret(4,dest)
 elif a==0x516160:
  dest=get(sp+4);put(dest,0);ret(8,dest)
 elif a==0x412e90:ret(4,definition)
 elif a==0x436860:ret(val=train)
 elif a==0x4e0860:
  assert get(sp+4)==0
  ret(4,rating)
for a in (0x409410,0x519510,0x4d4bc0,0x4d5270,0x4d5870,0x5da3c0,0x5b11c0,0x5b2480,0x516130,0x516160,0x412e90,0x436860,0x4e0860):
 uc.hook_add(UC_HOOK_CODE,hook,begin=a,end=a)
put(profile+0x3c,head);put(head,entry);put(entry+0x20,theme);put(profile+0x48,theme);put(theme+0x1c,meta)
put(meta+0x14,3);put(profile+0x20,1);put(0x7857ac,105,90,50,3000,2000)
put(0x80239c,park);put(0x8023a0,tiles);put(0x7cf83c,park);put(0x7cfb90+20,entity)
put(0x877b58,0x4a454647);put(0x877b60,pool);put(entity+0x28,0x100);put(pool,1);put(pool+0xbc,parts)
small(0xfb34ba,1);put(0xfb3b7c,0);small(entity+2,3)
def measure(track,ui,expected):
 put(definition+0x9c,track);put(definition+0x4ac,ui)
 values=(run(0x4cc920,park,meta+32,0),run(0x4cc3b0,park,meta+32),run(0x4cc6f0,park,meta+32,2))
 print('track',track,ui,values)
 assert values==expected
def set_length(n):
 for i in range(n):
  part=parts+i*0x28
  put(part+4,9+i%7);put(part+0x24,part+0x28 if i<n-1 else 0)
def state(expected):
 events.clear();run(0x4d4a00,0)
 global_bits=sum((v!=0)<<i for i,v in enumerate(uc.mem_read(profile+0x18,4)))
 secret_bits=sum((v!=0)<<i for i,v in enumerate(uc.mem_read(profile+0x26,2)))
 actual=global_bits,secret_bits,run(0x5af680,profile),run(0x5af5d0,profile)
 print('global secret keys wallet',actual,'events',events,flush=True)
 assert actual==expected
def landscape(n,kind=4):
 uc.mem_write(tiles,(bytes(8)+struct.pack('<I',kind)+bytes(56))*n+(bytes(8)+struct.pack('<I',7)+bytes(56))*(16384-n))
def peak(value):uc.mem_write(train+0x110,struct.pack('<f',value))
landscape(0)
assert run(0x4cd720,park)==0
peak(105.99);rating=90;set_length(50)
measure(3,0,(105,0,0));state((0,0,1,0))
measure(1,0,(0,90,0));state((0,0,1,0))
measure(2,0,(0,0,50));state((0,0,1,0))
peak(106);rating=91;set_length(51)
measure(1,1,(0,0,0));measure(2,1,(0,0,0))
measure(3,1,(106,0,0))
small(entity+2,2);measure(3,0,(0,0,0));small(entity+2,3)
measure(3,0,(106,0,0));state((1,0,1,1))
measure(1,0,(0,91,0));state((3,0,1,2))
measure(2,0,(0,0,51));state((7,0,2,3))
landscape(2000);state((7,0,2,3))
landscape(2001);state((15,0,2,4));state((15,0,2,4));assert not events
for kind in [0,1,2,3,4,7,9,10,21,30]:
 landscape(1,kind)
 assert run(0x4cd7f0,park)==int(kind in (4,9,10,21))
landscape(0)
for i in [3,4]:
 r,s=(3,10) if i==3 else (5,20)
 fx=tiles+0x1d9104+i*12
 small(fx+10,r);small(fx+6,s)
 index=lambda x,y:x+y*128
 for x,y in [(0,0),(r,r),(r+1,0)]:put(tiles+index(x,y)*68+8,0)
 run(0x4d8440,tiles,i,1)
 values=[struct.unpack('<h',uc.mem_read(tiles+0x1b1104+10*index(x,y)+6,2))[0]for x,y in [(0,0),(r,r),(r+1,0)]]
 assert values==[s,1,0],values
 assert run(0x4cd720,park)==66
 put(tiles+index(r+1,0)*68+8,2)
 assert run(0x4cd720,park)==100
 print('security',i,r,s,values)
 if i==3:
  state((15,1,2,5));state((15,1,2,5));assert not events
 run(0x4d8460,tiles,i,1)
 assert run(0x4cd720,park)==0
 landscape(0)
small(theme,1);put(profile+0x1c,2);state((15,1,3,4))
# Existing island records in a simulated profile. Include the secret in totals.
entry2,theme2,entry3,theme3=range(0x20a0000,0x20e0000,0x10000)
next_entry.update({entry:entry2,entry2:entry3,entry3:head})
put(entry2+0x20,theme2);put(entry3+0x20,theme3)
put(theme2+0x1c,meta);put(theme3+0x1c,meta)
uc.mem_write(theme2,bytes([1,1,1,0,1,1]));state((15,1,4,9))
small(theme3,1);state((15,1,5,10))
# Same-profile global award transfers only to another island beating the
# record. An improvement by its current holder leaves the record unchanged.
put(profile+0x48,theme2)
assert run(0x5af940,profile,0,106)==0
assert run(0x5af940,profile,0,107)==4
assert get(theme2+12)==107 and uc.mem_read(theme+6,1)==b'\0'
assert run(0x5af940,profile,0,108)==0 and get(theme2+12)==107
print('record transferred to second island without paying again')
state((15,1,5,10))
