"""Day message to history entry: synthetic counters and rates, native gain."""
import json, struct, sys
from unicorn import Uc, UC_ARCH_X86, UC_MODE_32, UC_HOOK_CODE
from unicorn.x86_const import UC_X86_REG_EAX, UC_X86_REG_ECX, UC_X86_REG_ESP, UC_X86_REG_EIP
from token45_reader_x86 import mapped_pe, BASE, STACK, require


def run(image):
    u=Uc(UC_ARCH_X86,UC_MODE_32)
    u.mem_map(BASE,(len(image)+4095)&~4095);u.mem_write(BASE,image)
    u.mem_map(STACK,65536);u.mem_map(0,4096)
    owner,sp,msg,stub=STACK,STACK+32768,STACK+8192,0x401000
    def put(a,n): u.mem_write(a,struct.pack('<I',n))
    def get(a): return struct.unpack('<I',u.mem_read(a,4))[0]
    put(msg,msg+16);put(msg+16,stub);put(sp+4,msg)
    put(0xa02260,100);put(owner+0x214,80);put(owner+0x244,1)
    seen=[]
    def hook(cpu,pc,size,data):
        if pc==stub:
            require(u.reg_read(UC_X86_REG_ECX)==msg,'message receiver')
            top=u.reg_read(UC_X86_REG_ESP);seen.append('day')
            u.reg_write(UC_X86_REG_EAX,11);u.reg_write(UC_X86_REG_ESP,top+4)
            u.reg_write(UC_X86_REG_EIP,get(top))
        elif pc in (0x628ca0,0x629650,0x62d1a0):
            require(u.reg_read(UC_X86_REG_ECX)==owner,'owner')
            seen.append(hex(pc))
            if pc==0x62d1a0: u.emu_stop()
    u.hook_add(UC_HOOK_CODE,hook)
    rows=[]
    rates={4:0xa0239c,5:0xa02384,6:0xa0235c,7:0xa023f4,8:0xa023b8,20:0xa02384}
    for i,addr in enumerate(sorted(set(rates.values()))): put(addr,8+i*4)
    for role,addr in rates.items():
        u.mem_write(owner+2,bytes([role]));rate=get(addr)
        samples=[([4 if k==i else 0 for k in range(7)],20,0) for i in range(7)]
        samples += [([1,1,1,0,0,1,0],20,3),([1,3,0,0,0,0,0],20,3),([4,0,0,0,0,0,0],98,0),([0,4,0,0,0,0,0],100,0),([1,31,0,0,0,0,0],20,64)]
        for counters,initial,bonus in samples:
            seen.clear();put(owner+0x210,initial);put(0xa02428+36,bonus)
            block=struct.pack('<7I',*counters);u.mem_write(owner+0x280,block)
            u.reg_write(UC_X86_REG_ECX,owner);u.reg_write(UC_X86_REG_ESP,sp)
            u.emu_start(0x6265c0,0,count=800)
            require(seen==['day','0x628ca0','0x629650','0x62d1a0'] and get(0)==0,'dispatch')
            fraction=(counters[0]+counters[5])/sum(counters)
            gain=int(rate*fraction)
            if gain: gain+=int(bonus*fraction)
            actual=get(owner+0x210)
            require(actual==min(99,initial+gain),f'gain {role} {counters} {actual} vs {initial+gain}')
            require(get(owner+0x214)==80 and u.mem_read(owner+0x280,28)==block,'wage or counters')
            rows.append([role,rate,bonus,counters,initial,actual])
    return rows


if __name__=='__main__':
    digest,image=mapped_pe(sys.argv[1])
    print(json.dumps(dict(sha256=digest,scope='synthetic day getter, counters, rates, cap 100, +26c zero; stop before history',cases=run(image))))
