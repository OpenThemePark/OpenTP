using System.Buffers.Binary;
using System.Diagnostics;
using System.Reflection.PortableExecutable;
using System.Security.Cryptography;
using OpenTP.Simulation.FlyingRides;
using Xunit;
using Xunit.Abstractions;

namespace OpenTP.Simulation.Tests;

public sealed class FlyingRideTerrainAngleEnvironmentTests(ITestOutputHelper output)
{
    private static string Root
    {
        get
        {
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "OGData/Game.exe"))) directory = directory.Parent;
            return directory?.FullName ?? throw new InvalidOperationException("Original PE required.");
        }
    }

    private static readonly Lazy<string> Library = new(() =>
    {
        string? supplied = Environment.GetEnvironmentVariable("OPENTPI_FLYINGRIDE_ANGLE_LIBRARY");
        if (supplied is not null) return supplied;
        string scratch = Environment.GetEnvironmentVariable("TMPDIR")
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".hermes/cache/scratch");
        string directory = Path.Combine(scratch, "opentpi-terrain-angle-" + Guid.NewGuid().ToString("N"));
        var start = new ProcessStartInfo("python3") { WorkingDirectory = Root, RedirectStandardOutput = true, RedirectStandardError = true };
        start.ArgumentList.Add("tools/flyingride_angle_x86_oracle.py");
        start.ArgumentList.Add("--build"); start.ArgumentList.Add("--output"); start.ArgumentList.Add(directory);
        using var process = Process.Start(start)!;
        var stdout = process.StandardOutput.ReadToEndAsync(); var stderr = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(120000)) { process.Kill(entireProcessTree: true); throw new TimeoutException("Native angle build timed out."); }
        Assert.True(process.ExitCode == 0, stdout.GetAwaiter().GetResult() + stderr.GetAwaiter().GetResult());
        return Path.Combine(directory, "libopentpi_flyingride_angle.so");
    });

    [Theory]
    [InlineData(FlyingRideNumericAdmission.MaskedExceptionsPrecision53, -1287)]
    [InlineData(FlyingRideNumericAdmission.MaskedExceptionsPrecision64, -1286)]
    public void ExplicitAdmissionBindsPrecisionDependentNativeAngleAndDirectGrid(FlyingRideNumericAdmission admission, int angle)
    {
        using var native = FlyingRideAngleCore.Load(Library.Value);
        var memory = new FlatGridMemory();
        var services = new DirectGridOnly();
        var host = new Host(new(), new(1), admission, native, memory, services);
        Assert.Equal(angle, host.AtanScaledTruncated(-2147473823, -915871136, 0x93f280));
        Assert.Equal(0, host.ReadTerrainHeightTruncated(50, 50));
        Assert.Equal(0, host.GetDistanceCost(150000, 150000));
        Assert.True(memory.PixelReads >= 2);
        Assert.Equal(0, services.Calls);
        Assert.Equal(100000, host.GetDistanceCost(320000, 150000));
        // A different raw pixel image must flow through the terrain implementation,
        // not an adapter-level constant-zero shortcut.
        var raised = new Host(new(), new(1), admission, native, new FlatGridMemory(255), services);
        Assert.Equal(100, raised.ReadTerrainHeightTruncated(50, 50));
        Assert.Equal(30000, raised.GetDistanceCost(150000, 150000));
        Assert.Throws<ArgumentOutOfRangeException>(() => host.AtanScaledTruncated(1, 1, 0x1234));
        // Borrowers cannot hide provider disposal behind a managed fallback.
        Assert.Equal(512, native.AtanScaledTruncated(1, 1, 0x93f280));
        native.Dispose();
        Assert.Throws<ObjectDisposedException>(() => host.AtanScaledTruncated(1, 1, 0x93f280));
    }

    [Theory]
    [InlineData(FlyingRideNumericAdmission.MaskedExceptionsPrecision53)]
    [InlineData(FlyingRideNumericAdmission.MaskedExceptionsPrecision64)]
    public void ConstructorScriptAndBoundedFlightUseRealNumericRandomAndTerrainServices(FlyingRideNumericAdmission admission)
    {
        using var native = FlyingRideAngleCore.Load(Library.Value);
        var table = new FlyingRideIslandTable();
        var random = new FlyingRideMapRandomState(1); // Fixed documented seed; no search for a successful trajectory.
        var memory = new FlatGridMemory(); var services = new DirectGridOnly();
        var host = new Host(table, random, admission, native, memory, services);
        var context = new FlyingRideTourScriptContext(new byte[0xcc]);
        context.WriteInt32(8, 123); context.WriteInt32(0xc8, 7);
        Command(1, 0, context, table, host);
        Assert.Equal(1, context.ReadInt32(0x9c));
        var island = table[1]!; var slot = island.GetSlot(0);
        Assert.Equal(1, Read(island, 0xdc));
        Assert.Equal(new FlyingRideVector(150000, 0, 150000), slot.Position);
        Assert.Equal(3382464445u, random.State); // Five original constructor calls, seed=1.
        Command(8, 300, context, table, host);
        Command(11, 0, context, table, host); // Consume constructor completion: permits genuine departure.
        Assert.Equal(1, context.ReadInt32(0x48));
        Command(14, 1, context, table, host);
        var transitions = new List<(int Tick, int State)> { (0, 1) };
        int highestY = slot.Position.Y;
        int ticks = 0;
        for (int tick = 1; tick <= 8192; tick++)
        {
            FlyingRideDomainCore.TickAll(table, host);
            ticks = tick;
            int state = Read(island, 0xdc);
            if (state != transitions[^1].State) transitions.Add((tick, state));
            highestY = Math.Max(highestY, slot.Position.Y);
            if (transitions.Count > 1 && state == 1) break;
        }
        output.WriteLine($"admission={admission}; transitions={string.Join(",", transitions)}; position={slot.Position}; target={slot.Target}; highestY={highestY}; rng={random.State}; pixelReads={memory.PixelReads}; moves={host.Moves}");
        Assert.Equal(new[] { (0, 1), (1, 2), (33, 3), (4688, 4), (4754, 8), (4755, 6), (5073, 7), (5099, 1) }, transitions);
        Assert.Equal(new FlyingRideVector(150174, 0, 150061), slot.Position);
        Assert.Equal(new FlyingRideVector(150000, 0, 150000), slot.Target);
        Assert.Equal(1961267004u, random.State);
        Assert.Equal(322, memory.PixelReads);
        Assert.Equal(1, Read(island, 0xdc));
        Assert.Equal(1, Read(island, 0x3c));
        Assert.Equal(island.Position.Y, slot.Position.Y);
        Assert.True(highestY > 14000);
        Assert.True(memory.PixelReads > 0);
        Assert.Equal(0, services.Calls);
        Assert.Equal(ticks, host.Moves);
        Assert.NotEmpty(host.Configurations);
        Assert.True(host.ResourceResolutions >= ticks);
        Command(10, 0, context, table, host);
        Assert.Equal(1, context.ReadInt32(0x48));
        Command(11, 0, context, table, host);
        Assert.Equal(1, context.ReadInt32(0x48));
        Command(11, 0, context, table, host);
        Assert.Equal(0, context.ReadInt32(0x48));
        // No slot/image state writes occur in this scenario: commands and actual ticks own every transition.
        Command(2, 0, context, table, host);
        Assert.Null(table[1]);
        Assert.Equal(new[] { "model:80", "tail:90", "free" }, host.Cleanup);
        Assert.Equal(512, native.AtanScaledTruncated(1, 1, 0x93f280));
    }

    [Fact]
    public void DependenciesAreMandatoryAndEngineBoundariesRemainAbstract()
    {
        using var native = FlyingRideAngleCore.Load(Library.Value);
        var memory = new FlatGridMemory(); var services = new DirectGridOnly();
        Assert.Throws<ArgumentNullException>(() => new Host(null!, new(1), FlyingRideNumericAdmission.MaskedExceptionsPrecision53, native, memory, services));
        Assert.Throws<ArgumentNullException>(() => new Host(new(), null!, FlyingRideNumericAdmission.MaskedExceptionsPrecision53, native, memory, services));
        Assert.Throws<ArgumentNullException>(() => new Host(new(), new(1), FlyingRideNumericAdmission.MaskedExceptionsPrecision53, null!, memory, services));
        Assert.Throws<ArgumentNullException>(() => new Host(new(), new(1), FlyingRideNumericAdmission.MaskedExceptionsPrecision53, native, null!, services));
        Assert.Throws<ArgumentNullException>(() => new Host(new(), new(1), FlyingRideNumericAdmission.MaskedExceptionsPrecision53, native, memory, null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => new Host(new(), new(1), (FlyingRideNumericAdmission)24, native, memory, services));
        var type = typeof(FlyingRideTerrainAngleEnvironment);
        Assert.True(type.IsAbstract);
        Assert.Equal(typeof(FlyingRideProvenServicesEnvironment), type.BaseType);
        foreach (string method in new[] { "ResolveResource", "ReadConstructionPosition", "AllocateIslandImage", "CreateController", "PlayModeSound" })
            Assert.True(type.GetMethod(method)!.IsAbstract);
        foreach (string method in new[] { "AtanScaledTruncated", "ReadTerrainHeightTruncated", "GetDistanceCost" })
            Assert.True(type.GetMethod(method)!.IsFinal);
        Assert.False(typeof(IDisposable).IsAssignableFrom(type));
        Assert.Throws<NotImplementedException>(() => services.ReadFallbackHeightTruncated(0, 0));
    }

    private static int Read(FlyingRideIslandState island, int offset) => BinaryPrimitives.ReadInt32LittleEndian(island.Image.Slice(offset, 4));
    private static void Command(int command, int value, FlyingRideTourScriptContext context, FlyingRideIslandTable table, Host host) =>
        Assert.True(FlyingRideTourScriptCore.Execute(command, context, new Operand(value), table, host));
    private sealed class Operand(int value) : IFlyingRideTourScriptOperands
    {
        public bool IsVariableOperand(int index) => false;
        public int ReadOperand(int index) { Assert.Equal(0, index); return value; }
        public void WriteOperand(int index, int result) => throw new NotImplementedException("fixture variable writes");
    }

    // Synthetic bounded flat map, direct owner->grid branch only. Numeric constants
    // are read from the SHA-bound original PE, not guessed or scripted outputs.
    private sealed class FlatGridMemory : IFlyingRideTerrainMemory
    {
        private readonly Dictionary<uint, byte> bytes = new();
        private const uint Map = 0x2000000, Owner = 0x2200000, Wrapper = 0x2201000,
            Descriptor = 0x2202000, Transform = 0x2203000, Grid = 0x2204000, Pixels = 0x2300000;
        private readonly byte sample;
        public int PixelReads { get; private set; }
        public FlatGridMemory(byte sample = 0)
        {
            this.sample = sample;
            byte[] pe = File.ReadAllBytes(Path.Combine(Root, "OGData/Game.exe"));
            Assert.Equal("6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7", Convert.ToHexString(SHA256.HashData(pe)).ToLowerInvariant());
            using var stream = new MemoryStream(pe); using var reader = new PEReader(stream);
            foreach (uint address in new uint[] { 0x93a238, 0x93afc8, 0x93aa74, 0x93afc4 })
            {
                int rva = checked((int)(address - reader.PEHeaders.PEHeader!.ImageBase));
                var section = reader.PEHeaders.SectionHeaders.Single(s => rva >= s.VirtualAddress && rva < s.VirtualAddress + s.SizeOfRawData);
                for (uint i = 0; i < 4; i++) bytes[address + i] = pe[section.PointerToRawData + rva - section.VirtualAddress + i];
            }
            Dword(0x9d94b4, 300000); Dword(0x9d94b8, 0); Dword(0x9d94bc, 300000); Dword(0x9d94c0, 0);
            Dword(0xa2abe4, 100); Dword(0xa2ac44, 100); Dword(0xaa1484, Map);
            for (uint a = 0xb8ec28; a < 0xb8edb4; a += 4) Dword(a, 0); // No proximity obstacles in this separate raw cost image.
            Dword(0xa327a8, Owner); Dword(Owner + 0xcc, Grid); Dword(Owner + 8, Wrapper);
            Dword(Wrapper + 4, Descriptor); Dword(Wrapper + 0x10, 0); Dword(Descriptor + 0x78, Transform);
            Dword(Transform + 0x40, 0); Dword(Transform + 0x44, 0); Dword(Transform + 0x48, 0);
            // 100x100 cells, native 128-wide encoded map row, forty-byte entries.
            for (uint z = 0; z < 100; z++) for (uint x = 0; x < 100; x++)
            {
                uint entry = Map + 0x120438 + (z * 128 + 1 + x) * 40;
                Dword(entry + 4, 1); Dword(entry + 8, 0);
            }
            bytes[Grid + 8] = 128; bytes[Grid + 9] = 0;
            // Negative native Z scale yields a negative row: column - row*stride
            // increases from the first pixel as cellZ increases.
            Dword(Grid + 0x10, Pixels);
        }
        private void Dword(uint address, uint value)
        { for (int i = 0; i < 4; i++) bytes[address + (uint)i] = (byte)(value >> (i * 8)); }
        public byte ReadByte(uint address)
        {
            if (address >= Pixels && address < Pixels + 128 * 128) { PixelReads++; return sample; }
            return bytes.TryGetValue(address, out byte value) ? value : throw new NotImplementedException($"Unmapped fixture memory {address:x8}");
        }
    }

    private sealed class DirectGridOnly : IFlyingRideTerrainServices
    {
        public int Calls { get; private set; }
        private NotImplementedException Unsupported() { Calls++; return new NotImplementedException("Only direct-owner grid terrain is admitted in this fixture."); }
        public ushort ReadCellObjectId(int x, int z) => throw Unsupported();
        public bool HasOriginOverride(uint address) => throw Unsupported();
        public uint ReadObjectDefinition(uint address) => throw Unsupported();
        public int ReadFallbackHeightTruncated(float x, float z) => throw Unsupported();
        public void MissingTrackMesh() => throw Unsupported();
    }

    // Explicit resource/asset fixtures only. Every numeric/RNG/terrain service is
    // sealed in the production base and therefore cannot return scripted values.
    private sealed class Host(FlyingRideIslandTable table, FlyingRideMapRandomState random,
        FlyingRideNumericAdmission admission, FlyingRideAngleCore angle,
        IFlyingRideTerrainMemory memory, IFlyingRideTerrainServices services)
        : FlyingRideTerrainAngleEnvironment(table, random, admission, angle, memory, services)
    {
        public List<(int, int, int)> Configurations { get; } = new();
        public List<string> Cleanup { get; } = new();
        public int Moves { get; private set; }
        public int ResourceResolutions { get; private set; }
        public override FlyingRideNavigationMap Map => new(0, 300000, 0, 300000, 100, 100);
        public override int ResolveConstructionPart(int asset, int category, int ordinal)
        { Assert.Equal(7, asset); Assert.Equal(0x800, category); Assert.Equal(0x63, ordinal); return 17; }
        public override FlyingRideTourPosition ReadConstructionPosition(int asset, int part) => new(500f, 0f, 500f);
        public override int ReadConstructionAngle(int asset) => 90;
        public override FlyingRideIslandState AllocateIslandImage() => new();
        public override int CreateResource(int template, FlyingRideVector position) { Assert.Equal(123, template); return 90; }
        public override int CreateModel(ushort type) => 80;
        public override void ConfigureModel(int model, int a, int b, int c) { Assert.Equal(80, model); Configurations.Add((a, b, c)); }
        public override int FindModelPart(int model, int category, int ordinal) => -1;
        public override int ResolveResource(int type, int selector) { Assert.Equal(123, type); Assert.Equal(10, selector); ResourceResolutions++; return 91; }
        public override int AdjustResource(int handle, int resource, int amount) { Assert.Equal(90, handle); Assert.Equal(91, resource); return handle; }
        public override int MoveResource(int handle, int x, int y, int z) { Assert.Equal(90, handle); Moves++; return handle; }
        public override void ReleaseResource(int handle) => Cleanup.Add($"resource:{handle}");
        public override void ReleaseModel(int handle) => Cleanup.Add($"model:{handle}");
        public override void ReleaseTail(int handle) => Cleanup.Add($"tail:{handle}");
        public override void FreeIslandImage(FlyingRideIslandState image) => Cleanup.Add("free");
        public override void AttachModelPart(int model, int attachment, int payload) => throw new NotImplementedException("fixture attachment");
        public override int CreateController(int type, int x, int y, int z, int flags) => throw new NotImplementedException("fixture controller");
        public override void PlayModeSound(int x, int y, int z) => throw new NotImplementedException("fixture sound");
    }
}
