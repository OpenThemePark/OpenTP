using System.Buffers.Binary;

namespace OpenTP.Simulation.Animation;

/// <summary>Caller-owned raw native image; not an HMP or MD2 object binding.</summary>
public sealed class NativeAnimationRequestImage(uint address, byte[] bytes)
{
    public byte[] Bytes { get; } = bytes ?? throw new ArgumentNullException(nameof(bytes));
    private Span<byte> At(uint pointer, int length)
    {
        ulong offset = (ulong)pointer - address;
        if (pointer < address || offset + (uint)length > (ulong)Bytes.Length)
            throw new NotSupportedException($"Unmapped animation image address {pointer:x8}");
        return Bytes.AsSpan((int)offset, length);
    }
    public byte Read8(uint pointer) => At(pointer,1)[0];
    public void Write8(uint pointer,byte value) => At(pointer,1)[0]=value;
    public uint Read(uint pointer) => BinaryPrimitives.ReadUInt32LittleEndian(At(pointer,4));
    public ushort Read16(uint pointer) => BinaryPrimitives.ReadUInt16LittleEndian(At(pointer,2));
    public void Write(uint pointer, uint value) => BinaryPrimitives.WriteUInt32LittleEndian(At(pointer,4),value);
    public float Float(uint pointer) => BitConverter.UInt32BitsToSingle(Read(pointer));
    public void WriteFloat(uint pointer, float value) => Write(pointer,BitConverter.SingleToUInt32Bits(value));
}

/// <summary>
/// Bounded 004022a7 -> 004df610 request-state port, with the idle-entry branch of
/// 004df220 and restart branch of 004decb0. See native-animation-request.md.
/// Requires original startup PC53 arithmetic; no FPS/frame-count interpretation.
/// No production engine adapter, frame tick, queue consumption or renderer.
/// </summary>
public static class NativeAnimationRequestCore
{
    private static readonly double DurationScale = BitConverter.UInt32BitsToSingle(0x42055555);
    private static readonly double ProgressScale = BitConverter.UInt32BitsToSingle(0x3cf5c28f);

    /// <summary>Opt-in live-clock request with actual baseline restoration. The legacy
    /// Request signature/admission is preserved. Clocks are mapped cell addresses.</summary>
    public static uint RequestLive(NativeAnimationRequestImage image,uint model,int animationId,int sectionIndex,
        uint flags,uint speedBits,uint channel,uint primary,uint alternate,uint scratch,uint scratchBytes,uint control,
        Action<uint,uint> attach,Action<uint,uint,uint>? traceCarry=null)
    {
        ArgumentNullException.ThrowIfNull(image);ArgumentNullException.ThrowIfNull(attach);
        if(channel>=image.Read16(model+0xe))throw new NotSupportedException("Channel outside native allocation");
        if((image.Read(model+4)&8)!=0)throw new NotSupportedException("Activation branch not admitted");
        uint state=checked(image.Read(model+0x10)+channel*56),current=image.Read(state+4);
        if(current==12)return Request(image,model,animationId,sectionIndex,flags,speedBits,channel,image.Read(primary),image.Read(alternate),attach);
        if(current>=12 || (uint)animationId>12)throw new NotSupportedException("Special/invalid animation ID not admitted");
        _=Descriptor(image,model,current,image.Read(state+8));
        float end=image.Float(state+0x1c),progress=image.Float(state+0x20);
        if(!float.IsFinite(end) || !float.IsFinite(progress))throw new NotSupportedException("Nonfinite active timing");
        if(progress<=end && (image.Read(state)&6)==0 && (flags&2)==0)
            return Request(image,model,animationId,sectionIndex,flags,speedBits,channel,image.Read(primary),image.Read(alternate),attach);
        if((flags&2)!=0)
        {
            image.Write(state+0x24,12);image.Write(state+0x28,0);image.Write(state+0x30,0);
        }
        uint result=NativeAnimationCarryCore.Transition(image,model,state,unchecked((uint)animationId),unchecked((uint)sectionIndex),
            flags,speedBits,primary,alternate,scratch,scratchBytes,control,attach,traceCarry);
        return result==0 ? 1000u : result;
    }

    private static uint Descriptor(NativeAnimationRequestImage image, uint model, uint animation, uint section)
    {
        if (animation >= 12) throw new NotSupportedException("Animation descriptor outside admitted 0..11 table");
        uint slot=unchecked(model+0x18+animation*12);
        if ((image.Read(slot)&3)==0 || section>=image.Read(slot+4))
            throw new NotSupportedException("Missing or out-of-range animation section");
        uint pointer=image.Read(unchecked(image.Read(slot+8)+section*8+4));
        if (pointer==0) throw new NotSupportedException("Null section descriptor not admitted");
        return pointer;
    }

    private static uint Duration(NativeAnimationRequestImage image, uint descriptor)
    {
        uint difference=unchecked(image.Read(descriptor+8)-image.Read(descriptor+4));
        return unchecked((uint)(long)Math.Truncate(difference*DurationScale));
    }

    /// <param name="attach">Required live 00409b79 boundary (section descriptor, resource),
    /// not a no-op default. Callback writes are not rolled back and are reloaded where native does.</param>
    public static uint Request(NativeAnimationRequestImage image, uint model, int animationId,
        int sectionIndex, uint flags, uint speedBits, uint channel, uint clock, uint alternateClock,
        Action<uint,uint> attach)
    {
        ArgumentNullException.ThrowIfNull(image);
        ArgumentNullException.ThrowIfNull(attach);
        if (channel>=image.Read16(model+0xe)) throw new NotSupportedException("Channel outside native allocation");
        if ((image.Read(model+4)&8)!=0) throw new NotSupportedException("0040b186 activation branch not admitted");
        uint animation=unchecked((uint)animationId),section=unchecked((uint)sectionIndex);
        if (animation>12) throw new NotSupportedException("Special/invalid animation ID not admitted");
        uint state=unchecked(image.Read(model+0x10)+channel*56);
        uint current=image.Read(state+4);
        if (current!=12)
        {
            if (current>=12) throw new NotSupportedException("Unsupported current animation descriptor");
            uint slot=unchecked(model+0x18+current*12);
            float end=image.Float(state+0x1c),progress=image.Float(state+0x20);
            if (!float.IsFinite(end) || !float.IsFinite(progress))
                throw new NotSupportedException("Nonfinite active timing");
            if ((image.Read(slot)&3)==0 || image.Read(state+8)>=image.Read(slot+4) ||
                progress>end || (image.Read(state)&6)!=0 || (flags&2)!=0)
                throw new NotSupportedException("Active immediate/carry/stop transition not admitted");
            // 004df6be..004df747: this is a pending request, NOT a busy boolean.
            double remaining=((double)end-progress)*DurationScale;
            if (remaining>=long.MaxValue) throw new NotSupportedException("Remaining duration outside admitted ftol domain");
            image.Write(state+0x2c,flags);image.Write(state+0x24,animation);
            image.Write(state+0x28,section);image.Write(state+0x30,speedBits);
            uint queuedResult=unchecked((uint)(long)Math.Truncate(remaining));
            if (animation!=12)
            {
                uint targetSlot=unchecked(model+0x18+animation*12);
                if ((image.Read(targetSlot)&3)!=0 && section<image.Read(targetSlot+4))
                    return unchecked(queuedResult+Duration(image,Descriptor(image,model,animation,section)));
            }
            return unchecked(queuedResult+1000);
        }
        uint descriptor=animation==12 ? 0 : Descriptor(image,model,animation,section);
        float speed=BitConverter.UInt32BitsToSingle(speedBits);
        if (animation!=12 && !float.IsFinite(speed)) throw new NotSupportedException("Nonfinite immediate speed");
        // Pre-read descriptor words before effects: raw-pointer validity is an admission.
        if (descriptor!=0) { _=image.Read(descriptor+4); _=image.Read(descriptor+8); }

        if ((flags&2)!=0)
        {
            image.Write(state+0x24,12);image.Write(state+0x28,0);image.Write(state+0x30,0);
        }
        uint stateFlags=image.Read(state);
        stateFlags=(stateFlags&~1u)|(flags&1);
        stateFlags=(stateFlags&~0x20u)|((flags&4)<<3);
        image.Write(state,stateFlags);
        if (animation==12)
        {
            image.Write(state+4,12);
            image.Write(state+0x10,0);image.Write(state+0x14,0);image.Write(state+0x18,0);
            image.Write(state+0xc,0x3f800000);image.Write(state+0x20,0);
        }
        else
        {
            image.Write(state+8,section);image.Write(state+4,animation);image.Write(state+0xc,speedBits);
            // 004decb0's restart=1 path: wrap32 difference, uint FILD, binary32 duration.
            uint difference=unchecked(image.Read(descriptor+8)-image.Read(descriptor+4));
            image.WriteFloat(state+0x1c,difference);
            uint selectedClock=(image.Read(state)&0x40)!=0 ? alternateClock : clock;
            image.Write(state+0x10,selectedClock);image.Write(state+0x18,selectedClock);image.Write(state+0x14,selectedClock);
            if ((image.Read(model+4)&0x8000)==0)
            {
                double elapsed=unchecked(image.Read(state+0x14)-image.Read(state+0x10));
                double scaled=elapsed*image.Float(state+0xc);
                image.WriteFloat(state+0x20,(float)(scaled*ProgressScale));
            }
            if ((flags&8)==0) attach(descriptor,image.Read(model+8));
        }
        // 004df44a: reload the model flag and channel table AFTER the callback.
        if ((image.Read(model+4)&0x1000000)==0)
        {
            uint owner=image.Read(image.Read(model+8)+4);
            image.Write(owner+0x30,image.Read(owner+0x30)&~0x80000u);
            uint count=image.Read16(model+0xe);
            image.Write(model+0x14,0);
            uint cursor=unchecked(image.Read(model+0x10)+4);
            for (uint i=0;i<count;++i,cursor=unchecked(cursor+56))
                if (image.Read(cursor)<12) image.Write(model+0x14,unchecked(image.Read(model+0x14)+1));
            if (image.Read(model+0x14)!=0)
            {
                owner=image.Read(image.Read(model+8)+4);
                image.Write(owner+0x30,image.Read(owner+0x30)|0x80000);
            }
        }
        // ESI retains the originally selected state, even if attach replaces model+10.
        current=image.Read(state+4);
        uint result=0;
        if (current!=12 && current<12)
        {
            uint slot=unchecked(model+0x18+current*12);
            if ((image.Read(slot)&3)!=0 && image.Read(state+8)<image.Read(slot+4))
                result=Duration(image,Descriptor(image,model,current,image.Read(state+8)));
        }
        else if (current!=12) throw new NotSupportedException("Callback selected an unsupported descriptor");
        return result==0 ? 1000u : result;
    }
}
