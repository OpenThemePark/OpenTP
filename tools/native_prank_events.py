#!/usr/bin/env python3
"""Inc. Check the prank table, the reuse of the decision roll, guard events, routes and release.
Run at the project root with optional argument OGData/Game.exe. The tests execute the
original instructions. Entity slots, SAM constants and route results are synthetic.
"""
from pathlib import Path
import hashlib,sys,struct
import pefile
from unicorn import Uc,UC_ARCH_X86,UC_MODE_32,UC_HOOK_CODE
from unicorn.x86_const import (UC_X86_REG_EAX as AX, UC_X86_REG_EBX as BX, UC_X86_REG_ECX as CX,
    UC_X86_REG_EBP as BP,UC_X86_REG_ESP as SP,UC_X86_REG_ESI as SI,UC_X86_REG_EIP as IP,UC_X86_REG_FPCW)
data=Path(sys.argv[1] if len(sys.argv)>1 else 'OGData/Game.exe').read_bytes()
sha=hashlib.sha256(data).hexdigest()
if sha!='6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7' or not __debug__:
    sys.exit('Requires Inc 6cfe1937 and assertions enabled')
pe=pefile.PE(data=data)
u=Uc(UC_ARCH_X86,UC_MODE_32)
base=pe.OPTIONAL_HEADER.ImageBase
u.mem_map(base,(pe.OPTIONAL_HEADER.SizeOfImage+4095)&~4095)
for section in pe.sections:
    u.mem_write(base+section.VirtualAddress,section.get_data())
u.mem_map(0,4096)
world=0x2000000
u.mem_map(world,0x500000)
tiles=world+0x460
p,v,g,m,bus,head,node,stats,board=[world+0x300000+i*0x30000 for i in range(9)]
stack,stop=world+0x4e0000,world+0x4f0000
def put(a,*values):u.mem_write(a,struct.pack('<'+'I'*len(values),*values))
def get(a):return struct.unpack('<I',u.mem_read(a,4))[0]
def word(a,v):u.mem_write(a,struct.pack('<H',v))
def short(a):return struct.unpack('<H',u.mem_read(a,2))[0]
def real(a,v):u.mem_write(a,struct.pack('<f',v))
def value(a):return struct.unpack('<f',u.mem_read(a,4))[0]
def ref(n):return 0xaa18b0+20*n
def pos(a,x,y):put(a+4,x<<8|y<<24)
def run(pc,owner,*args):
    put(stack,stop,*args)
    for r,x in [(CX,owner),(SP,stack),(SI,owner),(BX,0),(BP,world),(UC_X86_REG_FPCW,0x027f)]:u.reg_write(r,x)
    try:u.emu_start(pc,stop,count=150000)
    except Exception:
        print(hex(pc),hex(u.reg_read(IP)),log)
        raise
    return u.reg_read(IP)
tile=20+20*128
def reset():
    global log,routes,walk
    routes=[1]
    walk=0
    log=[]
    for i,(a,k) in enumerate([(stats,2),(board,19),(p,1),(v,1),(g,7),(m,9)],1):
        u.mem_write(a,bytes(0x700))
        put(ref(i),a,i,0)
        put(a,i+(k<<16))
        pos(a,20,20)
    put(0xade6b0,world,tiles)
    put(0xaa1484,world)
    put(0xa09728,bus)
    put(bus+14*20+8,head)
    put(head,node,node)
    put(node,head,head,0,6)
    pos(m,0,0)
    word(world+0x1eab54,1)
    word(world+0x1eab6a,2)
    word(world+0x1eab86,5)
    put(world+0x1eab3c,1,1000)
    put(stats+0x22824,0,0,0)
    put(board+0x18,38)
    put(board+0xa0,3)
    put(0xa01afc,10,25,15,10,180,2,2)
    put(0xa02254,1)
    put(0xa02260,100000)
    put(0xa02290,25)
    put(0xa0230c,10,75)
    put(0xa02638,46,11,47,10)
    put(0xa025d0,47,17,48,17)
    put(0xa01a7c,15)
    put(g+0x210,20000,180)
    real(g+0x234,100)
    real(g+0x238,90)
    real(p+0x1bc,14.9)
    real(v+0x1bc,45)
    put(p+0x2c0,6)
    put(tiles+72*tile,tile+1,0,1)
    put(tiles+72*tile+0x30,0)
    word(tiles+72*tile+0x28,3)
    word(tiles+0x1c1104+10*tile+6,10)
    put(0xc64e91,1)
    put(0xc65b80,0)
def hook(uc,pc,size,user):
    sp=u.reg_read(SP)
    def supply(val=0,nargs=0):
        u.reg_write(AX,val)
        u.reg_write(SP,sp+4+4*nargs)
        u.reg_write(IP,get(sp))
    if pc in (0x60c830,0x61523f,0x5d46d6,0x5d431f):
        u.emu_stop()
    elif pc==0x60be90: # speech
        log.append(('sound',get(sp+8)))
        supply(0,2)
    elif pc==0x638960:
        log.append(('thought',get(sp+4)))
        supply(0,2)
    elif pc==0x436dd0: # actual list traversal follows
        msg=get(sp+4)
        assert get(msg)==0x93e6b0 and short(msg+8)==3
        log.append(('message',get(msg+12)))
    elif pc==0x62eac0: # external route to a tile
        log.append(('route',get(sp+4)&65535))
        supply(routes.pop(0),1)
    elif pc==0x60b460:supply(walk)
    elif pc==0x5d42d1: # diagnostic output after both release attempts fail
        u.reg_write(SP,sp+4)
        u.reg_write(IP,0x5d42d7)
    elif pc==0x5aee30:log.append(('outcome',get(sp+8)))
    elif pc==0x6493e0:log.append(('draw',get(sp)))
    elif pc==0x5d74a0: # regional effect
        log.append(('region',get(sp+4)))
        supply(0,2)
    elif pc==0x60b8e0: # visitor route
        log.append(('home',get(sp+4)>>8&255,get(sp+8)>>8&255))
        supply(1,2)
    elif pc in (0x4d15a0,0x4e4810,0x4e49a0,0x4e3d10,0x65bd10,0x649430,0x638d10,0x5d1050,0x5d1000,0x60bd80,0x62b4d0):
        # Logging, visual resource calls, dirty tile, old bubble, animation, teleport, energy.
        supply(1,{0x649430:1,0x5d1000:3,0x60bd80:2}.get(pc,0))
for a in (0x60c830,0x61523f,0x5d46d6,0x5d431f,0x60be90,0x638960,0x436dd0,0x62eac0,0x60b460,0x5d42d1,
          0x5aee30,0x6493e0,0x5d74a0,0x60b8e0,0x4d15a0,0x4e4810,0x4e49a0,0x4e3d10,0x65bd10,0x649430,
          0x638d10,0x5d1050,0x5d1000,0x60bd80,0x62b4d0):
    u.hook_add(UC_HOOK_CODE,hook,begin=a,end=a)
for group,table in enumerate(((1,1,2,2,3,3,4,4,6,6),(8,8,8,8,7,7,7,7,6,6),(8,8,8,8,7,7,7,7,6,6))):
    for i,item in enumerate(table):
        for r in (9,10,109,110):
            reset()
            word(p,100+i)
            put(p+0x2a4,group)
            u.reg_write(AX,r)
            assert run(0x60c7d8,p)==0x60c830
            assert get(p+0x1e4)==(item if r%100<10 else 0)
print('120 spawn selections OK')
def prank(kind=1,roll=9,happy=14.9,blocked=0,held=False):
    put(p+0x1e4,kind)
    real(p+0x1bc,happy)
    put(p+0x29c,blocked)
    if held:
        word(p+10,4)
        put(v+0x294,0x222,12)
        put(v+0x2a0,2)
    put(stack+0x1c,roll)
    pc=run(0x614e56,p)
    assert pc==0x61523f,(hex(pc),log)
for kind,roll,happy,blocked,held,expected in [(1,9,14.9,0,False,1),(1,10,14,0,False,0),(1,109,0,0,False,1),
        (1,9,15,0,False,0),(1,9,13,1,False,0),(0,9,1,0,False,0),(6,2,10,0,False,0),(6,2,10,0,True,6)]:
    reset()
    prank(kind,roll,happy,blocked,held)
    assert [x[1] for x in log if x[0]=='message']==([expected] if expected else []),log
    assert (get(g+0x1b4)==26)==bool(expected) and get(stats+0x2282c)==0,log
    if expected:
        assert get(g+0x5d8)==110 and short(g+0x5d2)==3,(get(g+0x5d8),log)
        assert get(tiles+72*tile+0x30)==(8 if kind==1 else 11),log
        assert ('thought',21) in log and len([t for t in log if t[0]=='draw'])==2,log
        if held:assert value(v+0x1bc)==30 and get(v+0x298)==0
    assert abs(value(p+0x1bc)-happy-int(expected!=0))<0.0001
print('8 immediate event cases OK')
for offers in ([1],[0,1],[0,0]):
    reset()
    prank()
    routes=offers.copy()
    pc=run(0x5d3c60,g)
    if not any(offers):
        assert pc==0x5d431f and get(stats+0x2282c)==get(board+0x88)==2 and get(stats+0x22828)==1,(hex(pc),log)
        continue
    assert pc==stop and get(p+0x2c0)==21 and get(g+0x1b4)==28 and get(board+0x88)==1,(hex(pc),log)
    assert get(stats+0x2282c)==1 and get(stats+0x22828)==0
    routes=[1]
    put(0xa025b8,42,5)
    pc=run(0x5d3c60,g)
    assert pc in (stop,0x5d46d6) and get(p+0x2c0)==22 and get(g+0x1b4)==29,(hex(pc),log)
    assert value(p+0x1bc)==10 and ('thought',11) in log and ('home',42,5) in log,log
print('3 escort paths OK',sha)
