#!/usr/bin/env python3
"""World FR. Oracle hors ligne des contrôles de terrain sur cartes synthétiques.
Ne lance pas tp.exe. Nécessite le jeu local, Unicorn et Python 3."""
import hashlib, json, os, re, struct
from pathlib import Path
from unicorn import Uc, UC_ARCH_X86, UC_MODE_32, UC_HOOK_CODE
from unicorn.x86_const import UC_X86_REG_EAX as AX, UC_X86_REG_ESP as SP, UC_X86_REG_EIP as IP
root=Path(os.environ["TP"])
raw=(root/"tp.exe").read_bytes()
sha=hashlib.sha256(raw).hexdigest()
assert sha=="d0399acfc1bcbdcbe5836814b19e386486bfa06f057646ae7821bc25e9927ac9"
u=Uc(UC_ARCH_X86,UC_MODE_32)
u.mem_map(0x400000,0x500000)
pe=struct.unpack_from("<I",raw,60)[0]
for k in range(struct.unpack_from("<H",raw,pe+6)[0]):
    a=pe+24+struct.unpack_from("<H",raw,pe+20)[0]+40*k
    name,sz,va,ns,o=struct.unpack_from("<8sIIII",raw,a)
    if va<0x500000:u.mem_write(0x400000+va,raw[o:o+ns])
P=0x1000000; S=0x17f0000; HALT=0x880000; AC=0x1300000
u.mem_map(P,0x800000)
def put(a,x):u.mem_write(a,struct.pack("<I",x&0xffffffff))
def get(a):return struct.unpack("<I",u.mem_read(a,4))[0]
def account(uc,address,size,user):
    uc.reg_write(AX,AC)
    sp=uc.reg_read(SP)
    uc.reg_write(IP,get(sp));uc.reg_write(SP,sp+4)
u.hook_add(UC_HOOK_CODE,account,begin=0x5195d0,end=0x5195d0)
def run(at,*args):
    u.reg_write(SP,S)
    for i,x in enumerate((HALT,)+args):put(S+4*i,x)
    u.emu_start(at,HALT,count=5000000)
    assert u.reg_read(IP)==HALT,hex(u.reg_read(IP))
    return u.reg_read(AX)
price=int(re.search(rb"Costs\.MapCell\s+([0-9]+)",(root/"data/levels/Standard.sam").read_bytes())[1])
assert price==100
put(0x78560c,price)
put(0x7cf83c,P);put(0x8023a0,P+0x2d8)
put(0x81d740,128);put(0x81b1b0,128)
# Plateau synthétique. Le bord Jungle y=39 porte des blocs de 2x2.
# Les deux extrémités de l'entrée sont décalées, loin des rectangles testés.
for a,x in zip(range(0x7639f0,0x763a00,4),[51,17,43,17]):put(a,x)
def tile(x,y):return P+0x294+68*(128*y+x+1)
def upper(x,y):return P+40*(0x6cde+128*y+x+1)
def purchase(x1,y1,x2,y2,cash=50000):
    put(AC+12,cash);put(0x816d5c,0);put(0x785a2c,0)
    ok=run(0x531a50,x1,y1,x2,y2,1)
    return [ok,get(0x81af4c),get(0x816d5c)]
# 005365d0 met à jour le dessin. Les masques sont déjà modifiés par 0053a530.
def skip(uc,address,size,user):
    sp=uc.reg_read(SP)
    uc.reg_write(IP,get(sp));uc.reg_write(SP,sp+4)
u.mem_map(0,0x1000)
put(0x80239c,P)
u.hook_add(UC_HOOK_CODE,skip,begin=0x5365d0,end=0x5365d0)
for k,(x,y) in enumerate([(0,-1),(0,1),(-1,1),(1,1),(-1,-1),(1,0),(-1,0),(1,-1)]):
    put(0x7cdba0+k*8,x);put(0x7cdba4+k*8,y)
def make():
    sam=(root/'data/levels/jungle/Hoardings.sam').read_bytes()
    points=[]
    for x,y in re.findall(rb'\.X\s+(-?\d+)\s+HoardingClicks\[\d+\]\.Y\s+(-?\d+)',sam):
        if int(x)==512:break
        end=(51+int(x),17+int(y))
        if not points:points.append(end)
        while points[-1]!=end:
            a,b=points[-1]
            points.append((a+2*((end[0]>a)-(end[0]<a)),b+2*((end[1]>b)-(end[1]<b))))
    return points
def init(points):
    low=bytearray(68*16384);high=bytearray(40*16384)
    for i in range(16384):
        struct.pack_into("<Hx5xI2xH",low,i*68,i+1,0,0x40)
        struct.pack_into("<H",high,i*40,i+1)
    for k,(x,y) in enumerate(points):
        mask=0
        for index in [k-1,k+1]:
            if 0<=index<len(points):
                cx,cy=points[index]
                mask|={(2,0):4,(-2,0):64,(0,2):16,(0,-2):1}[cx-x,cy-y]
        struct.pack_into("<IB",high,(y*128+x)*40+8,25,mask)
    u.mem_write(tile(0,0),bytes(low))
    u.mem_write(upper(0,0),bytes(high))
    run(0x531040,1)
    run(0x5311c0)
    run(0x531040,0)
    run(0x532960)
from unicorn.x86_const import UC_X86_REG_ECX as CX
clear_calls=[]
# Observer les demandes du défrichage. La démolition effective et ses remboursements restent hors sonde.
def effect(uc,address,size,user):
    sp=uc.reg_read(SP)
    if address==0x527ee0:
        X,Y,what=(get(sp+i) for i in [4,8,12])
        clear_calls.append(["object",X,Y,what]);skip(uc,address,size,user)
    else:
        pos=(uc.reg_read(CX)-tile(0,0))//68
        clear_calls.append(["path",pos%128,pos//128,get(sp+4),get(sp+8)])
        skip(uc,address,size,user);uc.reg_write(SP,sp+12)
for e in [0x527ee0,0x5367a0]:u.hook_add(UC_HOOK_CODE,effect,begin=e,end=e)
def clear(cells,rect=(65,35,65,35)):
    clear_calls.clear()
    for x in range(63,69):
        for y in range(33,38):
            put(tile(x,y)+8,0);put(tile(x,y)+14,0)
    for x,y,t,flags,g in cells:
        put(tile(x,y)+8,t);put(tile(x,y)+14,flags+65536*g)
    run(0x52bdd0,*rect)
    return list(clear_calls)

def probe():
    points=make()
    assert len(points)==107 and points[0]==(51,17) and points[-1]==(43,17)
    init(points)
    assert all(not(get(tile(66,y)+14)&64) for y in range(34,39))
    assert all(get(tile(66,y)+14)&64 for y in range(39,48))
    result=dict(exe_sha256=sha,appuis=len(points),prix_unitaire=price,achats=[],défrichage=[])
    for bounds,cash,want in [
        ((63,39,71,47),3600,[1,3600,0]),
        ((63,39,71,47),3599,[0,3600,1]),
        ((71,47,63,39),3600,[1,3600,0]),
        ((63,39,67,43),400,[1,400,0]),
        ((63,39,69,45),1600,[1,1600,0]),
        ((63,37,71,47),4800,[1,4800,0]),
        ((63,39,65,45),50000,[0,0,0]),
        ((63,41,71,47),50000,[0,0,0]),
        ((63,33,69,37),50000,[0,0,0]),
        ((51,17,55,21),50000,[0,0,0]),
        ((43,17,49,21),50000,[0,0,0]),
        ((63,39,91,67),50000,[0,67600,1]),
    ]:
        observed=purchase(*bounds,cash)
        assert observed==want,(bounds,cash,observed)
        result["achats"].append(dict(rectangle=bounds,solde=cash,accepté=observed[0],prix=observed[1],fonds_insuffisants=observed[2]))
    put(tile(63,43)+8,7)
    assert purchase(63,39,71,47)==[1,3600,0]
    put(tile(63,45)+8,30)
    assert purchase(63,39,71,47)==[0,0,0]
    result["deux_obstacles_sur_le_côté"]="refus"
    obj=["object",65,35,0];path=["path",65,35,0,0]
    for cells,want in [
        ([(65,35,t,0,9)], [obj] if t in (4,9,10) else [path] if t==1 else [])
        for t in (0,1,2,3,4,5,7,9,10,25)
    ]+[
        ([(65,35,4,16,9)],[]),
        ([(65,35,4,64,9)],[obj]),
        ([(65,35,4,0,9),(66,35,4,0,9)],[]),
        ([(65,35,4,0,9),(66,35,4,0,10)],[obj]),
        ([(65,35,4,0,9),(66,35,1,16,10)],[]),
        ([(65,35,4,0,9),(66,36,1,16,10)],[obj]),
        ([(65,35,1,16,9)],[path]),
    ]:
        observed=clear(cells)
        assert observed==want,(cells,observed)
        result["défrichage"].append(dict(cases=cells,appels=observed))
    assert clear([(65,35,1,0,9),(66,35,4,0,10)],(66,35,65,35))==[["object",66,35,0],path]
    result["ordre"]="objets puis chemins"
    # Fixture after the 6 x 6 purchase. Recompute native flags on the new 115-piece contour.
    i=points.index((71,39));j=points.index((63,39))
    contour=points[:i+1]+[(71,y) for y in range(41,48,2)]+[(x,47) for x in range(69,62,-2)]+[(63,y) for y in range(45,39,-2)]+points[j:]
    assert len(contour)==115
    init(contour)
    assert purchase(63,39,71,47)==[1,0,0]
    assert all(not(get(tile(66,y)+14)&64) for y in range(39,47))
    assert all(get(tile(66,y)+14)&64 for y in range(47,50))
    result["contour_reconstitué"]=dict(appuis=len(contour),confirmation=purchase(63,39,71,47))
    return result
if __name__=="__main__":
    print(json.dumps(probe(),ensure_ascii=False,indent=2))
