"""Read-only World x86 evaluator, French tp.exe. E must name the supplied executable.
Synthetic one-ride scene, catalogue lookup, list iteration and UI sinks.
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
for a in (0x409410,0x519510,0x4d4bc0,0x4d5270,0x4d5870,0x5da3c0,0x5b11c0,0x5b2480,0x516130,0x516160,0x412e90,0x436860):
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
import json
import sys
save=Path(sys.argv[1])
data=json.loads(save.read_bytes())
site=next(x for x in data['Objects'] if x['TypeId']==1150)
points=[(c['X'],c['Y']) for c in site['Circuit']]
count=len(points)
assert count==24 and len(set(points))==24
for i,(x,y) in enumerate(points):
 x0,y0=points[i-1]; x1,y1=points[(i+1)%count]
 assert abs(x-x1)+abs(y-y1)==2
 heading={(0,-2):1,(2,0):4,(0,2):16,(-2,0):64}
 mask=heading[x0-x,y0-y]|heading[x1-x,y1-y]
 kind={0x05:5,0x41:6,0x50:7,0x14:8,0x44:9,0x11:10}[mask]
 if i<2:kind|=0x10000
 p=parts+i*0x28
 put(p+4,kind)
 put(p+0x24,p+0x28 if i<count-1 else 0)
out=profile+0x500
run(0x545310,0,0x100,out,out+4,out+8,out+12)
stats=[get(out+4*i) for i in range(4)]
assert stats[:3]==[4,7,0]
print('save U',hashlib.sha256(save.read_bytes()).hexdigest(),'stats',stats,flush=True)
landscape(0)
put(definition+0x9c,1);put(definition+0x4ac,0);put(definition+0x13c,80)
put(definition+0x1a8,60); put(definition+0x1a0,3)
for speed,duration,expected in [(60,3,63),(60,4,78),(69,4,90),(70,4,91),(75,4,98)]:
 put(entity+0x58,speed);small(entity+0x5c,duration)
 rating=run(0x4e0860,entity,0)&255
 print(speed,duration,'rating',rating,flush=True)
 assert rating==expected
 measure(1,0,(0,expected,0))
 won=int(expected>90)
 state((2*won,0,1,won))
state((2,0,1,1))
assert not events
def f32(n):
 return struct.unpack('<f',struct.pack('<f',n))[0]
def clamp(n):
 return min(1.25,max(0.75,n))
outliers=[]; tickets=[]; ratings=bytearray()
for speed in range(1,101):
 for duration in range(1,11):
  put(entity+0x58,speed);small(entity+0x5c,duration)
  rating=run(0x4e0860,entity,0)&255
  ratings.append(rating)
  managed=int(clamp(f32(duration/3))*clamp(speed/60)*63)
  if managed!=rating:outliers.append((speed,duration,managed,rating))
  if (managed>90)!=(rating>90):tickets.append((speed,duration,managed,rating))
print('All 1000 legal settings on U, numerical differences',outliers,'ticket differences',tickets)
assert not tickets and not outliers
print('Digest',hashlib.sha256(ratings).hexdigest().upper())
