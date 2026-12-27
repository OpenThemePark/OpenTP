#!/usr/bin/env python3
"""Inc 0067e320 / 0067e240 / 0067cb70 / 0067fde0 with an isolated cell.
No game process, hooks, patched instructions, or writes to saves. With --save
also verify the real 3x3 Science footprint used in the Astra decor77a run."""
from native_path_search_x86_oracle import Native, ROOT, EXE_SHA256, TILES, EXTRA, STACK, STOP
from unicorn.x86_const import *
import json, argparse, re, hashlib
import struct
u=Native().uc
def put(a,*v):u.mem_write(a,struct.pack('<'+'I'*len(v),*v))
def get(a):return struct.unpack('<I',u.mem_read(a,4))[0]
def cell(x=43,y=35):return TILES+0x418+72*(x+128*y+1)
def upper(x=43,y=35):return TILES+0x120438+40*(x+128*y+1)
def run(at,*args):
 sp=STACK+0x8000;put(sp,STOP,*args)
 u.reg_write(UC_X86_REG_ECX,cell());u.reg_write(UC_X86_REG_ESP,sp)
 u.emu_start(at,STOP,count=100000)
 assert u.reg_read(UC_X86_REG_EIP)==STOP
 return u.reg_read(UC_X86_REG_EAX)
put(0xaa18b0+20,EXTRA);put(EXTRA+12,50000);put(0xc64e3e,1);put(0xb13736,0);put(0xa03c94,0)
put(0xaa1484,TILES);put(0xade6b0,TILES,TILES+0x460)
put(TILES+0x1eab5a,1);put(TILES+0x1eab54,2)
for y in range(32,39):
 for x in range(39,47):
  put(cell(x,y),x+128*y+1+65536)
  put(upper(x,y),x+128*y+1+131072)
def reset(t,f):
 u.mem_write(cell()+4,bytes(68))
 put(cell()+8,t);put(cell()+14,f)

def trace(kind, flags):
    reset(kind,flags)
    preview=run(0x67e320,4,0)
    checked=run(0x67e320,4,1)
    assert preview==checked
    writable=run(0x67e240,4)
    if preview==0:
        assert writable and run(0x67cb70,4)==1 and get(cell()+8)==4
        run(0x67fde0,0,0)
    return dict(before=kind,flags=flags,preview=preview,writable=writable,after=get(cell()+8))
def main():
    parser=argparse.ArgumentParser()
    parser.add_argument('--save')
    opt=parser.parse_args()
    cases=[]
    for typ,flags,blocked,write,after in [(0,0,0,1,0),(1,0,0,1,0),(1,32,1,1,1),(1,64,1,1,1),(3,0,1,0,3)]:
        row=trace(typ,flags)
        assert [row['preview'],row['writable'],row['after']]==[blocked,write,after],row
        cases.append(row)
    result=dict(exe_sha256=EXE_SHA256,cases=cases)
    if opt.save:
        raw=open(opt.save,'rb').read()
        save=json.loads(raw)
        assert save['Level']=='science' and save['Turn']==26476
        paths={(t['X'],t['Y']) for t in save['Paths']}
        footprint={(row,col) for row in range(32,35) for col in range(44,47)}
        assert len(paths)==202 and len(paths & footprint)==3
        cells={str(xy):trace(int(xy in paths),0) for xy in sorted(footprint)}
        assert all(v['after']==0 for v in cells.values())
        result.update(save_sha256=hashlib.sha256(raw).hexdigest(),overlap=sorted(paths & footprint),
                      unprotected_assumption=True,cell_replay=cells)
    print(json.dumps(result,indent=2))
if __name__=='__main__':main()
