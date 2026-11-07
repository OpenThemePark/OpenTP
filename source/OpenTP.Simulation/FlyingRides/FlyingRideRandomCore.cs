namespace OpenTP.Simulation.FlyingRides;

/// <summary>
/// Raw ParkMap RNG transition at Game.exe:0040a92f → 006493e0.
/// TOUR callers and other simulation consumers use the same map pointer from
/// 00aa1484 and its state at +0x1eab3c, not independent per-owner streams.
/// This arithmetic core neither owns that map nor connects engine callbacks.
/// </summary>
public static class FlyingRideRandomCore
{
    /// <summary>
    /// Copies a supplied 32-bit seed without normalization or consumption, as
    /// 00648166 stores the return bits from 00872826 into ParkMap+0x1eab3c.
    /// Choosing a seed from the OS clock or restoring a save remains external.
    /// </summary>
    public static void Seed(ref uint state, uint seed) => state = seed;

    /// <summary>
    /// Advances the raw state bits and returns the signed EAX bit pattern.
    /// The rotated state is stored BEFORE signed absolute; INT_MIN remains
    /// INT_MIN under x86 NEG. No range reduction or caller-side ABS is applied.
    /// Original stores: 006493f8 (LCG intermediate), 00649407 (rotated state).
    /// Only the final state is exposed; transient memory writes are not modeled.
    /// </summary>
    public static int Next(ref uint state)
    {
        uint value = unchecked(state * 0x19660du + 0x3c6ef35fu);
        state = (value >> 13) | (value << 19);
        int result = unchecked((int)state);
        return result < 0 ? unchecked(-result) : result;
    }
}
