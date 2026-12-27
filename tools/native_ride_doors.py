"""Inc / World. Emulate the native SAM row conversion and marker neighbour.
Only the values entering each block (loader frame, placement frame) are supplied.
No hook inside the selected instructions. Set P=project, E=path/to/tp.exe."""
from pathlib import Path
import struct,hashlib,os,json
import pefile
from unicorn import Uc,UC_ARCH_X86,UC_MODE_32
from unicorn.x86_const import (UC_X86_REG_EAX as AX, UC_X86_REG_EBX as BX, UC_X86_REG_ECX as CX, UC_X86_REG_EDX as DX, UC_X86_REG_EBP as BP, UC_X86_REG_EDI as DI, UC_X86_REG_ESI as SI, UC_X86_REG_EIP as IP, UC_X86_REG_ESP as SP)
def probe(world):
 image=(Path(os.environ['E']) if world else Path(os.environ['P'])/'OGData/Game.exe').read_bytes()
 digest=hashlib.sha256(image).hexdigest()
 assert digest==('d0399acfc1bcbdcbe5836814b19e386486bfa06f057646ae7821bc25e9927ac9' if world else '6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7')
 cpu=Uc(UC_ARCH_X86,UC_MODE_32);cpu.mem_map(0x400000,0xc00000)
 for section in pefile.PE(data=image,fast_load=True).sections:cpu.mem_write(0x400000+section.VirtualAddress,section.get_data())
 stack=0x2001000;text=0x2010000;frame=0x2020000
 cpu.mem_map(0x2000000,0x30000)
 def put(addr,v):cpu.mem_write(addr,struct.pack('<I',v))
 def val(addr):return struct.unpack('<I',cpu.mem_read(addr,4))[0]
 def run(start,stop):
  cpu.reg_write(SP,stack);cpu.emu_start(start,stop,count=20000)
  assert cpu.reg_read(IP)==stop
 if world:
  parse,done,table,count,argument,first,stride=0x402794,0x4029ad,0x7396c8,19,0xd54,0xbc,20
  execute=0x529157;targets={9:(0x52938d,0x24,0x28),10:(0x52928c,0x34,0x38)}
 else:
  parse,done,table,count,argument,first,stride=0x41ae0b,0x41afe8,0x98df88,24,0x3374,0x15c,40
  execute=0x66853a;targets={9:(0x6687d6,0x44,0x60),10:(0x66869a,0x64,0x54)}
 result=[]
 for shape in ['***/***/**E/***/*2*','**S*/****/****/*2**','****/****/****/*2N*','*S*/***/W**/***/*2*','N8E/4*6/W2S']:
  rows=shape.split('/');cpu.mem_write(text,('\n---\n'+'\n'.join(rows)+'\n---\n\0').encode())
  cpu.mem_write(stack,bytes(0x4000))
  put(stack+argument,table);put(stack+argument+4,count)
  cpu.reg_write(BP,0);cpu.reg_write(SI,text)
  run(parse,done)
  data=stack+first
  assert (val(data),val(data+4))==(len(rows[0]),len(rows))
  for r,row in enumerate(rows):
   for col,ch in enumerate(row):
    y=len(rows)-1-r;pos=8*(stride*y+col)
    kind,direction=val(data+8+pos),val(data+12+pos)&255
    if ch=='*':assert kind==4;continue
    assert kind==(9 if ch in '2468' else 10)
    for turn in range(4):
     angle=(-90*turn)%360
     # World 00528f62..00529031 rotates the template coordinate and writes the mask.
     put(frame+0x14,1<<(2*turn))
     if world:
      put(frame+0x8c,angle);put(frame+0x18,y);put(frame+0x1c,col)
      cpu.reg_write(SP,frame);cpu.emu_start(0x528f62,0x529031,count=40)
      assert cpu.reg_read(IP)==0x529031 and val(frame+0x14)&255==1<<(2*turn)
     put(frame+0x78,kind);cpu.reg_write(DX,kind)
     cpu.reg_write(BX,pos);cpu.reg_write(CX,data)
     cpu.reg_write(DI,60);cpu.reg_write(BP,40)
     cpu.reg_write(SP,frame)
     end,row_offset,col_offset=targets[kind]
     cpu.emu_start(execute,end,count=200)
     assert cpu.reg_read(IP)==end
     step=(val(frame+row_offset)-40,val(frame+col_offset)-60)
     result.append([shape,ch,r,col,y,kind,direction,turn,angle,*step])
 return digest,result
inc,a=probe(False);world,b=probe(True)
assert a==b
print(json.dumps(dict(Inc=inc,World=world,fields='SAM glyph text_row col engine_row type direction turns angle delta_row delta_col',samples=a),indent=1))
