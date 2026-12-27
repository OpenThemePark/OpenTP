"""World simulator. Check mechanic grade, pay and upgrade timers against tp.exe.
Run with --exe .../tp.exe --levels .../data/levels beside native_world_research.py."""
import runpy
from pathlib import Path
src=Path(__file__).with_name('native_world_research.py')
mod=runpy.run_path(str(src))
globals().update({k:v for k,v in mod.items() if not k.startswith('__')})
put(0x785384,read('PerTypeStaffConsts[1].PayMultiplier'))
duration=[read(f'MechanicConstsPerGrade[{i}].WorkDuration') for i in range(5)]
for grade,n in enumerate(duration):put(0x78542c+grade*8,n)
count=0
for island in ('jungle','hallow','fantasy','space'):
 avg=(shared|settings(args.levels/island/'Standard.sam'))['staffpoolinfo.avggradeofmechanics']
 put(0x78529c,avg)
 for roll in range(6):
  hook.__globals__['draws']=iter((23,roll,49))
  run(0x507600,PERSON,1,0)
  grade=get(PERSON+8)&255
  wage=run(0x5077f0,PERSON)
  assert grade==min(4,(avg+roll%3-1)&255)
  assert wage==[120,150,180,240,360][grade]
  assert get(PERSON+0x10)==169
  count+=1
print('PASS',count,'World mechanic grades, wages, timeouts')
# Only sprite, unrelated movement, completion dispatch and logs are stubbed.
CAT,OBJ,RIDE=0x7890a0,0x2030000,0x2040000
put(0x7cfb90+20*3,RIDE)
put(CAT,OBJ)
put(CAT+0x528,1)
put(OBJ,1100)
put(RIDE+0xe,1100)
put(RIDE+0x19c,2)
def side_effect(uc,a,size,_):
 if a==0x4da8aa:
  completed.append(1)
  uc.reg_write(IP,0x4da8dc)
  return
 sp=uc.reg_read(SP)
 uc.reg_write(SP,sp+(8 if a==0x4217f0 else 4))
 uc.reg_write(IP,get(sp))
for addr in (0x4217f0,0x506760,0x4da8aa):
 u.hook_add(UC_HOOK_CODE,side_effect,begin=addr,end=addr)
rides=settings(args.levels/'jungle/rides/Rides.sam')
for level in range(2):
 work=rides[f'upgrades[{level+1}].durationofupgrade']
 put(RIDE+0x50,level)
 put(OBJ+0x1fc+64*level,work)
 for grade,d in enumerate(duration):
  completed=[]
  put(PERSON+0x218,3)
  put(PERSON+0x1e4,grade)
  run(0x4da370,PERSON,13)
  assert get(PERSON+0x214)==d*work
  for left in range(d*work-1,-1,-1):
   run(0x4da830,PERSON)
   assert not completed and get(PERSON+0x214)==left
  run(0x4da830,PERSON)
  assert len(completed)==1
  print('PASS mechanic level',level,'grade',grade,'turns',d*work,'+1')
