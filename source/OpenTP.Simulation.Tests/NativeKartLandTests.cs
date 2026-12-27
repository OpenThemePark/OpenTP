using OpenTP.Simulation.Rides;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class NativeKartLandTests
{
    // tools/native_kart_land_x86_oracle.py, 00683900, new track on empty upper layer.
    [Fact]
    public void TheEndOfADragProtectsTheQueueAndTheEntranceIsAlwaysReserved()
    {
        foreach (bool last in new[] { false, true })
        {
            for (int type = 0; type <= 30; type++)
            {
                bool blocked = (last ? new[] { 3, 4, 5, 7, 9, 10, 21, 30 } :
                    new[] { 4, 5, 7, 9, 10, 21, 30 }).Contains(type);
                Assert.Equal(!blocked, NativeKartLand.AllowsGroundCell(type, 0, 0, last));
            }
            Assert.True(NativeKartLand.AllowsGroundCell(0, 0x10, 0, last));
            Assert.Equal(!last, NativeKartLand.AllowsGroundCell(0, 0x20, 0, last));
            Assert.False(NativeKartLand.AllowsGroundCell(0, 0x40, 0, last));
            Assert.False(NativeKartLand.AllowsGroundCell(0, 0, 1, last));
        }
    }

    [Fact]
    public void TheMiddleVertexCanSetTheHeightOfTheEntireTrackPiece()
    {
        Assert.Equal(37.5f, NativeKartLand.ModelHeight([0, 1, 2, 3, 75, 5, 6, 7, 8]));
        Assert.Equal(1.25f, NativeKartLand.ModelHeight([0, 1, 2, 3, -5.5f, 5, 6, 7, 8]));
        Assert.Throws<ArgumentException>(() => NativeKartLand.ModelHeight([0, 1, 2, 3]));
    }
}
