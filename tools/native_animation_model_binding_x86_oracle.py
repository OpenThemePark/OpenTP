"""SHA-bound original instructions, bounded three-theme MD2 binding/clone oracle.
Requires unicorn==2.1.4, pefile==2024.8.26 and original OGData.
Template assembly and backend callbacks are explicitly injected, NOT loader/pose parity.
"""
from pathlib import Path
import argparse,json,struct,hashlib,sys,zlib,base64
from importlib.metadata import version
import pefile
from unicorn import Uc,UC_ARCH_X86,UC_MODE_32,UC_HOOK_CODE
from unicorn.x86_const import *
parser=argparse.ArgumentParser(description=__doc__)
parser.add_argument('--root',type=Path,default=Path(__file__).resolve().parents[1])
parser.add_argument('--out',type=Path,required=True)
parser.add_argument('--verify-fixture',type=Path)
args=parser.parse_args();ROOT=args.root;OUT=args.out;OUT.mkdir(parents=True,exist_ok=True)
def check(x,m):
 if not x:raise RuntimeError(m)
def sha(b):return hashlib.sha256(b).hexdigest()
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

# The archive reader retains exact entry identities and offsets, not loose-file guesses.
themes=[];inventory=[]
for theme,wad,mesh in [('science','tourride','plane'),('water','TourRide','bird'),('arabian','tourride','bird')]:
 wb=(ROOT/f'OGData/Data/levels/{theme}/rides/{wad}.wad').read_bytes();check(wb[:4]==b'DWFB','WAD magic');n=struct.unpack_from('<I',wb,72)[0];check(88+n*40<=len(wb),'directory bounds');directory='';rows=[]
 for i in range(n):
  _,no,nl,off,size,comp,decoded,*_=struct.unpack_from('<10I',wb,88+i*40)
  check(no+nl<=len(wb) and off+size<=len(wb),'entry bounds')
  name=wb[no:no+nl].rstrip(b'\0').decode('latin1').replace('\\','/')
  if '/' in name:directory,base=name.rsplit('/',1)
  else:base=name
  name=(directory+'/' if directory else '')+base
  inventory.append(dict(theme=theme,ordinal=i,name=name,offset=off,size=size,compression=comp,decoded_size=decoded,archive_sha256=sha(wb)))
  if name.lower()=='tourride.sam' or (name.lower().endswith('.md2') and name.lower().startswith(mesh)):
   check(comp in (0,4) and size>0,'selected compression/size');b=refpack(wb[off:off+size]) if comp==4 else wb[off:off+size];check(not decoded or len(b)==decoded,'decoded size')
   (OUT/(theme+'-'+name)).write_bytes(b)
   row=dict(inventory[-1],sha256=sha(b))
   if name.lower().endswith('.md2'):row['descriptor_offset']=struct.unpack_from('<I',b,0x98)[0]
   rows.append(row)
 themes.append(dict(theme=theme,rows=rows))
corpus=dict(themes=themes);selected_rows=[r for t in themes for r in t['rows']]
check(len(inventory)==142 and len(selected_rows)==27 and len({r['sha256'] for r in selected_rows})==27 and not any(r['size']==0 for r in inventory),'bounded corpus:142 entries/27 unique selected/zero empty')
(OUT/'corpus.json').write_text(json.dumps(corpus,indent=2))
fixture=[]
raw=(ROOT/'OGData/Game.exe').read_bytes();check(sha(raw)=='6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7','PE sha');check(version('unicorn')=='2.1.4' and version('pefile')=='2024.8.26','versions');pe=pefile.PE(data=raw)
results=[]
ranges=[(0x4d6f20,0x4d7654),(0x4ac0e0,0x4ac37a),(0x4aafb0,0x4aba44),(0x4abd00,0x4abf54),(0x4b6ee0,0x4b6f13),(0x499720,0x4998a2),(0x499920,0x4999fe),(0x4dc9f0,0x4dcb12),(0x4dcbd0,0x4dcbf4)]
thunks={0x404930,0x405add}
for theme in corpus['themes']:
 u=Uc(UC_ARCH_X86,UC_MODE_32);u.mem_map(0x400000,(pe.OPTIONAL_HEADER.SizeOfImage+4095)&~4095);u.mem_write(0x400000,pe.get_memory_mapped_image());BASE=0x2400000;u.mem_map(BASE,0x400000);u.mem_map(0x3000000,0x20000);STACK=0x3010000;STOP=0x301f000;PATH=0x3000000;RESULT=0x3001000;heap=BASE;allocs=[];calls=[];files={};nextfile=1
 sources={r['name'].lower():(OUT/(theme['theme']+'-'+r['name'])).read_bytes() for r in theme['rows'] if r['name'].lower().endswith('.md2')}
 def put(a,v):u.mem_write(a,struct.pack('<I',v&0xffffffff))
 def get(a):return struct.unpack('<I',u.mem_read(a,4))[0]
 def h(a):return struct.unpack('<H',u.mem_read(a,2))[0]
 def string(a):
  b=bytearray()
  while True:
   c=bytes(u.mem_read(a+len(b),1))
   if c==b'\0':return b.decode('latin1')
   b.extend(c);check(len(b)<2048,'string cap')
 def allocate(size,zero,label):
  global heap
  check(0<size<0x100000 and heap+size<BASE+0x400000,'allocation bounds');a=heap;heap=(heap+size+15)&~15;u.mem_write(a,bytes([0 if zero else 0xcd])*size);allocs.append(dict(address=a,size=size,zero=zero,label=label));return a
 def ret(v=0):
  sp=u.reg_read(UC_X86_REG_ESP);u.reg_write(UC_X86_REG_EAX,v);u.reg_write(UC_X86_REG_EIP,get(sp));u.reg_write(UC_X86_REG_ESP,sp+4)
 def hook(uc,a,size,data):
  global nextfile
  if a==STOP:uc.emu_stop();return
  sp=uc.reg_read(UC_X86_REG_ESP)
  if a in [0x4038a0,0x4039b3,0x407950,0x405ef7,0x402cf2,0x8714e0,0x401c30,0x40c0cc,0x4095a2,0x403e45]:
   args=[get(sp+4*i) for i in range(1,6)]
   if a==0x4038a0:
    name=string(args[0]).lower();check(name in sources,'missing actual asset '+name);handle=nextfile;nextfile+=1;files[handle]=sources[name];calls.append(dict(call='file-open',name=name,sha256=sha(sources[name])));ret(handle)
   elif a==0x4039b3:ret(len(files[args[0]]))
   elif a==0x407950:
    dest,sz,count,handle=args[:4];b=files[handle];check(sz*count==len(b),'full file read');u.mem_write(dest,b);ret(count)
   elif a==0x405ef7:ret()
   elif a==0x402cf2:ret(allocate(args[0],bool(args[1]&1),'004b6df0 injected allocator'))
   elif a==0x8714e0:
    s=string(args[0]);i=s.find(chr(args[1]&255));ret(0 if i<0 else args[0]+i)
   else:calls.append(dict(call=hex(a),arguments=args[:1],status='injected unverified backend boundary; no pose result asserted'));ret()
  else:check(a in thunks or any(lo<=a<hi for lo,hi in ranges),'unadmitted '+hex(a))
 u.hook_add(UC_HOOK_CODE,hook)
 from unicorn import UC_HOOK_MEM_INVALID
 def invalid(uc,access,address,size,value,data):
  print('INVALID',theme['theme'],hex(uc.reg_read(UC_X86_REG_EIP)),hex(address),size,'allocations',allocs[-5:]);return False
 u.hook_add(UC_HOOK_MEM_INVALID,invalid)
 def call(a,args):
  put(STACK,STOP)
  for i,x in enumerate(args):put(STACK+4+i*4,x)
  u.reg_write(UC_X86_REG_ESP,STACK);u.reg_write(UC_X86_REG_FPCW,0x27f);u.emu_start(a,STOP+1,count=300000);check(u.reg_read(UC_X86_REG_EIP)==STOP,'no return '+hex(a));return u.reg_read(UC_X86_REG_EAX)
 def load(name,flags):
  u.mem_write(PATH,name.encode()+b'\0');p=call(0x4d6f20,[PATH,flags]);check(p!=0,'loader rejected '+name);return p
 primary=next(r['name'] for r in theme['rows'] if r.get('descriptor_offset')==0);base=load(primary,2);owner=call(0x4b6ee0,[base]);check(get(owner+4)==base,'native wrapper identity')
 table=pe.get_data(0x93b20c-0x400000,96);loaded=[]
 for slot in range(12):
  letter=chr(table[slot*8]).lower();name=primary[:-4]+letter+'.md2'
  # Native loader probes numbered names first, then this unnumbered fallback.
  if name.lower() in sources:
   p=load(name,0);d=get(p+0x98);check(d!=0,'no descriptor');loaded.append(dict(slot=slot,name=name,file=p,descriptor=d,raw_descriptor=struct.unpack_from('<I',sources[name.lower()],0x98)[0]))
 for r in loaded:
  # Snapshot the raw relocated descriptor before owner-node/flag binding.
  d=r['descriptor'];rawfile=sources[r['name'].lower()];count=h(d+0x12);sections=get(d+0x2c)
  chunks=[dict(offset=d-r['file'],hex=bytes(u.mem_read(d,72)).hex())]
  if count:chunks.append(dict(offset=sections-r['file'],hex=bytes(u.mem_read(sections,count*64)).hex()))
  for j in range(count):
   sec=sections+j*64;flags=get(sec+4);p=get(sec+0x28)
   if flags&0x1000 and not flags&0x4000:
    chunks.append(dict(offset=p-r['file'],hex=bytes(u.mem_read(p,52)).hex()))
    if h(p+2):chunks.append(dict(offset=get(p+12)-r['file'],hex=bytes(u.mem_read(get(p+12),h(p+2)*20)).hex()))
  for field,count_field,stride in ((0x20,0x0c,16),(0x30,0x18,8)):
   offset=struct.unpack_from('<I',rawfile,r['raw_descriptor']+field)[0];items=h(d+count_field)
   if offset and items:chunks.append(dict(offset=offset,hex=bytes(u.mem_read(r['file']+offset,items*stride)).hex()))
  check(call(0x4abd00,[d,0,0,RESULT+8])==1,'direct descriptor clone');clone=get(RESULT+8);allocation=next(a for a in allocs if a['address']==clone)
  fixture.append(dict(theme=theme['theme'],name=r['name'],slot=r['slot'],file_base=r['file'],descriptor_offset=r['raw_descriptor'],section_offset=struct.unpack_from('<I',rawfile,r['raw_descriptor']+0x2c)[0],source_sha256=sha(rawfile),raw_z=base64.b64encode(zlib.compress(rawfile,9)).decode(),chunks=chunks,clone_base=clone,clone_hex=bytes(u.mem_read(clone,allocation['size'])).hex()))
 for r in loaded:
  call(0x4dcbd0,[owner,r['descriptor']]);call(0x4dc9f0,[owner,r['descriptor'],r['slot']==0])
 call(0x499720,[owner]);check(get(owner+0x28)!=0,'native owner+28 producer')
 # Admission: construct the exact already-loaded template input, not a successful real 004c2080 run.
 template=allocate(0x138,True,'INJECTED assembled template+one 56-byte channel');put(template+8,owner);u.mem_write(template+0xe,struct.pack('<H',1));put(template+0x10,template+0x100)
 channels=bytes((i*7+3)&255 for i in range(56));u.mem_write(template+0x100,channels)
 descriptors=allocate(len(loaded)*4,True,'INJECTED template descriptor directory');put(template+0xa8,len(loaded));put(template+0xac,descriptors)
 binding=[]
 for index,r in enumerate(loaded):
  put(descriptors+index*4,r['descriptor']);entries=allocate(8,True,'INJECTED per-ID section-selector entry');put(entries,index);put(entries+4,r['descriptor']);s=r['slot'];put(template+0x18+s*12,1);put(template+0x1c+s*12,1);put(template+0x20+s*12,entries)
  binding.append(dict(**r,index=index,entries=entries,section_count=h(r['descriptor']+0x12),relocated_section_array=get(r['descriptor']+0x2c)))
 before=heap;check(call(0x4ac0e0,[template,0,0x211f,RESULT,0])==1,'clone return');model=get(RESULT);resource=get(model+8);modelalloc=next(x for x in allocs if x['address']==model)
 # Reject a null template through the original entry, without overwriting previous output.
 put(RESULT+4,0x12345678);check(call(0x4ac0e0,[0,0,0x211f,RESULT+4,0])==0 and get(RESULT+4)==0x12345678,'null-template rejection')
 check(get(model)==template and get(model+0xe0)==model,'model template/raw-allocation identity');check(get(model+0x10)==model+0x100 and h(model+0xe)==1,'channel placement');check(bytes(u.mem_read(model+0x100,56))==channels,'actual channel copy');check(resource!=owner and get(resource+4)==resource+0x40,'resource clone inline descriptor identity');check(get(resource+8)==owner,'resource original owner link')
 for r in binding:
  e=get(model+0x20+r['slot']*12);d=get(e+4);check(d==get(get(model+0xac)+r['index']*4) and d!=r['descriptor'],'relocated ID directory');check(get(d+0x2c)==d+0x48 or r['section_count']==0,'descriptor inline section array')
  r.update(cloned_entry=e,cloned_descriptor=d,cloned_section_array=get(d+0x2c));check(bytes(u.mem_read(d,0x44))!=b'','nonempty')
  source=sources[r['name'].lower()];rawdesc=r['raw_descriptor'];rawsections=struct.unpack_from('<I',source,rawdesc+0x2c)[0]
  check(r['descriptor']==r['file']+rawdesc and r['relocated_section_array']==(r['file']+rawsections if rawsections else 0),'actual file-offset relocation')
  for off in (0x20,0x24,0x28,0x2c,0x38,0x3c):
   rawvalue=struct.unpack_from('<I',source,rawdesc+off)[0];check(get(r['descriptor']+off)==(rawvalue+r['file'] if rawvalue else 0),'descriptor raw pointer relocation')
  for j in range(r['section_count']):
   old=r['relocated_section_array']+j*64;new=r['cloned_section_array']+j*64
   check(bytes(u.mem_read(old,0x28))==bytes(u.mem_read(new,0x28)) and bytes(u.mem_read(old+0x2c,0x14))==bytes(u.mem_read(new+0x2c,0x14)),'section copy except conditional+28 payload')
   flags=get(old+4)
   if flags&0x1000 and not flags&0x4000:
    p=get(old+0x28);q=get(new+0x28);count=h(p+2)
    allocation=next(x for x in allocs if x['address']==d);check(q!=p and d<=q<d+allocation['size'],'deep payload identity')
    check(bytes(u.mem_read(p,12))==bytes(u.mem_read(q,12)) and bytes(u.mem_read(p+16,36))==bytes(u.mem_read(q+16,36)),'52-byte payload copy except+c')
    check(get(q+12)==q+52 and bytes(u.mem_read(get(p+12),count*20))==bytes(u.mem_read(q+52,count*20)),'nested20-byte record copy')
  r.update(raw_section_array=rawsections,source_sha256=sha(source),descriptor_allocation=next(x for x in allocs if x['address']==d))
 arena=bytes(u.mem_read(BASE,heap-BASE));fn=theme['theme']+'-arena-'+('optimized' if sys.flags.optimize else 'normal')+'.bin';(OUT/fn).write_bytes(arena)
 results.append(dict(theme=theme['theme'],primary=primary,primary_file=base,template=template,source_owner=owner,model=model,resource=resource,resource_descriptor=get(resource+4),resource_original_owner=get(resource+8),model_allocation=modelalloc,bindings=binding,allocations=allocs,calls=calls,arena_file=fn,arena_sha256=sha(arena),arena_size=len(arena),model_hex=bytes(u.mem_read(model,modelalloc['size'])).hex()))
result=dict(pe_sha256=sha(raw),admission='Template header/directory/channel assembled explicitly; original loader/resource-wrapper/model/resource/descriptor clones execute. Backend pose registration/finalizer boundaries injected and NOT verified; no real template-loader/registry/normal-level claim.',results=results)
mode='optimized' if sys.flags.optimize else 'normal';(OUT/('native-'+mode+'.json')).write_text(json.dumps(result,indent=2));print(json.dumps(dict(mode=mode,themes=len(results),descriptors=sum(len(x['bindings']) for x in results),allocations=sum(len(x['allocations']) for x in results))))

check(len(fixture)==21,'21 descriptors')
sections=sum(struct.unpack_from('<H',bytes.fromhex(f['chunks'][0]['hex']),0x12)[0] for f in fixture)
deep=sum(1 for f in fixture for j in range(struct.unpack_from('<H',bytes.fromhex(f['chunks'][0]['hex']),0x12)[0]) if (struct.unpack_from('<I',bytes.fromhex(f['chunks'][1]['hex']),j*64+4)[0]&0x5000)==0x1000)
check(sections==43 and deep==34,'43 sections /34 payloads')
packed=base64.b64encode(zlib.compress(json.dumps(fixture,separators=(',',':')).encode(),9)).decode()
(OUT/'fixture.txt').write_text(packed)
if args.verify_fixture:
 import re
 text=args.verify_fixture.read_text();match=re.search(r'EmbeddedNativeFixture = "([A-Za-z0-9+/=]+)";',text)
 check(match is not None,'embedded fixture constant missing')
 embedded=json.loads(zlib.decompress(base64.b64decode(match.group(1))))
 check(embedded==fixture,'embedded fixture differs from fresh original instructions')
print(json.dumps(dict(status='PASS-controlled-raw-descriptor-and-injected-template-only',descriptors=len(fixture),sections=sections,deep_payloads=deep,fixture_sha256=sha(json.dumps(fixture,sort_keys=True).encode()))))
