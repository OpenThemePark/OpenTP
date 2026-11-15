using System.Security.Cryptography;
using System.IO.Compression;
using System.Text.Json;
using Xunit;

namespace OpenTP.Files.Tests;

public sealed class RseNativeContextRegistryTests
{
    // SHA-bound original-instruction oracle output, including decompressed original RSE bytes.
    // Regenerate using tools/rse_native_context_registry_x86_oracle.py; no external artifact at test time.
    private const string Fixture = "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";
    private static JsonDocument Evidence()
    {
        using var source = new MemoryStream(Convert.FromBase64String(Fixture));
        using var gzip = new GZipStream(source, CompressionMode.Decompress);
        return JsonDocument.Parse(gzip);
    }
    private sealed class Harness
    {
        public readonly Dictionary<uint,byte> Memory = new();
        public readonly List<uint[]> Allocations = new();
        public readonly List<uint[]> AllocationStates = new();
        public readonly List<string> Opens = new();
        public readonly Dictionary<string,byte[]> Files = new(StringComparer.OrdinalIgnoreCase);
        private uint heap = 0x2400000;
        public readonly RseNativeContextRegistry Registry;
        public byte Byte(uint a) => Memory.GetValueOrDefault(a);
        public void Byte(uint a,byte b) => Memory[a] = b;
        public uint Read(uint a) => (uint)(Byte(a) | Byte(a+1)<<8 | Byte(a+2)<<16 | Byte(a+3)<<24);
        public void Write(uint a,uint v) { for(uint i=0;i<4;i++) Byte(a+i,(byte)(v>>(int)(i*8))); }
        public byte[] Bytes(uint a,int n) => Enumerable.Range(0,n).Select(i=>Byte(a+(uint)i)).ToArray();
        public uint Allocate(uint size)
        {
            uint p=heap; heap=(heap+size+15)&~15u; Allocations.Add([p,size]); AllocationStates.Add([Read(0xb8c5c8),Read(0xb8c5c4),Read(0xb8c5c0)]);
            // Poison every allocation: native loader, not the allocator, must zero owned tables/nodes.
            for(uint i=0;i<size;i++) Byte(p+i,0xa5);
            return p;
        }
        public Harness(JsonElement row)
        {
            Files[row.GetProperty("main_path").GetString()!] = Convert.FromBase64String(row.GetProperty("main_base64").GetString()!);
            Files[row.GetProperty("event_path").GetString()!] = Convert.FromBase64String(row.GetProperty("event_base64").GetString()!);
            Write(0xb8c5b8,1); Write(0xb8c5c0,0x123456); Write(0xb8c5b4,1);
            Registry = new RseNativeContextRegistry(Byte,Byte,Allocate,
                p => { Opens.Add(p); return Files.GetValueOrDefault(p); });
        }
        public void Snapshot(JsonElement row,int index)
        {
            var expected=row.GetProperty("snapshots")[index];
            Assert.Equal(expected.GetProperty("globals").EnumerateArray().Select(x=>x.GetUInt32()),
                new uint[]{ Read(0xb8c5b8),Read(0xb8c5c0),Read(0xb8c5c4),Read(0xb8c5c8),Read(0xb8c5b4) });
            Assert.Equal(expected.GetProperty("allocations").GetArrayLength(),Allocations.Count);
            for(int i=0;i<Allocations.Count;i++)
            {
                Assert.Equal(expected.GetProperty("allocations")[i].EnumerateArray().Select(x=>x.GetUInt32()),Allocations[i]);
                Assert.Equal(Convert.FromHexString(expected.GetProperty("blocks")[i].GetString()!),Bytes(Allocations[i][0],(int)Allocations[i][1]));
                Assert.Equal(expected.GetProperty("allocation_states")[i].EnumerateArray().Select(x=>x.GetUInt32()),AllocationStates[i]);
            }
            foreach(var node in expected.GetProperty("nodes").EnumerateArray())
            {
                uint a=node.GetProperty("address").GetUInt32();
                Assert.Equal(Convert.FromHexString(node.GetProperty("image").GetString()!),Bytes(a,0xf4));
                Assert.Equal(Convert.FromHexString(node.GetProperty("table").GetString()!),Bytes(Read(a+0x1c),(int)Read(a+0x8c)*4));
            }
        }
    }
    [Fact]
    public void Fixture_contains_exact_SHA_bound_original_bytes_without_external_runtime_dependencies()
    {
        using var evidence=Evidence();
        Assert.Equal("6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7",evidence.RootElement.GetProperty("pe_sha256").GetString());
        Assert.Equal(3,evidence.RootElement.GetProperty("results").GetArrayLength());
        foreach(var row in evidence.RootElement.GetProperty("results").EnumerateArray())
        foreach(string prefix in new[]{"main","event"})
            Assert.Equal(row.GetProperty(prefix+"_sha256").GetString(),Convert.ToHexString(SHA256.HashData(Convert.FromBase64String(row.GetProperty(prefix+"_base64").GetString()!))).ToLowerInvariant());
    }
    [Fact]
    public void Unsupported_association_auxiliary_counts_and_unqualified_instructions_fail_closed()
    {
        using var evidence=Evidence(); var row=evidence.RootElement.GetProperty("results")[1];
        var h=new Harness(row); string path=row.GetProperty("main_path").GetString()!;
        Assert.Throws<NotSupportedException>(() => h.Registry.Load(path,(ushort)1,1u));
        Assert.Empty(h.Opens); Assert.Empty(h.Allocations);
        h.Files[path][12]=1;
        Assert.Throws<NotSupportedException>(() => h.Registry.Load(path,(ushort)0,1u));
        Assert.Empty(h.Allocations); h.Files[path][12]=0;
        h.Files[path]=h.Files[path][..55];
        Assert.Throws<NotSupportedException>(() => h.Registry.Load(path,(ushort)0,1u));
        Assert.Empty(h.Allocations);
        h.Files[path]=Convert.FromBase64String(row.GetProperty("main_base64").GetString()!);
        h.Registry.Load(path,(ushort)0,1u); uint main=h.Read(0xb8c5c8);
        Assert.Throws<NotSupportedException>(() => h.Registry.InitializeCompanionFirstSlice(main,50));
        h.Write(main+0x3c,2); h.Write(h.Read(main+0x18)+12,0x10000001);
        // Offset 1 is a legal byte location, not an item index. It opens the suffix
        // of the debug name; no EventMap is guessed when that file is absent.
        Assert.Equal(0u,(uint)h.Registry.SpawnSound(main));
        Assert.Equal(0u,h.Read(main+0x14)); Assert.Equal(1u,h.Read(0xb8c5c4));
        h.Write(main+0x3c,2); h.Write(h.Read(main+0x18)+12,0x100000ff);
        Assert.Throws<NotSupportedException>(() => h.Registry.SpawnSound(main));
        h.Write(0xb8c5b8,0); int opens=h.Opens.Count;
        Assert.Equal(0u,(uint)h.Registry.Load(path,(ushort)0,1u)); Assert.Equal(opens,h.Opens.Count);
    }
    [Fact]
    public void Resolve_matches_original_two_first_match_walks_with_interleaving_duplicates_and_signed_bounds()
    {
        using var evidence=Evidence();
        foreach(var row in evidence.RootElement.GetProperty("results").EnumerateArray())
        {
            var h=new Harness(row); string path=row.GetProperty("main_path").GetString()!;
            uint serial=h.Registry.Load(path,(ushort)0,1u);
            uint main=h.Read(0xb8c5c8); h.Write(main+0x3c,2); h.Registry.SpawnSound(main);
            h.Registry.InitializeCompanionFirstSlice(h.Read(0xb8c5c8),50);
            uint firstChild=h.Read(0xb8c5c8);
            var selectors=row.GetProperty("selectors").EnumerateArray().ToArray();
            for(int i=0;i<selectors.Length;i++) Assert.Equal(row.GetProperty("resolved")[i].GetUInt32(),(uint)h.Registry.Resolve(serial,selectors[i].GetInt32()));
            Assert.Equal(row.GetProperty("missing").GetUInt32(),(uint)h.Registry.Resolve(0xabcdefu,10));
            h.Write(0xb8c5b8,0);
            Assert.Equal(row.GetProperty("disabled").GetUInt32(),(uint)h.Registry.Resolve(serial,0));
            h.Write(0xb8c5b8,1);
            uint secondSerial=h.Registry.Load(path,(ushort)0,1u); uint second=h.Read(0xb8c5c8);
            Assert.Equal(0x123458u,secondSerial); h.Snapshot(row,3);
            Assert.Equal(row.GetProperty("absent").GetUInt32(),(uint)h.Registry.Resolve(secondSerial,0));
            h.Write(second+0x3c,2); h.Registry.SpawnSound(second);
            h.Registry.InitializeCompanionFirstSlice(h.Read(0xb8c5c8),50); h.Snapshot(row,4);
            h.Write(0xb8c5c0,0x123457); h.Registry.Load(row.GetProperty("event_path").GetString()!,(ushort)0,1u);
            h.Snapshot(row,5);
            Assert.Equal(row.GetProperty("duplicate_companion").GetUInt32(),(uint)h.Registry.Resolve(serial,0));
            h.Write(0xb8c5c0,0x123456); h.Registry.Load(path,(ushort)0,1u); h.Snapshot(row,6);
            Assert.Equal(row.GetProperty("duplicate_main").GetUInt32(),(uint)h.Registry.Resolve(serial,0));
            Assert.Equal(row.GetProperty("read_boundaries").EnumerateArray().Select(x=>x.GetProperty("name").GetString()),h.Opens.Select(x=>x.Replace('\\','/').ToLowerInvariant()));
            // Synthetic operand edge probes are separate from immutable shipped execution.
            var copywords=row.GetProperty("synthetic_copy_words");
            for(int i=0;i<copywords.GetArrayLength();i++) h.Write(0x24f0200+(uint)i*4,copywords[i].GetUInt32());
            h.Write(firstChild+0x18,0x24f0200); h.Write(firstChild+0x50,(uint)copywords.GetArrayLength());
            h.Write(firstChild+0x3c,0); h.Write(firstChild+0x98,7); h.Write(0xb8c5b4,1);
            Assert.Equal(row.GetProperty("synthetic_copy_trace").GetArrayLength(),(int)h.Registry.InitializeCompanionFirstSlice(firstChild,50));
            h.Snapshot(row,7);
        }
    }
    [Fact]
    public void Original_companion_first_slice_initializes_table_by_COPY_not_theme_mapping()
    {
        using var evidence=Evidence();
        foreach(var row in evidence.RootElement.GetProperty("results").EnumerateArray())
        {
            var h=new Harness(row);
            h.Registry.Load(row.GetProperty("main_path").GetString()!, (ushort)0, 1u);
            uint main=h.Read(0xb8c5c8); h.Write(main+0x3c,2); h.Registry.SpawnSound(main);
            uint child=h.Read(0xb8c5c8);
            int instructions=h.Registry.InitializeCompanionFirstSlice(child, 50);
            Assert.Equal(row.GetProperty("trace").GetArrayLength(),instructions);
            h.Snapshot(row,2);
        }
    }
    [Fact]
    public void Spawnsound_uses_raw_pool_byte18_and_publishes_child_after_native_load()
    {
        using var evidence=Evidence();
        foreach(var row in evidence.RootElement.GetProperty("results").EnumerateArray())
        {
            var h=new Harness(row);
            h.Registry.Load(row.GetProperty("main_path").GetString()!, (ushort)0, 1u);
            uint main=h.Read(0xb8c5c8);
            h.Write(main+0x3c,2);
            uint child=h.Registry.SpawnSound(main);
            Assert.Equal(0x123457u,child);
            Assert.Equal(row.GetProperty("event_path").GetString(),h.Opens[1]);
            Assert.Equal(child,h.Read(main+0x14));
            Assert.Equal(0u,h.Read(main+0x10));
            h.Snapshot(row,1);
        }
    }
    [Fact]
    public void Raw_loader_matches_original_nodes_globals_allocations_and_zero_tables()
    {
        using var evidence=Evidence();
        foreach(var row in evidence.RootElement.GetProperty("results").EnumerateArray())
        {
            var h=new Harness(row);
            uint serial=h.Registry.Load(row.GetProperty("main_path").GetString()!, (ushort)0, 1u);
            Assert.Equal(0x123456u,serial);
            h.Snapshot(row,0);
            uint ctx=h.Read(0xb8c5c8);
            Assert.Equal(50u,h.Read(ctx+0x94));
            Assert.Equal(50u,h.Read(ctx+0xc0)&0xffff);
            Assert.Equal(0u,h.Read(ctx+0x98));
        }
    }
}
