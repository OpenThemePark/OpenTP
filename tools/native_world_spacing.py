"""Measure the centre distance of each pair of suspended cars on World PC.
Setup like native_world_suspended.py. Set the sample pitch to 3, then to 1
to cross-check that the offset in world units does not depend on sampling.
"""
from native_world_suspended import (fields,files,root,Payload,Model,struct,write,read,stage,u,put,CW,BP,SI,DI,BX,run)
from unicorn.x86_const import UC_X86_REG_ECX as CX
def main():
    u.reg_write(CW, 0x27f)
    run(0x4708d0,4096)
    train,ctrl,cars,context,handle,instance,md,frame=[0x1400000+j*0x10000 for j in range(8)]
    roles=set()
    for wad in sorted((root / "data/levels").glob("*/rides/*")):
        if wad.suffix.lower() != '.wad':continue
        members=dict(files(wad));spec=fields(members.get("coaster.sam", b""))
        if spec.get('scoastertype.bissuspendedcoaster')!='1':continue
        ride=int(fields(members[wad.stem.lower()+'.sam'])['info.id'])
        assert all(spec['straintype.ui'+role+'cartypeindex']=='0' for role in ('front','centre','rear'))
        count=int(spec['straintype.uimaxcars'])
        model=Model(Payload(members[spec['ascartypes[0].pcmeshfilename'].lower()+'.md2']))
        add=tuple(float(spec['ascartypes[0].f'+end+'distanceadd']) for end in ('front','rear'))
        u.mem_write(md,model.data);put(md+0x78,md+model.root)
        put(handle+8,instance);put(instance+4,md)
        u.reg_write(BP,ctrl);u.reg_write(BX,handle)
        write(ctrl+0x10,'ff',*add)
        stage(0x43017d,0x4301be)
        nose,tail=read(ctrl+0x24,'ff')
        box=struct.unpack_from('<6f',model.data,0x80)
        expect=box[5]-box[2]+sum(add)
        assert abs(nose+tail-expect)<.00001
        for sampling in (3,1):
            put(train+12,count);put(train+0x28,cars);write(train+0x30,'f',0)
            for i in range(count):put(cars+i*0x60+4,ctrl)
            write(context+0xac,'f',sampling)
            u.reg_write(SI,train);u.reg_write(DI,context);u.reg_write(CX,0)
            stage(0x43cbda,0x43cc23)
            positions=[read(cars+0x60*i+0x40,'f')[0]*sampling for i in range(count)]
            assert all(abs((count-i-1)*expect-x)<.00001 for i,x in enumerate(positions))
            print(ride,sampling,'expected',expect,'cars',positions)
        roles.add(ride)
    assert roles=={1190,3180}
if __name__=='__main__':main()
