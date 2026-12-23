namespace OpenTP.Simulation.Animation;

/// <summary>0040bbb8 JMP 004de800. Caller-admitted raw mapped baseline/live arrays;
/// not HMP/MD2 binding or pose evaluation. Native clears count BYTES in scratch,
/// then indexes DWORDs; scratchBytes admits those actual accesses, not a repair.
/// Invalid accesses throw; effects already performed are not rolled back.</summary>
public static class NativeAnimationCarryCore
{
    private static readonly double Scale=BitConverter.UInt32BitsToSingle(0x42055555);
    private static readonly double ProgressScale=BitConverter.UInt32BitsToSingle(0x3cf5c28f);
    private static uint Ftol(double value)
    {
        if(!double.IsFinite(value) || value>=9223372036854775808d || value< -9223372036854775808d)
            throw new NotSupportedException("Carry ftol outside signed QWORD domain");
        return unchecked((uint)(long)Math.Truncate(value));
    }
    private static uint Descriptor(NativeAnimationRequestImage image,uint model,uint animation,uint section)
    {
        if(animation>=12)throw new NotSupportedException("Special animation descriptor not admitted");
        uint slot=checked(model+0x18+animation*12);
        if((image.Read(slot)&3)==0 || section>=image.Read(slot+4))throw new NotSupportedException("Missing carry descriptor");
        uint descriptor=image.Read(checked(image.Read(slot+8)+section*8+4));
        if(descriptor==0)throw new NotSupportedException("Null carry descriptor");
        return descriptor;
    }
    /// <summary>004df220 ordinary active transition, including actual004de800 and
    /// restart0 004decb0. Special13/14 remain explicit unsupported branches.
    /// traceCarry is instrumentation only and must not mutate the image.</summary>
    public static uint Transition(NativeAnimationRequestImage image,uint model,uint state,uint animation,uint section,
        uint flags,uint speedBits,uint primary,uint alternate,uint scratch,uint scratchBytes,uint control,
        Action<uint,uint> attach,Action<uint,uint,uint>? traceCarry=null)
    {
        ArgumentNullException.ThrowIfNull(image);ArgumentNullException.ThrowIfNull(attach);
        if(animation>12)throw new NotSupportedException("Special carry transition not admitted");
        uint current=image.Read(state+4);
        uint old=current==12 ? 0 : Descriptor(image,model,current,image.Read(state+8));
        uint descriptor=animation==12 ? 0 : Descriptor(image,model,animation,section);
        float end=image.Float(state+0x1c),progress=image.Float(state+0x20),speed=BitConverter.UInt32BitsToSingle(speedBits);
        if(!float.IsFinite(end) || !float.IsFinite(progress) || (descriptor!=0 && !float.IsFinite(speed)))
            throw new NotSupportedException("Nonfinite carry timing");
        bool restart=old==0 || progress<=end;
        float carry=old!=0 && progress>end ? (float)((double)progress-end) : 0;
        if(!float.IsFinite(carry))throw new NotSupportedException("Carry subtraction overflow");
        uint difference=descriptor==0 ? 0 : unchecked(image.Read(descriptor+8)-image.Read(descriptor+4));
        uint offset=descriptor!=0 && !restart ? Ftol((carry>difference ? (float)difference : carry)*Scale/speed) : 0;
        uint value=image.Read(state);
        image.Write(state,(value&~0x21u)|(flags&1)|((flags&4)<<3));
        if(old!=0 && descriptor!=0)image.Write(state,image.Read(state)&~6u);
        if(old!=0 && (flags&12)==0)
        {
            traceCarry?.Invoke(model,old,descriptor);
            Restore(image,model,old,descriptor,scratch,scratchBytes,control);
        }
        if(descriptor==0)
        {
            image.Write(state+4,12);image.Write(state+0x10,0);image.Write(state+0x14,0);image.Write(state+0x18,0);
            image.Write(state+0xc,0x3f800000);image.Write(state+0x20,0);
        }
        else
        {
            image.Write(state+8,section);image.Write(state+4,animation);image.Write(state+0xc,speedBits);
            image.WriteFloat(state+0x1c,difference);
            if(restart)
            {
                uint now=image.Read((image.Read(state)&0x40)!=0 ? alternate : primary);
                image.Write(state+0x10,now);image.Write(state+0x18,now);image.Write(state+0x14,now);
            }
            else
            {
                uint start=unchecked(image.Read(state+0x14)-offset);
                image.Write(state+0x10,start);image.Write(state+0x18,start);
            }
            if((image.Read(model+4)&0x8000)==0)
            {
                double elapsed=unchecked(image.Read(state+0x14)-image.Read(state+0x10));
                double scaled=elapsed*image.Float(state+0xc);
                float published=(float)(scaled*ProgressScale);
                if(!float.IsFinite(published))throw new NotSupportedException("Carry progress overflow");
                image.WriteFloat(state+0x20,published);
            }
            if((flags&8)==0)attach(descriptor,image.Read(model+8));
        }
        if((image.Read(model+4)&0x1000000)==0)
        {
            uint owner=image.Read(image.Read(model+8)+4);
            image.Write(owner+0x30,image.Read(owner+0x30)&~0x80000u);
            uint count=image.Read16(model+0xe),cursor=image.Read(model+0x10)+4;
            image.Write(model+0x14,0);
            for(uint i=0;i<count;i++,cursor+=56)
                if(image.Read(cursor)<12)image.Write(model+0x14,unchecked(image.Read(model+0x14)+1));
            if(image.Read(model+0x14)!=0)
            {
                owner=image.Read(image.Read(model+8)+4);image.Write(owner+0x30,image.Read(owner+0x30)|0x80000);
            }
        }
        current=image.Read(state+4);
        if(current==12)return 0;
        uint slot=checked(model+0x18+current*12);
        if(current>=12 || (image.Read(slot)&3)==0 || image.Read(state+8)>=image.Read(slot+4))return 0;
        uint final=Descriptor(image,model,current,image.Read(state+8));
        return Ftol(unchecked(image.Read(final+8)-image.Read(final+4))*Scale);
    }
    private static uint Record(NativeAnimationRequestImage image,uint owner,uint index)
    {
        uint split=image.Read16(owner+0x44),total=image.Read16(owner+0x42);
        if(split>total || index>=total)throw new NotSupportedException("Carry index outside admitted owner array");
        return index<split ? checked(image.Read(owner+0x70)+index*0xa0) : checked(image.Read(owner+0x74)+(index-split)*0x58);
    }

    public static void Restore(NativeAnimationRequestImage image,uint model,uint oldDescriptor,uint newDescriptor,
        uint scratch,uint scratchBytes,uint control)
    {
        ArgumentNullException.ThrowIfNull(image);
        if(oldDescriptor==0 || scratch==0)throw new NotSupportedException("Null carry allocation");
        uint baseline=image.Read(image.Read(image.Read(model)+8)+4);
        uint live=image.Read(image.Read(model+8)+4);
        uint localControl=image.Read(control),modelFlags=image.Read(model+4);
        uint Scratch(uint index)
        {
            if((ulong)index*4+4>scratchBytes)throw new NotSupportedException("Carry scratch DWORD outside admitted capacity");
            return checked(scratch+index*4);
        }
        void Copy(uint from,uint to,uint size)
        {
            // REP MOVSD is a forward, sequential DWORD copy (not memmove).
            for(uint i=0;i<size;i+=4)image.Write(checked(to+i),image.Read(checked(from+i)));
        }
        if((modelFlags&8)!=0)
            for(uint i=0;i<image.Read16(live+0x42);i++)
            {
                uint p=Record(image,live,i);image.Write(p,image.Read(p)&~0x10u);
            }
        else if((modelFlags&0x100000)!=0)localControl|=1;
        uint clearMask=(image.Read(live+0x30)&4)!=0 ? 0x800000u : 0xf40000u;
        uint selections=image.Read(oldDescriptor+0x38),selectedCount=image.Read16(oldDescriptor+0x1a);
        for(uint i=0;i<selectedCount;i++)
        {
            uint p=Record(image,live,image.Read16(selections+i*2));
            if((image.Read(p)&0x80000000)==0)image.Write(p,image.Read(p)&~0x10u);
        }
        uint count=image.Read16(oldDescriptor+0x12),records=image.Read(oldDescriptor+0x2c);
        if(count>scratchBytes)throw new NotSupportedException("Carry scratch byte clear outside admitted capacity");
        for(uint i=0;i<count;i++)image.Write8(checked(scratch+i),0);
        for(uint i=0;i<count;i++)
        {
            uint r=checked(records+i*64),index=image.Read16(r+0x14);
            image.Write(Scratch(index),image.Read(r+4));
            uint p=Record(image,live,index),value=image.Read(p)&~clearMask;
            image.Write(p,value);
            if((value&0x80000000)==0)image.Write(p,value&~0x10u);
        }
        if((localControl&1)==0 || (image.Read(live+0x30)&4)!=0)
        {
            if(newDescriptor!=0)
            {
                uint next=image.Read(newDescriptor+0x2c);
                for(uint i=0;i<image.Read16(newDescriptor+0x12);i++)
                {
                    uint r=checked(next+i*64),p=Scratch(image.Read16(r+0x14));
                    image.Write(p,image.Read(p)&~image.Read(r+4));
                }
            }
            for(uint i=0;i<count;i++)
            {
                uint index=image.Read16(checked(records+i*64+0x14));
                uint to=Record(image,live,index),from=Record(image,baseline,index),mask=image.Read(Scratch(index));
                if((mask&0x289)!=0)
                    foreach(uint off in new uint[]{0x10,0x14,0x18,0x20,0x24,0x28,0x30,0x34,0x38,0x40,0x44,0x48})
                        image.Write(to+off,image.Read(from+off));
                if((mask&0x11000)!=0 && (index>=image.Read16(live+0x44) || index>=image.Read16(baseline+0x44)))
                    throw new NotSupportedException("Vertex payload on secondary record not admitted");
                if((mask&0x1000)!=0)
                {
                    uint dst=image.Read(to+0x60),src=image.Read(from+0x60);
                    uint length=((uint)image.Read16(to+0x58)+3)/4*48;
                    if(dst!=0 && src!=0 && length!=0)Copy(src,dst,length);
                    Copy(from+0x78,to+0x78,24);
                }
                if((mask&0x10000)!=0)
                {
                    uint dst=image.Read(to+0x68),src=image.Read(from+0x68);
                    uint length=((uint)image.Read16(to+0x5e)+3)/4*32;
                    if(dst!=0 && src!=0 && length!=0)Copy(src,dst,length);
                }
            }
        }
        if((image.Read8(oldDescriptor)&2)!=0 && (image.Read(control)&8)==0)
        {
            uint p=image.Read(live+0x50);
            for(uint i=0;i<image.Read16(live+0x36);i++,p+=8)
                if((image.Read8(p)&0x40)!=0)
                {
                    image.Write8(p+1,(byte)(image.Read8(p+1)|4));
                    image.Write8(p+2,0);image.Write8(p+3,0);
                }
        }
    }
}
