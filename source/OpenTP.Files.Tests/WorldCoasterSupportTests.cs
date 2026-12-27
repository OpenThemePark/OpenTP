using F = OpenTP.ModelFile;
using T = OpenTP.ModelTransformComposer;
using V = System.Numerics.Vector3;

namespace OpenTP.Files.Tests;

public sealed class WorldCoasterSupportTests
{
    // WAD, part driven by the L clip, three station contact heights after
    // saturation of the two outer pylons, and the top of the body at loft 20.
    [Theory]
    [InlineData("jungle", "minecart", "mc_pylon", 12.042f, 12.042f, 12.042f, 20.1538f)]
    [InlineData("jungle", "coaster1", "STANCHION", 20, 20, 20, 24)]
    [InlineData("jungle", "coaster3", "PYLON", 29, 29, 29, 25.5700f)]
    [InlineData("hallow", "coasta", "mc_pylon", 4, 2.042f, 4, 20.1538f)]
    [InlineData("hallow", "c_hade", "PYLON", 14, 14, 14, 24)]
    [InlineData("hallow", "c_scat", "PYLON_TOWER", 5, 3.5f, 5, 20)]
    [InlineData("space", "shocker", "PYLON", 44.086f, 44.082f, 44.086f, 24.9454f)]
    [InlineData("space", "moonshot", "STANCHION", 17.426f, 21.559f, 42.319f, 29.3840f)]
    [InlineData("space", "megacost", "sc_pylon", 12.042f, 12.042f, 12.042f, 20.0071f)]
    [InlineData("fantasy", "b_drip", "trunk", 11.078f, 11.078f, 11.078f, 20.9072f)]
    [InlineData("fantasy", "cat_co", "PYLON_TOWER", 12.695f, 12.695f, 12.695f, 20)]
    [InlineData("fantasy", "candy_c", "cc_pylon", 10, 7.091f, 10, 20.1358f)]
    public void WorldEndSupports(string park, string ride, string body, float left, float middle, float right, float top)
    {
        string? world = Environment.GetEnvironmentVariable("OPENTPI_WORLD");
        if (string.IsNullOrEmpty(world)) return;
        using var archive = new WadArchive(Path.Combine(world, "levels", park, "rides", ride + ".wad"));
        byte[] Bytes(string name) => archive.GetFile(name + ".MD2").GetData();
        F Read(string name) => new(new MemoryStream(Bytes(name)));
        var model = Read("stdpylon");
        var lift = Read("stdpylonl");
        var motion = Assert.IsType<CoasterPylonMotion>(CoasterPylonMotion.Read(model, Bytes("stdpylon"), lift));
        var skin = Assert.IsType<CoasterPylonSurface>(CoasterPylonSurface.Bind(model, motion,
            lift, Read("stdpyloni"), ride is "coaster1" or "c_hade" or "cat_co" or "shocker" ? null : Read("stdpylonb"), world: true));
        int index = CoasterPylonSurface.WorldBody(model, lift);
        Assert.Equal(body, model.Meshes[index].Name.TrimEnd('\0'));
        var station = Read(ride);
        int n = 0;
        foreach (float height in new[] { left, middle, right })
        {
            Assert.True(motion.TryStationContact(station, Bytes(ride), ++n, out var point));
            Assert.InRange(Math.Abs(point.Y - height), 0, .001f);
        }
        foreach (float target in new[] { 20f, 50f, 20f })
        {
            skin.Sample(target, 0, 0, 0, 0);
            var matrices = T.ComposeMeshTransforms(T.NormalizeLocalTransforms(model.Meshes),
                model.Meshes.Select(m => m.ParentIndex).ToArray(), meshes: model.Meshes);
            var vertices = model.Meshes[index].Vertices.Select(v => V.Transform(
                new V(v.Position.X, v.Position.Y, v.Position.Z), matrices[index]) - skin.Pivot).ToArray();
            Assert.InRange(Math.Abs(vertices.Min(v => v.Y) -
                (ride == "moonshot" ? -.0416f : ride == "coaster3" ? 3.1879f : 0f)), 0, .001f);
            float expected = ride == "coaster3" && target == 50 ? 55.5413f : top + target - 20;
            Assert.InRange(Math.Abs(vertices.Max(v => v.Y) - expected), 0, .001f);
        }
    }
}
