namespace OpenTP.Simulation.FlyingRides;

/// <summary>
/// Opt-in binding of Game.exe:006b25f0 FPATAN and 006b4df0/004a8760 terrain
/// to the proven shared-map RNG, sine, sqrt and construction __ftol services.
/// Engine/resources/assets and scheduling remain mandatory host boundaries.
/// No provider is loaded implicitly and no game loop is registered.
/// </summary>
public abstract class FlyingRideTerrainAngleEnvironment : FlyingRideProvenServicesEnvironment
{
    private readonly FlyingRideAngleCore angle;
    private readonly IFlyingRideTerrainMemory terrainMemory;
    private readonly IFlyingRideTerrainServices terrainServices;
    private readonly FlyingRideNumericAdmission numericalAdmission;
    private readonly ushort controlWord;

    /// <summary>
    /// All dependencies are borrowed, including the native angle provider. The
    /// caller must keep them alive through every call, serialize shared mutable
    /// map/terrain consumers in native order, and dispose the provider afterwards.
    /// PC53 selects 027f; PC64 selects 037f (masked, nearest-even). These are
    /// explicit admitted choices, not a claim of the game's startup control word.
    /// The host's Map must describe the same globals as terrainMemory.
    /// </summary>
    protected FlyingRideTerrainAngleEnvironment(FlyingRideIslandTable table,
        FlyingRideMapRandomState randomState, FlyingRideNumericAdmission numericalAdmission,
        FlyingRideAngleCore angle, IFlyingRideTerrainMemory terrainMemory,
        IFlyingRideTerrainServices terrainServices) : base(table, randomState, numericalAdmission)
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(angle);
        ArgumentNullException.ThrowIfNull(terrainMemory);
        ArgumentNullException.ThrowIfNull(terrainServices);
        this.angle = angle;
        this.terrainMemory = terrainMemory;
        this.terrainServices = terrainServices;
        this.numericalAdmission = numericalAdmission;
        controlWord = numericalAdmission switch
        {
            FlyingRideNumericAdmission.MaskedExceptionsPrecision53 => 0x027f,
            FlyingRideNumericAdmission.MaskedExceptionsPrecision64 => 0x037f,
            _ => throw new ArgumentOutOfRangeException(nameof(numericalAdmission))
        };
    }

    public sealed override int AtanScaledTruncated(int z, int x, uint scaleAddress) =>
        angle.AtanScaledTruncated(z, x, scaleAddress, controlWord);

    public sealed override int GetDistanceCost(int x, int z) =>
        FlyingRideTerrainCore.GetDistanceCost(x, z, terrainMemory, terrainServices, numericalAdmission);

    public sealed override int ReadTerrainHeightTruncated(int cellX, int cellZ) =>
        FlyingRideTerrainCore.ReadTerrainHeightTruncated(cellX, cellZ, terrainMemory, terrainServices, numericalAdmission);
}
