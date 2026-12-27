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
from unicorn.x86_const import UC_X86_REG_ESI as SI
RIDE,META,CLOCK = 0x1410000,0x1420000,0x1430000
def external(uc,address,size,user):
    skip(uc,address,size,user)
    if address==0x4f8690:
        u.reg_write(AX,CLOCK);u.reg_write(SP,u.reg_read(SP)+36)
    if address==0x412e90:
        u.reg_write(AX,META);u.reg_write(SP,u.reg_read(SP)+4)
for addr in (0x4f8690,0x412e90,0x5da3c0):
    u.hook_add(UC_HOOK_CODE,external,begin=addr,end=addr)

def credit(days,count,level,cost,base=50):
    put(AC+12,1000)
    u.mem_write(CLOCK,struct.pack("<Q",days*864000000000))
    put(RIDE+0x1a0,count);put(RIDE+0x50,level)
    for i,rates in enumerate(((base,30,20,10),(60,40,30,15),(65,45,35,20))):
        u.mem_write(META+0x188+64*i,struct.pack("<4I",*rates))
    put(META+0x1b8,cost)
    u.reg_write(SI,RIDE);u.reg_write(AX,META);u.reg_write(SP,S)
    u.emu_start(0x4dd175,0x4d01b8,count=20000)
    assert u.reg_read(IP)==0x4d01b8
    return get(AC+12)-1000

def simple(flags,mask):
    init(make())
    put(AC+12,1000);put(0x81d7a8,0)
    t=tile(65,35)
    put(t+8,1);put(t+12,(flags<<16)+mask)
    run(0x52bdd0,65,35,65,35)
    return get(t+8),get(AC+12)-1000

# The object fixture exercises the live two-pass scanner, anchor lookup, layer
# removal, entity type dispatch and credit up to the native balance write.
# No UI, object-count statistics, global notification queue or post-credit cleanup.
SHAPE=0x1440000
def bookkeeping(uc,at,size,user):
    if at==0x50b79c:
        uc.reg_write(IP,0x50b7fe)
    elif at==0x4dd0c2:
        uc.reg_write(IP,0x4dd155)
    elif at==0x4d01b8:
        uc.emu_stop()
    else:
        skip(uc,at,size,user)
for addr in (0x50b79c,0x4dd0c2,0x4d01b8,0x52f200):
    u.hook_add(UC_HOOK_CODE,bookkeeping,begin=addr,end=addr)

def object_case(entity=3,flags=0,width=1,selected=1):
    init(make())
    put(0x785a2c,1);put(AC+12,1000);put(0x81d7a8,0)
    put(RIDE,1+(entity<<16));put(RIDE+0x34,35*128+65+1)
    put(RIDE+0x1a0,0);put(RIDE+0x50,0)
    put(0x7cfb90+20,RIDE);put(META+0x18,SHAPE)
    put(META+0x188,50);put(META+0x1b8,100)
    put(SHAPE,width);put(SHAPE+4,1)
    u.mem_write(CLOCK,bytes(8))
    for k in range(width):
        t=tile(65+k,35)
        put(t+8,4);put(t+14,flags+65536*(35*128+65+1))
        put(t+0x24,int(k==0 and entity!=0));put(SHAPE+8+8*k,1)
    for i,x in enumerate((HALT,65,35,64+selected,35)):put(S+4*i,x)
    u.reg_write(SP,S);u.emu_start(0x52bdd0,HALT,count=500000)
    assert u.reg_read(IP) in (HALT,0x4d01b8),hex(u.reg_read(IP))
    return ([get(tile(65+k,35)+8) for k in range(width)],get(AC+12)-1000)

def probe():
    res=dict(exe_sha256=sha,crédits=[],chemins=[])
    for days,count,level,cost,base,want in [
        (0,0,0,150,50,150),(29,0,0,150,50,150),(30,0,0,150,50,75),
        (0,1,0,150,50,75),(364,0,0,151,50,75),(365,0,0,150,50,45),
        (730,0,0,150,50,30),(1095,0,0,150,50,15),(1460,0,0,150,50,15),
        (0,0,1,150,50,150),(0,0,1,150,0,90),(30,0,2,150,50,97),
    ]:
        got=credit(days,count,level,cost,base)
        assert got==want,(days,count,level,cost,base,got)
        res["crédits"].append(dict(jours=days,compteur=count,niveau=level,coût=cost,taux_initial=base,crédit=got))
    for flags,mask,want in [(0,0,0),(0x10,0,0),(0x20,0,0),(0x20,4,1),(0,4,0)]:
        got=simple(flags,mask)
        assert got==(want,0),(flags,mask,got)
        res["chemins"].append(dict(flags=flags,masque=mask,type_après=got[0],crédit=got[1]))
    res["objets"]=[]
    for args,want in [
        ((0,0,1,1),([4],0)), ((2,0,1,1),([4],0)), ((3,16,1,1),([4],0)),
        ((3,0,2,1),([4,4],0)), ((3,0,1,1),([0],100)), ((3,0,2,2),([0,0],100)),
    ]:
        got=object_case(*args)
        assert got==want,(args,got)
        res["objets"].append(dict(type_entité=args[0],flags=args[1],largeur=args[2],sélection=args[3],cases_après=got[0],crédit=got[1]))
    return res
if __name__=="__main__":
    try: print(json.dumps(probe(),ensure_ascii=False,indent=2))
    except Exception:
        print(hex(u.reg_read(IP)))
        raise
