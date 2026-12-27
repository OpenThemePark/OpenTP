from native_water_track_x86_oracle import Water
from native_bumper_x86_oracle import CONFIG,RIDES
from native_path_search_x86_oracle import BUFFER
from unicorn.x86_const import UC_X86_REG_ECX
import struct
import native_water_track_x86_oracle as oracle
oracle.ANCHOR=(35,59)
n=Water()
n.scenario(0,1,None,trip=False)
E=CONFIG+0x1000
h=n.dword(E+0x30)
def put(a,v):n.put(a,'I',v)
def rate(speed,duration,handle=h):
 put(E+0x30,handle)
 put(E+0x6c,speed)
 put(E+0x70,duration)
 n.uc.reg_write(UC_X86_REG_ECX,E)
 return n.call(0x5e41d0,0)&255
put(0xa09ac8+0x528,1);put(0xa09ac8+0x938,0);put(0xa09ac8,CONFIG)
put(E+0x16,1160);put(E+0x7c,1);put(CONFIG,1160);put(CONFIG+0x600,0)
put(CONFIG+0x14c,2);put(CONFIG+0x29c,60);put(CONFIG+0x294,3);put(CONFIG+0x1f8,60)
count=n.call(0x694530,h,BUFFER,BUFFER+4,BUFFER+8,BUFFER+12)
stats=struct.unpack('<4i',n.uc.mem_read(BUFFER,16));print('stats',count,stats)
print('no track',rate(60,3,0))
for d in (1,3,4):
 print('duration',d,[(s,rate(s,d)) for s in (40,45,50,60,65,75,90)])
