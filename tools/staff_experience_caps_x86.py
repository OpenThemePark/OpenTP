"""Compare state-8 training with the 629731 gain suffix. No real-time scheduler."""
import json, struct, sys
from unicorn import Uc, UC_ARCH_X86, UC_MODE_32, UC_HOOK_CODE
from unicorn.x86_const import UC_X86_REG_EAX, UC_X86_REG_ECX, UC_X86_REG_ESI, UC_X86_REG_ESP, UC_X86_REG_EIP
from token45_reader_x86 import mapped_pe, BASE, STACK, require


def run(image):
    u=Uc(UC_ARCH_X86,UC_MODE_32)
    u.mem_map(BASE,(len(image)+4095)&~4095);u.mem_write(BASE,image)
    u.mem_map(STACK,65536)
    owner,sp,end=STACK,STACK+32768,0x401000
    def put(a,n): u.mem_write(a,struct.pack('<I',n))
    def get(a): return struct.unpack('<I',u.mem_read(a,4))[0]
    seen=[]
    def hook(cpu,pc,size,data):
        if pc==0x62aa50: seen.append('training')
        elif pc==0x62aaa7:
            # Skip notification and 0062ab90; restore pre-argument stack.
            require(u.reg_read(UC_X86_REG_ESP)==sp-76,'message stack')
            seen.append('skip');u.reg_write(UC_X86_REG_ESP,sp-52);u.reg_write(UC_X86_REG_EIP,0x62aad4)
        elif pc==0x62ab36:
            seen.append('skip service');u.reg_write(UC_X86_REG_EIP,0x62ab3b)
        elif pc==0x62d810:
            require(u.reg_read(UC_X86_REG_ECX)==owner,'owner')
            seen.append('work');u.emu_stop()
    u.hook_add(UC_HOOK_CODE,hook)
    put(0xa02260,100);put(0xa022b4,1);put(0xa022b8,10);put(0xa022ac,5)
    rows=[]
    for initial in (45,94,95,96,100):
        for mode in ('gain','incomplete','complete','bonus'):
            seen.clear();put(owner+0x210,initial);put(owner+0x214,80);put(owner+0x1b4,8)
            put(owner+0x218,2);put(owner+0x220,17);put(owner+0x224,8 if mode=='incomplete' else 9)
            put(owner+0x234,0);put(owner+0x244,1);put(0xa0242c+36,25 if mode=='bonus' else 0)
            put(sp,end);u.reg_write(UC_X86_REG_ESP,sp);u.reg_write(UC_X86_REG_ECX,owner)
            if mode=='gain':
                u.reg_write(UC_X86_REG_ESI,owner);u.reg_write(UC_X86_REG_EAX,5);u.reg_write(UC_X86_REG_ESP,sp-28)
                u.emu_start(0x629731,end,count=100)
                expected=min(initial+5,99);events=[]
            else:
                u.emu_start(0x6287a0,end,count=300)
                events=['training'];expected=initial
                if mode!='incomplete':
                    events+=['skip','skip service','work']
                    expected=min(100,(initial+5)*(125 if mode=='bonus' else 100)//100)
                    require([get(owner+i) for i in (0x218,0x220,0x224,0x234)]==[17,0,0,0x42c80000],'completion')
                else: require([get(owner+i) for i in (0x218,0x220,0x224,0x234)]==[2,17,9,0],'pending')
            require(seen==events and u.reg_read(UC_X86_REG_EIP)==(0x62d810 if 'work' in events else end),'route')
            require(get(owner+0x210)==expected and get(owner+0x214)==80,'cap or wage')
            rows.append([initial,mode,get(owner+0x210),get(owner+0x214),list(seen)])
    return rows


if __name__=='__main__':
    digest,image=mapped_pe(sys.argv[1])
    print(json.dumps(dict(sha256=digest,scope='synthetic cap 100, gain 5; skips 62aaa7..62aad4 and 62ab36 call; stops before work',cases=run(image))))
