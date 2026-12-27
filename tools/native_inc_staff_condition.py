#!/usr/bin/env python3
"""Inc employee condition. Run with tools/native_path_search_x86_oracle.py available.

Use the real Inc SAM constants and original x86 instructions. The roster,
experience, money and state are inputs. Stop before dispatching actions that
need the playable park (strike, find room and leave rest). No random stubs.
"""
import math
import re
import struct
from collections import Counter
from native_path_search_x86_oracle import Native, ROOT, STACK, TILES, STOP, EXE_SHA256
from unicorn.x86_const import (UC_X86_REG_ECX as CX, UC_X86_REG_ESI as SI, UC_X86_REG_EDI as DI,
    UC_X86_REG_EAX as AX, UC_X86_REG_ESP as SP, UC_X86_REG_EIP as IP, UC_X86_REG_FPCW as CW)

base = ROOT / 'OGData/Data/levels'
text = (base / 'Standard.sam').read_text('latin1')
fields = dict(re.findall(r'(?m)^([a-zA-Z][^ \t\r\n]*)[ \t]+(-?[\d.]+)', text))
person = TILES
sp = STACK + 0x8000
uc = Native().uc
counts = Counter()
jobs = {4: ('Mechanic',0xa0233c), 5: ('Handyman',0xa02308), 6: ('Entertainer',0xa022f4),
        7: ('Guard',0xa0231c), 8: ('Researcher',0xa02330), 20: ('Gardener',0xa022e0)}


def f32(n):
    return struct.unpack('<f', struct.pack('<f', n))[0]


def put(ptr, fmt, *values):
    uc.mem_write(ptr, struct.pack('<'+fmt, *values))


def get(ptr, fmt='I'):
    return struct.unpack('<'+fmt, uc.mem_read(ptr, struct.calcsize('<'+fmt)))


def execute(start, end=STOP, *, owner=person, arg=0):
    put(sp, '2I', STOP, arg)
    uc.reg_write(SP, sp)
    uc.reg_write(CX, owner)
    uc.reg_write(CW, 0x37f)
    uc.emu_start(start, end, count=20000)
    assert uc.reg_read(IP) == end, (hex(start),hex(uc.reg_read(IP)))
    return uc.reg_read(AX)


def check(kind, expected):
    actual = get(person+0x230,'3f')
    target = tuple(f32(min(100,max(0,val))) for val in expected)
    assert actual == target, (kind, actual, target)
    counts[kind] += 1


def setup(job, xp, tier, salary, h, m, e):
    uc.mem_write(person,bytes(0x700))
    put(person+2,'B',job)
    put(person+0x210,'2i',xp,salary)
    put(person+0x244,'I',tier)
    put(person+0x230,'3f',h,m,e)


def roster(rows):
    # 00649060 and 006490a0 iterate these linked descriptors without stubs.
    put(0xaa116c,'I',0xaa18b0+20 if rows else 0)
    for i,(job,xp,h,m,e) in enumerate(rows,1):
        p = person+i*0x800
        desc = 0xaa18b0+20*i
        put(desc,'3I',p,i,desc+20 if i<len(rows) else 0)
        put(p,'HB',i,job)
        put(p+0x210,'I',xp)
        put(p+0x230,'3f',h,m,e)
    result = TILES+0x7000
    put(result,'I',0xffff)
    low = execute(0x5afed0,arg=result)
    who = get(result,'H')[0]
    best = execute(0x5b32f0,arg=6)
    expected = min([100]+[int(r[2]) for r in rows if r[0] in jobs])
    first = next((i for i,r in enumerate(rows,1) if r[0] in jobs and int(r[2])==expected and expected<100),0)
    assert (low,who)==(expected,first), (rows,low,who,expected,first)
    assert best==max([0]+[r[1] for r in rows if r[0]==6])
    counts['min/max']+=1


def main():
    for off,key in enumerate(('RestLevel','HappyHitCosNoRestArea','HappyHitCosRoomInaccessible',
        'MaxExperience','UnHappyWageVal','HappyWageVal','LowestWageHappiness',
        'MinRecuperationRate','MaxRecuperationRate','MinHappinessRecuperationRate','MaxHappinessRecuperationRate')):
        addr=0xa02254+4*off
        val=fields['AllStaffConstants.'+key]
        if addr>=0xa02270:put(addr,'f',float(val))
        else:put(addr,'i',int(val))
    for job,(name,addr) in jobs.items():
        put(addr,'i',int(fields[name+'.MaxWage']))
    for tier in range(4):
        for i,key in enumerate(('MotivationGainModifier','MotivationLossModifier','RecuperationModifier',
                                'HappinessRecuperationModifier','InitialWageModifier')):
            put(0xa02410+36*tier+4*i,'i',int(fields[f'StaffAgencies[{tier}].'+key]))
    assert get(0xa02254,'6I')==(1,2,2,100000,5,2)
    assert get(0x93afc8,'f')==(f32(-.1),) and get(0x93e3b0,'f')==(f32(-.05),)
    assert get(0x93be4c,'f')==(-.25,)
    uc.reg_write(SI,person)
    execute(0x6263d6,0x6263ed)
    check('hire',(100,100,100))
    for xp in (0,1,18321,50000,99999,100000):
        ratio=xp/100000
        for h,m,e in ((100,79,100),(37.25,9.5,35.25),(0,0,0),(.01,99,.01)):
            for addr in (0x62b3e0,0x62b4d0):
                setup(6,xp,0,1,h,m,e)
                execute(addr)
                check('walk/work',(h-(1-ratio)*f32(.05),m,e-(1-ratio)*f32(.1)))
            setup(8,xp,0,1,h,m,e)
            put(person+0x1b4,'I',24)
            execute(0x6287a0,0x628a4a)
            check('research',(h-f32(1-ratio)*f32(.05),m,e-f32(f32(1-ratio)*f32(.1))))
        for tier in range(4):
            add,loss,recover,happy,flat=get(0xa02410+36*tier,'5I')
            for h,m,e in ((37.25,60.125,57.5),(99.5,90,99.875),(0,0,0)):
                setup(4,xp,tier,1,h,m,e)
                execute(0x62a1c0,0x62a33e)
                rate=ratio*10
                rate=min(3,rate+happy*rate*f32(.01))
                energy=f32(.2)+ratio
                energy=f32(min(.75,energy+recover*energy*f32(.01)))
                check('rest',(h+rate,m+rate,e+energy))
            for job,(name,addr) in jobs.items():
                target=max(10,((xp*16384//100000)*get(addr)[0]//16384)//20*20)+flat
                for pay in (target-1,target,target+1):
                    for h,m in ((81.25,73.75),(0,1),(100,100)):
                        setup(job,xp,tier,pay,h,m,55)
                        execute(0x62cda0,0x62d016)
                        penalty=5*(loss+1)
                        raised=2*(add+1)
                        check('pay',(h-penalty*.25,m-penalty//2,55) if pay<target else (h+raised,m+raised,55))
                        assert get(person+0x270)[0]==max(0,target-pay)
    for val in (0.,.999,1.,1.999,2.,55.99,99.999,100.):
        setup(6,12345,0,1,val,val,val)
        assert execute(0x62b3b0)==int(int(val)<1)
        for start,end in ((0x62686e,0x626896),(0x6268db,0x626903),(0x626c4f,0x626c77)):
            uc.reg_write(DI,person)
            execute(start,end)
            assert get(sp+0x20,'f')==(float(int(val)),)
            counts['save']+=1
    roster([])
    roster([(9,100000,0.,0.,0.),(6,38000,100.,0.,7.)])
    for job in jobs:
        roster([(9,100000,0.,0.,0.),(job,12345,24.99,100.,0.),(6,30000,25.,0.,0.),(6,73000,24.,1.,0.)])
        roster([(job,30000,25.,0.,100.),(6,29000,25.9,0.,0.)])
    print(EXE_SHA256,dict(counts),'all checks passed')


if __name__=='__main__':
    main()
