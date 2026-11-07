using OpenTP.Simulation.FlyingRides;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class FlyingRideNavigationCoreTests
{
    [Fact]
    public void LoiterContinuesDominantAxisAndResamplesHigherEndpoint()
    {
        var island = new FlyingRideIslandState();
        var slot = island.GetSlot(0);
        slot.Position = new(10000, 20000, 10000);
        slot.Target = new(10000, 500, 10000);
        slot.CommittedTarget = new(-10000, 0, 10000);
        var environment = new NavigationEnvironment();
        var map = new FlyingRideNavigationMap(0, 300000, 0, 300000, 100, 100);

        FlyingRideNavigationCore.PlanLoiterWaypoint(slot, map, environment);

        Assert.Equal(new FlyingRideVector(10000, 500, 10000), slot.CommittedTarget);
        Assert.Equal(new FlyingRideVector(30000, 29000, 10000), slot.Target);
        Assert.Equal(new[] { "rng", "cost:30000:10000", "height:10:3", "height:3:3", "height:10:3" }, environment.Calls);
    }

    [Theory]
    [InlineData(0, 25000, -25000)]
    [InlineData(1, -25000, -25000)]
    [InlineData(2, -25000, 25000)]
    [InlineData(3, 25000, 25000)]
    public void OrbitUsesIncrementedCycleAndDoesNotChangeUnrelatedState(int before, int x, int z)
    {
        var island = new FlyingRideIslandState();
        island.Image.Fill(0x5a);
        island.Position = new(0, int.MaxValue, 0);
        var slot = island.GetSlot(19);
        slot.WaypointCycle = before;
        slot.Target = new(1, 2, 3);
        byte[] old = island.Image.ToArray();
        FlyingRideNavigationCore.AdvanceOrbitWaypoint(island, slot);
        Assert.Equal(new FlyingRideVector(x, 14000, z), slot.Target);
        Assert.Equal(new FlyingRideVector(1, 2, 3), slot.CommittedTarget);
        Assert.Equal((before + 1) & 3, slot.WaypointCycle);
        Assert.Equal(old.AsSpan(0, 0x5c + 19 * 0xe4).ToArray(), island.Image[..(0x5c + 19 * 0xe4)].ToArray());
    }

    [Fact]
    public void LoiterNegativeExactGridMultipleSnapsToThePrecedingCell()
    {
        var island = new FlyingRideIslandState();
        var slot = island.GetSlot(0);
        slot.Target = new(-20000, 500, 0);
        slot.CommittedTarget = new(-40000, 0, 0);
        slot.Position = new(-20000, 0, 0);
        var environment = new NavigationEnvironment(0);
        FlyingRideNavigationCore.PlanLoiterWaypoint(slot,
            new(-300000, 300000, -300000, 300000, 200, 200), environment);
        Assert.Equal(new FlyingRideVector(-30000, 12000, 30000), slot.Target);
        Assert.Equal(new[] { "rng", "cost:-20000:20000", "height:0:10", "height:0:0", "height:0:0" }, environment.Calls);
    }

    [Fact]
    public void LoiterRejectsEqualCostThenRaisesThresholdAfterAllFourProbes()
    {
        var island = new FlyingRideIslandState();
        var slot = island.GetSlot(0);
        slot.Target = new(0, 0, 0);
        slot.CommittedTarget = new(-20000, 0, 0);
        var environment = new NavigationEnvironment(0, 5000);
        FlyingRideNavigationCore.PlanLoiterWaypoint(slot,
            new(100000, 200000, 100000, 200000, 100, 100), environment);
        Assert.Equal(new FlyingRideVector(10000, 12000, 30000), slot.Target);
        Assert.Equal(new[] { "rng", "cost:0:20000", "cost:0:-20000", "cost:20000:0", "cost:-20000:0", "cost:0:20000" }, environment.Calls);
    }

    private sealed class NavigationEnvironment(int random = 1, int cost = 0) : IFlyingRideNavigationEnvironment
    {
        public List<string> Calls { get; } = new();
        public int NextRandom() { Calls.Add("rng"); return random; }
        public int GetDistanceCost(int x, int z) { Calls.Add($"cost:{x}:{z}"); return cost; }
        public int ReadTerrainHeightTruncated(int x, int z)
        {
            Calls.Add($"height:{x}:{z}");
            return x == 10 ? 80 : 10;
        }
    }

    [Fact]
    public void OrbitCommitsOldTargetBeforeAdvancingClockwiseAroundIsland()
    {
        var island = new FlyingRideIslandState();
        island.Position = new(1000, 10000, 2000);
        var slot = island.GetSlot(0);
        slot.Target = new(11, 22, 33);
        slot.WaypointCycle = 3;

        FlyingRideNavigationCore.AdvanceOrbitWaypoint(island, slot);

        Assert.Equal(new FlyingRideVector(11, 22, 33), slot.CommittedTarget);
        Assert.Equal(new FlyingRideVector(26000, 15000, 27000), slot.Target);
        Assert.Equal(0, slot.WaypointCycle);
    }
}
