namespace OpenTP.Simulation.FlyingRides;

/// <summary>
/// Explicit admission of the original masked-exception, round-to-nearest x87
/// PC53/PC64 result domain (control words 027f/037f).
/// Not a host FPU configuration switch; PC24, traps and status flags are unmodeled.
/// </summary>
public enum FlyingRideNumericAdmission
{
    MaskedExceptionsPrecision53 = 53,
    MaskedExceptionsPrecision64 = 64
}

/// <summary>
/// Mandatory script/domain environment with only proven numeric and map RNG
/// services bound. FPATAN, terrain, resources and scheduling are NOT supplied.
/// See flyingride-rea-services-adapter.md and the original numeric/random evidence.
/// </summary>
public abstract class FlyingRideProvenServicesEnvironment : FlyingRideTourScriptEnvironment
{
    private readonly FlyingRideMapRandomState randomState;

    protected FlyingRideProvenServicesEnvironment(FlyingRideIslandTable table,
        FlyingRideMapRandomState randomState, FlyingRideNumericAdmission numericalAdmission) : base(table)
    {
        ArgumentNullException.ThrowIfNull(randomState);
        if (numericalAdmission is not FlyingRideNumericAdmission.MaskedExceptionsPrecision53
            and not FlyingRideNumericAdmission.MaskedExceptionsPrecision64)
            throw new ArgumentOutOfRangeException(nameof(numericalAdmission),
                "Only masked-exception x87 PC53/PC64 returned integer values are proven.");
        this.randomState = randomState;
    }

    // 0040a92f -> 006493e0, same ParkMap+1eab3c for every owner/consumer.
    public sealed override int NextRandom() => randomState.Next();
    public sealed override int ReadSineTable(int index) => FlyingRideNumericCore.ReadSineTable(index);
    public sealed override int SqrtTruncated(int squared) => FlyingRideNumericCore.SqrtTruncated(squared);

    // 006a9464 construction path -> 0086fab0. Binary32 -> binary64 promotion
    // is exact; unlike FPATAN there is no unrepresented 80-bit intermediate.
    public sealed override int TruncateConstructionCoordinate(float value) =>
        FlyingRideNumericCore.FtolLowEax((double)value);
}

/// <summary>
/// One shared ParkMap+0x1eab3c cell, not an owner-local stream. The caller supplies
/// seed/save bits and serializes all map consumers in original execution order.
/// </summary>
public sealed class FlyingRideMapRandomState
{
    private uint state;

    public FlyingRideMapRandomState(uint seed) => Seed(seed);
    public uint State => state;
    public void Seed(uint seed) => FlyingRideRandomCore.Seed(ref state, seed);
    public int Next() => FlyingRideRandomCore.Next(ref state);
}
