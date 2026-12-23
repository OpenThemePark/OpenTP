"""Original particle initialization to first reuse. External table and heap fixtures."""
import hashlib
import json
from pathlib import Path
import struct
import argparse
import pefile
import unicorn as u
from unicorn.x86_const import UC_X86_REG_EIP, UC_X86_REG_ESP, UC_X86_REG_EAX
from decompilation_progress import EXPECTED_SHA256

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument('binary', nargs='?', default='OGData/Game.exe', type=Path)
parser.add_argument('--plb', type=Path)
parser.add_argument('--cycle', action='store_true')
parser.add_argument('--normalization-probe', action='store_true')
parser.add_argument('--trace-effect',type=int,choices=(16,24,79,92))
parser.add_argument('--sprite-esp',type=Path)
args = parser.parse_args()
if args.trace_effect or args.sprite_esp:
    if not (args.trace_effect and args.sprite_esp and args.plb) or args.cycle or args.normalization_probe:
        parser.error('trace requires --trace-effect, --sprite-esp and --plb alone')
if args.normalization_probe and (not args.plb or args.cycle):
    parser.error('--normalization-probe requires --plb without --cycle')
if args.cycle and not args.plb:
    parser.error('--cycle requires --plb')
raw = args.binary.read_bytes()
if hashlib.sha256(raw).hexdigest() != EXPECTED_SHA256:
    raise ValueError('wrong Game.exe')
pe = pefile.PE(data=raw, fast_load=True)
DATA, POOL, STACK, END = 0xae0000, 0x2000000, 0x3000000, 0x65cff0
OWNER = 0xae9b34


def run(request):
    m = u.Uc(u.UC_ARCH_X86, u.UC_MODE_32)
    for base,size in [(0x402000,0xb000),(0x658000,0x5000),(0x7cb000,8192),(0x86f000,4096),(0x93e000,4096),(0x941000,4096),(0x41c000,4096),(0x7ce000,4096),(0x7f8000,4096)]:
        m.mem_map(base,size,u.UC_PROT_READ | u.UC_PROT_EXEC)
        m.mem_write(base,pe.get_data(base-pe.OPTIONAL_HEADER.ImageBase,size))
    capacity = min(32767,max(100,request))
    size = 52*capacity
    for base,n in [(DATA,0x14000),(POOL,(size+4096)&~4095),(STACK,8192)]:
        m.mem_map(base,n,u.UC_PROT_READ | u.UC_PROT_WRITE)
    m.mem_write(POOL,b'\xa5'*(size+1))
    m.mem_write(0xae9b08,b'\x5a'*(0xaf3978-0xae9b08))
    calls=[]

    def get(a,n=2):
        return int.from_bytes(m.mem_read(a,n),'little',signed=True)

    def hook(cpu,pc,n,_):
        if pc==0x658d40:
            calls.append('reset')
            return
        sp=cpu.reg_read(UC_X86_REG_ESP)
        if pc==0x658070:
            if args.plb:
                calls.append('table-x86')
                return
            calls.append('table-fixture')
            value=0xae0600
        else:
            count=get(sp+4,4)
            calls.append(count)
            value=POOL if len(calls)==2 else STACK+4096
        cpu.reg_write(UC_X86_REG_EAX,value)
        cpu.reg_write(UC_X86_REG_ESP,sp+4)
        cpu.reg_write(UC_X86_REG_EIP,get(sp,4))

    for pc in (0x658070,0x7cbb70,0x658d40):
        m.hook_add(u.UC_HOOK_CODE,hook,begin=pc,end=pc)

    def invoke(pc,*args):
        sp=STACK+0xe00
        m.mem_write(sp,struct.pack('<'+'I'*(1+len(args)),END,*args))
        m.reg_write(UC_X86_REG_ESP,sp)
        m.emu_start(pc,END,count=2000000)
        if m.reg_read(UC_X86_REG_EIP)!=END or m.reg_read(UC_X86_REG_ESP)!=sp+4:
            raise ValueError('return')
        return m.reg_read(UC_X86_REG_EAX)

    if args.plb:
        from unicorn.x86_const import UC_X86_REG_FPCW
        m.reg_write(UC_X86_REG_FPCW,0x27f)
    invoke(0x658bf0,0,1024,request)
    if calls!=['table-x86' if args.plb else 'table-fixture',size,'reset',0xaf0] or get(0xae9b14,4)!=capacity:
        raise ValueError((request,calls))
    heads=[get(a) for a in range(0xaf3954,0xaf395e,2)]
    if heads!=[-1,-1,0,0,0] or get(0xae9b20)!=1 or get(0xae9b22)!=1 or get(0xae9b18,4)!=1:
        raise ValueError(('heads or serial',heads))
    hashes=[]
    for base,stride,count,link in [(OWNER,320,120,0xd0),(0xaf3134,104,20,0x60),(POOL,52,capacity,0x30)]:
        expected=bytearray(stride*count)
        for i in range(count):
            struct.pack_into('<hh',expected,i*stride+link,i+1 if i+1<count else -1,i-1)
        actual=m.mem_read(base,len(expected))
        if actual!=expected:
            raise ValueError(('pool mismatch',hex(base+next(i for i,v in enumerate(actual) if expected[i]!=v))))
        hashes.append(hashlib.sha256(actual).hexdigest())
    if get(POOL+size,1)!=-91:
        raise ValueError('pool overrun')
    if args.plb:
        return load_plb(m,invoke,get,calls)
    # Only the definition is supplied after setup; no changes to any initialized list.
    definition=bytearray(320)
    for off,value in [(0x10,-1),(0x60,1),(0x78,1),(0x98,-1),(0xb4,-1)]:
        struct.pack_into('<i',definition,off,value)
    m.mem_write(0xae0fa8+320*7,bytes(definition))
    first=invoke(0x65bd10,7,32,48,64,0)
    if first!=0x10000 or get(OWNER+6)!=0 or get(OWNER+8)!=1 or get(0xaf395c)!=1:
        raise ValueError(('spawn',first))
    # Already enabled: re-entry must not reset live lists or repeat allocations.
    before=bytes(m.mem_read(DATA,0x14000))+bytes(m.mem_read(POOL,size))
    invoke(0x658bf0,0,1,1)
    if len(calls)!=4 or before!=bytes(m.mem_read(DATA,0x14000))+bytes(m.mem_read(POOL,size)):
        raise ValueError('reentry')
    steps=[]
    for _ in range(4):
        invoke(0x6598b0)
        steps.append([get(0xaf3954),get(0xaf3958),get(0xaf395c),get(OWNER+8),invoke(0x65c320,first)])
    if steps!=[[0,1,1,1,1],[0,1,1,1,1],[0,1,0,0,1],[-1,0,0,0,0]]:
        raise ValueError(steps)
    second=invoke(0x65bd10,7,32,48,64,0)
    if second!=0x20000 or invoke(0x65c320,first)!=0 or invoke(0x65c320,second)!=1:
        raise ValueError('reuse')
    return dict(request=request,capacity=capacity,calls=calls,heads=heads,pool_sha256=hashes,
                first=hex(first),steps=steps,second=hex(second))


def load_plb(m,invoke,get,calls):
    blob=args.plb.read_bytes()
    sha=hashlib.sha256(blob).hexdigest()
    if sha!='73d1992ae785640a38c6156f5f5c337c36e41868ada463a04ac32ed21fbdfc22':
        raise ValueError('wrong Tp2.plb')
    if args.normalization_probe:
        # Alter only the in-memory input; exercise both ends of each native loop.
        changed=bytearray(blob)
        for i in (0,104):
            struct.pack_into('<H',changed,8+320*i,0xface)
            struct.pack_into('<H',changed,8+320*i+162,0)
        struct.pack_into('<H',changed,8+320+162,0x1234)
        for i in (0,19):
            struct.pack_into('<I',changed,33616+104*i,0xdeadbeef)
        blob=bytes(changed)
    offset=0
    reads=[]
    stream=[]
    # Construct the real base wrapper. Only its backend is a supplied memory stream.
    from unicorn.x86_const import UC_X86_REG_ECX
    handle,backend,vtable,read_method=0x4100000,0x4100040,0x4100100,0x4101000
    m.mem_map(handle,4096,u.UC_PROT_READ | u.UC_PROT_WRITE)
    m.mem_map(read_method,4096,u.UC_PROT_READ | u.UC_PROT_EXEC)
    m.mem_write(handle,b'\xa5'*8)
    m.reg_write(UC_X86_REG_ECX,handle)
    if invoke(0x7ce610)!=handle or get(handle,4)!=0x941260 or get(handle+4,4)!=0:
        raise ValueError('base constructor')
    m.mem_write(handle+4,struct.pack('<I',backend))
    m.mem_write(backend,struct.pack('<I',vtable))
    m.mem_write(vtable+4,struct.pack('<I',read_method))
    forwards=[]
    path=STACK+0x100
    m.mem_write(path,b'Tp2.plb\0')
    completed=[]

    def io(cpu,pc,n,_):
        nonlocal offset
        sp=cpu.reg_read(UC_X86_REG_ESP)
        if pc==0x41c550:
            if cpu.reg_read(UC_X86_REG_ECX)!=handle or get(sp,4)!=0x7cc944:
                raise ValueError('unexpected wrapper caller')
            forwards.append(struct.unpack('<II',cpu.mem_read(sp+4,8)))
            return
        if pc==0x7cc95c:
            if get(cpu.reg_read(UC_X86_REG_EAX),4)!=1:
                raise ValueError('read wrapper did not publish success')
            completed.append(offset)
            return
        pop=0
        value=0
        if pc==0x4038a0:
            if get(sp+4,4)!=path or stream:
                raise ValueError('open')
            value=handle
            stream.append('open')
        elif pc==read_method:
            target,count=struct.unpack('<II',cpu.mem_read(sp+4,8))
            if (stream!=['open'] or offset+count>len(blob) or get(sp,4)!=0x41c56c
                    or cpu.reg_read(UC_X86_REG_ECX)!=backend or forwards[-1]!=(target,count)):
                raise ValueError('backend read')
            cpu.mem_write(target,blob[offset:offset+count])
            reads.append([offset,count,target])
            offset+=count
            value=count
            pop=8
        elif pc==0x7f8c00:
            if (stream!=['open'] or get(sp,4)!=0x7ce6bf
                    or cpu.reg_read(UC_X86_REG_ECX)!=backend):
                raise ValueError('backend release')
            stream.append('close')
        elif pc==0x86fece:
            if (stream!=['open','close'] or get(sp+4,4)!=handle or get(sp,4)!=0x7ce635
                    or get(handle+4,4)!=0 or get(handle,4)!=0x941260):
                raise ValueError('wrapper delete')
            stream.append('release')
        else:
            raise ValueError('unexpected fixture')
        cpu.reg_write(UC_X86_REG_EAX,value)
        cpu.reg_write(UC_X86_REG_ESP,sp+4+pop)
        cpu.reg_write(UC_X86_REG_EIP,get(sp,4))

    for pc in (0x4038a0,0x41c550,read_method,0x7f8c00,0x86fece,0x7cc95c):
        m.hook_add(u.UC_HOOK_CODE,io,begin=pc,end=pc)
    if invoke(0x6580e0,path)!=0 or stream!=['open','close','release'] or offset!=len(blob) or calls[-2:]!=[0xaf0,'reset']:
        raise ValueError((offset,stream,calls))
    if len(forwards)!=len(reads) or completed!=[at+size for at,size,_ in reads]:
        raise ValueError('incomplete read confirmations')
    if [v[1] for v in reads]!=[4,4]+[320]*105+[4,4]+[104]*20+[4,4]:
        raise ValueError('record sizes')
    expected=bytearray(blob[8:33608]+blob[33616:35696])
    for i in range(105):
        p=i*320
        expected[p:p+2]=bytes(2)
        if not any(expected[p+162:p+164]):
            struct.pack_into('<H',expected,p+162,1000)
    for i in range(20):
        p=33600+i*104
        expected[p:p+4]=bytes(4)
    actual=m.mem_read(0xae0fa8,len(expected))
    if actual!=expected or (get(0xae05f4,4),get(0xae05f8,4))!=(33,1024):
        raise ValueError('table or footer')
    if args.normalization_probe:
        return dict(original_sha256=sha,fixture_sha256=hashlib.sha256(blob).hexdigest(),
                    table_sha256=hashlib.sha256(actual).hexdigest(),
                    changed_offsets=[i for i,(a,b) in enumerate(zip(blob[8:33608]+blob[33616:35696],actual)) if a!=b])
    if args.trace_effect:
        return trace_particle(m,invoke,get,sha)
    samples=[]
    def capture(cpu,access,address,size,value,_):
        samples.append([hex(address),get(address,4)])
    m.hook_add(u.UC_HOOK_MEM_READ,capture,begin=0xae0600,end=0xae0fa7)
    name=bytes(actual[63*320+280:63*320+312]).split(bytes(1))[0].decode('ascii')
    first=invoke(0x65bd10,63,32,48,64,0)
    if first!=0x10000 or get(OWNER+0xc)!=63 or get(OWNER+8)!=1 or get(OWNER+6)!=0:
        raise ValueError(('spawn',first,get(OWNER+8)))
    if not samples or not any(v for _,v in samples):
        raise ValueError(samples)
    result=dict(sha256=sha,reads=reads,samples=samples.copy(),trig_sha256=hashlib.sha256(m.mem_read(0xae0600,2048)).hexdigest(),table_sha256=hashlib.sha256(actual).hexdigest(),
                footer=[33,1024],name=name,first=hex(first),record=bytes(m.mem_read(POOL,52)).hex())
    if args.cycle:
        result['cycle']=cycle(m,invoke,get,first)
    return result


def native_sprite_table(esp):
    """Run the ESP header and sequence reads, skipping filename construction."""
    from unicorn.x86_const import UC_X86_REG_EBP, UC_X86_REG_EBX
    cpu=u.Uc(u.UC_ARCH_X86,u.UC_MODE_32)
    cpu.mem_map(0x68e000,4096,u.UC_PROT_READ | u.UC_PROT_EXEC)
    cpu.mem_write(0x68e000,pe.get_data(0x28e000,4096))
    cpu.mem_map(STACK,8192,u.UC_PROT_READ | u.UC_PROT_WRITE)
    stream=STACK+0x800
    obj=STACK+0x1000
    callback=0x4200000
    cpu.mem_map(callback,4096,u.UC_PROT_READ | u.UC_PROT_EXEC)
    cpu.mem_write(callback,bytes.fromhex('c20800'))  # thiscall return
    cpu.mem_write(stream,struct.pack('<4I',stream+4,0,0,callback))
    cpu.reg_write(UC_X86_REG_ESP,STACK+0x100)
    cpu.reg_write(UC_X86_REG_EBP,stream)
    cpu.reg_write(UC_X86_REG_EBX,obj)
    cursor=0
    sizes=[]
    def read(c,pc,size,data):
        nonlocal cursor
        dest,n=struct.unpack('<II',c.mem_read(c.reg_read(UC_X86_REG_ESP)+4,8))
        sizes.append(n)
        c.mem_write(dest,esp[cursor:cursor+n])
        cursor+=n
        c.reg_write(UC_X86_REG_EAX,n)
    cpu.hook_add(u.UC_HOOK_CODE,read,begin=callback,end=callback)
    for begin,end in [(0x68eb07,0x68eb59),(0x68ebac,0x68ec04)]:
        cpu.emu_start(begin,end,count=2000)
        if cpu.reg_read(UC_X86_REG_EIP)!=end:
            raise ValueError('incomplete ESP read')
    table=bytes(cpu.mem_read(obj+0x220,64))
    if (sizes!=[8,4,256,1,1]+[2,1,1]*16 or table!=esp[0x10e:0x14e]
            or int.from_bytes(cpu.mem_read(obj+0x21e,2),'little')!=sum(bool(v) for v in table[2::4])):
        raise ValueError('ESP table mismatch')
    return table


def particle_blend(packet,mode):
    """Isolate the packet override and the device setter, without a GPU."""
    from unicorn.x86_const import UC_X86_REG_EDI, UC_X86_REG_ECX
    cpu=u.Uc(u.UC_ARCH_X86,u.UC_MODE_32)
    for base in (0x6e6000,0x6c5000,0x706000):
        cpu.mem_map(base,4096,u.UC_PROT_READ | u.UC_PROT_EXEC)
        cpu.mem_write(base,pe.get_data(base-0x400000,4096))
    cpu.mem_map(STACK,4096,u.UC_PROT_READ | u.UC_PROT_WRITE)
    sp=STACK+0x200
    cpu.mem_write(STACK,packet)
    cpu.reg_write(UC_X86_REG_EDI,STACK)
    cpu.reg_write(UC_X86_REG_ESP,sp)
    # 006fa4f0 initializes mode 0x100. Optional 006fa350 selects 0x200.
    # Dimension bits 0..2 are not tested by 00706630.
    texture=STACK+0x800
    cpu.mem_write(texture+0x1c,struct.pack('<I',0x11200040|mode))
    cpu.mem_write(sp,struct.pack('<I',0x7066ff))
    cpu.reg_write(UC_X86_REG_ECX,texture)
    cpu.emu_start(0x706630,0x7066ff,count=64)
    cpu.mem_write(sp+0x38,struct.pack('<I',cpu.reg_read(UC_X86_REG_EAX)))
    cpu.reg_write(UC_X86_REG_ESP,sp)
    cpu.emu_start(0x6e6517,0x6e6556,count=64)
    options=struct.unpack('<I',cpu.mem_read(sp+0x38,4))[0]
    additive=bool(packet[24]&4)
    expected=0x200d52 if additive else {0x100:0x2f56,0x200:0xd56}[mode]
    device=STACK+0x500
    backend=STACK+0x600
    callback=0x4200000
    cpu.mem_map(callback,4096,u.UC_PROT_READ | u.UC_PROT_EXEC)
    cpu.mem_write(callback,bytes.fromhex('c20c00'))
    for addr,val in [(device,device+0x40),(device+0x24,backend),(backend,backend+4),
                     (backend+4+0x58,callback),(sp,0x6c521c),(sp+4,options)]:
        cpu.mem_write(addr,struct.pack('<I',val))
    states=[]
    def record(c,pc,size,data):
        states.append(struct.unpack('<II',c.mem_read(c.reg_read(UC_X86_REG_ESP)+8,8)))
    cpu.hook_add(u.UC_HOOK_CODE,record,begin=callback,end=callback)
    cpu.reg_write(UC_X86_REG_ECX,device)
    cpu.emu_start(0x6c51c0,0x6c521c,count=96)
    if options!=expected or states!=[(19,5),(20,2 if additive else 6)] or cpu.reg_read(UC_X86_REG_ESP)!=sp+8:
        raise ValueError(('blend state',options,states))
    return dict(options=hex(options),states=states)


def trace_particle(m,invoke,get,sha):
    """Run native emission, update and draw against a minimal sprite registry."""
    esp=args.sprite_esp.read_bytes()
    if not esp.startswith(b'ESP_FILE2.00') or len(esp)<0x14e:
        raise ValueError('expected Spr_pa.esp')
    for base in (0x657000,0x690000):
        m.mem_map(base,4096,u.UC_PROT_READ | u.UC_PROT_EXEC)
        m.mem_write(base,pe.get_data(base-0x400000,4096))
    sprite=0x4000000
    images=sprite+0x500
    for base in (0x9d7000,0xb88000,sprite):
        m.mem_map(base,4096,u.UC_PROT_READ | u.UC_PROT_WRITE)
    # Category base zero, sprite group A only. Image pointers are opaque.
    for address,value in [(0xb88aec,sprite),(sprite,sprite+0x400),(sprite+0x404,images)]:
        m.mem_write(address,struct.pack('<I',value))
    m.mem_write(sprite+0x220,native_sprite_table(esp))
    writes=[]
    def record_color(cpu,access,address,size,value,_):
        if size==4:
            writes.append(value & 0xffffffff)
    m.hook_add(u.UC_HOOK_MEM_WRITE,record_color,begin=POOL+24,end=POOL+27)
    if invoke(0x65b6e0,args.trace_effect,0,0,0,0,0,0)!=0x10000:
        raise ValueError('directional spawn')
    seq=get(OWNER+0x94)
    count=get(OWNER+0x96)
    if not 0<=seq<16 or not count:
        raise ValueError((seq,count))
    first,length,direction=struct.unpack_from('<HBB',esp,0x10e+4*seq)
    if length!=count:
        raise ValueError((first,length,direction,count))
    palette=struct.unpack('<16I',m.mem_read(OWNER+0xd8,64))
    mode=get(OWNER+0x58,4)
    start,end=get(OWNER+0x74),get(OWNER+0xa6)
    rows=[]
    for tick in range(256):
        live=get(OWNER+8)
        if live>137:
            raise ValueError('draw buffer capacity')
        index=get(OWNER+6) if live else -1
        for rank in range(live):
            if index==0:
                break
            index=get(POOL+52*index+0x30)
        else:
            if rows:
                if rows[-1][1]!=0 or len(rows)!=rows[0][2]:
                    raise ValueError('incomplete lifetime')
                return dict(blend=blend,initial='%08X'%writes[0],effect=args.trace_effect,plb=sha,esp=hashlib.sha256(esp).hexdigest(),
                            sequence=seq,first=first,count=count,expired=tick,rows=rows)
            invoke(0x6598b0)
            continue
        m.mem_write(0xaf3974,bytes(4))
        packet=invoke(0x657b90,0)+28*rank
        if not rows:
            blend={hex(mode):particle_blend(bytes(m.mem_read(packet,28)),mode)
                   for mode in (0x100,0x200)}
        elif flags!=get(packet+24,4):
            raise ValueError('flags changed during lifetime')
        color,image,size,rotation,flags=struct.unpack('<IIHHI',m.mem_read(packet+12,16))
        remaining=get(POOL+32,4)
        life=get(POOL+28,4)
        frame=get(POOL+44)
        rows.append([tick,remaining,life,'%08X'%color,frame,(image-images)//24,size,hex(flags),rotation,live,*struct.unpack('<iii',m.mem_read(packet,12))])
        if mode not in (0,2) or writes[0] not in palette or (mode==0 and writes[0]!=palette[15]):
            raise ValueError(('initial color',mode,writes[0]))
        expected=palette[15*remaining//life] if mode==0 else writes[0]
        offset=count-1-(count-1)*remaining//life
        scalar=end+int((start-end)*remaining/life)
        if (color,frame,image,size,flags,rotation)!=(
                expected,offset,images+24*(first+offset),2*scalar,
                get(OWNER+0x70,4)|0x4000,get(POOL+46)&0xffff):
            raise ValueError(('packet',rows[-1],expected,offset,scalar))
        invoke(0x6598b0)
    raise ValueError('no complete first lifetime')


def cycle(m,invoke,get,first):
    events=[]
    history=[]
    def track(cpu,pc,n,_):
        events.append(hex(pc))
    for pc in (0x659e20,0x65a800,0x65b610,0x659d50,0x65aa30,0x65b140):
        m.hook_add(u.UC_HOOK_CODE,track,begin=pc,end=pc)

    def chain(head,base,stride,link,limit,live):
        rows=[]
        while head!=-1:
            if not 0<=head<limit or head in rows:
                raise ValueError(('invalid list',head))
            at=base+stride*head+link
            if live and get(at+2)!=(rows[-1] if rows else -1):
                raise ValueError(('back link',head))
            rows.append(head)
            head=get(at)
        return rows

    def check(label,handle):
        owners=chain(get(0xaf3954),OWNER,320,0xd0,120,True)
        free=chain(get(0xaf3958),OWNER,320,0xd0,120,False)
        live=chain(get(OWNER+6),POOL,52,0x30,137,True) if owners else []
        unused=chain(get(0xaf395c),POOL,52,0x30,137,False)
        if sorted(owners+free)!=list(range(120)) or sorted(live+unused)!=list(range(137)):
            raise ValueError('lost or duplicate slot')
        if owners not in ([0],[]) or len(live)!=get(OWNER+8) or len(live)!=get(0xae9b08,4):
            raise ValueError('count')
        if invoke(0x65c320,handle)!=int(bool(owners)):
            raise ValueError('handle')
        if any(get(POOL+i*52+0x24)!=0 for i in unused):
            raise ValueError('free state')
        particles=[]
        for i in live:
            p=POOL+i*52
            if get(p+0x26)!=0 or get(p+0x24) not in (1,2):
                raise ValueError('particle state')
            particles.append([i,get(p+0x20,4),get(p+0x24)])
        history.append(dict(label=label,owner=owners,timer=get(OWNER+0x20,4),live=particles,
                            calls=events.copy(),digest=hashlib.sha256(bytes(m.mem_read(DATA,0x14000))+
                            bytes(m.mem_read(POOL,137*52))).hexdigest()))
        events.clear()
        return owners

    check('spawn',first)
    for step in range(1,101):
        invoke(0x6598b0)
        if not check(step,first):
            break
    else:
        raise ValueError('owner still active')
    second=invoke(0x65bd10,63,32,48,64,0)
    if second!=0x20000 or invoke(0x65c320,first)!=0:
        raise ValueError('reuse')
    check('reuse',second)
    # Pin observed order for this exact asset, seed and direct invocation only.
    if step!=44 or history[0]['live']!=[[0,17,2]] or history[-1]['live']!=[[0,18,2]]:
        raise ValueError('lifecycle endpoints')
    for i in range(1,45):
        expected=[] if i==1 else ['0x65aa30','0x65b140']
        if i in (19,43):
            expected.append('0x65b610')
        if i==20:
            expected[:0]=['0x659e20','0x65a800']
        if i==44:
            expected.insert(0,'0x659d50')
        live=[]
        if i<=18:
            live=[[0,18-i,2 if i==1 else 1]]
        elif 20<=i<=42:
            live=[[0,42-i,1]]
        if history[i]['calls']!=expected or history[i]['live']!=live or history[i]['timer']!=21-i:
            raise ValueError(('tick mismatch',i))
    return history


print(json.dumps(dict(binary=EXPECTED_SHA256,unicorn=u.__version__,cases=[run(n) for n in ((137,) if args.plb else (1,137,32768))]),indent=2))
