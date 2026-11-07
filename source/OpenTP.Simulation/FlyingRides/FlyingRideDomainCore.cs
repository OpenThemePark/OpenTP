namespace OpenTP.Simulation.FlyingRides;

/// <summary>
/// Connects proven lifecycle, movement and TOUR operations. Native numerical,
/// terrain, model and resource services remain mandatory host implementations.
/// No Godot registration, timer or synthetic engine adapter is installed here.
/// </summary>
public abstract class FlyingRideDomainEnvironment(FlyingRideIslandTable table)
    : FlyingRideLifecycleBoundary, IFlyingRideMovementEnvironment, IFlyingRideTourEnvironment
{
    public abstract FlyingRideNavigationMap Map { get; }
    public abstract int ReadSineTable(int index);
    public abstract int SqrtTruncated(int squared);
    public abstract int AtanScaledTruncated(int z, int x, uint scaleAddress);
    public abstract int GetDistanceCost(int x, int z);
    public abstract int ReadTerrainHeightTruncated(int cellX, int cellZ);
    public abstract int ResolveResource(int type, int selector);
    public abstract int AdjustResource(int handle, int resource, int amount);
    public abstract int MoveResource(int handle, int x, int y, int z);
    public abstract void AttachModelPart(int model, int attachment, int payload);
    public abstract int CreateController(int type, int x, int y, int z, int flags);
    /// <summary>Sound_PlayAtPos(0,DAT_00ae0120,0xbb,x,y,z), not a generic sound selector.</summary>
    public abstract void PlayModeSound(int x, int y, int z);

    // 006b25f0 calls 006b2080 before scanning the twenty slots.
    public void Populate(int owner, FlyingRideIslandState island)
    {
        var map = Map;
        FlyingRideLifecycleCore.AllocateSlot(island, owner, map.MinX, map.MaxX, map.MinZ, map.MaxZ, this);
    }

    // 006b2470 and 006b5000 are the same proven callees used by lifecycle.
    public void SetAnimation(int owner, FlyingRideIslandState island, int slot, int animation, int p0, int p1) =>
        FlyingRideLifecycleCore.ConfigureSlotModel(island, slot, animation, p0, p1, this);
    public void RemoveSlot(int owner, FlyingRideIslandState island, int slot) =>
        FlyingRideLifecycleCore.CleanupSlot(island, slot, this);

    public int ResolveAttachment(int asset, int category, int ordinal) => FindModelPart(asset, category, ordinal);
    public void Attach(int asset, int attachment, int payload) => AttachModelPart(asset, attachment, payload);
    public void Detach(int asset, int attachment) => RemoveModelPart(asset, attachment);
    public int CreateResource(int type, int x, int y, int z, int flags) => CreateController(type, x, y, z, flags);
    public void TransitionSlot(int owner, int slot, int state, int a, int b)
    {
        if (owner <= 0 || owner >= FlyingRideIslandTable.Capacity || table[owner] is null) return;
        FlyingRideLifecycleCore.ConfigureSlotModel(table[owner]!, slot, state, a, b, this);
    }
}

public static class FlyingRideDomainCore
{
    /// <summary>
    /// 006b25f0 outer registry order: 1..99, skipping null entries. Known-state,
    /// same-owner restrictions of TickIsland remain; host scheduling is external.
    /// </summary>
    public static void TickAll(FlyingRideIslandTable table, IFlyingRideMovementEnvironment environment)
    {
        for (int owner = 1; owner < FlyingRideIslandTable.Capacity; owner++)
        {
            var island = table[owner];
            if (island is not null) FlyingRideMovementCore.TickIsland(owner, island, environment);
        }
    }
}
