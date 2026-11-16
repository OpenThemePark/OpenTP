namespace OpenTP;

/// <summary>
/// Live native-addressed context, not a snapshot. The delegates must access the
/// same image used by 006a6cf0. Clock is the shared absolute 00a03bc0 clock.
/// RAND requires an explicit shared map draw delegate; this context owns no RNG.
/// </summary>
public sealed class RseNativeInstructionContext
{
    public RseNativeInstructionContext(uint address, Func<uint, uint> read32,
        Action<uint, uint> write32, Func<uint> absoluteClock, bool admitStartupPc53 = false)
    {
        if (address == 0) throw new ArgumentOutOfRangeException(nameof(address));
        Address = address;
        Read32 = read32 ?? throw new ArgumentNullException(nameof(read32));
        Write32 = write32 ?? throw new ArgumentNullException(nameof(write32));
        AbsoluteClock = absoluteClock ?? throw new ArgumentNullException(nameof(absoluteClock));
        AdmitStartupPc53 = admitStartupPc53;
    }

    /// <summary>
    /// Explicit shared map draw boundary (0040a92f -> 006493e0). Required only
    /// for RAND; caller owns the state/seed and ordering with all other consumers.
    /// No fallback, private stream or default seed is installed.
    /// </summary>
    public Func<int>? NextRandom { get; init; }

    /// <summary>Explicit matching live engine contract; no legacy animation fallback.</summary>
    public IRseNativeAnimationRuntimeHost? AnimationHost { get; init; }

    internal RseNativeContextRegistry? Registry { get; init; }

    public uint Address { get; }
    public bool AdmitStartupPc53 { get; }
    public Func<uint, uint> Read32 { get; }
    public Action<uint, uint> Write32 { get; }
    internal Func<uint> AbsoluteClock { get; }
    public uint Read(uint offset) => Read32(checked(Address + offset));
    public void Write(uint offset, uint value) => Write32(checked(Address + offset), value);
    internal int ReadVariable(int index)
    {
        ValidateVariable(index);
        return unchecked((int)Read32(checked(Read(0x1c) + (uint)index * 4)));
    }
    internal void WriteVariable(int index, int value)
    {
        ValidateVariable(index);
        Write32(checked(Read(0x1c) + (uint)index * 4), unchecked((uint)value));
    }
    private void ValidateVariable(int index)
    {
        if (index < 0 || (uint)index >= Read(0x8c) || Read(0x1c) == 0)
            throw new NotSupportedException($"Unadmitted native variable {index}");
    }
}
