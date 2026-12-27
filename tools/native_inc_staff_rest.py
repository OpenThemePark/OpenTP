#!/usr/bin/env python3
"""Inc. Run room selection and states 2, 3 and 35 on the original PE.

The employee's room list, door positions, walk result and RSE variable 0
are controlled inputs. Logging, thought bubbles and state requests are
intercepted. The selector, counters, thresholds and ParkMap RNG are native.
"""
from native_inc_staff_condition import uc, put, get, setup, execute, person, EXE_SHA256, SI, AX, SP, IP, STOP
from native_path_search_x86_oracle import EXTRA
from unicorn import UC_HOOK_CODE
from unicorn.x86_const import UC_X86_REG_EBX as BX
from collections import Counter
import struct

# Numeric entrance shapes in clockwise order. 005db505 sets the rotated entry tile.
assert get(0x98e00c, '12I') == (56, 9, 1, 54, 9, 4, 50, 9, 16, 52, 9, 64)
counts = Counter()
park = EXTRA
put(0xade6b0, 'I', park)
uc.mem_map(0, 0x1000)
# 00418f60 and 00419cd0 parse the original staff keys; private allocator arena.
from native_inc_staff_condition import base, sp, CX, CW
put(0xa01a60,'I',0x93a048)
uc.mem_write(0x7cbb70,b'\xb8'+struct.pack('<I',person+0x100000)+b'\xc3')
def invoke(pc,*args):
    put(sp,'I'*(1+len(args)),STOP,*args)
    uc.reg_write(SP,sp)
    uc.reg_write(CX,0xa01a60)
    uc.reg_write(CW,0x37f)
    uc.emu_start(pc,STOP,count=10000000)
    assert uc.reg_read(IP)==STOP,hex(uc.reg_read(IP))
    return uc.reg_read(AX)
invoke(0x418f60)
keys=(b'AllStaffConstants.', b'StaffAgencies[')
rows=[r for r in (base/'Standard.sam').read_bytes().splitlines() if r.startswith(keys)]
uc.mem_write(person+0x180000,b'Standard.sam\0')
uc.mem_write(person+0x190000,b'\r\n'.join(rows)+b'\r\n\0')
assert invoke(0x419cd0,person+0x180000,person+0x190000,0)==1
assert get(0xa02294,'3I')==(50,10,10),get(0xa02294,'3I')
assert get(0xa02254, 'III') == (1, 2, 2) and get(0xa0229c)==(10,)

def hook(u, pc, length, opaque):
    global occupancy
    def pop(value, size=0):
        sp=u.reg_read(SP)
        u.reg_write(AX,value)
        u.reg_write(IP,get(sp)[0])
        u.reg_write(SP,sp+4+size)
    def arg(k):
        return get(u.reg_read(SP)+4*k)[0]
    if pc == 0x62bbad: # Start after the unrelated strike check.
        u.reg_write(IP,0x62bc88)
    elif pc in (0x4d15a0,0x4d15c0,0x5e5da0): pop(0)
    elif pc == 0x638960: pop(0,8)
    elif pc == 0x60b440: pop(walk)
    elif pc == 0x62eb10:
        routes.append((arg(1)&65535,arg(2)&65535))
        pop(reachable,8)
    elif pc == 0x628180:
        requests.append(arg(1))
        put(person+0x1b4,'I',arg(1))
        pop(0,4)
    elif pc == 0x6b0740: pop(0x777)
    elif pc == 0x6b0c90:
        assert arg(1)==0x777 and arg(2)==0
        pop(occupancy)
    elif pc == 0x6b0780:
        assert arg(1)==0x777 and arg(2)==0
        occupancy=arg(3)
        pop(0)
    elif pc in (0x629f6f,0x62be2b,0x62bd8d,0x62a34d,0x628a60,0x628ad3):
        cut.append(pc)
        u.reg_write(IP,STOP)
    else: raise AssertionError(hex(pc))

for pc in (0x62bbad,0x4d15a0,0x4d15c0,0x5e5da0,0x638960,0x60b440,0x62eb10,0x628180,0x6b0740,0x6b0c90,0x6b0780,
           0x629f6f,0x62be2b,0x62bd8d,0x62a34d,0x628a60,0x628ad3):
    uc.hook_add(UC_HOOK_CODE,hook,begin=pc,end=pc)

def reset(e=1.5, state=0, seed=18, rooms=((14,10,2,1),)):
    global occupancy,reachable,walk,cut,routes,requests
    setup(7,20000,0,50,45,20,e)
    occupancy,reachable,walk=0,1,0
    cut,routes,requests=[],[],[]
    put(person+5,'BxB',10,10)
    put(person+0x1b4,'I',state)
    put(person+0x248,'H',1 if state in (2,3,35) else 0)
    put(park+0x1eab3c,'I',seed)
    put(park+0x1eab88,'H',int(bool(rooms)))
    for i,(x,y,flag,valid) in enumerate(rooms,1):
        p=person+0x1000*i
        put(0xaa18b0+20*i,'I',p)
        put(p+5,'BxB',x,y)
        put(p+0x14,'H',i+1 if i<len(rooms) else 0)
        put(p+0x42,'B',flag)
        put(p+0x46,'H',x+2+128*y)
        put(p+0x7c,'I',valid)

def state(): return get(person+0x1b4)[0]
def energy(): return get(person+0x238,'f')[0]
def happy(): return get(person+0x230,'f')[0]
def rng(): return get(park+0x1eab3c)[0]
def next_seed(seed):
    p=(seed*1664525+1013904223)&0xffffffff
    return ((p>>13)|(p<<19)) & 0xffffffff

def main():
    global occupancy,reachable,walk
    for e in (49.999,50,51):
        for x,y in ((13,10),(13,11),(13,12),(14,10)):
            reset(e,rooms=((x,y,2,1),))
            actual=execute(0x62d650)&255
            assert actual == int(int(e)<50 and (x-10)**2+(y-10)**2<=10), (e,x,y,actual)
            assert len(routes)==actual
            counts['slacking']+=1
    for e in (0,.999,1,1.999,2,100):
        reset(e)
        execute(0x62bba0)
        assert state()==(2 if e<2 else 0) and routes==([(0xf80,0xa80)] if e<2 else [])
        assert rng()==18
        counts['gate']+=1
    for rooms,expected in [(((10,15,2,1),(13,13,2,1)),2),
                           (((10,15,2,1),(13,14,2,1)),1),
                           (((11,10,0,1),(12,10,2,0),(13,10,6,1)),3)]:
        reset(rooms=rooms)
        execute(0x62bba0)
        assert get(person+0x248,'H')==(expected,) and state()==2 and len(routes)==1
        counts['nearest']+=1
    for seed in range(32):
        for blocked in (False,True):
            reset(seed=seed,rooms=((11,10,2,1),(12,10,2,1)) if blocked else ())
            reachable=0
            execute(0x62bba0)
            assert len(routes)==int(blocked) and rng()==next_seed(seed) and happy()==(43 if rng()&15==0 else 45)
            counts['no_room']+=1
    for result in (0,1,2):
        for n in (0,9,10,11):
            reset(state=2)
            occupancy,walk=n,result
            execute(0x629ef0)
            assert state()==({1:2,2:0}.get(result,3 if n<10 else 35))
            assert occupancy==n+int(result==0 and n<10)
            assert happy()==(43 if result==2 else 45) and energy()==1.5 and rng()==18
            counts['arrival']+=1
    for result in (0,1,2):
        for n in (9,10):
            for seed in range(32):
                reset(state=35,seed=seed)
                occupancy,walk=n,result
                execute(0x62ca90)
                r=next_seed(seed)
                if n==10 and result!=1:
                    r2=next_seed(r)
                    assert routes==[(0xa00+(r&255 if r<0x80000000 else -r&255),
                                     0xa00+(r2&255 if r2<0x80000000 else -r2&255))]
                    r=next_seed(r2)
                assert rng()==r and happy()==(43 if r&15==0 else 45)
                assert state()==(2 if n<10 else 35) and occupancy==n
                counts['waiting']+=1
    reset(state=35,rooms=())
    execute(0x62ca90)
    assert state()==0 and rng()==18
    for e in (1,1.999,2,2.125,100):
        reset(e,state=24)
        execute(0x6287a0)
        assert cut==([0x628a60] if int(energy())<=1 else [0x628ad3])
        counts['lab']+=1
    for tier in range(4):
        reset(state=3)
        put(person+0x244,'I',tier)
        occupancy=4
        turns=0
        while not cut:
            execute(0x62a1c0)
            turns+=1
            assert turns<600 and bool(cut)==(int(energy())==100)
        uc.reg_write(SI,person)
        uc.reg_write(BX,0)
        execute(0x62c2c9,0x62c31a)
        assert occupancy==3 and get(person+0x248,'H')==(0,)
        print('tier',tier,'turns',turns,'happiness, motivation, energy',get(person+0x230,'3f'))
        counts['leave']+=1
    print(EXE_SHA256,dict(counts))
if __name__=='__main__':main()
