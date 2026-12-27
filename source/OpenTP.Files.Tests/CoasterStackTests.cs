using F = OpenTP.ModelFile;
using T = OpenTP.ModelTransformComposer;
using V = System.Numerics.Vector3;

namespace OpenTP.Files.Tests;

public sealed class CoasterStackTests
{
    [Theory]
    [InlineData("arabian/rides/baba","pole",28.079575,118.079575)]
    [InlineData("arabian/rides/babylon","stdpylon",27.609997,117.610001)]
    [InlineData("arabian/rides/horus","stdpylon",27.609997,117.610001)]
    [InlineData("arabian/rides/kingtut","pylon",25.227364,95.305733)]
    [InlineData("arabian/rides/svoyage","pole",32.720997,122.720993)]
    [InlineData("science/rides/isumb","stdpylon",27.609997,117.610001)]
    [InlineData("science/rides/log","pylon",32.719471,122.72377)]
    [InlineData("science/rides/rocket","stdpylon",27.609997,117.610001)]
    [InlineData("water/rides/alpine","stdpylon",27.609997,117.610001)]
    [InlineData("water/rides/bobsl","stdpylon",27.609997,117.610001)]
    [InlineData("water/rides/lostsub","stdpylon",27.609997,117.610001)]
    [InlineData("water/rides/snowtrac","stdpylon",27.609997,117.610001)]
    [InlineData("water/rides/tsunami","stdpylon",28.079575,118.079575)]
    [InlineData("water/rides/walrus","stdpylon",28.079575,118.079575)]
    [InlineData("water/rides/yeti","stdpylon",27.609997,117.610001)]
    public void Stack_uses_previous_marker_and_only_the_required_braces(string ride, string pylon,
        double low, double high)
    {
        string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../.."));
        using var wad = new WadArchive(Path.Combine(root, "OGData/Data/levels", ride + ".wad"));
        byte[] Bytes(string suffix) => wad.GetFile(pylon + suffix + ".MD2").GetData();
        F Read(string suffix) => new(new MemoryStream(Bytes(suffix)));
        var model = Read("");
        var lift = Read("l");
        bool king = ride.EndsWith("kingtut");
        bool log = ride.EndsWith("/log");
        bool sinbad = ride.EndsWith("svoyage");
        var motion = Assert.IsType<CoasterPylonMotion>(CoasterPylonMotion.Read(model, Bytes(""), lift));
        Assert.True(motion.CanStack);
        var skin = Assert.IsType<CoasterPylonSurface>(CoasterPylonSurface.Bind(model, motion,
            lift, Read("i"), null));
        int brace = model.Meshes.FindIndex(m => m.Name.TrimEnd('\0') is "cc_stack" or "stack");
        int leg = model.Meshes.FindIndex(m => m.Name.TrimEnd('\0') == "stack01");
        // Template creation drops non-cap faces after binding.
        if (!king) model.Meshes[brace].Indices = [];
        foreach (var (bottom, top, phase) in new[] {
            (true, false, 0f), (false, true, 1f), (false, false, .5f), (true, true, .5f), (true, false, 1f) })
        {
            skin.Sample(motion.Height(phase), 0, 0, 0, 0, bottom, top);
            Assert.Equal(king ? bottom : !top, model.Meshes[brace].Indices.Length > 0);
            if (king) Assert.Equal(!bottom, model.Meshes[leg].Indices.Length > 0);
            double marker = low + phase * (high - low);
            Assert.InRange(Math.Abs(motion.StackHeight(phase) - marker), 0, .0001);
            var matrices = T.ComposeMeshTransforms(T.NormalizeLocalTransforms(model.Meshes),
                model.Meshes.Select(m => m.ParentIndex).ToArray(), meshes: model.Meshes);
            var ys = Enumerable.Range(1, model.Meshes.Count-1)
                .Where(i => model.Meshes[i].Indices.Length > 0)
                .SelectMany(i => model.Meshes[i].Vertices.Select(v => (V.Transform(
                    new V(v.Position.X, v.Position.Y, v.Position.Z), matrices[i]) - skin.Pivot).Y)).ToArray();
            double foot = king ? bottom ? -.02978 : -.05349 : sinbad || log ? .009995 : 0;
            Assert.InRange(Math.Abs(ys.Min()-foot), 0, .001);
            if (!top && !king)
            {
                double offset = log ? -.42376 : sinbad ? .00903 : 0;
                Assert.InRange(Math.Abs(ys.Max()-marker-offset), 0, .001);
            }
            if (top && !king) Assert.True(ys.Max() < marker - 10);
        }
    }
}
