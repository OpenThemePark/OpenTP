"""Game.exe 006b50f0 graphics transform for the first active airplane.
The movement states and model registry are controlled inputs. No callbacks
are replaced. Resolve the real render table via 004dc860 first."""
import hashlib
import struct
from native_path_search_x86_oracle import Native, EXE_SHA256, EXTRA, STACK, STOP
from unicorn.x86_const import UC_X86_REG_FPCW,UC_X86_REG_EIP,UC_X86_REG_ESP

def probe():
    native=Native()
    u=native.uc
    def put(p,*values):u.mem_write(p,struct.pack("<"+"I"*len(values),*(n&0xffffffff for n in values)))
    def raw(p,count=1):return struct.unpack("<"+"I"*count,u.mem_read(p,4*count))
    def floats(p,count=1):return struct.unpack("<"+"f"*count,u.mem_read(p,4*count))
    u.reg_write(UC_X86_REG_FPCW,0x027f)
    native.call(0x4dc860,4096)
    print(EXE_SHA256)
    print("sines",hashlib.sha256(u.mem_read(0xa4390c,4096*4)).hexdigest())
    owner,instance,wrap,desc,record=[EXTRA+0x2000*i for i in range(5)]
    u.mem_write(0xb8ec28,bytes(99*4))
    put(0xb8ec28,owner)
    put(owner+0xdc,3)
    put(owner+0x124,1)
    put(owner+0x11c,80)
    put(0xa327a4+80*4,instance)
    put(instance+8,wrap)
    put(wrap+4,desc)
    put(desc+0x78,record)
    print("order",u.mem_read(raw(0x9af908+14*4)[0],3))
    def sample(previous,current,ms):
        put(owner+0x60,*current)
        put(owner+0x78,*previous)
        alpha=struct.unpack('<I',struct.pack('<f',ms*floats(0x93f128)[0]))[0]
        sp=STACK+0x8000
        put(sp,STOP,alpha)
        u.reg_write(UC_X86_REG_ESP,sp)
        u.emu_start(0x6b50f0,0x6b5586,count=50000)
        assert u.reg_read(UC_X86_REG_EIP)==0x6b5586
        print(ms, floats(owner+0x90,6), "fresh",raw(owner+0x124)[0])
        print("matrix",[round(x,8) for x in floats(record+0x10,16)])
        print("bits",u.mem_read(record+0x10,64).hex())
    a=(241500,12900,79500,0,0,0)
    b=(241950,13040,78415,4090,60,3880)
    c=(240179,-1754,82300,234,3900,757)
    d=(-15201,17947,-838,2048,2400,4052)
    sample(c,a,10)
    sample(a,b,31)
    sample(b,c,62)
    sample(c,d,154)
    sample(d,b,0)
    put(owner+0x124,1)
    sample(a,c,62)
if __name__=="__main__":
    probe()
