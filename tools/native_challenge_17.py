#!/usr/bin/env python3
"""Inc 17 (type 10). Game.exe branches and real Water sheets, synthetic park.
python3 -B tools/native_challenge_17.py [OGData/Game.exe]. Requires pefile, unicorn.
Only the clock, campaign/mode lookups and diagnostic logger are supplied.
Stop at outcome handlers. Neither the sales counter nor either survey is intercepted.
"""
import re
from pathlib import Path
import hashlib, json, struct, sys
import pefile
from unicorn import Uc, UC_ARCH_X86, UC_MODE_32, UC_HOOK_CODE
from unicorn.x86_const import (UC_X86_REG_EAX as AX, UC_X86_REG_ECX as CX, UC_X86_REG_ESI as SI,
                               UC_X86_REG_ESP as SP, UC_X86_REG_EIP as IP)
SHA='6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7'
data=Path(sys.argv[1] if len(sys.argv)>1 else 'OGData/Game.exe').read_bytes()
if hashlib.sha256(data).hexdigest()!=SHA:
    raise SystemExit('Wrong Inc executable')
pe=pefile.PE(data=data)
u=Uc(UC_ARCH_X86,UC_MODE_32)
base=pe.OPTIONAL_HEADER.ImageBase
u.mem_map(base,(pe.OPTIONAL_HEADER.SizeOfImage+0xfff)&~0xfff)
for section in pe.sections:
    u.mem_write(base+section.VirtualAddress,section.get_data())
world,tiles,entities=0x2000000,0x2200000,0x2400000
board,stats,shop,desc=0x2500000,0x2510000,0x2520000,0x2521000
mode,campaign,holder,outputs=0x2530000,0x2540000,0x2550000,0x2560000
stack,stop=0x2608000,0x260f000
u.mem_map(world,0x610000)
slot=board+0x18
DAY=864000000000
today=100
trace=[]

def put(a,*values):
    u.mem_write(a,struct.pack('<'+'I'*len(values),*values))
def get(a):
    return struct.unpack('<I',u.mem_read(a,4))[0]
def byte(a):
    return u.mem_read(a,1)[0]
def word(a,v):
    u.mem_write(a,struct.pack('<H',v))
def qword(a,v):
    u.mem_write(a,struct.pack('<Q',v))
def ref(index):
    return 0xaa18b0+20*index
def check(x,m):
 if not x:raise RuntimeError(m)
def refpack(b):
 check(b[:2]==b'\x10\xfb','refpack magic');expected=int.from_bytes(b[2:5],'big');o=bytearray();p=5
 while p<len(b):
  c=b[p];p+=1;dist=ln=0;stop=False
  if c<0x80:
   d=b[p];p+=1;lit=c&3;ln=((c&0x1c)>>2)+3;dist=((c&0x60)<<3)+d+1
  elif c<0xc0:
   a,d=b[p:p+2];p+=2;lit=a>>6;ln=(c&0x3f)+4;dist=((a&0x3f)<<8)+d+1
  elif c<0xe0:
   a,d,e=b[p:p+3];p+=3;lit=c&3;ln=((c&12)<<6)+e+5;dist=((c&16)<<12)+(a<<8)+d+1
  elif c<0xfc:lit=((c&31)+1)*4
  else:lit=c&3;stop=True
  check(p+lit<=len(b),'literal bounds');o.extend(b[p:p+lit]);p+=lit
  check(not ln or 0<dist<=len(o),'copy bounds')
  for _ in range(ln):o.append(o[-dist])
  if stop:break
 check(len(o)==expected,'decompressed size');return bytes(o)

def files(path,pat):
 wb=(inc/'Data'/path).read_bytes()
 check(wb[:4]==b'DWFB','archive magic')
 directory=''
 for i in range(struct.unpack_from('<I',wb,72)[0]):
  _,no,nl,off,size,comp,decoded,*_=struct.unpack_from('<10I',wb,88+i*40)
  name=wb[no:no+nl].rstrip(b'\0').decode('latin1').replace('\\','/')
  if '/' in name:directory,leaf=name.rsplit('/',1)
  else:leaf=name
  file=(directory+'/' if directory else '')+leaf
  if re.search(pat,file,re.I):
   check(comp in (0,4) and off+size<=len(wb),'entry')
   b=wb[off:off+size]
   b=refpack(b) if comp==4 else b
   check(not decoded or len(b)==decoded,'decoded size')
   yield file.lower(),b
if not __debug__: raise SystemExit('Run without -O')
inc=Path(sys.argv[1] if len(sys.argv)>1 else 'OGData/Game.exe').parent
sam=next(b for _,b in files('levels/water/shops/costshop.wad',r'costshop\.sam$')).decode('latin1')
for key,v in [('Info.Id',2204),('UsageInfo.AppearanceEffect',2),('UsageInfo.ShopType',5)]:
    assert int(re.search('^'+re.escape(key)+r'\s+(-?\d+)',sam,re.M)[1])==v
assets=dict(files('esprites.wad',r'^water/costume'))
def shape(group,expected,path):
    name=bytes(u.mem_read(get(0x9d7000+12*group),20)).split(b'\0')[0].decode()
    assert name==expected
    names=[n[:-4] for n in assets if n.startswith('water/'+name+'/') and n.endswith('.esp')]
    assert names==['water/'+name+'/'+path]
    put(0x9d7008+12*group,len(names))
    key=names[0]
    clips=[struct.unpack_from('<HBB',assets[key+'.esp'],i)for i in range(270,350,4)]
    frames=struct.unpack_from('<I',assets[key+'.tpc'],4)[0]
    assert all(f+steps*angles<=frames for f,steps,angles in clips)
    if group==6:assert frames==165==struct.unpack_from('<I',assets[key+'.fpc'],4)[0]
    else:assert frames==56 and clips[0]==(0,8,7)
    return [group,key,frames]
results={'sha256':SHA,'sheets':[shape(6,'costumes','spr_es'),shape(7,'costumeheads','spr_es')]}
def jump(x,table,targets):
    return get(targets+4*byte(table+x))
assert jump(9,0x5c3c14,0x5c3bb8)==0x5c3991
assert jump(1,0x5c5334,0x5c52dc)==0x5c502a
assert jump(0,0x5c3ec0,0x5c3e90)==0x5c3e5c
assert jump(10,0x5c416c,0x5c4130)==0x5c3f9f
from unicorn.x86_const import UC_X86_REG_EDI as DI, UC_X86_REG_EBX as BX, UC_X86_REG_EBP as BP
outcomes={0x5c7a39:'continue',0x5c5680:'start',0x5c47d0:'lose',0x5c4250:'win'}
def hook(uc,pc,size,user):
    sp=u.reg_read(SP)
    def supply(val=0,nargs=0):
        u.reg_write(AX,val)
        u.reg_write(SP,sp+4+4*nargs)
        u.reg_write(IP,get(sp))
    if pc in (0x608c70,0x6089c0):
        buf=get(sp+4)
        qword(buf,today*DAY)
        supply(buf,1 if pc==0x608c70 else 9)
    elif pc==0x42a3b0:supply(campaign)
    elif pc==0x570f40:supply(mode)
    elif pc==0x4d15a0:supply()
    elif pc==0x5c2150:supply(0,1)
    elif pc==0x40a92f:
        trace.append(hex(get(sp)))
        # Run the actual map generator, including the reseed on a second visit.
    elif pc==0x403e45:supply()
    else:u.emu_stop()
for address in (0x608c70,0x6089c0,0x42a3b0,0x570f40,0x4d15a0,0x5c2150,0x40a92f,
                0x403e45,0x5c3b4c,0x5c3bb0,*outcomes):
    u.hook_add(UC_HOOK_CODE,hook,begin=address,end=address)
def execute(entry,this,*args):
    trace.clear()
    put(stack,stop,*args)
    u.reg_write(SP,stack)
    u.reg_write(CX,this)
    u.reg_write(SI,slot)
    u.emu_start(entry,stop,count=200000)
    return u.reg_read(IP)
def call(entry,this,*args):
    end=execute(entry,this,*args)
    assert end==stop,(hex(entry),hex(end))
    return u.reg_read(AX)&255
put(0xaa131c,holder)
put(holder,world)
put(0xaa1484,world)
put(0xade6b0,world,tiles)
put(ref(2),stats,2,0)
put(ref(3),board,3,0)
word(world+0x1eab54,2)
word(world+0x1eab6a,3)
put(0xa9b894,0)
put(board+0x5c0,1)
put(slot,10,60,15)
put(slot+0x30,1,31,5)
put(slot+0x40,0,9030,17,17)
put(slot+0x54,2)
put(campaign+0x105c,2)
put(0xa01b44,20)
put(desc+0x21c,2)
put(shop+0x8c,50)
put(entities,10+65536)
put(ref(10),entities,10,0)
put(0x9d7008,4) # Four Generic/Kids sprite sets for returning to sheet group zero.
results['settlements']=[]
for before in [0,1,2,6]:
    trace.clear()
    put(world+0x1eab3c,1)
    put(entities+0x30,0,before)
    put(entities+0x2a4,min(before,2))
    put(entities+0x2d8,0)
    n=get(stats+0x1c)
    for reg,val in [(SP,stack),(DI,desc),(SI,entities),(BX,shop),(BP,0)]:u.reg_write(reg,val)
    u.emu_start(0x612e89,0x612fd7,count=1000)
    assert u.reg_read(IP)==0x612fd7
    after=get(entities+0x34)
    assert after==(0 if before==6 else 6)
    assert get(entities+0x30)<(4 if before==6 else 1)
    assert get(stats+0x1c)-n==(before!=6)
    assert len(trace)==(1 if before==6 else 3)
    assert get(entities+0x2d8)==(0 if before==6 else 0x42040000)
    draws=trace.copy()
    call(0x60ffb0,entities)
    assert u.reg_read(AX)==(get(entities+0x30) if before==6 else 0x80000000)
    results['settlements'].append(dict(before=before,after=after,variant=get(entities+0x30),draw_returns=draws,
        counter=get(stats+0x1c),head=hex(u.reg_read(AX)),map_random=get(world+0x1eab3c)))
results['triggers']=[]
for today,mission,count,expected in [(0,2,6,0),(1,1,6,0),(1,2,5,0),(1,2,6,1),(9030,2,0,0),(9031,2,0,1),(9031,1,0,0)]:
    put(stats+0x1c,count)
    put(campaign+0x105c,mission)
    pc=execute(0x5c36d0,slot)
    assert pc==(0x5c3b4c if expected else 0x5c3bb0),(today,mission,count,hex(pc))
    results['triggers'].append([today,mission,count,expected])
today=100
def people(entries):
    put(stats+0x1f0d8,0) # fresh park, no cached census
    put(0xaa116c,ref(10) if entries else 0)
    for n,(sprite,tile,kind,gen) in enumerate(entries):
        x,y=n+5,9
        index=10+n
        addr=entities+0x400*n
        put(ref(index),addr,index,ref(index+1) if n+1<len(entries) else 0)
        put(addr,index+(kind<<16),(x<<8)+(y<<24))
        put(addr+0x34,sprite)
        put(addr+0x2a4,gen)
        put(tiles+72*(x+128*y)+8,tile)
def population(count,total):return [(6 if i<count else 0,1,1,i%3) for i in range(total)]
def measure(entries):
    people(entries)
    put(slot+0x70,0xeeee)
    call(0x5c4dd0,slot)
    return get(slot+0x70)
results['tiles']=[]
for tile in range(32):
    v=measure([(6,tile,1,2),(0,1,1,0)])
    assert v==(50 if tile in (0,1,3,9,10) else 0),(tile,v)
    results['tiles'].append([tile,v])
assert measure([(6,1,3,0),(6,1,1,2),(7,1,1,0)])==50
results['decisions']=[]
for state,remaining,n,total,expected in [(2,DAY,0,0,'continue'),(2,DAY-1,0,0,'start'),
        (3,DAY,0,0,'lose'),(3,DAY,3,21,'lose'),(3,DAY,3,20,'continue'),(3,DAY,2,3,'continue'),
        (3,DAY-1,3,21,'lose'),(3,DAY-1,3,20,'win'),(3,0,0,0,'lose'),(3,0,2,3,'win')]:
    people(population(n,total))
    put(slot+0x88,state)
    qword(slot+0x80,today*DAY+remaining)
    pc=execute(0x5c7930,board)
    score=get(slot+0x70)
    assert score==(n*100//total if total else 0) and outcomes.get(pc)==expected,(n,total,hex(pc),score)
    results['decisions'].append(dict(state=state,remaining_ticks=remaining,costumes=n,eligible=total,
        score=score,branch=outcomes[pc],target=hex(pc)))
print(json.dumps(results,indent=2))
