"""Exercise the native selection/cleanup logic; allocation, constructors, virtual services injected."""
import json,struct,sys
from unicorn import Uc,UC_ARCH_X86,UC_MODE_32,UC_HOOK_CODE
from unicorn.x86_const import UC_X86_REG_EAX as AX,UC_X86_REG_ECX as CX,UC_X86_REG_ESP as SP,UC_X86_REG_EIP as IP
from token45_reader_x86 import mapped_pe,BASE,STACK,require

def run(image,x,y):
    u=Uc(UC_ARCH_X86,UC_MODE_32);u.mem_map(0,4096);u.mem_map(BASE,(len(image)+4095)&~4095);u.mem_write(BASE,image);u.mem_map(STACK,65536)
    sp,end,out,slot=STACK+60000,0x401000,STACK,STACK+4
    def get(a):return int.from_bytes(u.mem_read(a,4),'little')
    def put(a,v):u.mem_write(a,struct.pack('<I',v&0xffffffff))
    put(0,123);put(out,42);u.mem_write(sp,struct.pack('<5I',end,out,slot,77,88));u.reg_write(SP,sp);u.reg_write(CX,STACK+32)
    require(get(0x950500)==0x8bbae0 and get(0x950318)==0x8babf0,"init slots")
    tables=[0x9504e8,0x950300];obs=[];alloc=[];clean=[]
    def hook(cpu,a,size,data):
        s=u.reg_read(SP);c=u.reg_read(CX);arg=get(s+4);n=0
        if a==0x86fed9:
            alloc.append(arg);v=STACK+256*len(alloc)
        elif a in (0x8bba70,0x8ba8d0):
            v=c;put(c,tables[int(a==0x8ba8d0)]);n=4 if a==0x8bba70 else 0
        elif a in (0x8bbae0,0x8babf0):
            j=int(a==0x8babf0);require(get(slot)==c and get(s+8)==77,'receiver');obs.append(j);put(arg,[x,y][j]);v=arg;n=8
        elif a in {get(t+k) for t in tables for k in (0,28)}:
            require(get(slot)==c,'cleanup');n=4 if a==get(get(c)) else 0;clean.append((c-STACK,n));v=0
        elif 0x8ac400<=a<0x8ac542:return
        else:raise RuntimeError(hex(a))
        u.reg_write(AX,v);u.reg_write(IP,get(s));u.reg_write(SP,s+4+n)
    u.hook_add(UC_HOOK_CODE,hook);u.emu_start(0x8ac400,end,count=500)
    winner=1 if x>=0 else 2 if y>=0 else 0
    require(obs==([0] if x>=0 else [0,1]) and alloc==[80,40][:len(obs)],'order')
    require(clean==[(j*256,n) for j in range(1,len(obs)+1) if j!=winner for n in (0,4)],'cleanup')
    require(get(slot)==(STACK+256*winner if winner else 0) and get(out)==(0 if winner else 0xffffffff),'result')
    require(u.reg_read(IP)==end and u.reg_read(SP)==sp+20 and u.reg_read(AX)==out and get(0)==123,'ABI')
    return [x,y if x<0 else None,winner]

if __name__=='__main__':
    sha,image=mapped_pe(sys.argv[1]);print(json.dumps(dict(sha=sha,scope=__doc__,cases=[run(image,x,y) for x in (0,1,-1,-2147483648) for y in ((0,) if x>=0 else (0,1,-1,-2147483648))])))
