#!/usr/bin/env python3
"""Inc 1160. Hash all active ring states and the exit handoff every 31 ms.
Run with --output DIR for uncommitted per-tick diagnostic traces.
"""
import argparse
import hashlib
from pathlib import Path
import struct
from native_water_track_x86_oracle import Water
from native_bumper_x86_oracle import CONFIG, RIDES, AREAS, VEHICLES, BOARD, ADD, TICK, LEAVER, SPEED

def run(n,angle,side,speed,count,gap,folder):
    n.scenario(angle,side,None,trip=False)
    h=n.dword(CONFIG+0x1030)
    n.call(SPEED,h,speed)
    trace=hashlib.sha256()
    output=(folder / f'{angle}_{side}_{speed}_{count}_{gap}.csv').open('w') if folder else None
    left=[]
    for tick in range(5000):
        if tick:n.call(TICK)
        if tick%gap==0 and tick//gap<count:
            for j in range(3):assert n.call(BOARD,h,67+3*(tick//gap)+j)==1
            assert n.call(ADD,h,0)!=0
        row=[tick,n.seed(),n.dword(RIDES+0x50),n.dword(RIDES+0x5c),n.dword(RIDES+0x60)]
        for idx in range(count):
            v=struct.unpack('<43i',n.uc.mem_read(VEHICLES+idx*0xac,0xac))
            if not v[0]&1:continue
            row.extend([idx,v[0]&~0x200000,*v[13:24],*v[26:32],*v[34:37],(v[38]-AREAS)//32,*v[41:43]])
            node=v[12]
            while node:
                row.append(n.dword(node))
                node=n.dword(node+0x10)
        person=n.call(LEAVER,h)
        row.append(person)
        line=','.join(map(str,row))+'\n'
        trace.update(line.encode('ascii'))
        if output:output.write(line)
        if person:left.append((tick,person))
        if len(left)==count*3:break
    if output:output.close()
    assert len(left)==count*3 and sorted(p for t,p in left)==list(range(67,67+count*3))
    print(angle,side,speed,count,gap,tick,trace.hexdigest(),left,flush=True)

if __name__=='__main__':
    parser=argparse.ArgumentParser()
    parser.add_argument('--output',type=Path)
    args=parser.parse_args()
    n=Water()
    for args_ in [(0,-1,50,1,1),(0,1,50,1,1),(90,1,60,1,1),(180,-1,75,1,1),(270,1,60,1,1),(0,-1,50,4,50)]:
        run(n,*args_,args.output)
