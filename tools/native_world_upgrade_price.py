"""tp.exe price checks and final debit isolated from unrelated rendering and finance."""
import runpy
from pathlib import Path
src=Path(__file__).with_name('native_world_mechanics.py')
mod=runpy.run_path(str(src))
globals().update({k:v for k,v in mod.items() if not k.startswith('__')})
from unicorn.x86_const import UC_X86_REG_EBX as BX,UC_X86_REG_EDI as DI
requests=[]
charged=[]
def finance(uc,a,size,_):
 if a==0x4df974:
  uc.reg_write(IP,0x4dfa5f)
  return
 sp=uc.reg_read(SP)
 if a==0x4d01f0:charged.append(get(sp+4))
 if a==0x4e0050:requests.append(get(sp+4))
 uc.reg_write(SP,sp+(8 if a in (0x4e0050,0x4d01f0) else 4))
 uc.reg_write(IP,get(sp))
for addr in (0x4e0050,0x4df974,0x55a070,0x55a0b0,0x475550,0x5195d0,0x4d01f0):
 u.hook_add(UC_HOOK_CODE,finance,begin=addr,end=addr)
for level in range(2):
 for cost in (400,rides[f'upgrades[{level+1}].costofupgrade']):
  put(OBJ+0x1f8+level*64,cost)
  put(RIDE+0x50,level)
  for b in (cost-1,cost,cost+1):
   requests.clear()
   u.reg_write(SP,STACK)
   u.reg_write(BX,RIDE)
   u.reg_write(DI,b)
   put(STACK+0x20,-1-level)
   u.emu_start(0x4af4ce,0x4af5db,count=1000)
   assert u.reg_read(IP)==0x4af5db
   assert requests==([1] if b>cost else []),(level,cost,b,requests)
  u.reg_write(SP,STACK)
  u.reg_write(CX,RIDE)
  charged.clear()
  put(RIDE+0x19c,2)
  u.emu_start(0x4df8f0,0x4dfa9b,count=1000)
  assert u.reg_read(IP)==0x4dfa9b
  assert charged==[cost] and get(RIDE+0x50)==level+1,(cost,charged)
  print('PASS native strict balance on request and one debit on completion',level,cost)
