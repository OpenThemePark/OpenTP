"""SHA-bound 89f460 -> {89f8e0,8a15f0} -> 89faa0, conditional on one outer object.
Engine/resource/stream boundaries below are fixtures. No original session implied.
"""
import hashlib
import json
from pathlib import Path
import struct
import pefile
from unicorn import Uc, UC_ARCH_X86, UC_MODE_32, UC_HOOK_CODE, UC_HOOK_MEM_WRITE
from unicorn.x86_const import UC_X86_REG_EAX as AX, UC_X86_REG_ECX as CX
from unicorn.x86_const import UC_X86_REG_ESP as SP, UC_X86_REG_EIP as IP

SHA = '6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7'
ROOT = Path(__file__).resolve().parents[1]
OUTER, ENV, DESC, ARG, DEVICE, STREAM, OUT, VEC, ARR, OBJ, VT = [0x2000000+i*0x100 for i in range(11)]
STACK, END, HEAP = 0x2010000, 0x2011000, 0x2020000
INIT, ENTER, LEAVE, TYPE, INDEX, ACCEPT, READ = [END+16*i for i in range(1,8)]
FACTORIES = [(0,0,0x948dc0),(4,0,0x948d68),(0x404,0,0x948cb8),(6,0,0x948d10),
             (0x106,0,0x949258),(0x406,0,0x948e70),(0x14,0,0x948e18),(0x416,1,0x9492b0)]
LOADED = [0x948e70,0x948e18,0x948dc0,0x948d68,0x948d10,0x948cb8]


def check(value, detail):
    if not value:
        raise ValueError(detail)


def run(pe, load):
    u = Uc(UC_ARCH_X86,UC_MODE_32)
    u.mem_map(0,4096)
    u.mem_map(OUTER,0x80000)
    for page in [0x7cc000,0x86f000,0x873000,0x89c000,0x89d000,0x89f000,
                 0x8a1000,0x8a2000,0x8a3000,0x8a4000,0x8a5000,0x8a6000,
                 0x8a8000,0x8ad000,0x948000,0x949000,0xc64000,0xc68000]:
        u.mem_map(page,4096)
        if page < 0xc00000:
            u.mem_write(page,pe.get_data(page-0x400000,4096))

    def get(a):
        return int.from_bytes(u.mem_read(a,4),'little')

    def put(a,*values):
        u.mem_write(a,struct.pack('<'+'I'*len(values),*values))

    put(0,0x12345678)
    put(0xc68fa4,INIT)
    put(0xc68f9c,ENTER)
    put(0xc68f60,LEAVE)
    put(0xc64564,ENV)
    put(ENV+0x2c,0x40000000)
    put(ENV+0x3c,ARR,0,ARR,0)
    put(ARR,OBJ)
    put(OBJ,VT)
    put(OBJ+8,OBJ+0x40)
    put(ARG,VT)
    put(ARG+0x1c,ARG+0x40,1)
    put(VT,TYPE,INDEX,READ)
    put(VT+0x30,ACCEPT)
    put(DEVICE,VT)
    put(STREAM,VT)
    put(VEC,0x3f800000,0x40000000,0x40400000)
    keys = [0x210063,0x220064,0x230000,0x240001,0x250002,0x2600c7]
    stream = [0,0,0,0,len(keys),2]
    for i,k in enumerate(keys,1):
        stream.extend([k,i])
    calls, writes, allocated, records = [], [], [], []
    alloc = HEAP
    kind = 0
    def write(cpu,access,addr,size,value,data):
        if size == 4:
            writes.append((cpu.reg_read(IP),addr,value))

    def step(cpu,pc,size,data):
        nonlocal alloc
        sp, cx = cpu.reg_read(SP),cpu.reg_read(CX)
        a = get(sp+4)
        calls.append((pc,a if pc in (ENTER,LEAVE,INIT) else cx))
        n = result = 0
        if pc == 0x86fed9:
            check(a in (84,120,124,2404,8012,32,12,8),('heap',a))
            allocated.append((a,alloc))
            result = alloc
            u.mem_write(alloc,b'\xa5'*a)
            alloc += (a+15)&~15
        elif pc in (ENTER,LEAVE,INIT):
            check(a==HEAP+4,('lock',a))
            n = 1
        elif pc == 0x89dde0:  # unrelated +3c pool not consumed by this route
            check(cx==HEAP+0x3c and a==30,'pool')
            put(cx,0)
            result,n = cx,1
        elif pc == 0x873570:
            check(get(sp+12)==HEAP,'registration')
        elif pc == 0x8a6290:
            result = ENV
        elif pc == TYPE:
            result = kind
        elif pc == INDEX:
            check(cx in (ARG,OBJ),'arg')
        elif pc == ACCEPT:
            result,n = 1,2
        elif pc == 0x8adce0:
            result,n = DESC,2
        elif pc == READ:
            check(cx==STREAM and get(sp+8)==4 and stream,'stream')
            put(a,stream.pop(0))
            n = 2
        elif pc in (0x8a3e60,0x8a5bc0,0x8a5d90,0x8a5e90,0x8a6040):
            # Controlled slot +38 supplies a blank resource, never the entry vtable/key.
            check(get(get(cx)+0x38)==pc and a==0,'resource receiver')
            put(cx+8,OBJ+0x40)
            result,n = 1,1
        elif pc == 0x8a3cd0:
            check(get(get(cx)+0x3c)==pc and a==0,'resource selection')
            result,n = OBJ+0x80,1
        elif pc in (0x8a4820,0x8a8890):
            put(a,0)
            result,n = a,{0x8a4820:3,0x8a8890:2}[pc]
        elif pc not in (0x7ccb50,0x8a86d0):
            return
        cpu.reg_write(AX,result)
        cpu.reg_write(SP,sp+4+n*4)
        cpu.reg_write(IP,get(sp))

    u.hook_add(UC_HOOK_MEM_WRITE,write,begin=HEAP,end=HEAP+0x50000)
    for pc in (INIT,ENTER,LEAVE,TYPE,INDEX,ACCEPT,READ,0x86fed9,0x89dde0,0x873570,
               0x8a3e60,0x8a5bc0,0x8a5d90,0x8a5e90,0x8a6040,0x8a3cd0,
               0x8a6290,0x8adce0,0x8a35b0,0x8a4820,0x8a8890,0x7ccb50,0x8a86d0,
               0x89d710,0x89d460,0x89db40,0x89d8e0,0x8a3330,0x8a51c0):
        u.hook_add(UC_HOOK_CODE,step,begin=pc,end=pc)

    def call(pc,*args):
        put(STACK,END,*args)
        u.reg_write(SP,STACK)
        u.reg_write(CX,OUTER)
        try:
            u.emu_start(pc,END,count=100000)
        except Exception as exc:
            raise RuntimeError((hex(pc),hex(u.reg_read(IP)),calls[-3:])) from exc
        check((u.reg_read(IP),u.reg_read(SP),get(0))==(END,STACK+4+4*len(args),0x12345678),hex(pc))
        return u.reg_read(AX)

    check(call(0x89f460)==OUTER and get(OUTER+32)==HEAP,'container')
    create,dispatch = get(get(OUTER)+16),get(get(OUTER)+20)
    check((create,dispatch)==(0x89f8e0,0x89faa0),'outer table')
    if load:
        put(OUT,0xdeadbeef)
        check(call(0x8a15f0,OUT,STREAM,1)==OUT and not get(OUT) and not stream,'load')
        check((0x89db40,HEAP) in calls and calls.count((0x89d710,HEAP))==2,'loader owner')
    else:
        put(OUTER+36,DEVICE)
        keys = []
        for i,(flags,kind,table) in enumerate(FACTORIES):
            put(DESC+16,flags)
            key = call(create,0,ARG)
            check(key==((i+1)<<16)+99-i,('create',i,hex(key)))
            keys.append(key)
        check(calls.count((0x89d460,HEAP))==len(keys) and (0x89d710,HEAP) in calls,'allocator owner')
    setup = calls.copy()
    for i,key in enumerate(keys):
        table = LOADED[i] if load else FACTORIES[i][2]
        block = get(HEAP+28)
        slot = key & 65535
        if slot>=100:
            block = get(block+8)
        entry = block+12+80*(slot%100)
        check(get(entry)==table and get(entry+44)==key,('identity',i,hex(get(entry)),hex(table)))
        stores = [(hex(pc),hex(v)) for pc,a,v in writes if a==entry]
        check(stores and stores[-1][1]==hex(table),'missing vtable store')
        check((0x89dd63 if load else 0x89d704,entry+44,key) in writes,'key writer')
        check((0x8a4820 if load else 0x8a35b0,entry) in setup,'boundary')
        if not load:
            check(get(entry+4)==DESC and get(entry+0x1c)==250 and get(entry+0x28)==OBJ,'slot10')
        target = 0x8a51c0 if table in (0x948d68,0x948cb8) else 0x8a3330
        check(get(table+36)==target,'slot24')
        calls.clear()
        check(call(dispatch,key,VEC)==key and calls==[(ENTER,HEAP+4),(0x89d8e0,HEAP),(LEAVE,HEAP+4),(target,entry)],('dispatch',calls))
        expected = (2.,4.,6.) if target==0x8a51c0 else (1.,2.,3.)
        check(u.mem_read(entry+16,12)==struct.pack('<fff',*expected),'vector')
        calls.clear()
        check(call(dispatch,key^0x80000000,VEC)==0 and calls==[(ENTER,HEAP+4),(0x89d8e0,HEAP),(LEAVE,HEAP+4)],'wrong generation')
        records.append(dict(key=hex(key),slot=slot,entry=hex(entry),stores=stores,target=hex(target)))
    return records


if __name__ == '__main__':
    raw = (ROOT/'OGData/Game.exe').read_bytes()
    check(hashlib.sha256(raw).hexdigest()==SHA,'unexpected binary')
    image = pefile.PE(data=raw,fast_load=True)
    print(json.dumps(dict(sha=SHA,creation=run(image,False),loading=run(image,True))))