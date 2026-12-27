"""Inc Robot Swing, x86 RAND at RSE word 141. Read-only execution in an isolated emulator."""
from native_path_search_x86_oracle import Native, ROOT, EXE_SHA256, TILES, EXTRA, BUFFER, STACK
from unicorn import UC_HOOK_CODE
from unicorn.x86_const import UC_X86_REG_EBP, UC_X86_REG_EBX, UC_X86_REG_EDI, UC_X86_REG_EAX, UC_X86_REG_ESP
from pathlib import Path
import struct,hashlib
native=Native()
uc=native.uc
script=(ROOT/'extracted/Data/levels/science/rides/robot/robot.RSE').read_bytes()
sha=hashlib.sha256(script).hexdigest()
assert sha=='937c379eba4069e289e63bb5e154b5c3cba98f5a2869c93bc45259537d032240'
def read(p):return struct.unpack('<I',uc.mem_read(p,4))[0]
def write(p,x):uc.mem_write(p,struct.pack('<I',x))
print('Game.exe',EXE_SHA256,'robot.RSE',sha)
words=struct.unpack_from('<I',script,48)[0]
uc.mem_write(BUFFER,script[52:52+4*words])
op,dest,bound=map(lambda i:read(BUFFER+4*i),range(141,144))
print('words',hex(op),hex(dest),bound)
assert op&0xffffff==28 and dest==0x40000010 and bound==3
vm=EXTRA
slot=EXTRA+0x1000
write(vm+0x18,BUFFER);write(vm+0x1c,slot);write(vm+0x50,words)
trace=[]
def record(uc,address,size,user_data):
 if address in (0x6a8c7c,0x40a92f,0x6493e0,0x649407,0x6a8c87,0x6a8c93,0x6a75f8,0x6a7612):trace.append(address)
uc.hook_add(UC_HOOK_CODE,record)
def run(seed,maximum,count):
 write(BUFFER+4*143,maximum)
 write(TILES+0x1eab3c,seed)
 out=[]
 for draw in range(count):
  trace.clear()
  write(vm+0x3c,142);write(vm+0x48,0xffffffff);write(slot+64,0xffffffff)
  for register,value in [(UC_X86_REG_EBP,vm),(UC_X86_REG_EAX,142),(UC_X86_REG_EDI,0),(UC_X86_REG_EBX,0xffffffff),(UC_X86_REG_ESP,STACK+0x8000)]:uc.reg_write(register,value)
  uc.emu_start(0x6a8c47,0x6a7615,count=100)
  assert trace==[0x6a8c7c,0x40a92f,0x6493e0,0x649407,0x6a8c87,0x6a8c93,0x6a75f8,0x6a7612],list(map(hex,trace))
  state=read(TILES+0x1eab3c)
  result=read(slot+64)
  assert result==read(vm+0x48) and 0<=result<=maximum and read(vm+0x3c)==144
  out.append((hex(state),result))
 print(hex(seed),maximum,out)
for seed in [0,1,0x12345678,0xffffffff,0xc179964e,0x15b0a713,0x1b51950a]:
 run(seed,bound,6)
print("Synthetic bound operands, memory only:")
for maximum in (1,0):
 run(1,maximum,1)
print("executed",*map(hex,trace))
