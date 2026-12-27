#!/usr/bin/env python3
"""Offline x86 checks of the supplied French World staff and research code.
Run with --exe .../tp.exe --levels .../data/levels. Requires pefile and Unicorn.
Only sprite, name, RNG, logging, notification and unrelated movement are stubbed.
"""
from pathlib import Path
import argparse,hashlib,struct,re
import pefile
from unicorn import Uc,UC_ARCH_X86,UC_MODE_32,UC_HOOK_CODE
from unicorn.x86_const import (UC_X86_REG_EAX as AX,UC_X86_REG_ECX as CX,
                               UC_X86_REG_EIP as IP,UC_X86_REG_ESP as SP)
parser=argparse.ArgumentParser(description=__doc__)
parser.add_argument('--exe',type=Path,required=True)
parser.add_argument('--levels',type=Path,required=True)
args=parser.parse_args()
blob=args.exe.read_bytes()
assert hashlib.sha256(blob).hexdigest()=='d0399acfc1bcbdcbe5836814b19e386486bfa06f057646ae7821bc25e9927ac9'
pe=pefile.PE(data=blob,fast_load=True)
u=Uc(UC_ARCH_X86,UC_MODE_32)
u.mem_map(0,0x1000)
u.mem_map(0x400000,0xc00000)
for section in pe.sections:u.mem_write(0x400000+section.VirtualAddress,section.get_data())
PERSON,LAB,STACK,STOP,WORLD=0x2000000,0x2010000,0x20fd000,0x20ff000,0x2100000
u.mem_map(PERSON,0x300000)
def put(a,*values):u.mem_write(a,struct.pack('<%dI'%len(values),*(n&0xffffffff for n in values)))
def get(a):return struct.unpack('<I',u.mem_read(a,4))[0]
def fbits(value):return struct.unpack('<I',struct.pack('<f',value))[0]
def f(value):return struct.unpack('<f',struct.pack('<I',value))[0]
def run(addr,this,*args):
 put(STACK,STOP,*args)
 u.reg_write(SP,STACK)
 u.reg_write(CX,this)
 u.emu_start(addr,STOP,count=10000)
 assert u.reg_read(IP)==STOP and u.reg_read(SP)==STACK+4*len(args)+4
 return u.reg_read(AX)
def hook(uc,a,size,_):
 if a==0x5046c3:
  uc.reg_write(IP,0x50472c) # ID was unlocked. Skip the subsequent message dispatch.
  return
 sp=uc.reg_read(SP)
 pop=4 if a==0x481550 else 0
 value=next(draws) if a==0x516330 else 0
 uc.reg_write(AX,value)
 uc.reg_write(SP,sp+4+pop)
 uc.reg_write(IP,get(sp))
for addr in (0x541f70,0x507580,0x481550,0x41a960,0x516330,0x505490,0x5da3c0,0x5046c3):
 u.hook_add(UC_HOOK_CODE,hook,begin=addr,end=addr)
put(0x80239c,WORLD)
put(WORLD+0x1da720,2<<16)
put(0x7cfb90,PERSON)
put(0x7cfb90+2*20,LAB)
put(PERSON,42)
put(WORLD+0x1d943c,1106)
put(WORLD+0x1d943c+0x12c0,1)
def settings(path):
 return {k.lower():int(v) for k,v in re.findall(r'(?m)^([a-zA-Z0-9._\[\]]+)\s+(\d+)\b',path.read_text(encoding='latin-1'))}
shared=settings(args.levels/'Standard.sam')
def read(name):return shared[name.lower()]
pay=read('PerTypeStaffConsts[4].PayMultiplier')
put(0x785390,pay)
put(0x78530c,read('StaffPoolInfo.StaffTimeoutTime'))
weight=[]
for i in range(5):
 put(0x78532c+16*i,read(f'PerGradeStaffConsts[{i}].BaseWage'))
 put(0x78545c+12*i,read(f'ResearcherConstsPerGrade[{i}].ResearchAbility'))
 weight.append(read(f'ResearchCategories[{i}].Effort'))
count=0
for island in ('jungle','hallow','fantasy','space'):
 avg=(shared|settings(args.levels/island/'Standard.sam'))['staffpoolinfo.avggradeofresearchers']
 put(0x7852a8,avg)
 for roll in range(6):
  draws=iter((23,roll,49))
  run(0x507600,PERSON,4,0)
  grade=get(PERSON+8)&255
  wage=run(0x5077f0,PERSON)
  assert grade==min(4,(avg+roll%3-1)&255)
  assert wage==[140,175,210,280,420][grade]
  assert get(PERSON+0x10)==169
  count+=1
print('PASS',count,'World candidate grades, wages, timeouts')
def start(active,grade,state,turn,rate=85):
 put(WORLD+0x1da70c,turn)
 put(PERSON+0x19c,state)
 put(PERSON+0x1e4,grade)
 put(WORLD+0x1d943c+0x10,0)
 put(LAB+0x1460,rate)
 for i in range(5):
  put(LAB+0x140c+0x10*i,weight[i],0,i if active&(1<<i) else -1)
  put(LAB+0xc+20*i,1106+i,i,0,fbits(550),0)
def pulse():
 run(0x502960,PERSON)
 return [get(LAB+0x1c+20*i) for i in range(5)]
count=0
for turn in (19,20,21,40):
 for state in range(16):
  for grade in range(5):
   for mask in (0,1,3,7,15,31):
    start(mask,grade,state,turn)
    observed=pulse()
    total=sum(weight[i] for i in range(5) if mask&(1<<i))
    expected=[fbits(weight[i]/total*85*(grade+2)*f(fbits(.01))) if
              mask&(1<<i) and turn%20==0 and state not in (2,3,4,5,7) else 0 for i in range(5)]
    assert observed==expected,(turn,state,grade,mask,observed,expected)
    count+=1
print('PASS',count,'research pulses incl. every native state and 0..5 active categories')
for grade in range(5):
 start(31,grade,1,20)
 print('ALL',grade,pulse())
 start(1,grade,1,20)
 n=0
 while not get(WORLD+0x1d943c+0x10):
  n+=1
  put(WORLD+0x1da70c,n*20)
  result=pulse()
  assert n<500
 print('UNLOCK',grade,n,n*20,f(result[0]))
