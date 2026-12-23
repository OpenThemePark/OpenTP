using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text.Json;
using OpenTP;

public sealed class PlbNativeTableTests
{
    private static string Digest(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

    [Theory]
    [InlineData(33608)] // no secondary table
    [InlineData(35696)] // no footer
    [InlineData(35700)] // partial footer
    public void RejectsIncompleteDefinitionImage(int length)
    {
        byte[] source = new byte[length];
        BinaryPrimitives.WriteInt32LittleEndian(source, 105);
        BinaryPrimitives.WriteInt32LittleEndian(source.AsSpan(4), 320);
        if (length > 33608)
        {
            BinaryPrimitives.WriteInt32LittleEndian(source.AsSpan(33608), 20);
            BinaryPrimitives.WriteInt32LittleEndian(source.AsSpan(33612), 104);
        }
        var plb = new PlbFile(new MemoryStream(source, writable: false));
        Assert.Throws<InvalidDataException>(() => PlbNativeTable.Build(plb));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MatchesOriginalLoaderWithoutChangingRawRecords(bool perturb)
    {
        string root = Environment.GetEnvironmentVariable("OPENTPI_PLB_ROOT") ??
            Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../.."));
        byte[] source = File.ReadAllBytes(Path.Combine(root, "OGData/Data/Particle/Tp2.plb"));
        string receipt = perturb ? "particle-normalization" : "particle-plb";
        using var json = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(root,
            $"tools/rea/{receipt}-x86-20261215-r1.json")));
        var expected = json.RootElement.GetProperty("cases")[0];
        Assert.Equal(expected.GetProperty(perturb ? "original_sha256" : "sha256").GetString(), Digest(source));
        if (perturb)
        {
            foreach (int i in new[] { 0, 104 })
            {
                BinaryPrimitives.WriteUInt16LittleEndian(source.AsSpan(8 + 320*i), 0xface);
                source.AsSpan(8 + 320*i + 162, 2).Clear();
            }
            BinaryPrimitives.WriteUInt16LittleEndian(source.AsSpan(8 + 320 + 162), 0x1234);
            foreach (int i in new[] { 0, 19 })
                BinaryPrimitives.WriteUInt32LittleEndian(source.AsSpan(33616 + 104*i), 0xdeadbeef);
            Assert.Equal(expected.GetProperty("fixture_sha256").GetString(), Digest(source));
        }
        var plb = new PlbFile(new MemoryStream(source, writable: false));
        Assert.Equal(105, plb.Entries.Count);
        Assert.Equal(20, plb.AuxiliaryEntries.Count);
        Assert.Equal("LaserRing", plb.Entries[63].Name);
        Assert.Equal(new uint[] { 33, 1024 }, plb.FooterWords);
        byte[] raw = source[8..33608].Concat(source[33616..35696]).ToArray();
        byte[] table = PlbNativeTable.Build(plb);
        Assert.Equal(expected.GetProperty("table_sha256").GetString(), Digest(table));
        if (perturb)
            Assert.Equal(expected.GetProperty("changed_offsets").EnumerateArray().Select(x => x.GetInt32()),
                Enumerable.Range(0, raw.Length).Where(i => raw[i] != table[i]));
        table[0] ^= 1;
        Assert.Equal(raw, plb.Entries.SelectMany(x => x.RawData).Concat(plb.AuxiliaryEntries.SelectMany(x => x.RawData)).ToArray());
    }
}
