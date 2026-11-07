using OpenTP.Simulation.FlyingRides;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class FlyingRideControlCoreTests
{
    [Theory]
    [InlineData(1, 15)]
    [InlineData(-1, -15)]
    [InlineData(int.MaxValue, -15)]
    [InlineData(int.MinValue, 0)]
    [InlineData(2147484, -33554426)]
    public void Tour8WrapsMultiplyBy1000BeforeSignedDivision(int decoded, int expected)
    {
        var table = new FlyingRideIslandTable();
        var island = new FlyingRideIslandState();
        table[99] = island;
        FlyingRideControlCore.ApplyDecodedTour8Speed(table, 99, decoded);
        Assert.Equal(expected, island.SpeedTiming);
    }

    [Theory]
    [InlineData(-63, 0)]
    [InlineData(-64, -1)]
    [InlineData(-65, -1)]
    [InlineData(64, 1)]
    [InlineData(65, 1)]
    [InlineData(int.MinValue, -33554432)]
    [InlineData(int.MaxValue, 33554431)]
    public void SpeedUsesSignedTruncationAtEveryBoundary(int input, int expected)
    {
        var table = new FlyingRideIslandTable();
        var island = new FlyingRideIslandState();
        table[1] = island;
        FlyingRideControlCore.SetSpeed(table, 1, input);
        Assert.Equal(expected, island.SpeedTiming);
    }

    [Theory]
    [InlineData(int.MinValue)]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(100)]
    [InlineData(int.MaxValue)]
    public void InvalidOrAbsentTableIndexDoesNotTouchAnyIsland(int index)
    {
        var table = new FlyingRideIslandTable();
        var island = new FlyingRideIslandState();
        island.Image.Fill(0xa5);
        byte[] before = island.Image.ToArray();
        table[1] = island;
        table[0] = island;
        FlyingRideControlCore.SetSpeed(table, index, int.MinValue);
        Assert.Equal(before, island.Image.ToArray());
    }

    [Fact]
    public void SpeedDividesTowardZeroAndOnlyLowersEverySlotCountdown()
    {
        var table = new FlyingRideIslandTable();
        var island = new FlyingRideIslandState();
        table[1] = island;
        for (int i = 0; i < 20; i++) island.GetSlot(i).StateCountdown = i % 3 == 0 ? -2 : 9;

        FlyingRideControlCore.SetSpeed(table, 1, 63);

        Assert.Equal(0, island.SpeedTiming);
        for (int i = 0; i < 20; i++) Assert.Equal(i % 3 == 0 ? -2 : 0, island.GetSlot(i).StateCountdown);
    }
}
