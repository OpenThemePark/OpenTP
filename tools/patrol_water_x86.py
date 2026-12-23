"""Resume the reserved plant on the same memory; inject separate gardener ticks, not movement."""
import json, struct, sys
from unittest.mock import patch
from unicorn import Uc, UC_HOOK_CODE
from unicorn.x86_const import UC_X86_REG_EAX, UC_X86_REG_ECX, UC_X86_REG_EIP, UC_X86_REG_ESP
from token45_reader_x86 import STACK, mapped_pe, require
import patrol_gardener_x86 as pick


def run(image, inside, lost):
    instances=[]
    def factory(*args):
        instances.append(Uc(*args))
        return instances[-1]
    with patch.object(pick,'Uc',factory):
        row=pick.run(image,True,inside,True)
    u,=instances
    g,p,clock,sp,end=STACK,STACK+4096,0x5000000+0x1eab40,STACK+60000,0x401000
    def get(a,f='I'): return struct.unpack('<'+f,u.mem_read(a,struct.calcsize('<'+f)))[0]
    def snapshot(): return [get(g+0x1b4),get(g+0x20),get(g+0x5d4),get(p+0x54,'f'),get(p+0x72,'H'),get(p+0x78)]
    require(get(p+0x72,'H')==7 and get(g+0x5d8,'H')==11,'reservation')
    if lost: u.mem_write(p+0x72,b'\0\0')
    visits=[]
    def hook(cpu,pc,size,data):
        top=u.reg_read(UC_X86_REG_ESP)
        def finish(result=0,n=0):
            u.reg_write(UC_X86_REG_EAX,result)
            u.reg_write(UC_X86_REG_ESP,top+4+n)
            u.reg_write(UC_X86_REG_EIP,get(top))
        if pc in (0x60b440,0x62b4d0,0x609e60,0x6b0740,0x6b0780): finish()
        elif pc==0x62e4c0: finish(5)
        elif pc==0x636d10:
            require(get(top+4)==4 and struct.unpack('<4I',u.mem_read(get(top+8),16))==(44,45,46,47),'service list')
            finish(0,12)
        elif pc==0x5e31b0:
            require(u.reg_read(UC_X86_REG_ECX)==p,'plant')
            visits.append(get(clock))
        elif pc==0x628180:
            require(get(top+4)==0 and u.reg_read(UC_X86_REG_ECX)==g,'reset request')
            u.emu_stop()
    u.hook_add(UC_HOOK_CODE,hook)
    states=[]
    for tick in ([1235] if lost else [1235,1240,1241]):
        u.mem_write(clock,struct.pack('<I',tick))
        u.mem_write(sp,struct.pack('<I',end))
        u.reg_write(UC_X86_REG_ECX,g);u.reg_write(UC_X86_REG_ESP,sp)
        u.emu_start(0x5d2a60,end,count=1000)
        stop=lost or tick==1241
        require(u.reg_read(UC_X86_REG_EIP)==(0x628180 if stop else end),'tick exit')
        require(u.reg_read(UC_X86_REG_ESP)==(sp-28 if lost else sp-12 if stop else sp+4),'stack')
        states.append(snapshot())
    waiting=[32,25,1235,0.0,7,1]
    require(states==([[31,15,0,0.0,0,1]] if lost else [waiting,waiting,[32,3,1235,100.0,0,0]]),'states')
    require(visits==([] if lost else [1241]),'completion')
    return dict(tile=row['tile'],lost=lost,states=states,completion=visits)


if __name__=='__main__':
    digest,image=mapped_pe(sys.argv[1])
    print(json.dumps(dict(sha256=digest,scope='pick fixture + injected dispatches; movement status 0, duration 5, maintenance and plant services simulated; stop at reset request',cases=[run(image,i,l) for i in (False,True) for l in (False,True)])))
