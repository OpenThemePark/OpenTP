"""Read-only original corpus + SHA-bound original loader/VM/lookup replay.
All writes are private emulation memory or this external output directory.
No Windows process, sound device, managed foreign helper, or GUI is invoked.
"""
import json,struct,hashlib,sys,base64,argparse,gzip,re
from pathlib import Path
import pefile
from unicorn import Uc,UC_ARCH_X86,UC_MODE_32,UC_HOOK_CODE
from unicorn.x86_const import *
from importlib.metadata import version
ap=argparse.ArgumentParser(description=__doc__); ap.add_argument('--root',type=Path,default=Path(__file__).resolve().parents[1]); ap.add_argument('--output',type=Path,required=True); ap.add_argument('--verify-fixture',type=Path); args=ap.parse_args(); ROOT=args.root; OUT=args.output; OUT.mkdir(parents=True,exist_ok=True)
SHA='6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7'
CORPUS={
 'science':('a0413f444d8e37c14db5e340618626c632dded517c0b7c5aaaad3f521fb60271','7d3698c0b86e397affe3833f78c5eb6c68764b78b2fb60cb2f53ff5620ec3925'),
 'water':('5de4b7faf6252cca07c1a8f320b76b46021844d7c5fa9461c336bc98bda66573','b37e0547eca38318565b57ccf2f6f8052f395d1f25cc021db0de37ad6eb1ea73'),
 'arabian':('dd3e9c1a709ce397c87e809ec4eacde94072c371a95679e4201ae56d259339c7','b37e0547eca38318565b57ccf2f6f8052f395d1f25cc021db0de37ad6eb1ea73')}

def check(x,m):
 if not x:raise RuntimeError(m)
def sha(b):return hashlib.sha256(b).hexdigest()
def u32(b,p):return struct.unpack_from('<I',b,p)[0]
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
def rse(b):
 check(b[:8]==b'RSSEQ\x0f\x01\x00','RSE header');n=u32(b,48);end=52+n*4;check(end+4<=len(b),'code bounds')
 size=u32(b,end);pool=b[end+4:end+4+size];check(len(pool)==size,'pool bounds');p=end+4+size;names=[]
 for _ in range(u32(b,8)):
  l=u32(b,p);p+=4;check(l>0 and p+l<=len(b),'variable name bounds');names.append(b[p:p+l].rstrip(b'\0').decode('ascii'));p+=l
 check(p==len(b),'trailing data');return dict(header_hex=b[:52].hex(),variable_count=u32(b,8),words=list(struct.unpack_from('<%dI'%n,b,52)),pool_offset=end+4,pool_hex=pool.hex(),pool=pool,variable_names=names)
raw=(ROOT/'OGData/Game.exe').read_bytes();check(sha(raw)==SHA,'PE identity');check(version('unicorn')=='2.1.4' and version('pefile')=='2024.8.26','dependency pins');pe=pefile.PE(data=raw)
allrows=[];results=[];counts=[]
for theme,wad in [('science','tourride'),('water','TourRide'),('arabian','tourride')]:
 rel=f'Data/levels/{theme}/rides/{wad}.wad';wb=(ROOT/'OGData'/rel).read_bytes();check(wb[:4]==b'DWFB','WAD magic');n=u32(wb,72);selected={};directory=''
 for i in range(n):
  row=struct.unpack_from('<10I',wb,88+i*40);_,no,nl,do,dl,comp,ds,*_=row
  check(no+nl<=len(wb) and do+dl<=len(wb),'WAD bounds');name=wb[no:no+nl].rstrip(b'\0').decode('latin1').replace('\\','/')
  if '/' in name:directory,base=name.rsplit('/',1)
  else:base=name
  name=(directory+'/' if directory else '')+base
  rec=dict(theme=theme,archive=rel,archive_sha256=sha(wb),ordinal=i,name=name,offset=do,stored_size=dl,compression=comp,decoded_size=ds);allrows.append(rec)
  if name.lower() in ['tourride.sam','tourride.rse','eventmap.rse']:
   check(comp in [0,4] and dl>0,'selected entry admission');z=wb[do:do+dl];z=refpack(z) if comp==4 else z;check(not ds or len(z)==ds,'WAD size');rec.update(sha256=sha(z),raw_size=len(z));selected[name.lower()]=(rec,z)
 check(len(selected)==3,'exact SAM/main/companion corpus');counts.append(dict(theme=theme,wad_entries=n,selected=3))
 check(tuple(sha(selected[name][1]) for name in ['tourride.rse','eventmap.rse'])==CORPUS[theme],'shipped RSE identity')
 sam=selected['tourride.sam'][1].decode('latin1');samfacts=[s for s in sam.splitlines() if any(t in s for t in ['Info.Id','SupplementalMeshes','EventMap','RSE','Sound','sound'])]
 main=rse(selected['tourride.rse'][1]);evt=rse(selected['eventmap.rse'][1]);check(main['words'][2:4]==[0x80000040,0x10000012],'SPAWNSOUND words');target=main['pool'][18:].split(b'\0')[0].decode('ascii');check(target.lower()=='eventmap.rse','actual pool byte reference')
 # Original 006aec50 is executed, with file IO/allocator/logging as explicit boundaries.
 u=Uc(UC_ARCH_X86,UC_MODE_32);u.mem_map(0x400000,(pe.OPTIONAL_HEADER.SizeOfImage+4095)&~4095);u.mem_write(0x400000,pe.get_memory_mapped_image());u.mem_map(0x2400000,0x100000);u.mem_map(0x3000000,0x20000)
 STACK,STOP,PATH=0x3010000,0x301f000,0x24f0000;heap=0x2400000;files={};nextfile=1;boundaries=[];allocations=[];allocation_states=[];snapshots=[]
 sources={f'data/levels/{theme}/rides/{wad.lower()}/tourride.rse':selected['tourride.rse'][1],f'data/levels/{theme}/rides/{wad.lower()}/eventmap.rse':selected['eventmap.rse'][1]}
 def put(a,v):u.mem_write(a,struct.pack('<I',v&0xffffffff))
 def get(a):return u32(bytes(u.mem_read(a,4)),0)
 def string(a):
  z=bytearray()
  while True:
   c=bytes(u.mem_read(a+len(z),1))
   if c==b'\0':return z.decode('ascii')
   z.extend(c);check(len(z)<1024,'string bound')
 def ret(value=0):
  sp=u.reg_read(UC_X86_REG_ESP);u.reg_write(UC_X86_REG_EAX,value);u.reg_write(UC_X86_REG_EIP,get(sp));u.reg_write(UC_X86_REG_ESP,sp+4)
 def hook(uc,a,size,data):
  global heap,nextfile
  if a==STOP:uc.emu_stop();return
  if a in [0x4038a0,0x407950,0x403e45,0x4052e0,0x405ef7]:
   sp=uc.reg_read(UC_X86_REG_ESP);args=[get(sp+4*i) for i in range(1,5)]
   if a==0x4038a0:
    name=string(args[0]).replace('\\','/').lower();check(name in sources,'unprovided file '+name);handle=nextfile;nextfile+=1;files[handle]=[sources[name],0];boundaries.append(dict(call='open-original-bytes',name=name,sha256=sha(sources[name])));ret(handle)
   elif a==0x407950:
    dest,size,count,handle=args;check(handle in files,'file handle');b,p=files[handle];length=size*count;check(p+length<=len(b),'original read bounds');u.mem_write(dest,b[p:p+length]);files[handle][1]+=length;ret(count)
   elif a==0x4052e0:
    size=args[0];check(0<size<0x10000 and heap+size<0x24e0000,'allocation bounds');p=heap;heap=(heap+size+15)&~15;u.mem_write(p,b'\xa5'*size);allocations.append([p,size]);allocation_states.append([get(0xb8c5c8),get(0xb8c5c4),get(0xb8c5c0)]);ret(p)
   elif a==0x403e45:ret()
   elif a==0x405ef7:
    b,p=files[args[0]];meta=rse(b);check(p==meta['pool_offset']+len(meta['pool']),'native loader must consume through raw pool, not debug variable names');ret()
  else:
   check((0x6aec50<=a<=0x6af34f) or (0x6a73a0<=a<0x6ab5ee) or (0x6ad380<=a<0x6ae100) or (0x6b0cd0<=a<0x6b0da0) or a in [0x403b70,0x40c1f3,0x409db3] or 0x4313d0<=a<=0x4313dc,'unadmitted execution '+hex(a))
 u.hook_add(UC_HOOK_CODE,hook)
 def call(a,args):
  put(STACK,STOP)
  for i,v in enumerate(args):put(STACK+4+4*i,v)
  u.reg_write(UC_X86_REG_ESP,STACK);u.reg_write(UC_X86_REG_FPCW,0x27f);u.emu_start(a,STOP+1,count=100000);check(u.reg_read(UC_X86_REG_EIP)==STOP,'did not return');return u.reg_read(UC_X86_REG_EAX)
 def snapshot(label):
  nodes=[]; node=get(0xb8c5c8)
  while node:
   check(len(nodes)<20,'list bound');nodes.append(dict(address=node,image=bytes(u.mem_read(node,0xf4)).hex(),table=bytes(u.mem_read(get(node+0x1c),get(node+0x8c)*4)).hex()));node=get(node)
  snapshots.append(dict(label=label,globals=[get(0xb8c5b8),get(0xb8c5c0),get(0xb8c5c4),get(0xb8c5c8),get(0xb8c5b4)],nodes=nodes,allocations=list(allocations),allocation_states=list(allocation_states),blocks=[bytes(u.mem_read(a,n)).hex() for a,n in allocations]))
 def load(path):
  u.mem_write(PATH,path.encode()+b'\0');return call(0x6aec50,[PATH,0,1])
 def spawn(node):
  put(node+0x3c,2);call(0x6a73a0,[node]);return get(0xb8c5c8)
 def firstslice(node):
  trace=[]
  for _ in range(100):
   pc=get(node+0x3c);word=get(get(node+0x18)+4*pc);call(0x6a73a0,[node]);trace.append([pc,word,get(node+0x3c)])
   if word==0x80000006:return trace
  raise RuntimeError('no first yield')
 put(0xb8c5b8,1);put(0xb8c5c0,0x123456);put(0xb8c5c8,0);put(0xb8c5c4,0);put(0xb8c5b4,1)
 mainpath=f'Data\\levels\\{theme}\\rides\\{wad}\\TourRide.RSE'
 eventpath=mainpath.rsplit('\\',1)[0]+'\\EventMap.rse'
 serial=load(mainpath);ctx=get(0xb8c5c8);snapshot('main-loaded')
 child=spawn(ctx);snapshot('spawned-zero');trace=firstslice(child);snapshot('first-yield')
 selectors=[0,10,-1,11,-2147483648,2147483647]
 resolved=[call(0x409db3,[serial,sel&0xffffffff]) for sel in selectors]
 missing=call(0x409db3,[0xabcdef,10]);put(0xb8c5b8,0);disabled=call(0x409db3,[serial,0]);put(0xb8c5b8,1)
 secondserial=load(mainpath);second=get(0xb8c5c8);snapshot('second-main');absent=call(0x409db3,[secondserial,0])
 secondchild=spawn(second);firstslice(secondchild);snapshot('second-first-yield')
 put(0xb8c5c0,0x123457);load(eventpath);snapshot('duplicate-companion-zero');duplicatecompanion=call(0x409db3,[serial,0])
 put(0xb8c5c0,0x123456);load(mainpath);snapshot('duplicate-main-unbound');duplicatemain=call(0x409db3,[serial,0])
 # Separate synthetic operand coverage, still dispatched by actual PE instructions.
 copywords=[0x80000003,0x40000001,0xffffffff,0x80000003,0x40000002,0x40000001,0x80000006]
 for i,word in enumerate(copywords):put(PATH+0x200+i*4,word)
 put(child+0x18,PATH+0x200);put(child+0x50,len(copywords));put(child+0x3c,0);put(child+0x98,7);put(0xb8c5b4,1)
 copytrace=firstslice(child);snapshot('synthetic-signed-variable-copy')
 check(serial==0x123456 and get(child+8)==0x123457 and secondserial==0x123458,'interleaved serials')
 results.append(dict(theme=theme,main_path=mainpath,event_path=eventpath,main_base64=base64.b64encode(selected['tourride.rse'][1]).decode(),event_base64=base64.b64encode(selected['eventmap.rse'][1]).decode(),main_sha256=sha(selected['tourride.rse'][1]),event_sha256=sha(selected['eventmap.rse'][1]),snapshots=snapshots,trace=trace,synthetic_copy_words=copywords,synthetic_copy_trace=copytrace,selectors=selectors,resolved=resolved,missing=missing,disabled=disabled,absent=absent,duplicate_companion=duplicatecompanion,duplicate_main=duplicatemain,read_boundaries=boundaries))

report=dict(pe_sha256=SHA,scope='three exact shipped ride WADs; original loader + SPAWNSOUND + companion first slice + Resolve. Null placement/mesh context and explicit serial counter seed. File IO, allocation addresses and log sink injected; no audio device/normal session/movement claimed.',counts=counts,wad_entries=sum(r['wad_entries'] for r in counts),selected_entries=sum(r['selected'] for r in counts),unique_selected_sha256=len({r['sha256'] for r in allrows if 'sha256' in r}),zero_size_entries=sum(r['stored_size']==0 for r in allrows),failures=[],results=results)
check(report['wad_entries']==142 and report['selected_entries']==9 and report['unique_selected_sha256']==8,'corpus denominator')
if args.verify_fixture:
 text=args.verify_fixture.read_text();match=re.search(r'private const string Fixture = "([A-Za-z0-9+/=]+)";',text);check(match is not None,'embedded fixture marker')
 check(json.loads(gzip.decompress(base64.b64decode(match.group(1))))==report,'embedded fixture differs from original-instruction observations')
mode='optimized' if sys.flags.optimize else 'normal';(OUT/('observations-'+mode+'.json')).write_text(json.dumps(report,indent=2));print(json.dumps(dict(mode=mode,entries=report['wad_entries'],results={r['theme']:r['resolved'] for r in results})))
