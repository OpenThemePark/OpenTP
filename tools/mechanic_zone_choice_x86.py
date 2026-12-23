"""Two objects, native selection and patrol check; injected path response."""
import json, struct, sys
from unicorn import Uc, UC_ARCH_X86, UC_MODE_32, UC_HOOK_CODE
from unicorn.x86_const import UC_X86_REG_EAX, UC_X86_REG_ECX, UC_X86_REG_ESI, UC_X86_REG_EBX, UC_X86_REG_EIP, UC_X86_REG_ESP
from token45_reader_x86 import mapped_pe, BASE, STACK, require


def check_idle(cpu,owner,grid,sp,get,put,prior,pair=None):
    # Resume manually at mechanic state dispatch. No scheduler or time progression implied.
    end=0x401000
    seen=[]
    def monitor(u,pc,size,data):
        if pc==0x40a92f:
            top=u.reg_read(UC_X86_REG_ESP)
            u.reg_write(UC_X86_REG_EAX,1);u.reg_write(UC_X86_REG_ESP,top+4)
            u.reg_write(UC_X86_REG_EIP,get(top))
        elif pc==0x62ca51: seen.append(u.reg_read(UC_X86_REG_ECX))
        elif pc==0x62d810:
            require(u.reg_read(UC_X86_REG_ECX)==owner,'redispatch owner')
            u.emu_stop()
    cpu.hook_add(UC_HOOK_CODE,monitor)
    put(0xa02260,100)
    rows=[]
    levels=[(0,50),(25,37),(50,25),(75,12),(100,0)]
    if pair is not None:
        wage,experience=pair
        require((get(owner+0x214),get(owner+0x210))==pair,'constructor pair')
        levels=[(experience,dict(levels)[experience])]
    for value,delay in levels:
        if pair is None: put(owner+0x210,value)
        threshold=(1234 if prior else 0)+delay
        for tick in sorted({1234,threshold,threshold+1,max(0,threshold-1)}):
            put(grid+0x1eab40,tick);put(sp,owner);put(sp+4,end)
            cpu.reg_write(UC_X86_REG_ESI,owner);cpu.reg_write(UC_X86_REG_ESP,sp)
            seen.clear();cpu.emu_start(0x5da283,end,count=500)
            stop=cpu.reg_read(UC_X86_REG_EIP)
            require(seen==[threshold],f'threshold {seen} vs {threshold}')
            require(stop==(0x62d810 if tick>threshold else end),'strict dispatch')
            rows.append([value,tick,seen[0],stop==0x62d810])
    return rows


def run(image,cursor,reserved,mask,ok,moved=None,prior=None,retry=False,pair=None):
    cpu=Uc(UC_ARCH_X86,UC_MODE_32)
    cpu.mem_map(BASE,(len(image)+4095)&~4095)
    cpu.mem_write(BASE,image)
    cpu.mem_map(STACK,65536)
    owner,sp,ride,grid=STACK,STACK+32768,STACK+4096,0x5000000
    cpu.mem_map(grid,0x200000)
    def put(a,n,fmt='I'): cpu.mem_write(a,struct.pack('<'+fmt,n))
    def get(a,fmt='I'): return struct.unpack('<'+fmt,cpu.mem_read(a,struct.calcsize('<'+fmt)))[0]
    put(0xade6b0,grid);put(0xaa1484,grid);put(0xaa18b0+20*11,ride)
    put(owner,7,'H');put(owner+2,4,'B');put(ride+0x46,1547,'H')
    cpu.mem_write(owner+0x24c,struct.pack('<4I',3,7,9,12))
    manager,other=STACK+8192,STACK+12288
    put(grid+0x1eab4e,9,'H');put(grid+0x1eab88,11,'H')
    put(0xaa18b0+20*9,manager);put(0xaa18b0+20*7,owner);put(0xaa18b0+20*12,other)
    put(manager+20,cursor,'H');put(ride+20,12,'H');put(ride+0x72,reserved,'H')
    for a,i,x in [(owner,7,9),(ride,11,10),(other,12,8)]:
        put(a,i,'H');put(a+5,x,'B');put(a+7,12,'B')
        if a!=owner:
            put(a+0xa0,1);put(a+0x46,1537+x,'H')
    def cell(n): return grid+0x418+72*n
    for n in (1545,1546,1547,1548):
        put(cell(n),n,'H');put(cell(n)+8,1)
    put(cell(1547)+13,mask,'B');put(0xb1a94c,0,'B')
    cpu.mem_map(0,4096)
    if pair is not None:
        put(sp+0x28,pair[0]);put(sp+0x2c,pair[1]);put(sp+0x34,0)
        cpu.reg_write(UC_X86_REG_ESI,owner);cpu.reg_write(UC_X86_REG_ESP,sp)
        cpu.emu_start(0x6261c0,0x6261ec,count=16)
        require(cpu.reg_read(UC_X86_REG_EIP)==0x6261ec,'constructor slice')
    for start,length in [(0x5d9690,25),(0x5d9810,25)]:
        cpu.reg_write(UC_X86_REG_ESP,sp)
        cpu.emu_start(start,start+length,count=10)
        require(cpu.reg_read(UC_X86_REG_EIP)==start+length,'vector init')
    cpu.reg_write(UC_X86_REG_ECX,owner);cpu.reg_write(UC_X86_REG_ESP,sp)
    winner=12 if reserved or cursor==11 else 11
    gate=winner==12 or mask==4
    if prior is not None:
        put(owner+0x14,STACK+16384);put(owner+0x1b4,prior)
        put(owner+0x23c,777);put(grid+0x1eab40,1234);put(owner+0x20,99)
        put(owner+0xd6,0xdead,'H');put(0xa02294,0);put(owner+0x238,50.0,'f')
    events=[]
    def hook(u,pc,size,data):
        top=u.reg_read(UC_X86_REG_ESP)
        def finish(result,clean=0):
            u.reg_write(UC_X86_REG_EAX,result)
            u.reg_write(UC_X86_REG_ESP,top+4+clean)
            u.reg_write(UC_X86_REG_EIP,get(top))
        if pc in (0x62bba0,0x62b3b0): finish(0)
        elif pc==0x5daad0:
            require(get(top+8,'H')==7,'mechanic id')
            require(u.reg_read(UC_X86_REG_ECX)==manager,'manager')
            events.append('select')
        elif pc==0x62b7d0:
            require(u.reg_read(UC_X86_REG_ECX)==owner and get(top+4)==1,'staff')
            events.append(get(u.reg_read(UC_X86_REG_ESI),'H'));finish(0,4)
        elif pc==0x62c6b0:
            require(get(top+4)==(ride if winner==11 else other) and get(owner+0x5d8,'H')==winner,'selected')
            events.append('zone')
        elif pc==0x67f5b0:
            events.append((u.reg_read(UC_X86_REG_ECX)-cell(0))//72)
        elif pc==0x403e45:
            events.append(hex(get(top+8)));finish(0)
        elif pc==0x62eac0:
            require(get(top+4,'H')==(1547 if winner==11 else 1545),'original tile')
            events.append('path');finish(int(ok),4)
        elif moved is not None and pc==0x609f70:
            require(u.reg_read(UC_X86_REG_ECX)==owner,'move owner')
            events.append('random');finish(int(moved))
        elif moved is not None and pc==0x628180:
            require(u.reg_read(UC_X86_REG_ECX)==owner,'state owner')
            events.extend(['state',get(top+4)])
            if prior is None: finish(0,4)
        elif pc==0x5da480 or pc==(0x5da537 if moved is None else 0x62d85d): u.emu_stop()
    cpu.hook_add(UC_HOOK_CODE,hook)
    cpu.emu_start(0x62d810,0,count=5000)
    expected=['select']+([12,11] if cursor else [11,12])+['zone']
    if winner==11: expected.append(1546 if mask==4 else 1548)
    if gate: expected+=['0x9ce834','path']+([] if ok else ['0x9ce804'])
    if moved is not None:
        expected+=['random']+([] if moved else ['0x9ce7cc'])+['state',int(moved)]
        require(events==expected,'fallback order')
        require(cpu.reg_read(UC_X86_REG_EIP)==0x62d85d and get(owner+0x5d8,'H')==winner,'target after return')
        row=dict(cursor=cursor,mask=mask,moved=moved,events=events,target=get(owner+0x5d8,'H'))
        if prior is not None:
            actual=[get(owner+0x1b4),get(owner+0x20),get(owner+0x23c),get(owner+0xd6,'H')]
            want=[1,15,777,0xdead] if moved else [0,3,1234 if prior==1 else 0,get(0x9cfb20,'H')]
            require(actual==want,f'state fields {actual} vs {want}')
            require(get(0)==0,'FS chain')
            row.update(prior=prior,fields=actual)
        if retry:
            row['checks']=check_idle(cpu,owner,grid,sp,get,put,prior,pair)
        if pair is not None: row['pay_xp']=[get(owner+0x214),get(owner+0x210)]
        return row
    require(events==expected,f'event order {events} vs {expected}')
    require(cpu.reg_read(UC_X86_REG_EIP)==(0x5da480 if gate and ok else 0x5da537),'exit')
    return dict(cursor=cursor,reserved=reserved,mask=mask,ok=ok,events=events,selected=get(owner+0x5d8,'H'))


if __name__=='__main__':
    digest,image=mapped_pe(sys.argv[1])
    if '--ratio' in sys.argv:
        print(json.dumps(dict(sha256=digest,scope='retry fixture plus constructor stores only; synthetic wage/experience, cap 100, RNG 1',
            cases=[run(image,0,0,64,False,moved=False,prior=1,retry=True,pair=(pay,xp)) for pay in (20,80) for xp in (0,25,50,75,100)])))
        sys.exit(0)
    if '--retry' in sys.argv:
        print(json.dumps(dict(sha256=digest,scope='state fixture, isolated idle suffix calls, RNG=1, synthetic ratio, stop at work entry',
            cases=[run(image,0,0,64,False,moved=False,prior=prior,retry=True) for prior in (0,1)])))
        sys.exit(0)
    if '--state' in sys.argv:
        print(json.dumps(dict(sha256=digest,scope='native state, +14 nonnull, threshold zero; fatigue, staff, diagnostic, path and random movement injected',
            cases=[run(image,c,b,m,False,moved,prior) for c,b,m in [(0,0,64),(11,0,64),(0,0,4)] for moved in (False,True) for prior in (0,1)])))
        sys.exit(0)
    if '--fallback' in sys.argv:
        print(json.dumps(dict(sha256=digest,simulated='same objects; fatigue, staff, diagnostic, path, random movement response and state application injected',
            cases=[run(image,c,b,m,False,moved) for c,b,m in [(0,0,64),(11,0,64),(0,0,4)] for moved in (False,True)])))
        sys.exit(0)
    print(json.dumps(dict(sha256=digest,simulated='synthetic +a0=1 pair, fatigue, staff service, diagnostic, path; stop before failure handling or repair',
        cases=[run(image,c,b,m,p) for c,b,m in [(0,0,64),(11,0,64),(0,7,64),(0,0,4)] for p in (False,True)])))
