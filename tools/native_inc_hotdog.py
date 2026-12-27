"""Inc. Check the original condition, dispatch, comparison and prize, without running a park.
Requires the same pinned environment as tools/native_challenge_tick.py.
The only supplied calls are the clock, the campaign getter and a trace message.
"""
from struct import pack,unpack
import json
from unicorn import UC_HOOK_CODE
from unicorn.x86_const import UC_X86_REG_EAX as AX, UC_X86_REG_ECX as CX, UC_X86_REG_EBX as BX, UC_X86_REG_EDI as DI, UC_X86_REG_ESI as SI,UC_X86_REG_EIP as IP, UC_X86_REG_ESP as SP
from native_path_search_x86_oracle import Native,EXTRA,TILES,STACK,STOP,EXE_SHA256

u=Native().uc
shop=EXTRA+0x20000
desc=EXTRA+0x21000
board=EXTRA+0x30000
slot=board+0x18
campaign=EXTRA+0x40000
cash=EXTRA+0x50000
stats=EXTRA+0x60000
day=1

def put(a,*values):
    u.mem_write(a,pack('<'+'I'*len(values),*values))

def get(a):
    return unpack('<I',u.mem_read(a,4))[0]

def supply(uc,pc,size,user):
    sp=u.reg_read(SP)
    after=get(sp)
    if pc==0x608c70:
        assert after in (0x5c3ad7,0x5c3b17)
        data=get(sp+4)
        u.mem_write(data,pack('<Q',day*864000000000))
        u.reg_write(AX,data)
        u.reg_write(SP,sp+8)
    elif pc==0x42a3b0:
        assert after==0x5c3b3a
        u.reg_write(AX,campaign)
        u.reg_write(SP,sp+4)
    elif pc==0x652860:
        assert after==0x5c42c5
        u.reg_write(SP,sp+4)
    else:
        u.emu_stop()
        return
    u.reg_write(IP,after)

for where in (0x608c70,0x42a3b0,0x652860,0x5c3b4c,0x5c3bb0,0x5e5f41,0x5e6007,0x5c433b):
    u.hook_add(UC_HOOK_CODE,supply,begin=where,end=where)

def run(addr,*args):
    sp=STACK+0x8000
    put(sp,STOP,*args)
    for reg,val in ((SP,sp),(CX,slot),(SI,shop),(DI,slot),(BX,desc)):
        u.reg_write(reg,val)
    u.emu_start(addr,STOP,count=4000)
    return u.reg_read(IP)

put(0xade6b0,TILES)
for idx,obj in enumerate((shop,stats,board,cash),1):
    put(0xaa18b0+20*idx,obj,0,0,0,0)
put(TILES+0x1eab54,2)
put(TILES+0x1eab6a,3)
put(TILES+0x1eab5a,4)
put(0xbfc484,campaign)
put(0xa09ac8+0x938,1207,desc)
put(shop,1+(3<<16),1)
put(shop+0x16,1207)
put(slot,2,60,30)
put(slot+0x18,5000,1)
put(slot+0x38,1)
put(slot+0x40,0,9000,10)
put(slot+0x54,2)
put(0xa9b894,0)
triggers=[]
for day,mission,ingredient,expected in [(0,2,1,False),(1,1,1,False),(1,2,1,True),(1,2,3,False),(1,2,None,False),(9000,2,None,False),(9001,2,None,True)]:
    put(0xaa116c,shop if ingredient else 0)
    put(campaign+0x105c,mission)
    put(desc+0x218,ingredient or 0)
    end=run(0x5c36d0)
    assert end in [0x5c3b4c,0x5c3bb0]
    assert (end==0x5c3b4c)==expected,(day,mission,ingredient,hex(end))
    triggers.append([day,mission,ingredient,expected])

sales=[]
for kind,ingredient in [(2,1),(4,1),(2,2),(4,3),(1,1)]:
    for stage in range(5):
        put(slot+0x88,stage)
        put(slot+0x70,29)
        put(desc+0x218,ingredient)
        put(desc+0x224,kind)
        end=run(0x5e5e92)
        assert end in (0x5e5f41,0x5e6007)
        delta=get(slot+0x70)-29
        assert delta==int(stage in (2,3) and kind in (2,4) and ingredient==1)
        sales.append([kind,ingredient,stage,delta])

thresholds=[]
for n in (0,29,30,31):
    for deadline in (0,1):
        put(slot+0x70,n)
        assert run(0x5c3f60,deadline)==STOP
        result=u.reg_read(AX)&255
        assert result==int(n>=30)
        thresholds.append([n,deadline,result])

# Start after the prologue, before the state write, end after the ticket credit.
put(slot+0x88,3)
put(cash+0x14,68176)
put(campaign+0x1074,5)
assert run(0x5c4285)==0x5c433b
prize=[get(slot+0x88),get(cash+0x14),get(campaign+0x1074)]
assert prize==[4,73176,6]
print(json.dumps(dict(sha256=EXE_SHA256,triggers=triggers,sales=sales,thresholds=thresholds,prize=prize),indent=2))
