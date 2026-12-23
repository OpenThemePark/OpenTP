"""Run the native SAM schema constructor through binding, before defaults or file I/O."""
import json, struct, sys
from unicorn import Uc, UC_ARCH_X86, UC_MODE_32, UC_HOOK_CODE
from unicorn.x86_const import UC_X86_REG_EAX, UC_X86_REG_ECX, UC_X86_REG_EIP, UC_X86_REG_ESP
from token45_reader_x86 import mapped_pe, BASE, STACK, require


def run(image,arena):
    u=Uc(UC_ARCH_X86,UC_MODE_32)
    u.mem_map(BASE,(len(image)+4095)&~4095);u.mem_write(BASE,image)
    u.mem_map(STACK,65536);u.mem_map(arena,8192);u.mem_write(arena,b'\xa5'*8192)
    def get(a): return struct.unpack('<I',u.mem_read(a,4))[0]
    allocations=[];visits=[]
    def hook(cpu,pc,size,data):
        top=u.reg_read(UC_X86_REG_ESP)
        if pc==0x7cbb70:
            require(get(top)==0x418f9a and get(top+4)==588*12,'allocation')
            allocations.append(get(top+4))
            u.reg_write(UC_X86_REG_EAX,arena);u.reg_write(UC_X86_REG_ESP,top+4)
            u.reg_write(UC_X86_REG_EIP,get(top))
        elif pc==0x41b350:
            require(u.reg_read(UC_X86_REG_ECX)==0xa01a60,'schema owner')
            visits.append(get(top+4))
    u.hook_add(UC_HOOK_CODE,hook)
    u.reg_write(UC_X86_REG_ESP,STACK+32768)
    u.emu_start(0x41b320,0x419108,count=150000)
    require(u.reg_read(UC_X86_REG_EIP)==0x419108 and allocations==[7056],'binding end')
    require(get(0xa01a60)==0x93a048 and get(0xa01a64)==arena,'table')
    require(visits[:589]==list(range(589)) and 199 in visits[589:],'descriptor visits')
    rows=[]
    for i in range(196,223):
        d=0x9966c0+60*i
        name=bytes(u.mem_read(d+4,36)).split(b'\0')[0].decode('ascii')
        target=get(arena+i*12)
        require(target==(0xa02254+4*(i-196) if i<222 else 0),'slot sequence')
        rows.append([i,name,hex(target)])
    require(rows[3]==[199,'MaxExperience','0xa02260'] and rows[-1][1]=='AllStaffConstants',str(rows[3]))
    return rows


if __name__=='__main__':
    sha,image=mapped_pe(sys.argv[1])
    rows=run(image,0x5000000)
    require(rows==run(image,0x5100000),'arena-dependent binding')
    print(json.dumps(dict(sha256=sha,scope='native bindings, CRT allocation injected; stop before 00419108, no parsing',bindings=rows)))
