"""Exercise the actual UI speed-apply arm and script scheduler with a live vehicle.
The contexts are synthetic. The native script serial is an explicit input.
The RSE bytecode section is empty to isolate the speed broadcast.
"""
import contextlib, io, struct
from native_bumper_x86_oracle import OPEN, SPEED, BOARD, ADD, DURATION, START, TICK, RIDES, VEHICLES, CONFIG
from native_path_search_x86_oracle import STACK, EXE_SHA256
from native_scarab_x86_oracle import build, N
from native_water_track_x86_oracle import Water
from unicorn.x86_const import UC_X86_REG_ESP, UC_X86_REG_EIP

def run(kind, serial):
    if kind == -4:
        native = N
        with contextlib.redirect_stdout(io.StringIO()):
            handle = build()
        native.call(OPEN, handle)
    else:
        native = Water()
        assert native.scenario(0, -1, None)['complete']
        handle = native.dword(CONFIG+0x1030)
    native.call(SPEED,handle,60)
    assert native.call(BOARD,handle,54)
    assert native.call(ADD,handle,0)
    if kind == -4:
        native.call(DURATION,handle,-4)
        native.call(START,handle)
    uc=native.uc
    ctx=CONFIG+0x16000
    entity=ctx+0x1000
    def put(p,v):uc.mem_write(p,struct.pack('<I',v))
    def controls():return struct.unpack('<5i',uc.mem_read(RIDES+0x1c,20))
    def position():return struct.unpack('<2i',uc.mem_read(VEHICLES+0x34,8))
    uc.mem_write(ctx,bytes(0x200))
    for p,v in [(0xb8c5b8,1),(0xb8c5c8,ctx),(0xb8c5bc,0),(ctx+8,serial),
                (ctx+0xac,7),(entity+0x30,handle),(0xaa18b0+7*20,entity),
                (0xa5960c,entity),(entity+0x2c,serial),(0xa6bbf0,75)]:
        put(p,v)
    uc.reg_write(UC_X86_REG_ESP,STACK+0x8000)
    uc.emu_start(0x57fee0,0x57fef3,count=1000)
    assert uc.reg_read(UC_X86_REG_EIP)==0x57fef3
    assert native.dword(entity+0x6c)==75 and native.dword(ctx+0xc0)&0xffff==75
    before=controls()
    assert before[0]==60
    due=(serial&7) or 8
    for tick in range(1,18):
        native.call(TICK)
        p=position()
        native.call(0x6a6cf0)
        assert p==position()
        assert controls()[0]==(60 if tick<due else 75),(tick,controls())
    print(kind,serial,due,before,controls(),position())

print(EXE_SHA256)
for kind in (-4,-5):
    for serial in (3,8):
        run(kind,serial)
