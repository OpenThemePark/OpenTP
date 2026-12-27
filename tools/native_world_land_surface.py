#!/usr/bin/env python3
"""World FR. Oracle hors jeu des cases initiales de chaque parc et des refus à Jungle.
TP désigne le répertoire du jeu. Repose sur le contexte Unicorn de native_world_land.py."""
from native_world_land import (u, put, get, run, init, make, tile, upper, purchase,
    CX, SP, IP, S, sha, root, struct, os, Path, json, hashlib)
from unicorn.x86_const import UC_X86_REG_ESI as SI
from collections import Counter
import re

# Same local RefPack decoder as native_animation_model_binding_x86_oracle.py.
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

def terr(name):
 wb=next(f for f in (Path(os.environ['TP'])/'data/levels'/name).glob('*.wad') if f.name.lower()=='terrain.wad').read_bytes()
 for i in range(struct.unpack_from('<I',wb,72)[0]):
  _,no,nl,off,size,comp,decoded,*_=struct.unpack_from('<10I',wb,88+i*40)
  file=wb[no:no+nl].rstrip(b'\0').decode('latin1')
  if file.lower() in ('base.map','base.md2'):
   b=wb[off:off+size]
   yield file.lower(),(refpack(b) if comp==4 else b)

def load(name):
    d=dict(terr(name)); b=d['base.map'];z=d['base.md2']
    standard=(root/'data/levels'/name/'Standard.sam').read_bytes()
    for axis in (b'X',b'Y'):
        assert int(re.search(rb'MapInfo\.Heightfield'+axis+rb'Start\s+(-?\d+)',standard)[1])==0
    off=struct.unpack_from('<I',z,108)[0]
    w,h=struct.unpack_from('<II',z,off+24)
    flags=struct.unpack_from('<I',z,off+44)[0]
    data=z[flags:flags+4*w*h]
    assert b[36:40]==b'MAP ' and b[44:52]==struct.pack('<II',128,128)
    assert w==96 and h==85
    # Fence is only used for the final Jungle check, not for deriving any ground type.
    init(make())
    block,ctx,mesh,height,attrs=0x1410000,0x1420000,0x1430000,0x1440000,0x1450000
    put(0x785584,0);put(0x785588,0);put(ctx+8,tile(0,0));u.mem_write(block,b[44:])
    u.reg_write(CX,ctx);run(0x4d8cf0,block,0)
    put(0x7a0854,mesh);put(mesh+0x6c,height);put(height+24,w);put(height+28,h);put(height+44,attrs);u.mem_write(attrs,data)
    result=Counter()
    for y in range(h):
        for x in range(w):
            t=tile(x,y);mask=b[72+x*128+y]
            assert u.mem_read(t+38,1)[0]==mask
            u.reg_write(CX,t);run(0x536490,0)
            typ=get(t+8)
            want=(2 if mask&2 else 30 if mask&128 else 7) if data[(x+y*w)*4]&1 else (1 if mask&8 else 0)
            assert typ==want,(x,y,typ,want)
            word=get(t+14)&65535
            expected=(32 if typ==1 else 64) | (128 if mask&16 else 0) | (1024 if mask&4 else 0)
            assert word==expected,(name,x,y,mask,typ,word,expected)
            result[(mask,data[(x+y*w)*4]&1,typ,word)]+=1


    links=[]
    for y in range(17,22):
        for x in (47,48):
            p=tile(x,y);u.reg_write(CX,p)
            assert get(p+8)==1 and (get(p+14)&32)!=0
            assert run(0x522790)>0
            links.append(get(p+12)&255)
    return dict(map_sha256=hashlib.sha256(b).hexdigest(),md2_sha256=hashlib.sha256(z).hexdigest(),
                entrance_links=links,classes=[[*key,n] for key,n in sorted(result.items())])

def protection(kind):
    # Rejoin the native command after footprint validation. The application flag
    # is true. This checks only which cells are tagged here, not placement itself.
    low=tile(65,35);high=upper(65,35)
    put(low+14,0);put(high+14,0)
    put(S+0x78,kind);put(S+0x90,1);put(S+0x4c,high)
    u.reg_write(SP,S);u.reg_write(SI,low)
    u.emu_start(0x529157,0x5296b5,count=200)
    assert u.reg_read(IP)==0x5296b5
    return [get(low+14)&65535,get(high+14)&65535]

def probe():
    parks={name:load(name) for name in ('fantasy','hallow','space','jungle')}
    # Re-evaluate the Jungle enclosure after the last park initialized its ground cells.
    run(0x531040,1); run(0x5311c0); run(0x531040,0); run(0x532960)
    quotes=[]
    for rect,want in [
        ((59,33,65,41),[0,0,0]),((59,39,67,47),[0,0,0]),
        ((61,39,67,47),[1,2400,0]),((63,39,71,47),[1,3600,0])]:
        got=purchase(*rect)
        assert got==want,(rect,got)
        quotes.append(dict(rect=rect,quote=got))
    flags={kind:protection(kind) for kind in (4,11,16)}
    assert flags=={4:[0,0],11:[16,16],16:[16,16]},flags
    return dict(exe_sha256=sha,parks=parks,jungle=quotes,protection=flags)
if __name__=='__main__':
    print(json.dumps(probe(),ensure_ascii=False,indent=2))
