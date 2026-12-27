using F = OpenTP.ModelFile;
using T = OpenTP.ModelTransformComposer;
using V = System.Numerics.Vector3;

namespace OpenTP.Files.Tests;

public sealed class CoasterSupportExtensionTests
{
    // A reference pair of measured model heights at two loft requests.
    // Miner and Power reach their lower L limits before the 20-unit request.
    [Theory]
    [InlineData("arabian/rides/baba", "pole", 0, 20.05607, 50.05607)]
    [InlineData("arabian/rides/babylon", "stdpylon", 0, 20.08062, 50.08062)]
    [InlineData("arabian/rides/babylon", "loopylon", 1, 21.96808, 51.96808)]
    [InlineData("arabian/rides/horus", "stdpylon", 0, 20.08062, 50.08062)]
    [InlineData("arabian/rides/horus", "lrkpyl", 1, 21.96808, 51.96808)]
    [InlineData("science/rides/log", "pylon", 0, 18.97590, 48.97118)]
    [InlineData("science/rides/miner", "pylon", 0, 26.24413, 53.24413)]
    [InlineData("science/rides/miner", "lppylon", 1, 26.31555, 53.26284)]
    [InlineData("science/rides/power", "pylon", 0, 28.75042, 58.69156)]
    [InlineData("science/rides/power", "lppylon", 1, 28.48417, 53.09291)]
    [InlineData("science/rides/wilbur", "stdpylon", 0, 20.08062, 50.08062)]
    [InlineData("science/rides/wilbur", "loopylon", 1, 21.96808, 51.96808)]
    [InlineData("water/rides/alpine", "stdpylon", 0, 20.08062, 50.08062)]
    [InlineData("water/rides/alpine", "loopylon", 1, 21.96808, 51.96808)]
    [InlineData("water/rides/bobsl", "stdpylon", 0, 20.08062, 50.08062)]
    [InlineData("water/rides/bobsl", "lrkpyl", 1, 21.96808, 51.96808)]
    [InlineData("water/rides/lostsub", "stdpylon", 0, 20.08062, 50.08062)]
    [InlineData("water/rides/yeti", "stdpylon", 0, 20.08062, 50.08062)]
    [InlineData("water/rides/yeti", "looppylon", 1, 21.96808, 51.96808)]
    public void Track_axis_and_lift_are_bound_to_the_declared_control(string ride, string pylon,
        int control, double low, double high)
    {
        string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../.."));
        using var wad = new WadArchive(Path.Combine(root, "OGData/Data/levels", ride + ".wad"));
        string sam = System.Text.Encoding.Latin1.GetString(wad.GetFile("coaster.sam").GetData());
        string line = sam.Split('\n').Single(l => l.StartsWith($"asPylonControls[{control}].pcMeshFilename"));
        Assert.Equal(pylon, line.Split('"')[1].ToLowerInvariant());
        byte[] Bytes(string suffix) => wad.GetFile(pylon + suffix + ".MD2").GetData();
        F Read(string suffix) => new(new MemoryStream(Bytes(suffix)));
        var raw = Bytes("");
        var model = Read("");
        var lift = Read("l");
        var motion = Assert.IsType<CoasterPylonMotion>(CoasterPylonMotion.Read(model, raw, lift));
        Assert.True(model.TryGetMarkerTransform(raw, 0x400000, 1, out var matrix, out _));
        var forward = new V(matrix.M31, matrix.M32, matrix.M33);
        Assert.True(V.Distance(control == 0 ? V.UnitZ : V.UnitY, forward) < .001f);
        bool hasBank = control == 0 && sam.Contains("asPylonControls[0].fBankAnimMultiplier");
        var skin = Assert.IsType<CoasterPylonSurface>(CoasterPylonSurface.Bind(model, motion,
            lift, control == 0 ? Read("i") : null, hasBank ? Read("b") : null));
        int index = model.Meshes.FindIndex(m => m.Name.ToLowerInvariant().Contains("pylon"));
        foreach (float height in new[] {20f, 50f, 20f})
        {
            skin.Sample(height, 0, 0, 0, 0);
            var matrices = T.ComposeMeshTransforms(T.NormalizeLocalTransforms(model.Meshes),
                model.Meshes.Select(m => m.ParentIndex).ToArray(), meshes: model.Meshes);
            var ys = model.Meshes[index].Vertices.Select(v => (V.Transform(
                new V(v.Position.X, v.Position.Y, v.Position.Z), matrices[index]) - skin.Pivot).Y).ToArray();
            Assert.InRange(Math.Abs(ys.Min() - (ride.EndsWith("/log") ? .01f : 0f)), 0, .001f);
            Assert.InRange(Math.Abs(ys.Max() - (height == 20 ? low : high)), 0, .001);
        }
    }
}
