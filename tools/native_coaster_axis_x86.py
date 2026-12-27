from native_path_search_x86_oracle import Native,STACK,TILES
from unicorn.x86_const import UC_X86_REG_ESP
from math import sin,cos,pi,hypot
import struct
u=Native().uc
sp=STACK+0x8000
u.reg_write(UC_X86_REG_ESP,sp)
for x,z,name in [(0,1,'TrackDummyIn->Out'),(0,-1,'Loop control')]:
 worst=0
 for n in range(-16,17):
  a=n*pi/16
  u.mem_write(sp+4,struct.pack('<Iff',TILES,cos(a),sin(a)))
  u.mem_write(TILES,struct.pack('<fff',x,0,z))
  u.emu_start(0x46fbb0,0x46fbd9)
  tx,y,tz=struct.unpack('<fff',u.mem_read(TILES,12))
  godot_yaw=pi/2-a-pi/2
  gx=x*cos(godot_yaw)-z*sin(godot_yaw)
  gz=-x*sin(godot_yaw)-z*cos(godot_yaw)
  worst=max(worst,hypot(tx-gx,tz+gz))
 assert worst<1e-6
 print(name,33,'rotations, maximum vector error',worst)
