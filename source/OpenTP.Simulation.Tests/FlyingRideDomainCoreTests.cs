using System.Buffers.Binary;
using OpenTP.Simulation.FlyingRides;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class FlyingRideDomainCoreTests
{
    private static int Read(FlyingRideIslandState image, int offset) => BinaryPrimitives.ReadInt32LittleEndian(image.Image.Slice(offset, 4));

    [Fact]
    public void ConnectedCreateBoardLaunchApproachLandUnboardAndDestroyRunsWithDeclaredEngineFixtures()
    {
        var table = new FlyingRideIslandTable();
        var engine = new ScriptedEngine(table);
        int owner = FlyingRideLifecycleCore.CreateIsland(table, 1170, 7, new(60000, 1000, 60000), 1024, 0,
            () => new FlyingRideIslandState(), 0, 300000, 0, 300000, engine);
        Assert.Equal(1, owner);
        var island = table[owner]!;
        Assert.Equal(1, Read(island, 0xdc));
        Assert.Equal(1, FlyingRideTourCore.Push(table, owner, 123, engine));
        Assert.Equal(1, FlyingRideTourCore.Push(table, owner, -456, engine));
        Assert.Equal(1, FlyingRideTourCore.ConsumeCompletion(table, owner));
        FlyingRideControlCore.ApplyDecodedTour8Speed(table, owner, 0);
        var visited = new HashSet<int>();
        bool landed = false;
        for (int tick = 0; tick < 2000; tick++)
        {
            FlyingRideDomainCore.TickAll(table, engine);
            int state = Read(island, 0xdc);
            visited.Add(state);
            if (visited.Contains(2) && state == 1) { landed = true; break; }
        }
        Assert.True(landed, $"No landing; observed states: {string.Join(',', visited)}");
        foreach (int state in new[] { 1, 2, 3, 4, 6, 7, 8 }) Assert.Contains(state, visited);
        Assert.Equal(-2, Read(island, 0xe8));
        Assert.Equal(-456, FlyingRideTourCore.Pop(table, owner, engine));
        Assert.Equal(123, FlyingRideTourCore.Pop(table, owner, engine));
        Assert.Equal(0, Read(island, 0x48));
        FlyingRideLifecycleCore.DestroyIsland(table, owner, engine);
        Assert.Null(table[owner]);
        Assert.Contains("free", engine.Calls);
        Assert.Contains("release-model:80", engine.Calls);
        Assert.Contains("release-tail:90", engine.Calls);
        Assert.True(engine.NumericCalls > 0);
    }

    [Fact]
    public void RegistryScansOwnersInNativeOrderAndSkipsNullEntries()
    {
        var table = new FlyingRideIslandTable();
        var engine = new ScriptedEngine(table);
        Assert.Equal(1, FlyingRideLifecycleCore.CreateIsland(table, 1170, 7, new(60000, 1000, 60000), 1024, 0,
            () => new FlyingRideIslandState(), 0, 300000, 0, 300000, engine));
        for (int i = 2; i < 99; i++) table[i] = new FlyingRideIslandState();
        Assert.Equal(99, FlyingRideLifecycleCore.CreateIsland(table, 2170, 8, new(60000, 1000, 60000), 1024, 0,
            () => new FlyingRideIslandState(), 0, 300000, 0, 300000, engine));
        for (int i = 2; i < 99; i++) table[i] = null;
        engine.Calls.Clear();
        FlyingRideDomainCore.TickAll(table, engine);
        Assert.Equal(new[] { "resolve:7", "resolve:8" }, engine.Calls.Where(x => x.StartsWith("resolve:")));
    }

    [Fact]
    public void PopulationTickCallsActualAllocatorAndImmediatelyProcessesTheNewSlot()
    {
        var table = new FlyingRideIslandTable();
        var engine = new ScriptedEngine(table);
        FlyingRideLifecycleCore.CreateIsland(table, 1170, 7, new(60000, 1000, 60000), 1024, 0,
            () => new FlyingRideIslandState(), 0, 300000, 0, 300000, engine);
        var island = table[1]!;
        // Explicit requested-population fixture; no movement state is fabricated.
        BinaryPrimitives.WriteInt32LittleEndian(island.Image[..4], 2);
        FlyingRideDomainCore.TickAll(table, engine);
        Assert.Equal(2, Read(island, 0xc));
        Assert.Equal(2, engine.Calls.Count(x => x == "create-model"));
        Assert.Equal(1, Read(island, 0x5c + 0xe4));
        Assert.Equal(8, Read(island, 0xdc + 0xe4));
    }

    [Fact]
    public void SurplusVehicleRetiresThroughStateNineAndActualLifecycleCleanup()
    {
        var table = new FlyingRideIslandTable();
        var engine = new ScriptedEngine(table);
        FlyingRideLifecycleCore.CreateIsland(table, 1170, 7, new(60000, 1000, 60000), 1024, 0,
            () => new FlyingRideIslandState(), 0, 300000, 0, 300000, engine);
        var island = table[1]!;
        Assert.True(FlyingRideLifecycleCore.AllocateSlot(island, 1, 0, 300000, 0, 300000, engine));
        Assert.Equal(2, Read(island, 0xc));
        FlyingRideDomainCore.TickAll(table, engine);
        Assert.Equal(9, Read(island, 0xdc + 0xe4));
        FlyingRideDomainCore.TickAll(table, engine);
        Assert.Equal(0, Read(island, 0xdc + 0xe4));
        Assert.Equal(1, Read(island, 0xc));
        Assert.Equal(0, Read(island, 0x11c + 0xe4));
        Assert.Equal(0, Read(island, 0x13c + 0xe4));
        Assert.Contains("release-model:80", engine.Calls);
        Assert.Contains("release-tail:90", engine.Calls);
        Assert.Same(island, table[1]);
    }

    private sealed class ScriptedEngine : FlyingRideDomainEnvironment
    {
        private readonly FlyingRideIslandTable table;
        public ScriptedEngine(FlyingRideIslandTable table) : base(table) => this.table = table;

        // Explicit synthetic boundaries exercise composition, NOT native numerical parity.
        public override FlyingRideNavigationMap Map => new(0, 300000, 0, 300000, 100, 100);
        public List<string> Calls { get; } = new();
        public int NumericCalls { get; private set; }
        public override int NextRandom() => 1;
        public override int ReadSineTable(int index) { NumericCalls++; return 0; }
        public override int SqrtTruncated(int squared) { NumericCalls++; return 0; }
        public override int AtanScaledTruncated(int z, int x, uint scale) { NumericCalls++; return 0; }
        public override int GetDistanceCost(int x, int z) => 0;
        public override int ReadTerrainHeightTruncated(int x, int z) => 0;
        public override int CreateResource(int template, FlyingRideVector position) => 90;
        public override int CreateModel(ushort type) { Calls.Add("create-model"); return 80; }
        public override void ConfigureModel(int model, int a, int b, int c) => Calls.Add($"animation:{a}");
        public override int FindModelPart(int model, int category, int ordinal) => ordinal is 1 or 2 ? ordinal : -1;
        public override void RemoveModelPart(int model, int part) => Calls.Add($"detach:{part}");
        public override void AttachModelPart(int model, int part, int payload) => Calls.Add($"attach:{part}:{payload}");
        public override void FreeIslandImage(FlyingRideIslandState image) { Assert.Same(image, table[1]); Calls.Add("free"); }
        public override void ReleaseResource(int handle) => Calls.Add($"release-resource:{handle}");
        public override void ReleaseModel(int handle) => Calls.Add($"release-model:{handle}");
        public override void ReleaseTail(int handle) => Calls.Add($"release-tail:{handle}");
        public override int ResolveResource(int type, int selector) { Calls.Add($"resolve:{type}"); return 100; }
        public override int AdjustResource(int handle, int resource, int amount) => handle;
        public override int MoveResource(int handle, int x, int y, int z) => handle;
        public override int CreateController(int type, int x, int y, int z, int flags) => throw new NotSupportedException("Not used by scenario");
        public override void PlayModeSound(int x, int y, int z) => throw new NotSupportedException("Not used by scenario");
    }
}
