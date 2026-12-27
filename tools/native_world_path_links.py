#!/usr/bin/env python3
"""World FR. Construct two neighbouring paths, apply a 0x20 attachment and clear in map order.
Uses the isolated synthetic grid of native_world_clear.py. Does not launch the game."""
import json
from native_world_clear import (u, put, get, tile, init, make, run, CX, IP, SP, SI, S, sha)

def state():
    return [[get(t+8),get(t+12)&255,get(t+14)&65535] for t in (tile(65,35),tile(66,35))]

def probe(marked,rectangles):
    init(make())
    # Suppress the construction charge and particles. Normal play applies the 0x20 check.
    put(0x8186d4,1); put(0x785a2c,1); put(0x81d7a8,0)
    for x in (65,66):
        low=tile(x,35)
        u.reg_write(CX,low); assert run(0x5346d0,1)
        u.reg_write(CX,low); run(0x5348d0,1,0,0,1)
    plain=state()
    assert plain==[[1,4,0],[1,64,0]]
    # Join at the committed attachment code, then stop directly after 0052994c.
    u.reg_write(SP,S); u.reg_write(SI,tile(marked,35)); put(S+0x90,1)
    u.emu_start(0x5298d5,0x529951,count=50000)
    assert u.reg_read(IP)==0x529951
    attached=state()
    assert attached==[[1,4,32 if marked==65 else 0],[1,64,32 if marked==66 else 0]]
    trace=[]
    for start,end,expected in rectangles:
        run(0x52bdd0,start,35,end,35)
        got=state()
        assert got==expected,(marked,start,end,got,expected)
        trace.append(dict(columns=[start,end],after=got))
    return dict(marked=marked,initial=plain,attached=attached,trace=trace)

if __name__=="__main__":
    empty=[[0,0,0],[0,0,0]]
    isolated=[[1,0,32],[0,0,0]]
    cases=[
        probe(65,[(65,65,[[1,4,32],[1,64,0]]),(66,66,isolated),(65,65,empty)]),
        probe(65,[(66,65,isolated),(65,66,empty)]),
        probe(66,[(65,66,empty)])]
    print(json.dumps(dict(exe_sha256=sha,fields=["kind","links","flags"],cases=cases),indent=2))
