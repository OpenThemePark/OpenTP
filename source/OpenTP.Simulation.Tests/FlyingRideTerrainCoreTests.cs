using System.Diagnostics;
using System.Reflection.PortableExecutable;
using System.Security.Cryptography;
using System.Text.Json;
using OpenTP.Simulation.FlyingRides;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class FlyingRideTerrainCoreTests
{
    private static readonly Lazy<JsonElement> Oracle = new(LoadOracle);
    private static string Root
    {
        get
        {
            var d = new DirectoryInfo(AppContext.BaseDirectory);
            while (d != null && !File.Exists(Path.Combine(d.FullName, "OGData/Game.exe"))) d = d.Parent;
            return d?.FullName ?? throw new InvalidOperationException("Original Game.exe required");
        }
    }
    private static JsonElement LoadOracle()
    {
        var start = new ProcessStartInfo(Environment.GetEnvironmentVariable("OPENTPI_ORACLE_PYTHON") ?? "/home/bazzite/tools/opentpi-oracle-venv/bin/python")
        { WorkingDirectory = Root, RedirectStandardOutput = true, RedirectStandardError = true };
        // The default still corroborates every probe on a live i386 process. On
        // hosts without i386 execution, require the exact retained 659-probe
        // native capture AND a fresh matching run of the original PE helpers.
        string? capture = Environment.GetEnvironmentVariable("OPENTPI_FLYINGRIDE_TERRAIN_CAPTURE");
        start.ArgumentList.Add("tools/flyingride_terrain_x86_oracle.py");
        start.ArgumentList.Add("--json");
        if (string.IsNullOrEmpty(capture)) start.ArgumentList.Add("--native-x87");
        using var p = Process.Start(start)!;
        string json = p.StandardOutput.ReadToEnd(); string error = p.StandardError.ReadToEnd(); p.WaitForExit();
        Assert.True(p.ExitCode == 0, error);
        var result = JsonDocument.Parse(json).RootElement.Clone();
        Assert.Equal("6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7", result.GetProperty("exe_sha256").GetString());
        if (string.IsNullOrEmpty(capture)) return result;
        byte[] bytes = File.ReadAllBytes(capture);
        Assert.Equal("7AE184BFAA00D46A3CD04D3FB2EBDCDC5FA9E39B8A09EAE6BD418B8A63850138",
            Convert.ToHexString(SHA256.HashData(bytes)));
        using var retained = JsonDocument.Parse(bytes);
        var native = retained.RootElement;
        Assert.Equal(result.GetProperty("exe_sha256").GetString(), native.GetProperty("exe_sha256").GetString());
        Assert.Equal(659, native.GetProperty("native_x87_count").GetInt32());
        var current = result.GetProperty("cases");
        var reference = native.GetProperty("cases");
        Assert.Equal(reference.GetArrayLength(), current.GetArrayLength());
        for (int i = 0; i < reference.GetArrayLength(); ++i)
            Assert.True(System.Text.Json.Nodes.JsonNode.DeepEquals(
                System.Text.Json.Nodes.JsonNode.Parse(reference[i].GetRawText()),
                System.Text.Json.Nodes.JsonNode.Parse(current[i].GetRawText())), $"Native terrain capture differs at probe {i}");
        return native.Clone();
    }
    private sealed class Memory : IFlyingRideTerrainMemory
    {
        private readonly Dictionary<uint, byte> writes = new();
        public readonly List<uint> SampleReads = new();
        private readonly byte[] pe = File.ReadAllBytes(Path.Combine(Root, "OGData/Game.exe"));
        private readonly PEHeaders headers;
        public Memory(JsonElement c)
        {
            Assert.Equal("6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7", Convert.ToHexString(SHA256.HashData(pe)).ToLowerInvariant());
            using var stream = new MemoryStream(pe); using var reader = new PEReader(stream); headers = reader.PEHeaders;
            foreach (var patch in c.GetProperty("patches").EnumerateArray())
            {
                uint a = patch[0].GetUInt32(); byte[] bytes = Convert.FromBase64String(patch[1].GetString()!);
                for (int i = 0; i < bytes.Length; i++) writes[a + (uint)i] = bytes[i];
            }
        }
        public byte ReadByte(uint address)
        {
            if ((address >= 0x2002000 && address < 0x2006000) || (address >= 0x2008000 && address < 0x200c000)) SampleReads.Add(address);
            if (writes.TryGetValue(address, out byte b)) return b;
            if (address >= 0x2000000 && address < 0x2400000) return 0; // same zero-mapped fixture arena as native oracle
            long rva = address - (long)headers.PEHeader!.ImageBase;
            foreach (var s in headers.SectionHeaders)
                if (rva >= s.VirtualAddress && rva < s.VirtualAddress + s.VirtualSize)
                {
                    int offset = (int)(rva - s.VirtualAddress);
                    return offset < s.SizeOfRawData ? pe[s.PointerToRawData + offset] : (byte)0;
                }
            throw new InvalidOperationException($"Unmapped original image read {address:x8}");
        }
        public void ApplyPatches(JsonElement patches)
        {
            foreach (var patch in patches.EnumerateArray())
            {
                uint a = patch[0].GetUInt32(); byte[] bytes = Convert.FromBase64String(patch[1].GetString()!);
                for (int i = 0; i < bytes.Length; i++) writes[a + (uint)i] = bytes[i];
            }
        }
    }
    private sealed class Services(Memory memory, JsonElement c) : IFlyingRideTerrainServices
    {
        public readonly List<string> Calls = new();
        public ushort ReadCellObjectId(int x, int z)
        {
            Calls.Add("object");
            Assert.Equal(c.GetProperty("cell")[0].GetInt32(), x); Assert.Equal(c.GetProperty("cell")[1].GetInt32(), z);
            return c.TryGetProperty("object_id", out var id) ? id.GetUInt16() : (ushort)7;
        }
        public bool HasOriginOverride(uint obj)
        {
            Calls.Add("override"); Assert.Equal(0x2000b00u, obj);
            if (c.TryGetProperty("mutation_writes", out var mutation)) memory.ApplyPatches(mutation);
            return c.GetProperty("override").GetBoolean();
        }
        public uint ReadObjectDefinition(uint obj) { Calls.Add("definition"); Assert.Equal(0x2000b00u, obj); return 0x2000c00; }
        public int ReadFallbackHeightTruncated(float x, float z)
        {
            Calls.Add("fallback");
            Assert.Equal((float)c.GetProperty("cell")[0].GetInt32() * 10f, x);
            Assert.Equal((float)c.GetProperty("cell")[1].GetInt32() * 10f, z);
            return -17;
        }
        public void MissingTrackMesh() => throw new InvalidOperationException("Unexpected original diagnostic boundary");
    }
    [Fact]
    public void Original_surface_matrix_preserves_rotations_float_stores_and_extended_conversions()
    {
        foreach (var c in Oracle.Value.GetProperty("cases").EnumerateArray().Where(c => c.GetProperty("operation").GetString() == "height" && c.GetProperty("surface").GetInt32() != 0 && (!c.TryGetProperty("grid", out var g) || g.GetBoolean())))
            CheckHeight(c);
    }
    [Fact]
    public void Object_resolution_fallback_and_reentrant_descriptor_mutation_follow_original_call_order()
    {
        foreach (var c in Oracle.Value.GetProperty("cases").EnumerateArray().Where(c => c.GetProperty("operation").GetString() == "height" && (c.GetProperty("surface").GetInt32() == 0 || c.TryGetProperty("grid", out _))))
            CheckHeight(c);
    }
    private static void CheckHeight(JsonElement c)
    {
        var memory = new Memory(c); var services = new Services(memory, c);
        int actual = FlyingRideTerrainCore.ReadTerrainHeightTruncated(c.GetProperty("cell")[0].GetInt32(), c.GetProperty("cell")[1].GetInt32(), memory, services,
            c.GetProperty("cw").GetInt32() == 0x27f ? FlyingRideNumericAdmission.MaskedExceptionsPrecision53 : FlyingRideNumericAdmission.MaskedExceptionsPrecision64);
        Assert.True(c.GetProperty("expected").GetProperty("result").GetInt32() == actual, $"{c.GetProperty("name").GetString()}: returned {actual}, expected {c.GetProperty("expected")}");
        Assert.Equal(c.GetProperty("expected").GetProperty("calls").EnumerateArray().Select(x => x.GetString()), services.Calls);
        var indices = c.GetProperty("expected").GetProperty("indices").EnumerateArray().Select(x => x.GetInt32()).ToArray();
        uint pixels = c.TryGetProperty("mutation", out var mutation) && mutation.GetBoolean() ? 0x200a000u : 0x2004000u;
        Assert.Equal(indices.Select(x => unchecked(pixels + (uint)x)), memory.SampleReads);
    }
    [Fact]
    public void Cost_obeys_extended_strict_bounds_proximity_quantization_signed_overflow_and_cell_clamps()
    {
        int count = 0;
        foreach (var c in Oracle.Value.GetProperty("cases").EnumerateArray().Where(c => c.GetProperty("operation").GetString() == "cost"))
        {
            var memory = new Memory(c); var services = new Services(memory, c);
            int actual = FlyingRideTerrainCore.GetDistanceCost(c.GetProperty("world")[0].GetInt32(), c.GetProperty("world")[1].GetInt32(), memory, services, FlyingRideNumericAdmission.MaskedExceptionsPrecision64);
            Assert.True(c.GetProperty("expected").GetProperty("result").GetInt32() == actual, $"{c.GetProperty("name").GetString()}: returned {actual}, expected {c.GetProperty("expected")}");
            Assert.Equal(c.GetProperty("expected").GetProperty("calls").EnumerateArray().Select(x => x.GetString()), services.Calls);
            count++;
        }
        Assert.Equal(20, count);
    }
    [Fact]
    public void All_byte_values_have_native_PC53_and_PC64_evidence_and_precision_is_observable()
    {
        var rows = Oracle.Value.GetProperty("cases").EnumerateArray().ToArray();
        Assert.Equal(659, rows.Length);
        Assert.Equal(rows.Length, Oracle.Value.GetProperty("native_x87_count").GetInt32());
        var bytes = rows.Where(c => c.TryGetProperty("sample_byte", out _)).ToArray();
        Assert.Equal(512, bytes.Length);
        Assert.Equal(256, bytes.Count(c => c.GetProperty("cw").GetInt32() == 0x27f));
        Assert.Equal(256, bytes.Count(c => c.GetProperty("cw").GetInt32() == 0x37f));
        var p53 = bytes.Single(c => c.GetProperty("name").GetString() == "byte-639-1");
        var p64 = bytes.Single(c => c.GetProperty("name").GetString() == "byte-895-1");
        Assert.Equal(0, p53.GetProperty("expected").GetProperty("result").GetInt32());
        Assert.Equal(1, p64.GetProperty("expected").GetProperty("result").GetInt32());
        CheckHeight(p53); CheckHeight(p64);
        var c = rows[0];
        Assert.Throws<ArgumentOutOfRangeException>(() => FlyingRideTerrainCore.ReadTerrainHeightTruncated(0, 0, new Memory(c), new Services(new Memory(c), c), (FlyingRideNumericAdmission)24));
    }
    [Fact]
    public void Normal_surface_executes_original_byte_and_descriptor_query()
    {
        var c = Oracle.Value.GetProperty("cases")[0]; var memory = new Memory(c); var services = new Services(memory, c);
        Assert.Equal(c.GetProperty("expected").GetProperty("result").GetInt32(),
            FlyingRideTerrainCore.ReadTerrainHeightTruncated(1, 2, memory, services, FlyingRideNumericAdmission.MaskedExceptionsPrecision64));
    }
}
