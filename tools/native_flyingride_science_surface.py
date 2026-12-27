"""Science 1170. Execute the terrain reader with actual HMP pixels, at a controlled
elevation of -7.445012. Station origin is the recorded corner, not its marker.
Compare the same address through direct surface and object ownership, with both
values of the special flag. No game functions are replaced."""
import hashlib
import struct
from pathlib import Path
from native_path_search_x86_oracle import Native, ROOT, EXE_SHA256, TILES, EXTRA, STACK, STOP
from unicorn.x86_const import UC_X86_REG_EAX, UC_X86_REG_EIP, UC_X86_REG_ESP, UC_X86_REG_FPCW

def sample(path):
    u = Native().uc
    data = path.read_bytes()
    print("Game.exe",EXE_SHA256,"tourride.hmp",hashlib.sha256(data).hexdigest())
    width,depth = struct.unpack_from("<HH",data,8)
    pixels = struct.unpack_from("<I",data,0x10)[0]
    assert (width,depth)==(5,7)
    def put(addr,*values):
        u.mem_write(addr,struct.pack("<"+"I"*len(values),*values))
    owner,wrapper,descriptor,record,grid,obj,definition=[EXTRA+0x1000*i for i in range(1,8)]
    u.mem_write(TILES,bytes(0x200000))
    put(0xaa1484,TILES)
    put(0x9d94b4,277500,10500,244500,10500)
    put(0xa2abe4,96)
    put(0xa2ac44,85)
    put(0xa025d0,0,0,0)
    put(0xa327a4+39*4,owner)
    put(owner+8,wrapper)
    put(owner+0xcc,grid)
    put(wrapper+4,descriptor)
    put(wrapper+0x10,0)
    put(descriptor+0x78,record)
    u.mem_write(record+0x40,struct.pack('<fff',780,-7.445012,230))
    u.mem_write(grid,data)
    put(grid+0x10,grid+pixels)
    put(0xaa18b0+19*20,obj)
    put(obj,19|(3<<16))
    put(obj+4,128|(78<<8)|(128<<16)|(23<<24))
    put(obj+0x14,1170<<16)
    put(obj+0x28,39)
    put(0xa09ac8+0x938,1170,definition)
    put(definition+0x34,0,0)
    put(TILES+0x418+3023*72+0x28,19)
    u.reg_write(UC_X86_REG_FPCW,0x27f)
    results=[]
    for direct,override in ((0,0),(0,1),(39,0)):
        put(definition+0x4c,override)
        costs=[]
        for z in range(23,30):
            for x in range(78,83):
                index = 1+128*z+x
                put(TILES+0x418+index*72+8, 9 if (x,z)==(80,23) else 10 if (x,z)==(80,29) else 4)
                put(TILES+0x418+index*72+0x10,3023)
                put(TILES+0x120438+index*40+4,direct)
                sp=STACK+0x8000
                put(sp,STOP,x*3000+1500,z*3000+1500)
                u.reg_write(UC_X86_REG_ESP,sp)
                u.emu_start(0x6b4df0,STOP,count=5000)
                assert u.reg_read(UC_X86_REG_EIP)==STOP
                costs.append(struct.unpack("<i",struct.pack("<I",u.reg_read(UC_X86_REG_EAX)))[0])
        results.append(costs)
    assert results[0]==results[1]==results[2]
    control=results[0]
    print('costs',control)
    sha=hashlib.sha256(struct.pack('<35i',*control)).hexdigest()
    assert sha=='921d1802928b85610c199e73395d595fc8259b0cefef95c35341130d98eb4d81'
    print('sha256',sha)

def bounds():
    native=Native()
    u=native.uc
    def put(addr,*values):
        u.mem_write(addr,struct.pack("<"+"I"*len(values),*values))
    data=(ROOT/"extracted/Data/levels/science/terrain/base.MD2").read_bytes()
    settings=(ROOT/"OGData/Data/levels/science/Standard.sam").read_text(encoding="latin1")
    info={line.split()[0]:int(line.split()[1]) for line in settings.splitlines() if line.startswith("MapInfo.Heightfield")}
    dims=tuple(info["MapInfo.Heightfield"+s] for s in ("XStart","YStart","Width","Height"))
    assert dims==(0,0,96,85)
    grid=struct.unpack_from("<I",data,0x6c)[0]
    corners,flags=struct.unpack_from("<II",data,grid+0x28)
    u.mem_write(EXTRA,data)
    put(0xa2b1e4,EXTRA)
    put(EXTRA+0x6c,EXTRA+grid)
    put(EXTRA+grid+0x28,EXTRA+corners,EXTRA+flags)
    u.mem_write(TILES,bytes(0x200000))
    put(0xaa1484,TILES)
    put(0xa0259c,*dims)
    u.mem_write(0xb8ec28,bytes(99*4))
    u.reg_write(UC_X86_REG_FPCW,0x027f)
    sp=STACK+0x8000
    u.reg_write(UC_X86_REG_ESP,sp)
    u.emu_start(0x4b053b,0x4b05ca,count=1000)
    assert u.reg_read(UC_X86_REG_EIP)==0x4b05ca
    native.call(0x6b2550)
    limit=struct.unpack("<4i",u.mem_read(0x9d94b4,16))
    print("006b2550 limits (maxX,minX,maxZ,minZ)",limit)
    assert limit==(277500,10500,244500,10500)
    costs=bytearray()
    for z in range(dims[3]):
        for x in range(dims[2]):
            put(sp,STOP,x*3000+1500,z*3000+1500)
            u.reg_write(UC_X86_REG_ESP,sp)
            u.emu_start(0x6b4df0,STOP,count=5000)
            assert u.reg_read(UC_X86_REG_EIP)==STOP
            costs+=struct.pack("<I",u.reg_read(UC_X86_REG_EAX))
    sha=hashlib.sha256(costs).hexdigest()
    assert sha=="582c9ec4bb9de3fda115ef5dba15ba1ce4eacb1b8bc51c63e60a9974b29fd61f"
    print("navigation grid",sha)

if __name__=="__main__":
    bounds()
    sample(ROOT/"extracted/Data/levels/science/rides/tourride/tourride.hmp")
