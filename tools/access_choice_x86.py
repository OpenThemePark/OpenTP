"""Native access search on synthetic cached configuration. No stubbed calls."""
import json, struct, sys
from unicorn import Uc, UC_ARCH_X86, UC_MODE_32, UC_HOOK_CODE
from unicorn.x86_const import UC_X86_REG_EAX, UC_X86_REG_ECX, UC_X86_REG_EIP, UC_X86_REG_ESP
from token45_reader_x86 import mapped_pe, BASE, STACK, require


def run(image):
    cpu=Uc(UC_ARCH_X86,UC_MODE_32)
    cpu.mem_map(BASE,(len(image)+4095)&~4095)
    cpu.mem_write(BASE,image)
    cpu.mem_map(STACK,65536)
    grid,sp,end=0x5000000,STACK+32768,0x401000
    cpu.mem_map(grid,0x130000)
    obj,cfg,dims,out=STACK,STACK+4096,STACK+8192,STACK+9000
    def put(a,*values,fmt='I'): cpu.mem_write(a,struct.pack('<'+fmt*len(values),*values))
    put(0xaa1484,grid);put(obj+22,7,fmt='H');put(0xa09ac8+0x938,7,fmt='H')
    put(0xa09ac8+0x93c,cfg);put(cfg+0x1c,dims);put(cfg+0x604,0,0)
    base=2601
    put(obj+0x44,base,fmt='H')
    def cell(n): return grid+0x418+72*n
    trace=[]; writes=[]
    def hook(u,pc,size,data):
        c=u.reg_read(UC_X86_REG_ECX)
        if pc==0x67f5b0: trace.append(c)
        if pc==0x65cba0: writes.append(c)
    cpu.hook_add(UC_HOOK_CODE,hook)
    rows=[]
    for rotation in (0,90,180,270):
        put(obj+0x18,rotation)
        for width,height in [(1,1),(2,3)]:
            put(dims,width,height)
            options=[]
            for i in range(height):
                for k in range(width):
                    dx,dy={0:(k,i),90:(i,-k),180:(-k,i),270:(i,k)}[rotation]
                    origin=base+128*dy+dx
                    for delta,mask in [(128,1),(1,64),(-128,16),(-1,4)]:
                        options.append((origin+delta,mask))
            for scenario,reference in [('tie',base),('right',base+6),('up',base-512),('none',base),('blocked',base)]:
                allowed=set(n for n,_ in options) if scenario!='none' else set()
                if scenario=='blocked': allowed.discard(options[0][0])
                for n,_ in options:
                    put(cell(n)+8,1 if n in allowed else 2);put(cell(n)+13,165,fmt='B')
                trace.clear();writes.clear();put(out,0xcccccccc);put(sp,end,out,reference)
                cpu.reg_write(UC_X86_REG_ESP,sp);cpu.reg_write(UC_X86_REG_ECX,obj)
                cpu.emu_start(0x5e9320,end,count=10000)
                require(cpu.reg_read(UC_X86_REG_EIP)==end and cpu.reg_read(UC_X86_REG_ESP)==sp+12 and cpu.reg_read(UC_X86_REG_EAX)==out,'return')
                require(trace==[cell(n) for n,_ in options],f'order {rotation, width, height,[(x-cell(base))//72 for x in trace]}')
                def score(pair):
                    n=pair[0]
                    return (((n-1)%128-(reference-1)%128)**2+((n-1)//128-(reference-1)//128)**2)
                best,mask=min((p for p in options if p[0] in allowed),key=score,default=(0,None))
                value=struct.unpack('<I',cpu.mem_read(out,4))[0]
                require(value==0xcccc0000+best and writes==([cell(best)] if best else []),'winner')
                for n,_ in options:
                    require(cpu.mem_read(cell(n)+13,1)[0]==(mask if n==best else 165),'direction')
                rows.append(dict(size=[width,height],angle=rotation,scenario=scenario,reference=reference,winner=value&65535,visits=len(trace)))
    return rows


if __name__=='__main__':
    sha,image=mapped_pe(sys.argv[1])
    print(json.dumps(dict(sha256=sha,scope='synthetic cached dimensions and grid, zero config offset',cases=run(image))))
