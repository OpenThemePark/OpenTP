namespace OpenTP.Simulation.FlyingRides;

public readonly record struct FlyingRideNavigationMap(
    int MinX, int MaxX, int MinZ, int MaxZ, int CellCountX, int CellCountZ);

/// <summary>
/// Explicit executable dependencies, not guessed game behavior. Height is the
/// signed low DWORD returned by __ftol after 004a8760, before multiplying by 300.
/// </summary>
public interface IFlyingRideNavigationEnvironment
{
    int NextRandom();
    int GetDistanceCost(int x, int z);
    int ReadTerrainHeightTruncated(int cellX, int cellZ);
}

/// <summary>Executable-backed flight waypoint operations; no Godot or implicit RNG.</summary>
public static class FlyingRideNavigationCore
{
    /// <summary>
    /// Game.exe:006b4310-006b4bb2. Complete state-3 waypoint planner, including
    /// one RNG call, ordered clearance probes, asymmetric negative-grid snapping,
    /// and all repeated endpoint terrain queries. Does not change flight state.
    /// </summary>
    public static void PlanLoiterWaypoint(
        FlyingRideSlotState slot,
        FlyingRideNavigationMap map,
        IFlyingRideNavigationEnvironment environment)
    {
        unchecked
        {
            FlyingRideVector target = slot.Target;
            FlyingRideVector previous = slot.CommittedTarget;
            int dx = target.X - previous.X;
            int dz = target.Z - previous.Z;
            int stepX = 0, stepZ = 0;
            if (Abs32(dz) < Abs32(dx)) stepX = Math.Sign(dx) * 20000;
            else stepZ = Math.Sign(dz) * 20000;

            slot.CommittedTarget = target;
            int threshold = slot.Position.Y + 5000;
            bool straight = (Abs32(environment.NextRandom()) % 4) != 0;
            if (straight)
                straight = environment.GetDistanceCost(target.X + stepX, target.Z + stepZ) < threshold;

            int x, z;
            if (straight)
            {
                x = Snap(target.X) + stepX;
                z = Snap(target.Z) + stepZ;
            }
            else
            {
                // Original loops without a retry cap; never substitute a default waypoint.
                while (true)
                {
                    if (environment.GetDistanceCost(target.X + stepZ, target.Z + stepX) < threshold)
                    { x = target.X + stepZ; z = target.Z + stepX; break; }
                    if (environment.GetDistanceCost(target.X - stepZ, target.Z - stepX) < threshold)
                    { x = target.X - stepZ; z = target.Z - stepX; break; }
                    if (environment.GetDistanceCost(target.X + stepX, target.Z + stepZ) < threshold)
                    { x = target.X + stepX; z = target.Z + stepZ; break; }
                    if (environment.GetDistanceCost(target.X - stepX, target.Z - stepZ) < threshold)
                    { x = target.X - stepX; z = target.Z - stepZ; break; }
                    threshold += 5000;
                }
                x = Snap(x);
                z = Snap(z);
            }
            slot.Target = new(x, target.Y, z);
            int targetHeight = SampleWorldHeight(x, z, map, environment);
            FlyingRideVector current = slot.Position;
            int currentHeight = SampleWorldHeight(current.X, current.Z, map, environment);
            // Both branches requery the higher endpoint; equal selects current.
            int selectedHeight = currentHeight < targetHeight
                ? SampleWorldHeight(x, z, map, environment)
                : SampleWorldHeight(current.X, current.Z, map, environment);
            int y = selectedHeight + 5000;
            if (y < 12001) y = 12000;
            slot.Target = new(x, y, z);
        }
    }

    private static int Abs32(int value) => value < 0 ? unchecked(-value) : value;

    private static int Snap(int value) => unchecked(
        (value / 20000) * 20000 - (value < 0 ? 20000 : 0) + 10000);

    internal static int SampleWorldHeight(int x, int z, FlyingRideNavigationMap map, IFlyingRideNavigationEnvironment environment)
    {
        if (x >= map.MaxX || z >= map.MaxZ || x < map.MinX || z < map.MinZ) return 0;
        int cellX = x / 3000, cellZ = z / 3000;
        // Game.exe:00469ee0 plus identical inlined clamps. Do not replace with
        // Math.Clamp: zero dimensions retain the original -1 upper-bound result.
        if (cellX < 0) cellX = 0;
        if (cellZ < 0) cellZ = 0;
        if (cellX >= map.CellCountX) cellX = unchecked(map.CellCountX - 1);
        if (cellZ >= map.CellCountZ) cellZ = unchecked(map.CellCountZ - 1);
        return unchecked(environment.ReadTerrainHeightTruncated(cellX, cellZ) * 300);
    }

    /// <summary>
    /// Game.exe:006b41f0-006b42b5. Caller resolves the slot's owner table index.
    /// Copies the old target first; increments the cycle before selecting its corner.
    /// Does not set the flight state or consume randomness.
    /// </summary>
    public static void AdvanceOrbitWaypoint(FlyingRideIslandState island, FlyingRideSlotState slot)
    {
        slot.CommittedTarget = slot.Target;
        FlyingRideVector origin = island.Position;
        int height = unchecked(origin.Y + 5000);
        if (height < 14000) height = 14000;
        int cycle = unchecked(slot.WaypointCycle + 1) & 3;
        slot.WaypointCycle = cycle;
        slot.Target = new(
            unchecked(origin.X + (cycle < 2 ? 25000 : -25000)),
            height,
            unchecked(origin.Z + (cycle is 0 or 3 ? 25000 : -25000)));
    }
}
