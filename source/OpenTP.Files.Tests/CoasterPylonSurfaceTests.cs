using F = OpenTP.ModelFile;
using T = OpenTP.ModelTransformComposer;
using V = System.Numerics.Vector3;

namespace OpenTP.Files.Tests;

public sealed class CoasterPylonSurfaceTests
{
    [Theory]
    [InlineData("arabian/rides/apcoast", "stdpylon", 3f, -4.5f, 13.428f, 16.436f, 16.417f, 13.399f)]
    [InlineData("arabian/rides/apcoast", "looppylon", 0f, 0f, 16.968f, 16.968f, 16.968f, 16.968f)]
    [InlineData("science/rides/logmill", "stdpylon", 1f, 0f, 14.522f, 15.634f, 15.634f, 14.522f)]
    public void Loft_and_incline_change_the_head_without_moving_the_foot(string ride, string pylon,
        float incline, float bank, float a, float b, float c, float d)
    {
        string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../.."));
        using var wad = new WadArchive(Path.Combine(root, "OGData/Data/levels", ride + ".wad"));
        byte[] Bytes(string suffix) => wad.GetFile(pylon + suffix + ".MD2").GetData();
        F Read(string suffix) => new(new MemoryStream(Bytes(suffix)));
        var model = Read("");
        var lift = Read("l");
        var motion = Assert.IsType<CoasterPylonMotion>(CoasterPylonMotion.Read(model, Bytes(""), lift));
        var skin = Assert.IsType<CoasterPylonSurface>(CoasterPylonSurface.Bind(model, motion,
            lift, incline == 0 ? null : Read("i"), bank == 0 ? null : Read("b")));
        int index = model.Meshes.FindIndex(m => m.Name.Contains("pylon", StringComparison.OrdinalIgnoreCase));
        var world = T.ComposeMeshTransforms(T.NormalizeLocalTransforms(model.Meshes),
            model.Meshes.Select(m => m.ParentIndex).ToArray(), meshes: model.Meshes)[index];
        V[] Vertices() => model.Meshes[index].Vertices.Select(v => V.Transform(
            new V(v.Position.X, v.Position.Y, v.Position.Z), world)).ToArray();
        var original = Vertices();
        var top = original.Max(v => v.Y);
        var foot = original.Min(v => v.Y);
        (float From, float To) Sample(float height, float pitch)
        {
            skin.Sample(height, pitch, 0, incline, bank);
            var vertices = Vertices();
            foreach (int i in Enumerable.Range(0, original.Length).Where(i => original[i].Y == foot))
                Assert.Equal(original[i], vertices[i]);
            var rim = vertices.Where((_, i) => original[i].Y > top - .01f).ToArray();
            return (rim.Where(v => v.Z < 0).Average(v => v.Y), rim.Where(v => v.Z > 0).Average(v => v.Y));
        }
        var up = Sample(15, -.5f);
        Assert.Equal(a, up.From, 3);
        Assert.Equal(b, up.To, 3);
        var down = Sample(15, .5f);
        Assert.Equal(c, down.From, 3);
        Assert.Equal(d, down.To, 3);
        var max = Sample(motion.Height(1), -.5f);
        Assert.True(max.From > up.From && max.To > up.To);
        Assert.Equal(max, Sample(100, -.5f));
        Assert.Equal(up, Sample(15, -.5f));
    }
}
