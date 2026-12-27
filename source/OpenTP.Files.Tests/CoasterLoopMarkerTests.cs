using V = System.Numerics.Vector3;

namespace OpenTP.Files.Tests;

public sealed class CoasterLoopMarkerTests
{
    // Game.exe 004ddae0..004ddff9 on original compact clips and marker frames.
    // Oracle: tools/native_inc_loop_guide.py. Arguments are native X,Y,Z.
    [Theory]
    [InlineData("arabian/rides/kingtut", "loopyl", 1, 0, 0, -1, true)]
    [InlineData("science/rides/miner", "lppylon", -1, 0, 0, -1, false)]
    [InlineData("science/rides/power", "lppylon", 0, 1, -1, 0, true)]
    [InlineData("science/rides/rocket", "looppylon", 0, -1, -1, 0, false)]
    [InlineData("arabian/rides/apcoast", "looppylon", 0, -1, -1, 0, false)]
    public void Guide_and_tangent_follow_both_authored_tracks(string ride, string pylon,
        int x0, int z0, int x90, int z90, bool flipsGuide)
    {
        var marker = Read(ride, pylon);
        for (int turn = 0; turn <= 1; ++turn)
        {
            var guide = turn == 0 ? new V(x0, 0, z0) : new V(x90, 0, z90);
            float yaw = turn * MathF.PI / 2;
            Check(marker.Sample(yaw, 0), guide, V.UnitY);
            Check(marker.Sample(yaw, .5f), flipsGuide ? -guide : guide, -V.UnitY);
            Check(marker.Sample(yaw - MathF.Tau, -.5f), flipsGuide ? -guide : guide, -V.UnitY);
        }
    }

    [Fact]
    public void King_Tut_uses_signed_rotation_and_the_eight_byte_ease_table()
    {
        var marker = Read("arabian/rides/kingtut", "loopyl");
        Check(marker.Sample(MathF.PI / 4, 0), new(-.7071069f, 0, .7071067f), V.UnitY);
        Check(marker.Sample(0, .05f), new(.96043055f, -.27851963f, 0), new(.27851966f, .96043055f, 0));
        Check(marker.Sample(3.0242f, .05f), new(-.9146900f, -.2785196f, .2928634f),
            new(-.2652551f, .9604306f, .0849288f));
        Check(marker.Sample(-.7755f, .5f), new(-.7135846f, 0, -.7005689f), -V.UnitY);
    }

    // Native 00470d40, normalized input marker and unit span.
    [Theory]
    [InlineData(0f, 0f, 3, 0, 2.1f)]
    [InlineData(0f, .5f, 3, 0, 2.1f)]
    [InlineData(0f, .25f, 3, 0, 1.25f)]
    [InlineData(0f, .25f, 0, 3, 2.1f)]
    [InlineData(0f, .125f, 3, 0, 1.675f)]
    [InlineData(0f, .125f, 3, 4, 1.947f)]
    [InlineData(1.2f, .25f, 0, 0, 1.3618529f)]
    [InlineData(3.0707936f, .11000001f, 1, -4, 2.089602f)] // Challenge Fate 14
    [InlineData(-2.482805f, .249999985f, -1, 4, 1.5759107f)] // Challenge Fate 15
    [InlineData(3.0242014f, .049999997f, -3, 2, 2.0529191f)] // Le roi 3
    [InlineData(-2.6972945f, .93f, 1, 4, 2.0939341f)] // Centrale électrac 4
    [InlineData(-1.8866388f, .49f, 2, -4, 2.0967147f)] // Mine d'or 5
    public void Loop_tangent_uses_the_partner_foot_and_half_turn_phase(float yaw, float phase,
        int column, int row, float expected)
    {
        float actual = CoasterLoopMarker.ReachFactor(yaw, phase, column, row);
        Assert.InRange(MathF.Abs(expected - actual), 0f, .000001f);
    }

    [Fact]
    public void Unsupported_or_missing_rotations_do_not_create_a_marker()
    {
        var (model, first, second) = Files("arabian/rides/kingtut", "loopyl");
        Assert.Null(CoasterLoopMarker.Read(model, second, first));
        Assert.Null(CoasterLoopMarker.Read(model, first, []));
        Assert.Null(CoasterLoopMarker.Read(model[..128], first, second));
        Assert.Null(CoasterLoopMarker.Read(model, first[..300], second));
        // R2 key 0 needs the real auxiliary table at track+34.
        Array.Clear(second, 324 + 0x34, 4);
        Assert.Null(CoasterLoopMarker.Read(model, first, second));
    }

    private static void Check((V Guide, V Tangent) result, V guide, V tangent)
    {
        Assert.InRange(V.Distance(result.Guide, guide), 0f, .00002f);
        Assert.InRange(V.Distance(result.Tangent, tangent), 0f, .00002f);
        Assert.InRange(MathF.Abs(V.Dot(result.Guide, result.Tangent)), 0f, .00001f);
    }

    private static CoasterLoopMarker Read(string ride, string pylon)
    {
        var (model, r1, r2) = Files(ride, pylon);
        return Assert.IsType<CoasterLoopMarker>(CoasterLoopMarker.Read(model, r1, r2));
    }

    private static (byte[], byte[], byte[]) Files(string ride, string pylon)
    {
        string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../.."));
        using var wad = new WadArchive(Path.Combine(root, "OGData/Data/levels", ride + ".wad"));
        byte[] Bytes(string suffix) => wad.GetFile(pylon + suffix + ".MD2")!.GetData();
        return (Bytes(""), Bytes("r1"), Bytes("r2"));
    }
}
