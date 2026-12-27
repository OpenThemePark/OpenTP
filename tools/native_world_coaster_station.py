"""tp.exe World, unmodified lookup at 00436B10 and 0044B220, synthetic instance pointers and live marker tables."""
from pathlib import Path
import struct,hashlib,os
from unicorn import Uc, UC_ARCH_X86, UC_MODE_32
from unicorn.x86_const import *
binary=Path(os.environ['E']).read_bytes()
assert hashlib.sha256(binary).hexdigest()=='d0399acfc1bcbdcbe5836814b19e386486bfa06f057646ae7821bc25e9927ac9'
u=Uc(UC_ARCH_X86,UC_MODE_32)
u.mem_map(0x400000,0x400000)
u.mem_write(0x401000,binary[0x400:0x2e6000])
u.mem_map(0x900000,0x100000)
def write(addr,*words):u.mem_write(addr,struct.pack('<%dI'%len(words),*words))
def read(addr):return struct.unpack('<I',u.mem_read(addr,4))[0]
station=0x900000;obj=station+0x100;model=station+0x200;md=station+0x1000;stack=0x9f0000
write(station+16,1);write(0x7a4614,obj);write(obj+8,model);write(model+4,md)
def lookup(number):
 u.reg_write(UC_X86_REG_ESP,stack);u.reg_write(UC_X86_REG_EBX,number-1);u.reg_write(UC_X86_REG_ESI,station)
 write(stack+0x14,1)
 u.emu_start(0x436b10,0x436b2f,count=256)
 assert u.reg_read(UC_X86_REG_EIP)==0x436b2f
 return u.reg_read(UC_X86_REG_EAX)
n=0
from native_world_land_surface import refpack
for wad in sorted((Path(os.environ['TP'])/'data/levels').glob('*/rides/*.wad')):
 archive=wad.read_bytes()
 files={}
 for i in range(struct.unpack_from('<I',archive,72)[0]):
  _,at,length,off,size,comp,*_=struct.unpack_from('<10I',archive,88+i*40)
  key=archive[at:at+length].rstrip(bytes(1)).decode('latin1').lower()
  files[key]=(off,size,comp)
 if 'coaster.sam' not in files:continue
 name=wad.stem.lower()
 off,size,comp=files[name+'.md2']
 data=archive[off:off+size]
 if comp==4:data=refpack(data)
 u.mem_write(md,data)
 table=md+read(md+0x7c);write(md+0x7c,table)
 indices=[lookup(i) for i in range(1,5)]
 assert indices[3]==0xffffffff
 for number,index in enumerate(indices[:3],1):
  assert index!=0xffffffff and read(table+20*index)&0x400000 and read(table+20*index+4)==number
  n+=1
 # Contradictory table order: the routine reads each ID, not array order.
 a,b=[table+20*i for i in indices[:2]]
 one,two=bytes(u.mem_read(a,20)),bytes(u.mem_read(b,20))
 u.mem_write(a,two);u.mem_write(b,one)
 assert lookup(1)==indices[1] and lookup(2)==indices[0]
 print(name,indices[:3])
print('STATION_NATIVE_OK',n)
assert n==36
