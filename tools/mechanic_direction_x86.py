"""Native direction and neighboring tile through mechanic zone decision on synthetic ParkMap."""
import json, struct, sys
from unicorn import Uc, UC_ARCH_X86, UC_MODE_32, UC_HOOK_CODE
from unicorn.x86_const import UC_X86_REG_EAX, UC_X86_REG_ECX, UC_X86_REG_EIP, UC_X86_REG_ESP
from token45_reader_x86 import mapped_pe, BASE, STACK, require


def run(image):
    cpu=Uc(UC_ARCH_X86,UC_MODE_32)
    cpu.mem_map(BASE,(len(image)+4095)&~4095)
    cpu.mem_write(BASE,image)
    cpu.mem_map(0,4096)  # scratch FS chain
    cpu.mem_map(STACK,65536)
    owner,sp,ride,grid,end=STACK,STACK+32768,STACK+4096,0x5000000,0x401000
    cpu.mem_map(grid,0x200000)
    def put(a,n,fmt='I'): cpu.mem_write(a,struct.pack('<'+fmt,n))
    def get(a,fmt='I'): return struct.unpack('<'+fmt,cpu.mem_read(a,struct.calcsize('<'+fmt)))[0]
    put(0xade6b0,grid);put(0xaa1484,grid);put(0xb1a94c,0,'B');put(ride+0x46,1547,'H')
    cpu.mem_write(owner+0x24c,struct.pack('<4I',3,7,9,12))
    cpu.mem_write(0xa9d308,b'\xa5'*64)
    for i,offset in enumerate((25,25,25,20,25,25,25,18)):
        start=0x5d95d0+i*96
        cpu.reg_write(UC_X86_REG_ESP,sp)
        cpu.emu_start(start,start+offset,count=10)
        require(cpu.reg_read(UC_X86_REG_EIP)==start+offset,'vector init')
    def cell(n): return grid+0x418+72*n
    events=[]
    def hook(u,pc,size,data):
        if pc==0x5d92e0: events.append(get(u.reg_read(UC_X86_REG_ESP)+4,'B'))
        if pc==0x67f5b0: events.append(u.reg_read(UC_X86_REG_ECX))
    cpu.hook_add(UC_HOOK_CODE,hook)
    rows=[]
    samples=[(d,k,0,(d>>4) or (d<<4)) for d,k in zip((1,2,4,8,16,32,64,128),(-128,-127,1,129,128,127,-1,-129))]
    samples.extend([(1,-128,5,4),(4,1,5,1),(16,128,80,64),(64,-1,80,16)])
    for direction,delta,links,mask in samples:
        for typ in (1,2):
            target=1547+delta
            put(cell(1547),1547,'H');put(cell(1547)+12,links,'B')
            put(cell(1547)+13,mask,'B')
            put(cell(target),target,'H');put(cell(target)+8,typ)
            events.clear();put(sp,end);put(sp+4,ride)
            cpu.reg_write(UC_X86_REG_ESP,sp);cpu.reg_write(UC_X86_REG_ECX,owner)
            cpu.emu_start(0x62c6b0,end,count=1000)
            require(cpu.reg_read(UC_X86_REG_EIP)==end and cpu.reg_read(UC_X86_REG_ESP)==sp+8,'return')
            require(events==[direction,cell(target)],f'direction {direction}: {events}')
            allowed=cpu.reg_read(UC_X86_REG_EAX)&255
            require(allowed==int(typ==1 and direction in (64,128)),'zone')
            rows.append(dict(links=links,mask=get(cell(1547)+13,'B'),direction=events[0],neighbor=get(events[1],'H'),type=typ,allowed=allowed))
    return rows


if __name__=='__main__':
    digest,image=mapped_pe(sys.argv[1])
    print(json.dumps(dict(sha256=digest,scope='synthetic +0c zero or orthogonal pair, +0d single bit; no path',cases=run(image))))
