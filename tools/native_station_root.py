"""Inc. Scope: placement of a root, unanimated child hierarchy, definition
of a station loft and application of the L limits on actual model data.
No patch or hooks. Coordinates of the station and foot ground are synthetic.
The input marker files come from the user's extracted Inc installation.
"""
import os
from pathlib import Path
from math import isclose
from native_station_loft import (EXE_SHA256, native, cases, ride, control, put, get, u, sp, IP, SP, AX, BX, SI, CW)
from native_loop_loft import asset, model, nodes, handles, matrix, STOP, EXTRA
from unicorn.x86_const import UC_X86_REG_EDI as DI, UC_X86_REG_EBP as BP
root_dir = Path(os.environ.get("P", str(Path(__file__).resolve().parents[1])))/"extracted/Data/levels"
names = ['rocket', 'isumb', 'walrus', 'tsunami', 'snowtrac', 'kingtut', 'svoyage',
         'wilbur', 'baba', 'lostsub', 'log', 'yeti', 'horus', 'bobsl', 'alpine', 'miner', 'babylon', 'power']
# Independent local Y of the three station nodes. Rocket's root is replaced.
distinct = {'rocket': (16.8973465,)*3, 'lostsub': (13.28679,13.28057,13.28679),
            'log': (13.65898,17.78708,13.65898), 'miner': (14.82654,16.94187,14.28753),
            'babylon': (13.98345,13.97379,13.98345)}
md = EXTRA + 0x10000

def run(a, end=STOP):
    u.reg_write(SP, sp)
    u.emu_start(a, end, count=2000)
    assert u.reg_read(IP) == end

def fixture(name, number, ground):
    folder, = root_dir.glob('*/rides/'+name)
    path, = [p for p in folder.iterdir() if p.name.lower() == name+'.md2']
    raw = path.read_bytes()
    u.mem_write(md,raw)
    root = md + get(md + 0x78)
    put(md + 0x78,'I',root)
    put(ride + 0x10,'I',42)
    put(0xa327a4+42*4,'I',asset)
    put(asset+8,'I',model)
    put(model+4,'I',md)
    put(model+0x28,'I',nodes)
    put(nodes+4,'I',handles)
    put(control,'I',0x20)
    # From 004c9ed0 after the rotation, with the original identity Y basis.
    assert abs(get(root+0x24,'f')-1)<1e-6
    frame=sp+0x100
    put(frame-12,'fff',420,0,320)
    put(frame+0x20,'f',ground)
    u.reg_write(BX,asset)
    u.reg_write(BP,frame)
    run(0x4ca067,0x4ca088)
    assert get(root+0x44,'f')==ground
    # Resolve the authored marker by number. Walk real parent links up to
    # the placed root, then multiply downwards with the callee of 00499b88
    # and 00499f07. No other nodes are needed for the unanimated hierarchy.
    n=get(md+0x48,'H')
    i,=[k for k in range(n) if get(md+get(md+0x7c)+k*20)&0x400000 and
            get(md+get(md+0x7c)+k*20+4)==number]
    q=i+get(md+0x46,'H')-get(md+0x44,'H')
    assert q>=0
    ptr=md+get(md+0x74)+q*88
    parents=[]
    while ptr!=root:
        assert md<ptr<md+len(raw) and ptr not in parents
        parents.append(ptr)
        ptr=md+get(ptr+4)
    u.mem_write(matrix,bytes(u.mem_read(root+0x10,64)))
    for p in reversed(parents):
        put(sp,'III',STOP,p+0x10,matrix)
        run(0x4dbfc0)
    put(handles+20*i+4,'I',matrix)
    u.reg_write(SI,number-1)
    u.reg_write(DI,ride)
    u.reg_write(BX,control)
    u.reg_write(AX,i)
    run(0x476e90,0x476fb0 if number==2 else 0x476f0d)
    return get(sp+0x24,'f')

if __name__=='__main__':
    u.reg_write(CW,0x27f)
    print(EXE_SHA256)
    n=0
    for name,(kind, nominal,lo,hi,minimum,maximum) in zip(names,cases,strict=True):
        markers=distinct.get(name,(nominal,)*3)
        for station in [-2.25,0.,5.75]:
            for number in [1,2,3]:
                expected=markers[number-1]
                request=fixture(name,number,station)
                assert isclose(request,expected+(station if number==2 else 0),abs_tol=.00002),(name,number,request)
                if number==2:
                    n+=1
                    continue
                for foot in [-3.5,0.,7.25]:
                    flag=get(0x476f5d if number==1 else 0x476f69)
                    loft,contact=native(flag,request,lo,hi,minimum,maximum,foot)
                    assert isclose(contact,foot+min(hi,max(lo,expected)),abs_tol=.00004)
                    n+=1
                    if number==1 and station==5.75 and foot==7.25:
                        print(name,'station',station,'middle',round(station+markers[1],5),'foot',foot,
                            'request',round(request,5),'contact',round(contact,5))
    print('STATION_ROOT_OK',n)
