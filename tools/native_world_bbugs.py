"""Retail tp.exe. Fantasy 4140, arena creation after slot selection.
Run with E pointing to the World executable and the project tools on PYTHONPATH.
The lookup, angle table, area and buoy allocators are real. The two empty
pools and (20, 25) input cell are controlled. No rendering, UI or visitors.
"""
from native_world_addons import u, entry, stack, put, word, SP, IP, BP
from unicorn.x86_const import UC_X86_REG_EBX as BX
import struct
def execute(start,end):
    u.ctl_flush_tb()
    u.emu_start(start,end,count=50000)
    assert u.reg_read(IP)==end,hex(u.reg_read(IP))

def create(kind):
    area,buoy=entry+0x100,entry+0x200
    u.mem_write(entry,bytes(0x600))
    for k,v in ((0x877b70,area),(0x877b78,buoy),(0x877b74,0),(0x877b7c,0),(0x877b64,0),
                (stack+0x1c,kind&0xffffffff),(stack+0x20,20*3072),(stack+0x24,25*3072),
                (stack+0x28,0),(stack+0x30,0)):put(k,v)
    u.reg_write(BP,0);u.reg_write(BX,entry);u.reg_write(SP,stack)
    execute(0x5458f9,0x54591d)
    assert word(entry)==kind&0xffffffff
    template=bytes(u.mem_read(entry+4,0xcc))
    execute(0x54591d,0x545efe)
    assert word(0x877b74)==1 and word(0x877b7c)==8
    assert word(entry+0xc0)==area and word(entry+0xa8)==buoy
    x,y=word(area+4),word(area+8)
    assert (x,y)==(20*3072+0x600,25*3072+0x600)
    assert word(area)==0x1f and word(area+12)==word(area+16)
    route=[(word(buoy+28*j+8)-x,word(buoy+28*j+12)-y) for j in range(8)]
    print(kind,(x,y),word(area+12),route)
    return template,word(area+12),route

if __name__=='__main__':
    u.reg_write(SP,stack)
    execute(0x5442e0,0x544320)
    assert word(0x877458)==word(0x877658)==181
    bugs=create(-11)
    first,second=create(-6),create(-14)
    assert bugs[0]==first[0]==second[0]
    assert bugs[1]==0x1100 and first[1]==second[1]==0x1600
    assert bugs[2][0]==(0,0xb00) and first[2][0]==second[2][0]==(0,0x1000)
