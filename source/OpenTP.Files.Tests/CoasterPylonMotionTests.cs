namespace OpenTP.Files.Tests;

public sealed class CoasterPylonMotionTests
{
    [Theory]
    [InlineData("science/rides/rocket", "looppylon", 5f, 5.641917f, -.5562115f, 95.641914f, 1.9680805f)]
    [InlineData("science/rides/rocket", "stdpylon", 5f, 8.729181f, 5f, 98.72918f, 18.880816f)]
    [InlineData("arabian/rides/kingtut", "loopyl", .12902021f, 18.797915f, 5f, 88.798325f, 5.782526f)]
    [InlineData("arabian/rides/kingtut", "pylon", 5f, 17.194809f, 5f, 87.27318f, 8.032555f)]
    public void Track_and_stack_use_their_own_markers(string ride, string pylon,
        float x, float y, float z, float high, float gap)
    {
        var motion = Read(ride, pylon);
        Assert.Equal(x, motion.Marker.X, 4);
        Assert.Equal(y, motion.Marker.Y, 4);
        Assert.Equal(z, motion.Marker.Z, 4);
        Assert.Equal(gap, motion.StackGap, 4);
        Assert.Equal(high, motion.Height(1), 4);
        Assert.Equal(motion.Height(0), motion.Height(-1));
        Assert.Equal(motion.Height(1), motion.Height(2));
    }

    [Theory]
    [InlineData("looppylon", .048427432775f)]
    [InlineData("stdpylon", .01412461698f)]
    public void Loop_Down_uses_two_lofts_for_the_same_ten_unit_height(string pylon, float loft)
    {
        var motion = Read("science/rides/rocket", pylon);
        Assert.InRange(motion.Height(loft), 9.9995f, 10.0005f);
    }

    private static CoasterPylonMotion Read(string ride, string pylon)
    {
        string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../.."));
        using var wad = new WadArchive(Path.Combine(root, "OGData/Data/levels", ride + ".wad"));
        byte[] raw = wad.GetFile(pylon + ".MD2")!.GetData();
        byte[] lift = wad.GetFile(pylon + "l.MD2")!.GetData();
        var model = new global::OpenTP.ModelFile(new MemoryStream(raw));
        return Assert.IsType<CoasterPylonMotion>(CoasterPylonMotion.Read(model, raw, new global::OpenTP.ModelFile(new MemoryStream(lift))));
    }
}
