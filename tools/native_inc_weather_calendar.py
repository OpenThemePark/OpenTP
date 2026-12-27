"""Inc weather. Run the original descriptor generator and clock reads, no game startup.
The supplied callbacks are FileTimeToSystemTime, CRT rand() and SAM heap storage. Test parameters
are controlled (100% chance to identify the four slots), not the outdoor SAM probabilities.
"""
import argparse
import datetime as dt
import hashlib
import json
import struct
from pathlib import Path
from unicorn import Uc, UC_ARCH_X86, UC_MODE_32, UC_HOOK_CODE
from unicorn.x86_const import UC_X86_REG_FPCW, UC_X86_REG_ESI, UC_X86_REG_EIP, UC_X86_REG_ESP, UC_X86_REG_EAX, UC_X86_REG_ECX

EXE = '6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7'
BASE, PARK, STACK = 0x400000, 0x1000000, 0x1300000
END, FT, SLOT = 0x1400000, 0x1401000, 0x1402000
YEAR = 365 * 86400
def run(path):
    raw = path.read_bytes()
    if hashlib.sha256(raw).hexdigest() != EXE:
        raise ValueError('Unexpected Game.exe')
    u = Uc(UC_ARCH_X86,UC_MODE_32)
    u.mem_map(BASE,0x1100000)
    u.reg_write(UC_X86_REG_FPCW,0x037f)
    u.mem_write(BASE,raw)
    def write(p,*values): u.mem_write(p,struct.pack('<%dI' % len(values), *values))
    def get(p): return struct.unpack('<I',u.mem_read(p,4))[0]
    def invoke(pc, obj, *params):
        write(STACK, END, *params)
        u.reg_write(UC_X86_REG_ESP,STACK)
        u.reg_write(UC_X86_REG_ECX,obj)
        u.emu_start(pc,END,count=1500000)
        assert u.reg_read(UC_X86_REG_EIP)==END
        return u.reg_read(UC_X86_REG_EAX)
    draws = []
    def hook(uc, pc, size, data):
        sp = uc.reg_read(UC_X86_REG_ESP)
        if pc == FT:
            ticks = struct.unpack('<Q',uc.mem_read(get(sp+4),8))[0]
            t = dt.datetime(1601,1,1) + dt.timedelta(seconds=ticks//10_000_000)
            uc.mem_write(get(sp+8),struct.pack('<8H',t.year,t.month,t.isoweekday()%7,t.day,t.hour,t.minute,t.second,0))
            value,n=1,8
        else:
            assert pc==0x870d38
            value,n=draws.pop(0),0
        uc.reg_write(UC_X86_REG_EAX,value)
        uc.reg_write(UC_X86_REG_ESP,sp+n+4)
        uc.reg_write(UC_X86_REG_EIP,get(sp))
    write(0xc68ea0,FT)
    for address in [FT,0x870d38]:
        u.hook_add(UC_HOOK_CODE,hook,begin=address,end=address)
    write(0xaa1484,PARK)
    write(0xade6b0,PARK)
    clock = PARK + 0x428
    u.mem_write(clock,struct.pack('<Q',125911584000000000))
    write(clock+0x1c,15000)
    write(0xa02504,95,40,100,95,0,20,0,40,0,15)
    # SAM schema built by the original constructor 0041b320, then the original
    # parser on the real shipped weather and arrival lines, without unrelated data.
    # Only the allocator target is replaced by a pointer to a private 64 KiB arena.
    write(0xa01a60,0x93a048)
    u.mem_write(0x7cbb70,bytes.fromhex('b8 00 00 10 01 c3'))
    def consume(file,first):
        keys = (b'Seasons[',b'Weather.',b'WeatherEffects.',b'Arrival.')
        selected = [line for line in file.read_bytes().splitlines() if line.startswith(keys)]
        assert selected
        u.mem_write(0x1250000,b'Standard.sam\0')
        u.mem_write(0x1260000,b'\r\n'.join(selected)+b'\r\n\0')
        assert invoke(0x419cd0,0xa01a60,0x1250000,0x1260000,int(not first))==1
    parks={}
    for name in ['science','water','arabian']:
        invoke(0x418f60,0xa01a60)
        levels=path.parent/'Data'/'levels'
        consume(levels/'Standard.sam',True)
        consume(levels/name/'Standard.sam',False)
        seasons=struct.unpack('<20i',u.mem_read(0xa024a0,80))
        assert seasons[16:]==(4,0,1,3 if name=='science' else 1)
        percent=struct.unpack('<4i',u.mem_read(0xa02244,16))
        assert percent==(90,80,75,120)
        counts = []
        for kind in range(5):
            # 005bcdde takes EAX=weather, ESI=park score, and the divisor at ESP+0xc.
            write(SLOT+0x70,kind)
            write(STACK+0xc,25,0x42c80000)
            u.reg_write(UC_X86_REG_ESP,STACK)
            u.reg_write(UC_X86_REG_EAX,SLOT)
            u.reg_write(UC_X86_REG_ESI,480)
            u.emu_start(0x5bcdde,0x5bce35,count=200)
            assert u.reg_read(UC_X86_REG_EIP)==0x5bce35
            counts.append(u.reg_read(UC_X86_REG_EAX))
        assert counts==[19,23,17,15,14], counts
        parks[name]=dict(seasons=seasons[:16],december=seasons[16:],percent=percent,score480_counts=counts)
    result=[]
    for year in range(2000,2004):
        for month in range(1,13):
            turn = ((dt.date(year,month,1)-dt.date(2000,1,1)).days*86400+3749)//3750
            elapsed = turn*3750//YEAR
            write(PARK+0x1eab40,turn)
            assert invoke(0x608dc0,clock)==elapsed
            write(SLOT,0)
            invoke(0x6089c0,clock,SLOT+16,0,SLOT,0,0,0,0,0,0)
            assert get(SLOT)==month
            # Generator integration with actual clock and deterministic draws.
            write(0xa024a0,*([0]*20))
            write(0xa024ec,1)
            if month in (2,5,8,11):
                write(0xa024a0 + ((month%12+1)//3)*16 + [2,5,8,11].index(month)*4,100)
            gate=get(0xa024ec)
            draws[:]=[0,7]
            invoke(0x642770,SLOT+64,SLOT)
            m,w,q,n,p=struct.unpack('<4IB',u.mem_read(SLOT,17))
            expected=(month%12+1)%3 or 3
            assert (m,n,p)==(month+1,expected,1)
            # At the last boundary the fourth slot also supplies the gate.
            assert w==(1+month//3 if month in (2,5,8,11) and elapsed>=gate else 0)
            assert len(draws)==int(w==0)
            if month in (2,5,8,11):
                result.append(dict(turn=turn,year=year,month=month,elapsed=elapsed,gate=gate,scheduled=m,kind=w,value=q,duration=n))
    return dict(exe_sha256=EXE,months_verified=48,shipped=parks,controlled_slots=result)
if __name__=='__main__':
    args=argparse.ArgumentParser(description=__doc__)
    args.add_argument('--exe',type=Path,default=Path('OGData/Game.exe'))
    args.add_argument('--out',type=Path)
    opt=args.parse_args()
    evidence=json.dumps(run(opt.exe),indent=2)+'\n'
    if opt.out: opt.out.write_text(evidence)
    else: print(evidence,end='')
