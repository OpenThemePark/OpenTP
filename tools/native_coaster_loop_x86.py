"""Inc. Use live 00472000 until the first loft is written by 00489670.
Skip 004890b0 (application of the edit to the live park). Execute 00471270
and 00470d40 unmodified. Call data synthetic. Station world height from inc17cc/test_palace_coaster/log:139.
The full MD2 animator is not invoked. Model-space and world-space test inputs
are distinct and intended to audit the effect of this choice, not establish it.
"""
import json,struct,math
from pathlib import Path
from unicorn.x86_const import UC_X86_REG_EDI,UC_X86_REG_EBX,UC_X86_REG_EBP,UC_X86_REG_ESI,UC_X86_REG_FPCW,UC_X86_REG_EIP,UC_X86_REG_ESP
from native_path_search_x86_oracle import Native,EXE_SHA256,TILES,STACK,STOP
native=Native()
u=native.uc
u.reg_write(UC_X86_REG_FPCW,0x027f)
native.call(0x4dc860,4096)
def write(at,fmt,*args):u.mem_write(at,struct.pack('<'+fmt,*args))
def read(at,fmt):return struct.unpack('<'+fmt,u.mem_read(at,struct.calcsize('<'+fmt)))
def ptr(at,n):write(at,'I',n)
def put(at,f):write(at,'f',f)
def run(pc,stop=STOP):
 try:u.emu_start(pc,stop,count=5000)
 except:print('at',hex(u.reg_read(UC_X86_REG_EIP)));raise
 assert u.reg_read(UC_X86_REG_EIP)==stop,hex(u.reg_read(UC_X86_REG_EIP))
sp=STACK+0x8000
def call(pc,fmt,*args,stop=STOP):
 write(sp,'I'+fmt,STOP,*args)
 u.reg_write(UC_X86_REG_ESP,sp)
 run(pc,stop)
coaster,ctrl,c0,c1,n0,ref,rcell,model,a,b,c,marker,res,pre,node,nxt,vect,hop,pt,settings=[TILES+0x1000*i for i in range(20)]
ptr(0xa14c34,coaster);put(coaster+0x118,15);ptr(coaster+0x3c+0x18,n0);ptr(n0+0x100,c0)
ptr(ctrl,0x4000);write(ctrl+0xbc,'ff',10,100);ptr(c0+0x18,ctrl);ptr(c1+0x2c,c0)
ptr(ref+0x100,rcell);ptr(rcell+0x18,ctrl);ptr(ref+0x70,2)
ptr(0xa327a4+2*4,model);ptr(model+8,a);ptr(a+0x28,b);ptr(b+4,c);ptr(c+4,marker)
station=Path('extracted/Data/levels/arabian/rides/apcoast/apcoast.MD2').read_bytes()
assert struct.unpack_from('<Ii',station,struct.unpack_from('<I',station,0x7c)[0]+3*20)[1]==3
h=struct.unpack_from('<f',station,0x9e60+68)[0]
print('Game.exe',EXE_SHA256,'apcoast #3 local Y',h)
# 00471b31 applies first support's local terrain translation, before 004e0450.
# Synthetic model memory, local marker with actual station height from the log.
world=29.17557
ptr(a+4,a+0x200);ptr(a+0x200+0x78,a+0x300)
put(rcell+0x20,world-h)
u.reg_write(UC_X86_REG_ESP,sp);u.reg_write(UC_X86_REG_EDI,model)
u.reg_write(UC_X86_REG_EBP,rcell);u.reg_write(UC_X86_REG_ESI,ref)
run(0x471b31,0x471b4f)
ty=read(a+0x300+0x44,'f')[0]
assert abs(ty-(world-h))<1e-5
# Translation alone is the controlled input to 0046f7e0 which copies rail point.
write(marker+0x30,'fff',825.2337,h+ty,284.9908)
u.reg_write(UC_X86_REG_ESP,sp);u.reg_write(UC_X86_REG_EDI,marker)
u.reg_write(UC_X86_REG_EBX,pt+0x40);u.reg_write(UC_X86_REG_ESI,ref)
run(0x46f7e0,0x46f7f1)
wy=read(pt+0x44,'f')[0]
print('reference Y as rail point',wy,'translation',ty)
assert abs(wy-world)<1e-5
for refY,dx,dz,dy,first in [(wy,30,0,0,0),(wy,0,-30,73,0),(h,30,0,0,0x80),(h,30,0,0,0),(h,0,-30,73,0),(15,30,40,52,0),(35,40,30,15,0)]:
 put(marker+0x34,refY);put(n0+0xe8,-1)
 write(c0+0x1c,'fff',10,9,25);write(c1+0x1c,'fff',10+dx,9+dy,25+dz)
 call(0x472000,'7I',c1,ctrl,n0,ref,first,1,res,stop=STOP if first else 0x4896a2)
 if not first:run(0x4896a7)
 v=read(res,'f')[0];prev=read(n0+0xe8,'f')[0]
 print('loft',refY,dx,dy,dz,'start' if first else 'end',v,'first normalized',prev)
 assert abs(v-(15 if first else refY+.5*math.hypot(dx,dz)))<.00001
 assert first or abs(prev-(v-10)/90)<.00001
# Arithmetic only. Model callbacks use the Y coordinate defined above.
for k,q in enumerate([pre,node,nxt]):
 ptr(q+0x90,q+0x200);write(q+0x200,'III',1,q+0x400,q+0x400)
ptr(node+0x68,pre);ptr(node+0x64,nxt);ptr(pt+0x10,node);put(settings+8,1.25)
write(pt+0x40,'fff',0,0,0)
for flag,adjflag,bank,yaw in [(0x40,0xc0,.5,.25),(0xc0,0,0,0),(0x40,0,0,0),(0x40,0xc0,0,0),(0x40,0xc0,0.25,0),(0x40,0xc0,0.25,0.25)]:
 ptr(node+8,flag);ptr(pre+8,adjflag);ptr(nxt+8,adjflag);put(node+0xf8,bank);put(node+0xec,yaw)
 for q,p in [(pre,(0,0,-30)),(node,(0,0,0)),(nxt,(60,80,0))]:
  write(q+0x4c,'fff',*p);write(q+0x440,'fff',*p)
 call(0x471270,'7I',0,node,res,res+4,1,0,0)
 d1,d2=read(res,'ff')
 assert abs(d1-30)<1e-5 and abs(d2-math.hypot(60,56))<1e-5
 sign=1 if flag==0xc0 else -1
 write(vect,'fff',0,sign,0)
 call(0x470d40,'IIIffIIIII',settings,vect,pt,d1,d2,ctrl,0,0,1,1)
 aa=read(pt+0x38,'f')[0];bb=read(pt+0x50,'f')[0]
 # 004735ae sets f8 = .5 for exit, 004735ba zero for entrance.
 if bank in (0,.5):
  kIn=2.1 if adjflag or flag==0x40 else 1.7
  kOut=2.1 if adjflag or flag==0xc0 else 1.7
  assert abs(-3*aa/(d1*sign)-kIn)<1e-5
  assert abs(3*bb/(d2*sign)-kOut)<1e-5
 print('tangents',hex(flag),hex(adjflag),'f8',bank,'ec',yaw,'d1,d2',d1,d2,'Yin,Yout',aa,bb,'multipliers',-3*aa/(d1*sign),3*bb/(d2*sign))
