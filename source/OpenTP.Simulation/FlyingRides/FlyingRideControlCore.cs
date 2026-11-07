namespace OpenTP.Simulation.FlyingRides;

/// <summary>DAT_00b8ec24 header/index 0 plus 99 IslandSim entries (1..99).</summary>
public sealed class FlyingRideIslandTable
{
    public const int Capacity = 100;
    private readonly FlyingRideIslandState?[] islands = new FlyingRideIslandState?[Capacity];
    public FlyingRideIslandState? this[int index]
    {
        get => islands[index];
        set => islands[index] = value;
    }
}

public static class FlyingRideControlCore
{
    /// <summary>
    /// TOUR 8 post-decode boundary, Game.exe:006a963d-006a9656. VM token
    /// decoding/cursor effects are external; this preserves the unchecked scale.
    /// </summary>
    public static void ApplyDecodedTour8Speed(FlyingRideIslandTable table, int index, int decodedSpeed) =>
        SetSpeed(table, index, unchecked(decodedSpeed * 1000));

    /// <summary>
    /// Game.exe:006b5e60-006b5eb7. Signed index guards, truncation toward zero
    /// (NOT ceiling), header write, and signed upper-clamp of all 20 slot timers.
    /// This function has no reliable status return and invokes no external services.
    /// </summary>
    public static void SetSpeed(FlyingRideIslandTable table, int index, int rawSpeed)
    {
        if (index <= 0 || index >= FlyingRideIslandTable.Capacity || table[index] is null) return;
        int speed = unchecked(rawSpeed + ((rawSpeed >> 31) & 63)) >> 6;
        table[index]!.SpeedTiming = speed;
        for (int i = 0; i < FlyingRideIslandState.SlotCount; i++)
        {
            FlyingRideSlotState slot = table[index]!.GetSlot(i);
            if (slot.StateCountdown > speed) slot.StateCountdown = speed;
        }
    }
}
