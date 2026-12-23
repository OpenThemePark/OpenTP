"""Exercise selector on two synthetic objects, +a0=1; inject staff service only."""
import json,struct,sys
from unicorn import Uc,UC_ARCH_X86,UC_MODE_32,UC_HOOK_CODE
from unicorn.x86_const import UC_X86_REG_EAX,UC_X86_REG_ECX,UC_X86_REG_EIP,UC_X86_REG_ESP,UC_X86_REG_ESI
from token45_reader_x86 import mapped_pe,BASE,STACK,require


def run(image):
    u=Uc(UC_ARCH_X86,UC_MODE_32);u.mem_map(BASE,(len(image)+4095)&~4095);u.mem_write(BASE,image)
    u.mem_map(STACK,65536)
    grid,sp,end=0x5000000,STACK+32768,0x401000
    u.mem_map(grid,0x200000)
    def put(a,n,f='I'): u.mem_write(a,struct.pack('<'+f,n))
    def get(a,f='I'): return struct.unpack('<'+f,u.mem_read(a,struct.calcsize('<'+f)))[0]
    put(0xade6b0,grid);put(grid+0x1eab88,11,'H')
    for i in (7,11,12):
        a=STACK+i*512;put(0xaa18b0+20*i,a);put(a,i,'H');put(a+0xa0,1);put(a+7,20,'B');put(a+5,40,'B')
    put(STACK+11*512+20,12,'H')
    seen=[]
    def hook(cpu,pc,size,data):
        top=getreg(UC_X86_REG_ESP)
        require(getreg(UC_X86_REG_ECX)==STACK+7*512 and get(top+4)==1,'staff')
        seen.append(get(getreg(UC_X86_REG_ESI),'H'))
        u.reg_write(UC_X86_REG_EAX,0);u.reg_write(UC_X86_REG_ESP,top+8);u.reg_write(UC_X86_REG_EIP,get(top))
    getreg=u.reg_read
    u.hook_add(UC_HOOK_CODE,hook,begin=0x62b7d0,end=0x62b7d0)
    rows=[]
    for cursor,order in [(0,[11,12]),(11,[12,11]),(12,[]),(99,[11,12])]:
        for col,reserved in [(39,0),(41,0),(44,0),(39,7),(39,8)]:
            put(STACK+11*512+5,col,'B');put(STACK+12*512+5,41,'B');put(STACK+11*512+0x72,reserved,'H')
            put(STACK+20,cursor,'H');put(STACK+100,0xcccccccc);put(sp,end);put(sp+4,STACK+100);put(sp+8,7)
            seen.clear();u.reg_write(UC_X86_REG_ECX,STACK);u.reg_write(UC_X86_REG_ESP,sp)
            u.emu_start(0x5daad0,end,count=2000)
            require(getreg(UC_X86_REG_EIP)==end and getreg(UC_X86_REG_ESP)==sp+12 and getreg(UC_X86_REG_EAX)==STACK+100,'return')
            require(seen==order and get(STACK+20,'H')==(order or [0])[0],'cursor')
            best=min((n for n in order if not (n==11 and reserved)),key=lambda n:abs(col-40) if n==11 else 1,default=0)
            require(get(STACK+100)==0xcccc0000+best,'winner')
            rows.append([cursor,col,reserved,list(seen),get(STACK+100,'H')])
    return rows


if __name__=='__main__':
    sha,image=mapped_pe(sys.argv[1])
    print(json.dumps(dict(sha256=sha,scope='two synthetic +a0=1 candidates, staff service 0',cases=run(image))))
