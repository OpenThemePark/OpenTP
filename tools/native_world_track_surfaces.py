"""World FR. Set E to the original tp.exe with data/levels/jungle alongside.
Uses the actual game MD2 tag scan, vertex projection and height evaluator.
No save or game launch. Synthetic owner and model relocation in Unicorn.
"""
from native_world_addons import u, put, word, stack, SP, IP
from pathlib import Path
import os, struct
from unicorn.x86_const import UC_X86_REG_EDI as DI, UC_X86_REG_ESI as SI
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

def assets():
    wanted={'gokarts','wateride','lavajump','mammtunn','watertun'}
    for path in (Path(os.environ['E']).parent/'data/levels/jungle').glob('*/*.wad'):
        if path.stem.lower() not in wanted:continue
        wad=path.read_bytes()
        for i in range(struct.unpack_from('<I',wad,72)[0]):
            _,no,nl,offset,size,comp,*rest=struct.unpack_from('<10I',wad,88+i*40)
            file=wad[no:no+nl].rstrip(bytes(1)).decode('latin1').lower()
            if not file.endswith('.md2'):continue
            chunk=wad[offset:offset+size]
            yield file[:-4],refpack(chunk) if comp==4 else chunk

data=dict(assets())
mem=0x2400000
u.mem_map(mem,0x50000)
model=mem
owner=mem+0x20000
tag=owner+0x100
vertices=mem+0x30000
# model flags: 8 enables tagged MD2 surfaces. An ordinary piece does not
# enter this branch; it has only an offset and uses the floor 004527f0.
def load(name,orientation):
    b=data[name]
    u.mem_write(model, b)
    nodes,extras,root,attrs=struct.unpack_from('<4I',b,0x70)
    for off in (0x70,0x74,0x78,0x7c):
        if word(model+off):put(model+off,word(model+off)+model)
    count,first,nattrs=struct.unpack_from('<3H',b,0x44)
    for i in range(count):
        for off in (4,8,12,0x60,0x64,0x68,0x6c,0x70,0x94):
            p=model+nodes+160*i+off
            if word(p):put(p,word(p)+model)
    u.mem_write(owner,bytes(0x1000))
    put(owner+4,model)
    put(owner+0x10,orientation)
    put(0x79f7e0,vertices)
    active=[]
    for i in range(nattrs):
        flags=word(model+attrs+20*i)
        if flags&2:active.append(first+i)
    # Native owner flags from the relocated asset, independent from our parser.
    put(owner+0x28,tag)
    put(tag+4,tag+0x100)
    u.reg_write(DI,owner)
    u.reg_write(SI,tag)
    u.emu_start(0x44a9dd,0x44a9fb,count=1000)
    assert bool(word(tag)&8)==bool(active)
    assert u.reg_read(IP)==0x44a9fb
    put(stack,mem+0x41000)
    put(stack+4,owner)
    u.reg_write(SP,stack)
    u.emu_start(0x450ea0,mem+0x41000,count=20000)
    assert u.reg_read(IP)==mem+0x41000
    return active,word(0x79fb10),struct.unpack_from('<f',b,0xa0)[0]
def sample(x,z):
    # Mode 2 of 004511a0 passes (x,z,0,1) and adds the MD2 0xa0 offset (0).
    u.mem_write(stack,struct.pack('<IffII',mem+0x41000,x,z,0,1))
    u.mem_write(mem+0x41000,b'\xd9\x1d'+struct.pack('<I',mem+0x41020)) # capture the FPU return
    u.reg_write(SP,stack)
    u.emu_start(0x451290,mem+0x41006,count=100000)
    assert u.reg_read(IP)==mem+0x41006
    return struct.unpack('<f',u.mem_read(mem+0x41020,4))[0]

def turn(x,z,yaw):
    for _ in range(yaw//90):x,z=z,-x
    return x,z

def marked_faces(b,n):
    # Interleaved groups of four vertices at +60, normal index and
    # three texture-vertex indices per face. Both road nodes have zero
    # translation, so the packed positions are already in model space.
    node=struct.unpack_from('<I',b,0x70)[0]+160*n
    assert max(map(abs,struct.unpack_from('<fff',b,node+0x40)))<1e-4
    vertices=struct.unpack_from('<I',b,node+0x60)[0]
    table=struct.unpack_from('<I',b,node+0x94)[0]
    def vertex(tex):
        i=struct.unpack_from('<H',b,table+tex*2)[0]
        base=vertices+48*(i//4)+4*(i%4)
        return tuple(struct.unpack_from('<f',b,base+k*16)[0]for k in range(3))
    start=struct.unpack_from('<I',b,node+0x70)[0]
    for j in range(struct.unpack_from('<H',b,node+0x5c)[0]):
        flags,p,q,r=struct.unpack_from('<4H',b,start+8*j)
        assert flags & 0x8000
        yield vertex(p),vertex(q),vertex(r)

def intersection(faces,x,z):
    best=-100.
    for (a,m,c),(d,e,f),(g,h,k) in faces:
        det=(f-k)*(a-g)+(g-d)*(c-k)
        if abs(det)<.00001:continue
        u=((f-k)*(x-g)+(g-d)*(z-k))/det
        v=((k-c)*(x-g)+(a-g)*(z-k))/det
        if min(u,v,1-u-v)>-.000001:best=max(best,m*u+e*v+h*(1-u-v))
    return best

for name in 'gokarts gk_trckb gk_trckb2 gk_trcks wateride wr_trckb wr_trckb2 wr_trcks watertun'.split():
    m,mode,off=load(name,0)
    assert not m and mode==1 and abs(off-(3.1 if name[0]=='g' else 3.254))<1e-6
    print(name,mode,round(off,3))
for name,x,depth,n,count in [('lavajump',10,20,3,56),('mammtunn',20,40,2,50)]:
    faces=list(marked_faces(data[name],n))
    assert len(faces)==count
    for yaw in range(0,360,90):
        assert load(name,yaw)==([n],2,0.)
        worst=0
        for i in range(-13,14):
            for j in range(depth):
                p=x+i*.5
                q=j+.479
                y=sample(*turn(p,q,yaw))
                v=intersection(faces,p,q)
                worst=max(worst,abs(y-v))
                assert abs(y-v)<.01,(name,yaw,p,q,y,v)
        print(name,yaw,27*depth,'max error %.6f'%worst)
print('World 1150/1160: 9 flat MD2 offsets, 6480 native surface comparisons, 106 marked faces.')
