namespace OpenTP.Simulation.Animation;

/// <summary>
/// Bounded 004025e5 JMP 004dfa30, with active 004df220 and 004decb0 carry.
/// Raw caller-owned channel image, startup PC53 arithmetic. No FPS, asset binding,
/// lifecycle, pose consumer or production tick is implied. The legacy signature
/// preserves a null third argument; the opt-in overload connects actual004de800
/// through the shared Carry core. Outer004e0450 remains separate.
/// </summary>
public static class NativeAnimationAdvanceCore
{
    private static readonly double Scale=BitConverter.UInt32BitsToSingle(0x42055555);
    private static readonly double ProgressScale=BitConverter.UInt32BitsToSingle(0x3cf5c28f);

    // Native __ftol returns a QWORD; consumers take low EAX, not a saturated int.
    private static uint Ftol(double value)
    {
        if(!double.IsFinite(value) || value>=9223372036854775808d || value< -9223372036854775808d)
            throw new NotSupportedException("Animation ftol outside admitted signed QWORD domain");
        return unchecked((uint)(long)Math.Truncate(value));
    }

    private static float Finite(NativeAnimationRequestImage image,uint p)
    {
        float value=image.Float(p);
        if(!float.IsFinite(value))throw new NotSupportedException("Nonfinite animation timing");
        return value;
    }

    private static uint Descriptor(NativeAnimationRequestImage image,uint model,uint animation,uint section)
    {
        if(animation>=12)throw new NotSupportedException("Unsupported current/queued animation");
        uint slot=checked(model+0x18+animation*12);
        if((image.Read(slot)&3)==0 || section>=image.Read(slot+4))throw new NotSupportedException("Invalid animation section");
        uint descriptor=image.Read(checked(image.Read(slot+8)+section*8+4));
        if(descriptor==0)throw new NotSupportedException("Null animation descriptor");
        _=image.Read(checked(descriptor+0x38));
        uint records=image.Read(descriptor+0x2c),count=image.Read16(descriptor+0x12);
        for(uint i=0;i<count;i++)
        {
            uint record=checked(records+i*64);
            _=image.Read(record);_=image.Read(checked(record+0x3c));
            _=image.Read(image.Read(record+0x3c));
        }
        return descriptor;
    }

    private static float Progress(NativeAnimationRequestImage image,uint state)
    {
        double elapsed=unchecked(image.Read(state+0x14)-image.Read(state+0x10));
        double scaled=elapsed*Finite(image,state+0xc);
        float value=(float)(scaled*ProgressScale);
        if(!float.IsFinite(value))throw new NotSupportedException("Animation progress overflow");
        return value;
    }

    private static void UpdateTiming(NativeAnimationRequestImage image,uint state,uint now)
    {
        uint flags=image.Read(state);
        if((flags&6)==0)
        {
            image.Write(state+0x14,now);image.Write(state+0x18,now);
            image.WriteFloat(state+0x20,Progress(image,state));
        }
        else if((flags&2)!=0)
        {
            image.Write(state+0x20,0);image.Write(state+0x14,image.Read(state+0x10));image.Write(state+0x18,now);
        }
        else
        {
            uint offset=Ftol(Finite(image,state+0x1c)*-Scale/Finite(image,state+0xc));
            image.Write(state+0x14,unchecked(image.Read(state+0x10)-offset));
            image.Write(state+0x20,image.Read(state+0x1c));image.Write(state+0x18,now);
        }
    }

    private static void Account(NativeAnimationRequestImage image,uint model)
    {
        if((image.Read(model+4)&0x1000000)!=0)return;
        uint owner=image.Read(image.Read(model+8)+4);
        image.Write(owner+0x30,image.Read(owner+0x30)&~0x80000u);
        uint count=image.Read16(model+0xe);image.Write(model+0x14,0);
        uint cursor=image.Read(model+0x10)+4;
        for(uint i=0;i<count;i++,cursor+=56)
            if(image.Read(cursor)<12)image.Write(model+0x14,unchecked(image.Read(model+0x14)+1));
        if(image.Read(model+0x14)!=0)
        {
            owner=image.Read(image.Read(model+8)+4);
            image.Write(owner+0x30,image.Read(owner+0x30)|0x80000);
        }
    }

    // Only the active branch missing from committed Request is supplied here.
    // The null third argument causes native advance to OR8 into replacement flags,
    // which explicitly suppresses 004de800 and section marking on that transition.
    private static void Transition(NativeAnimationRequestImage image,uint model,uint state,
        uint animation,uint section,uint flags,uint speed,uint primary,uint alternate,Action<uint,uint> apply,
        uint applyToken,uint scratch,uint scratchBytes,uint control,Action<uint,uint,uint>? traceCarry)
    {
        if(animation!=14 && applyToken!=0)
        {
            NativeAnimationCarryCore.Transition(image,model,state,animation,section,flags,speed,
                primary,alternate,scratch,scratchBytes,control,apply,traceCarry);
            return;
        }
        uint stateFlags=image.Read(state);
        stateFlags=(stateFlags&~1u)|(flags&1);
        stateFlags=(stateFlags&~0x20u)|((flags&4)<<3);
        image.Write(state,stateFlags);
        if(animation==14)
        {
            image.Write(state,image.Read(state)|0x14);
            uint now=image.Read((image.Read(state)&0x40)!=0 ? alternate : primary);
            image.Write(state+0x10,now);
            // 004df418: ID14 retains hold-start; it wins over hold-end.
            UpdateTiming(image,state,now);
        }
        else
        {
            uint descriptor=Descriptor(image,model,animation,section);
            float carry=(float)((double)Finite(image,state+0x20)-Finite(image,state+0x1c));
            image.Write(state,image.Read(state)&~6u);
            image.Write(state+8,section);image.Write(state+4,animation);image.Write(state+0xc,speed);
            uint difference=unchecked(image.Read(descriptor+8)-image.Read(descriptor+4));
            image.WriteFloat(state+0x1c,difference);
            // 004decb0 restart=0 compares carry to the unrounded uint duration.
            float bounded=carry>difference ? (float)difference : carry;
            uint offset=Ftol(bounded*Scale/Finite(image,state+0xc));
            uint start=unchecked(image.Read(state+0x14)-offset);
            image.Write(state+0x10,start);image.Write(state+0x18,start);
            if((image.Read(model+4)&0x8000)==0)image.WriteFloat(state+0x20,Progress(image,state));
            if((flags&8)==0)apply(descriptor,image.Read(model+8));
        }
        Account(image,model);
    }

    /// <param name="state">Exact retained 56-byte channel pointer; never reselected after callbacks.</param>
    /// <param name="primary">Address of the shared native a485e0 clock cell.</param>
    /// <param name="alternate">Address of the shared native a485e8 clock cell.</param>
    /// <param name="control">Address of the shared native a485f4 control word.</param>
    /// <param name="apply">Required actual section adapter, not a default no-op.</param>
    /// <param name="sample">Explicit unported 0040a6c3 pose consumer boundary.</param>
    /// <param name="secondary">Explicit unported 004097c8 boundary.</param>
    public static void Advance(NativeAnimationRequestImage image,uint model,uint state,uint primary,uint alternate,uint control,
        Action<uint,uint> apply,Action<uint,uint,uint,uint,uint> sample,Action<uint,uint,uint> secondary)
        =>Advance(image,model,state,primary,alternate,control,0,0,0,apply,sample,secondary);

    /// <summary>Opt-in native third-argument gate. Nonzero applyToken enables actual
    /// shared carry restoration and section marking; it is not a pose pointer here.
    /// Scratch is the explicitly mapped native a3cec4 allocation plus its capacity.
    /// All pose/secondary services remain required explicit caller providers.
    /// traceCarry is read-only instrumentation, never a substitute for Restore.</summary>
    public static void Advance(NativeAnimationRequestImage image,uint model,uint state,uint primary,uint alternate,uint control,
        uint applyToken,uint scratch,uint scratchBytes,Action<uint,uint> apply,
        Action<uint,uint,uint,uint,uint> sample,Action<uint,uint,uint> secondary,Action<uint,uint,uint>? traceCarry=null)
    {
        ArgumentNullException.ThrowIfNull(image);ArgumentNullException.ThrowIfNull(apply);
        ArgumentNullException.ThrowIfNull(sample);ArgumentNullException.ThrowIfNull(secondary);
        if(model==0)return;
        if((image.Read(model+0xfc)&0xff)==1)return;
        uint current=image.Read(state+4);
        if(current==12)return;
        if((image.Read(model+4)&0x8018)!=0)throw new NotSupportedException("Static/activation/retirement model branch not admitted");
        _=Descriptor(image,model,current,image.Read(state+8));
        float speed=Finite(image,state+0xc),end=Finite(image,state+0x1c);
        _=Finite(image,state+0x20);_=Finite(image,state+0x30);
        uint stateFlags=image.Read(state),queued=image.Read(state+0x24);
        if(queued!=12)_=Descriptor(image,model,queued,image.Read(state+0x28));
        uint now=image.Read((stateFlags&0x40)!=0 ? alternate : primary);
        // Pre-admit numerical effects (including later catchup) before timing writes.
        // Follow the native hold branch before numerical admission: held progress
        // never evaluates elapsed*speed (004dfb29..004dfba8). The ordinary path
        // rounds to binary32 before comparing against span, just like FSTP32.
        double candidate;
        if((stateFlags&2)!=0)candidate=0;
        else if((stateFlags&4)!=0)candidate=end;
        else
        {
            double scaled=unchecked(now-image.Read(state+0x10))*(double)speed;
            candidate=(float)(scaled*ProgressScale);
        }
        if(!float.IsFinite((float)candidate))throw new NotSupportedException("Animation progress overflow");
        if((stateFlags&6)==4 || candidate>end && (stateFlags&3)==0 && queued==12)
            _=Ftol(end*-Scale/speed);
        if(candidate>end && (queued!=12 || (stateFlags&1)!=0))
        {
            uint target=queued==12 ? current : queued;
            uint section=queued==12 ? image.Read(state+8) : image.Read(state+0x28);
            uint desc=Descriptor(image,model,target,section);
            float selectedSpeed=Finite(image,state+0x30);
            if(queued==12 && selectedSpeed==0)selectedSpeed=speed;
            uint duration=unchecked(image.Read(desc+8)-image.Read(desc+4));
            float carry=(float)((float)candidate-end);
            _=Ftol(Math.Min(carry,(double)duration)*Scale/selectedSpeed);
        }
        UpdateTiming(image,state,now);
        bool transitioned=false;
        if(image.Float(state+0x20)>image.Float(state+0x1c))
        {
            if(current==0)image.Write(state,stateFlags|8);
            if(queued!=12)
            {
                Transition(image,model,state,queued,image.Read(state+0x28),image.Read(state+0x2c)|(applyToken==0 ? 8u : 0),image.Read(state+0x30),primary,alternate,apply,applyToken,scratch,scratchBytes,control,traceCarry);
                image.Write(state+0x24,12);image.Write(state+0x28,0);image.Write(state+0x30,0);
            }
            else if((image.Read(state)&1)!=0)
            {
                uint selected=image.Read(state+0x30);
                if(image.Float(state+0x30)==0)selected=image.Read(state+0xc);
                Transition(image,model,state,current,image.Read(state+8),applyToken==0 ? 9u : 1u,selected,primary,alternate,apply,applyToken,scratch,scratchBytes,control,traceCarry);
            }
            else Transition(image,model,state,14,0,applyToken==0 ? 8u : 0,0x3f800000,primary,alternate,apply,applyToken,scratch,scratchBytes,control,traceCarry);
            transitioned=true;
        }
        if(image.Read(state+4)!=0 && (image.Read(state)&8)!=0)
        {
            image.Write(model+4,image.Read(model+4)|0x40000000);image.Write(state,image.Read(state)&~8u);
        }
        current=image.Read(state+4);
        uint selectedDescriptor=current==12 ? 0 : Descriptor(image,model,current,image.Read(state+8));
        if(transitioned && current!=12)UpdateTiming(image,state,now);
        // 004dfde5: force-update wins; otherwise applyToken and hold-end/dirty gate.
        uint postFlags=image.Read(state);
        if((image.Read(model+4)&0x400000)!=0 || applyToken!=0 && ((postFlags&4)==0 || (postFlags&0x10)!=0))
        {
            uint resource=image.Read(model+8);
            if(selectedDescriptor!=0)
            {
                uint records=image.Read(selectedDescriptor+0x2c);
                for(uint i=0;i<image.Read16(selectedDescriptor+0x12);i++,records+=64)
                    sample(state,image.Read(resource+4),selectedDescriptor,image.Read(records+0x3c),records);
                if((image.Read(selectedDescriptor)&2)!=0 && (image.Read(control)&8)==0)
                    secondary(image.Read(resource+4),selectedDescriptor,state);
            }
            image.Write(state+0x34,selectedDescriptor);image.Write(state,image.Read(state)&~0x10u);
        }
    }
}
