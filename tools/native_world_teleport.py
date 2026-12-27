"""tp.exe FR 00548c81. Check arm, release, strict boundaries, adjacent pairs and plain road."""
from native_world_track_effects import (product, u, SI, SP, piece, put, word, stop_at, vehicle, area, section)
n = 0
for axis,count,hidden,positive,d in product((12,13,9,10),(0,1,2,3),(0,1),(0,1),(-1201,-1200,-1199,0,1199,1200,1201)):
    piece(axis,3500)
    put(section+8,count)
    put(vehicle+0x98,area)
    put(vehicle,positive*0x800000 | hidden*0x200)
    put(vehicle+0x34,word(area+4)+(d if axis==12 else 0))
    put(vehicle+0x38,word(area+8)+(d if axis==13 else 0))
    u.reg_write(SI,vehicle)
    result=stop_at(0x548c81,0x548e24,0x548e80)
    action=word(u.reg_read(SP)+8) if result==0x548e80 else None
    expect=None
    if axis<12:
        if hidden: expect=0
    elif count==0:
        if not hidden and -1200<d<1200: expect=1
    elif hidden and (d>1200 if positive else d< -1200): expect=0
    assert action==expect,(axis,count,hidden,positive,d,action,expect)
    assert bool(word(vehicle)&0x800000)==(d<0 if expect==1 else positive)
    n+=1
print(n,"teleport mask checks passed")
