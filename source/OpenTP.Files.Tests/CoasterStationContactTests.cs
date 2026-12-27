using F = OpenTP.ModelFile;

namespace OpenTP.Files.Tests;

public sealed class CoasterStationContactTests
{
    // 004ca073, 004dbfc0, 00476e90, 004737e6 and 0046f4c8 on the original
    // models. The runtime test checks the three different ground samples and
    // the assignment of each local value to its own datum.
    [Theory]
    [InlineData("arabian/rides/kingtut", "pylon", 25.49479f, 25.49479f)]
    [InlineData("arabian/rides/svoyage", "pole", 10f, 11f)]
    [InlineData("science/rides/rocket", "stdpylon", 16.8973465f, 16.8973465f)]
    [InlineData("science/rides/isumb", "stdpylon", 11.999606f, 11.999606f)]
    [InlineData("water/rides/walrus", "stdpylon", 11.077963f, 11.077963f)]
    [InlineData("water/rides/tsunami", "stdpylon", 11.077963f, 11.077963f)]
    [InlineData("water/rides/snowtrac", "stdpylon", 11.077963f, 11.077963f)]
    [InlineData("arabian/rides/baba", "pole", 11.077963f, 11.077963f)]
    [InlineData("arabian/rides/babylon", "stdpylon", 13.97379f, 13.98345f)]
    [InlineData("arabian/rides/horus", "stdpylon", 22.99517f, 22.99517f)]
    [InlineData("science/rides/log", "pylon", 17.78708f, 13.65898f)]
    [InlineData("science/rides/miner", "pylon", 16.94187f, 23f)]
    [InlineData("science/rides/power", "pylon", 20f, 20f)]
    [InlineData("science/rides/wilbur", "stdpylon", 11.12299f, 11.12299f)]
    [InlineData("water/rides/alpine", "stdpylon", 21.71023f, 21.71023f)]
    [InlineData("water/rides/bobsl", "stdpylon", 11.077963f, 11.077963f)]
    [InlineData("water/rides/lostsub", "stdpylon", 13.28057f, 13.28679f)]
    [InlineData("water/rides/yeti", "stdpylon", 5.42792f, 8.729181f)]
    public void Contact_respects_the_root_and_the_clip_without_editor_limits(string ride, string pylon,
        float centre, float outer)
    {
        string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../.."));
        using var wad = new WadArchive(Path.Combine(root, "OGData/Data/levels", ride + ".wad"));
        byte[] Bytes(string name) => wad.GetFile(name + ".MD2").GetData();
        var raw = Bytes(Path.GetFileName(ride));
        var station = new F(new MemoryStream(raw));
        var support = Bytes(pylon);
        var motion = Assert.IsType<CoasterPylonMotion>(CoasterPylonMotion.Read(new F(new MemoryStream(support)),
            support, new F(new MemoryStream(Bytes(pylon + "l")))));
        for (int n = 1; n <= 3; n++)
        {
            Assert.True(station.TryGetMarker(raw, 0x400000, n, out var before));
            Assert.True(motion.TryStationContact(station, raw, n, out var point));
            Assert.Equal(before.X, point.X);
            Assert.Equal(before.Z, point.Z);
            Assert.Equal(n == 2 ? centre : outer, point.Y, 4);
        }
        Assert.False(motion.TryStationContact(station, raw, 4, out _));
    }
}
