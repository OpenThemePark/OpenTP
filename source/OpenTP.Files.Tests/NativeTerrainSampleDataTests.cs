using System.Buffers.Binary;
using OpenTP;

namespace OpenTP.Files.Tests;

public sealed class NativeTerrainSampleDataTests
{
    private static string Repo => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../.."));

    [Fact]
    public async Task Shipped_level_corpus_matches_original_loader_instructions()
    {
        var manifest = new List<object>();
        int wads = 0, hmpCount = 0, baseCount = 0;
        string output = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            ".hermes/cache/scratch", "native-terrain-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(output);
        void Walk(ArchiveDirectory dir, string prefix, string wadPath)
        {
            foreach (var item in dir.Children)
            {
                if (item is ArchiveDirectory sub) { Walk(sub, prefix + sub.Name + "/", wadPath); continue; }
                if (item is not WadArchiveFile file) continue;
                bool hmp = file.Name!.EndsWith(".hmp", StringComparison.OrdinalIgnoreCase);
                bool model = file.Name.Equals("base.md2", StringComparison.OrdinalIgnoreCase);
                if (!hmp && !model) continue;
                byte[] bytes = file.GetData();
                string path = Path.Combine(output, manifest.Count + ".bin");
                File.WriteAllBytes(path, bytes);
                if (hmp)
                {
                    int width = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(8));
                    int depth = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(10));
                    var parsed = NativeTerrainSampleData.FromHmpBytes(bytes, width, depth);
                    Assert.Equal(48 + 27 * width * depth, bytes.Length);
                    Assert.Equal(bytes.AsSpan(parsed.SampleFileOffset, width * depth).ToArray(), parsed.Samples.ToArray());
                    Assert.Equal(bytes.AsSpan(parsed.FineGridFileOffset, 25 * width * depth).ToArray(), parsed.FineGrid.ToArray());
                    Assert.Equal(bytes.AsSpan(parsed.MaskFileOffset, width * depth).ToArray(), parsed.Mask.ToArray());
                    Assert.Equal(bytes.AsSpan(0, 48).ToArray(), parsed.Header.ToArray());
                    byte[] retained = parsed.Samples.ToArray();
                    Array.Fill(bytes, (byte)0);
                    Assert.Equal(retained, parsed.Samples.ToArray());
                    hmpCount++;
                }
                else baseCount++;
                manifest.Add(new { kind = hmp ? "hmp" : "model", path, source = Path.GetRelativePath(Repo, wadPath) + "::" + prefix + file.Name });
            }
        }
        foreach (string path in Directory.EnumerateFiles(Path.Combine(Repo, "OGData/Data/levels"), "*", SearchOption.AllDirectories)
            .Where(p => p.EndsWith(".wad", StringComparison.OrdinalIgnoreCase)).Order())
        {
            using var wad = new WadArchive(path);
            Walk(wad.Root, "", path);
            wads++;
        }
        Assert.Equal(624, wads);
        Assert.Equal(869, hmpCount);
        Assert.Equal(8, baseCount);
        string input = Path.Combine(output, "manifest.json");
        File.WriteAllText(input, System.Text.Json.JsonSerializer.Serialize(manifest));
        var start = new System.Diagnostics.ProcessStartInfo(
            Environment.GetEnvironmentVariable("OPENTPI_ORACLE_PYTHON") ?? "/home/bazzite/tools/opentpi-oracle-venv/bin/python")
        { WorkingDirectory = Repo, RedirectStandardOutput = true, RedirectStandardError = true };
        start.ArgumentList.Add(Path.Combine(Repo, "tools/native_terrain_source_oracle.py"));
        start.ArgumentList.Add("--manifest"); start.ArgumentList.Add(input);
        start.ArgumentList.Add("--output"); start.ArgumentList.Add(Path.Combine(output, "native-results.json"));
        using var process = System.Diagnostics.Process.Start(start)!;
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(3));
        try { await process.WaitForExitAsync(timeout.Token); }
        catch (OperationCanceledException) { process.Kill(entireProcessTree: true); throw; }
        Assert.True(process.ExitCode == 0, await stdout + await stderr);
        using var result = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(output, "native-results.json")));
        Assert.Equal(869, result.RootElement.GetProperty("hmp_count").GetInt32());
        Assert.Equal(8, result.RootElement.GetProperty("model_count").GetInt32());
    }

    [Fact]
    public void Shipped_model_descriptor_is_the_exact_unrelocated_record_not_height_floats()
    {
        using var wad = new WadArchive(Path.Combine(Repo, "OGData/Data/levels/science/features/atm.wad"));
        byte[] model = wad.GetFile("atm.md2").GetData();
        byte[] hmp = wad.GetFile("atm.hmp").GetData();
        int width = BinaryPrimitives.ReadUInt16LittleEndian(hmp.AsSpan(8));
        int depth = BinaryPrimitives.ReadUInt16LittleEndian(hmp.AsSpan(10));
        var data = NativeTerrainSampleData.FromBytes(model, hmp, width, depth);
        int offset = BinaryPrimitives.ReadInt32LittleEndian(model.AsSpan(0x78));
        int length = (BinaryPrimitives.ReadUInt32LittleEndian(model.AsSpan(offset)) & 0x200) != 0 ? 0x58 : 0xa0;
        Assert.Equal(offset, data.RecordFileOffset);
        Assert.Equal(model.AsSpan(offset, length).ToArray(), data.Record.ToArray());
        Assert.Equal(BinaryPrimitives.ReadUInt32LittleEndian(model.AsSpan(offset + 0x40)), data.Record40Bits);
        Assert.Equal(BinaryPrimitives.ReadUInt32LittleEndian(model.AsSpan(offset + 0x44)), data.Record44Bits);
        Assert.Equal(BinaryPrimitives.ReadUInt32LittleEndian(model.AsSpan(offset + 0x48)), data.Record48Bits);
    }

    [Theory]
    [InlineData(0u, 0x80000000u, 0x7fc12345u)]
    [InlineData(0x200u, 0x7f800000u, 0xff800000u)]
    public void Descriptor_shape_and_arbitrary_float_bits_are_retained(uint compact, uint first, uint middle)
    {
        using var wad = new WadArchive(Path.Combine(Repo, "OGData/Data/levels/science/features/atm.wad"));
        byte[] model = wad.GetFile("atm.md2").GetData();
        byte[] hmp = wad.GetFile("atm.hmp").GetData();
        int offset = BinaryPrimitives.ReadInt32LittleEndian(model.AsSpan(0x78));
        uint flags = BinaryPrimitives.ReadUInt32LittleEndian(model.AsSpan(offset));
        BinaryPrimitives.WriteUInt32LittleEndian(model.AsSpan(offset), (flags & ~0x200u) | compact);
        BinaryPrimitives.WriteUInt32LittleEndian(model.AsSpan(offset + 0x40), first);
        BinaryPrimitives.WriteUInt32LittleEndian(model.AsSpan(offset + 0x44), middle);
        BinaryPrimitives.WriteUInt32LittleEndian(model.AsSpan(offset + 0x48), 0x00000001u);
        int width = BinaryPrimitives.ReadUInt16LittleEndian(hmp.AsSpan(8));
        int depth = BinaryPrimitives.ReadUInt16LittleEndian(hmp.AsSpan(10));
        var parsed = NativeTerrainSampleData.FromBytes(model, hmp, width, depth);
        Assert.Equal(compact == 0 ? 0xa0 : 0x58, parsed.Record.Length);
        Assert.Equal(first, parsed.Record40Bits);
        Assert.Equal(middle, parsed.Record44Bits);
        Assert.Equal(0x00000001u, parsed.Record48Bits);
        Array.Fill(model, (byte)0);
        Assert.Equal(first, parsed.Record40Bits);
        Assert.Equal(middle, parsed.Record44Bits);
    }

    [Fact]
    public void Model_admission_rejects_unproven_layouts_and_invalid_record_offsets()
    {
        using var wad = new WadArchive(Path.Combine(Repo, "OGData/Data/levels/science/features/atm.wad"));
        byte[] original = wad.GetFile("atm.md2").GetData();
        byte[] hmp = wad.GetFile("atm.hmp").GetData();
        int width = BinaryPrimitives.ReadUInt16LittleEndian(hmp.AsSpan(8));
        int depth = BinaryPrimitives.ReadUInt16LittleEndian(hmp.AsSpan(10));
        foreach (int cell in new[] { 0, 4, 0x30 })
        {
            byte[] bad = (byte[])original.Clone();
            bad[cell] ^= 1;
            Assert.Throws<InvalidDataException>(() => NativeTerrainSampleData.FromBytes(bad, hmp, width, depth));
        }
        foreach (uint offset in new[] { 0u, 4u, uint.MaxValue, (uint)original.Length - 4 })
        {
            byte[] bad = (byte[])original.Clone();
            BinaryPrimitives.WriteUInt32LittleEndian(bad.AsSpan(0x78), offset);
            Assert.Throws<InvalidDataException>(() => NativeTerrainSampleData.FromBytes(bad, hmp, width, depth));
        }
        Assert.Throws<InvalidDataException>(() => NativeTerrainSampleData.FromBytes(original[..0xb7], hmp, width, depth));
        Assert.Throws<InvalidOperationException>(() => NativeTerrainSampleData.FromHmpBytes(hmp, width, depth).Record40Bits);
    }

    [Fact]
    public void Loader_admission_rejects_wrong_signatures_dimensions_and_out_of_file_ranges()
    {
        using var wad = new WadArchive(Path.Combine(Repo, "OGData/Data/levels/arabian/facilities/ftoilet.wad"));
        byte[] original = wad.GetFile("ftoilet.hmp").GetData();
        Assert.Throws<InvalidDataException>(() => NativeTerrainSampleData.FromHmpBytes(original, 3, 2));
        foreach (int cell in new[] { 0, 4 })
        {
            byte[] bad = (byte[])original.Clone();
            bad[cell] ^= 1;
            Assert.Throws<InvalidDataException>(() => NativeTerrainSampleData.FromHmpBytes(bad, 2, 3));
        }
        foreach (int cell in new[] { 12, 16, 20 })
        {
            byte[] bad = (byte[])original.Clone();
            BinaryPrimitives.WriteUInt32LittleEndian(bad.AsSpan(cell), uint.MaxValue);
            Assert.Throws<InvalidDataException>(() => NativeTerrainSampleData.FromHmpBytes(bad, 2, 3));
        }
        Assert.Throws<InvalidDataException>(() => NativeTerrainSampleData.FromHmpBytes(original[..0x2f], 2, 3));
        Assert.Throws<InvalidDataException>(() => NativeTerrainSampleData.FromHmpBytes(original[..^1], 2, 3));
        Assert.Throws<InvalidDataException>(() => NativeTerrainSampleData.FromHmpBytes(original, 0, 3));
    }

    [Fact]
    public void Shipped_hmp_extraction_preserves_the_actual_byte_grid()
    {
        using var wad = new WadArchive(Path.Combine(Repo, "OGData/Data/levels/arabian/facilities/ftoilet.wad"));
        byte[] hmp = wad.GetFile("ftoilet.hmp").GetData();
        var data = NativeTerrainSampleData.FromHmpBytes(hmp, 2, 3);
        int offset = BinaryPrimitives.ReadInt32LittleEndian(hmp.AsSpan(0x10));
        Assert.Equal(hmp.AsSpan(offset, 6).ToArray(), data.Samples.ToArray());
    }
}
