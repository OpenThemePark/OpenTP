using OpenTP.Simulation.FlyingRides;

namespace OpenTP.Simulation.Animation;

/// <summary>
/// Game.exe 0040299b -> 004e0a70: broadcast a binary32 word to channel+30.
/// This writes pending-request speed, not animation advancement or section application.
/// All addresses remain live; the caller admits actual raw model/channel storage.
/// No resource lookup, allocation, missing-resource fallback or renderer is supplied.
/// </summary>
public static class NativeSchedulerAssetControlCore
{
    /// <returns>Native EAX: number of iterations (not a documented engine API result).</returns>
    public static uint Apply(FlyingRideScriptTickMemory memory,uint model,uint controlBits)
    {
        ArgumentNullException.ThrowIfNull(memory);
        if(model==0) throw new NotSupportedException("Null scheduler asset model");
        uint count=memory.Read16(unchecked(model+0xe));
        if(count==0) return 0; // Native does not read the channel pointer here.
        // No arithmetic or FMA occurs. SNaN conversion/exception behavior is not
        // qualified by Unicorn's FLD/FSTP emulation; do not copy its raw-word result.
        if((controlBits&0x7f800000)==0x7f800000 && (controlBits&0x007fffff)!=0 && (controlBits&0x00400000)==0)
            throw new NotSupportedException("Signaling NaN scheduler control is not qualified");
        uint iterations=0,offset=0;
        do {
            uint channels=memory.Read32(unchecked(model+0x10));
            if(channels==0) throw new NotSupportedException("Null scheduler asset channels");
            iterations=unchecked(iterations+1);
            memory.Write32(unchecked(channels+offset+0x30),controlBits);
            offset=unchecked(offset+0x38);
        } while(iterations<memory.Read16(unchecked(model+0xe)));
        return iterations;
    }
}
