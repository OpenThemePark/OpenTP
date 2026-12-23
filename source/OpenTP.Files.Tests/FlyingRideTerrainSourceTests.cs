using System.Buffers.Binary;
using System.Security.Cryptography;

namespace OpenTP.Files.Tests;

public sealed class FlyingRideTerrainSourceTests
{
    [Fact]
    public void Shipped_hmp_supplies_the_sampled_bytes_not_md2_corner_heights()
    {
        var (model, hmp) = Shipped();
        var source = FlyingRideTerrainSource.FromBytes(model, hmp, 3, 3);
        Assert.Equal(3, source.Width);
        Assert.Equal(3, source.Depth);
        Assert.Equal(273, source.SampleFileOffset);
        Assert.Equal(0x51a8, source.RecordFileOffset);
        Assert.Equal(Enumerable.Repeat((byte)107, 9), source.Samples.ToArray());
        Assert.Equal(0u, source.Record40Bits);
        Assert.Equal(0u, source.Record44Bits);
        Assert.Equal(0u, source.Record48Bits);
        Assert.Equal(model.AsSpan(0x51a8, 0xa0).ToArray(), source.Record.ToArray());
    }

    private static (byte[] Model, byte[] Hmp) Shipped()
    {
        using var wad = new WadArchive(Path.Combine(Root, "OGData/Data/levels/jungle/rides/tourride.wad"));
        byte[] model = wad.GetFile("Tourride.MD2")!.GetData();
        byte[] hmp = wad.GetFile("tourride.hmp")!.GetData();
        Assert.Equal("f40cc9ffc118f28747d1be8b1b5311ab8d366d8f95a735a2c430f3076f53a5d4", Convert.ToHexString(SHA256.HashData(model)).ToLowerInvariant());
        Assert.Equal("ed81149a55725a02b269a86bcf183bcc56d9ff11d3a91e320c527fe74b99380a", Convert.ToHexString(SHA256.HashData(hmp)).ToLowerInvariant());
        return (model, hmp);
    }

    private static string Root => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../.."));
}
