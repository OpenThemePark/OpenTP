using F = OpenTP.ModelFile;
using T = OpenTP.ModelTransformComposer;
using V = System.Numerics.Vector3;

namespace OpenTP.Files.Tests;

public sealed class CoasterPylonCatalogTests
{
    [Theory]
    [InlineData("arabian/rides/kingtut", "pylon", -.05349f, 28.3698f)]
    [InlineData("arabian/rides/kingtut", "loopyl", -.13192f, 26.1074f)]
    [InlineData("arabian/rides/svoyage", "pole", .009995f, 18.9773f)]
    [InlineData("science/rides/rocket", "stdpylon", 0f, 20.081f)]
    [InlineData("science/rides/rocket", "looppylon", 0f, 21.968f)]
    [InlineData("science/rides/isumb", "stdpylon", 0f, 20.081f)]
    [InlineData("science/rides/isumb", "loopylon", 0f, 21.968f)]
    [InlineData("water/rides/walrus", "stdpylon", 0f, 20.056f)]
    [InlineData("water/rides/walrus", "looppylon", 0f, 21.968f)]
    [InlineData("water/rides/tsunami", "stdpylon", 0f, 20.056f)]
    [InlineData("water/rides/snowtrac", "stdpylon", 0f, 20.081f)]
    [InlineData("water/rides/snowtrac", "looppylon", 0f, 21.968f)]
    public void Catalogue_supports_keep_the_foot_and_move_the_whole_head(string ride, string pylon,
        float floor, float upper)
    {
        string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../.."));
        using var wad = new WadArchive(Path.Combine(root, "OGData/Data/levels", ride + ".wad"));
        byte[] Bytes(string suffix) => wad.GetFile(pylon + suffix + ".MD2").GetData();
        F Read(string suffix) => new(new MemoryStream(Bytes(suffix)));
        bool king = ride.EndsWith("kingtut");
        bool loop = pylon.Contains("loop");
        var model = Read("");
        var lift = Read("l");
        var motion = Assert.IsType<CoasterPylonMotion>(CoasterPylonMotion.Read(model, Bytes(""), lift));
        var skin = Assert.IsType<CoasterPylonSurface>(CoasterPylonSurface.Bind(model, motion,
            lift, loop ? null : Read("i"), loop || ride.Contains("svoyage") ||
                ride.Contains("tsunami") || ride.Contains("walrus") ? null : Read("b")));
        Assert.True(V.Distance(skin.Pivot, ride.EndsWith("svoyage") ? new V(5, 0, 5) : V.Zero) < .001f);
        foreach (float height in new[] { 20f, 50f, 20f })
        {
            skin.Sample(height, 0, 0, 0, 0);
            var matrices = T.ComposeMeshTransforms(T.NormalizeLocalTransforms(model.Meshes),
                model.Meshes.Select(m => m.ParentIndex).ToArray(), meshes: model.Meshes);
            var parts = Enumerable.Range(1, model.Meshes.Count - 1).Where(i => king ||
                model.Meshes[i].Name.Contains("pylon")).ToDictionary(i => model.Meshes[i].Name, i =>
                    model.Meshes[i].Vertices.Select(v => V.Transform(
                        new V(v.Position.X, v.Position.Y, v.Position.Z), matrices[i]) - skin.Pivot).ToArray());
            var all = parts.Values.SelectMany(p => p).ToArray();
            Assert.InRange(Math.Abs(all.Min(v => v.Y) - floor), 0, .001f);
            Assert.InRange(Math.Abs(all.Max(v => v.Y) - upper - (height - 20)), 0, .001f);
            if (king)
            {
                foreach (var leg in parts.Where(p => p.Key.StartsWith("stack")))
                {
                    Assert.True(leg.Value.Min(v => v.Y) <= 0);
                    Assert.True(leg.Value.Max(v => v.Y) > parts["pylon"].Min(v => v.Y));
                }
            }
        }
    }
}
