using System.Buffers.Binary;
using OpenTP.Simulation.FlyingRides;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class FlyingRideLifecycleCoreTests
{
    private static int Read(FlyingRideIslandState s, int o) => BinaryPrimitives.ReadInt32LittleEndian(s.Image.Slice(o, 4));
    private static void Write(FlyingRideIslandState s, int o, int v) => BinaryPrimitives.WriteInt32LittleEndian(s.Image.Slice(o, 4), v);

    [Fact]
    public void CleanupOrdersCallbacksAndDoesNotClearStateOrOtherBytes()
    {
        var s = new FlyingRideIslandState();
        s.Image.Fill(0xa5);
        Write(s, 0xc, 3);
        Write(s, 0x120, 11);
        Write(s, 0x11c, 12);
        Write(s, 0x13c, 13);
        byte[] expected = s.Image.ToArray();
        var log = new List<string>();
        FlyingRideLifecycleCore.CleanupSlot(s, 0, new CleanupBoundary(s, log));
        Assert.Equal(new[] { "resource:11", "model:12", "tail:13" }, log);
        foreach (int o in new[] { 0x120, 0x11c, 0x13c }) BinaryPrimitives.WriteInt32LittleEndian(expected.AsSpan(o, 4), 0);
        BinaryPrimitives.WriteInt32LittleEndian(expected.AsSpan(0xc, 4), 2);
        Assert.Equal(expected, s.Image.ToArray());
    }

    [Theory]
    [InlineData(0, -45100, 100)]
    [InlineData(1, 300, -45300)]
    public void AllocateInitializesFirstFreeSlotWithFiveOrderedRandomCalls(int side, int x, int z)
    {
        var s = new FlyingRideIslandState();
        s.Image.Fill(0xa5);
        for (int i = 0; i < 20; i++) Write(s, 0x5c + i * 0xe4 + 0x80, 7);
        int b = 0x5c + 2 * 0xe4;
        Write(s, b + 0x80, 0);
        Write(s, 0xc, 1); Write(s, 0x28, 300); Write(s, 0x54, 77);
        var calls = new AllocationBoundary(new[] { -123, side, 4, 0, int.MinValue });
        Assert.True(FlyingRideLifecycleCore.AllocateSlot(s, 9, -100, 900, -300, 700, calls));
        Assert.Equal(new FlyingRideVector(x, 14000, z), s.GetSlot(2).Position);
        Assert.Equal(323, Read(s, b + 0x7c));
        Assert.Equal(int.MinValue, Read(s, b + 0xd8));
        Assert.Equal(2, Read(s, 0xc));
        Assert.Equal(4, Read(s, b + 0x80));
        Assert.Equal(9, Read(s, b));
        Assert.Equal(91, Read(s, b + 0xe0));
        Assert.Equal(92, Read(s, b + 0xc0));
        Assert.Equal(2, Read(s, b + 0xdc));
        Assert.Equal(0, Read(s, b + 0xcc));
        Assert.Equal(unchecked((int)0xa5a5a5a5), Read(s, b + 0x88));
        Assert.Equal(new[] { "rng", "rng", "rng", "rng", "resource:77", "rng", "model", "setup:92", "find:1", "find:2", "find:3" }, calls.Log);
        Assert.Equal(new FlyingRideVector(x / 300, 46, z / 300), calls.CreatedAt);
        Assert.False(FlyingRideLifecycleCore.AllocateSlot(s, 9, -100, 900, -300, 700, calls));
    }

    [Theory]
    [InlineData(0, 5000)]
    [InlineData(1, 2500)]
    public void ConstructorUsesInjectedNonzeroAllocationImageAndFirstFreeTableEntry(int mode, int expectedTimer)
    {
        var table = new FlyingRideIslandTable();
        table[1] = new FlyingRideIslandState();
        var allocation = new FlyingRideIslandState();
        allocation.Image.Fill(0xa5);
        var boundary = new AllocationBoundary(new[] { 1, 0, 2, 0, 3 });
        Assert.Equal(2, FlyingRideLifecycleCore.CreateIsland(table, 0x1234, 77, new(10,20,30), int.MinValue, mode,
            () => allocation, -100, 900, -300, 700, boundary));
        Assert.Same(allocation, table[2]);
        Assert.Equal(1, Read(allocation, 0));
        Assert.Equal(1, Read(allocation, 4));
        Assert.Equal(300, Read(allocation, 0x10));
        Assert.Equal(1024, Read(allocation, 0x20));
        Assert.Equal(1024, Read(allocation, 0x24));
        Assert.Equal(expectedTimer, Read(allocation, 0x30));
        Assert.Equal(unchecked(1024 - int.MinValue), Read(allocation, 0x40));
        Assert.Equal(0xa5a51234u, unchecked((uint)Read(allocation, 0x58)));
        Assert.Equal(unchecked((int)0xa5a5a5a5), Read(allocation, 8));
        Assert.Equal(new FlyingRideVector(10,20,30), allocation.GetSlot(0).Position);
        Assert.Equal(1, Read(allocation, 0x3c));
        Assert.Equal(1, Read(allocation, 0xc));
        Assert.Equal(0, Read(allocation, 0x5c + 0x7c));
        for (int i = 1; i < 20; i++) Assert.Equal(0, Read(allocation, 0x5c + i * 0xe4 + 0x80));
        for (int i = 3; i < 100; i++) table[i] = table[1];
        Assert.Equal(-1, FlyingRideLifecycleCore.CreateIsland(table, 0, 0, default, 0, 0,
            () => throw new Exception("must not allocate"), 0, 1, 0, 1, boundary));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(100)]
    [InlineData(99)]
    public void DestroyGuardsInvalidAndMissingEntries(int index)
    {
        FlyingRideLifecycleCore.DestroyIsland(new FlyingRideIslandTable(), index, new AllocationBoundary(Array.Empty<int>()));
    }

    [Fact]
    public void DestroyRemovesReferencedPartsDescendingThenCleansThenFreesBeforeTableClear()
    {
        var s = new FlyingRideIslandState();
        var table = new FlyingRideIslandTable(); table[9] = s;
        Write(s, 0xc, 1);
        Write(s, 0xdc, 4); Write(s, 0xe8, -3);
        Write(s, 0x134, 4); Write(s, 0x138, 3);
        Write(s, 0x11c, 12); Write(s, 0x120, 11); Write(s, 0x13c, 13);
        var boundary = new DestroyBoundary(table, s);
        FlyingRideLifecycleCore.DestroyIsland(table, 9, boundary);
        Assert.Null(table[9]);
        Assert.Equal(new[] { "find:2", "remove:20", "find:1", "find:3", "remove:30", "resource:11", "model:12", "tail:13", "free" }, boundary.Log);
        Assert.Equal(4, Read(s, 0xdc));
    }

    private sealed class DestroyBoundary(FlyingRideIslandTable table, FlyingRideIslandState state) : FlyingRideLifecycleBoundary
    {
        public List<string> Log { get; } = new();
        public override int FindModelPart(int model, int category, int ordinal) { Assert.Equal(12, model); Assert.Equal(0x80, category); Log.Add($"find:{ordinal}"); return ordinal == 1 ? -1 : ordinal * 10; }
        public override void ReleaseResource(int h) => Log.Add($"resource:{h}");
        public override void ReleaseModel(int h) => Log.Add($"model:{h}");
        public override void RemoveModelPart(int model, int part) { Assert.Equal(12, model); Log.Add($"remove:{part}"); }
        public override void FreeIslandImage(FlyingRideIslandState image) { Assert.Same(state, image); Assert.Same(state, table[9]); Assert.Equal(0, Read(state, 0xc)); Log.Add("free"); }
        public override void ReleaseTail(int h) => Log.Add($"tail:{h}");
    }

    [Fact]
    public void AllocatorStoresSampledCoordinateBeforeFourthRandomCall()
    {
        var s = new FlyingRideIslandState();
        var calls = new AllocationBoundary(new[] { 0, 0, 4, 0, 0 });
        calls.BeforeRandom = ordinal => { if (ordinal == 4) Assert.Equal(100, Read(s, 0x5c + 0x54)); };
        FlyingRideLifecycleCore.AllocateSlot(s, 1, -100, 900, -300, 700, calls);
    }

    // Game.exe 006b2206–006b2229 reloads the target triple after RNG4;
    // 006b2256–006b22a4 derives resource arguments from the copied position.
    // Original-instruction mutation traces: external REA lifecycle evidence,
    // rng4-reread/native-probe.json (SHA-bound Game.exe, controlled boundaries).
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void AllocatorRereadsTargetAfterFourthRandomCallForPosition(int side)
    {
        var (state, _) = AllocateWithFourthRandomTargetMutation(side);
        Assert.Equal(side == 0 ? new FlyingRideVector(-45300, 900, 600) : new(600, 900, -45300),
            state.GetSlot(0).Position);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void AllocatorRereadsTargetAfterFourthRandomCallForCommittedTarget(int side)
    {
        var (state, _) = AllocateWithFourthRandomTargetMutation(side);
        var expected = side == 0 ? new FlyingRideVector(-65300, 900, 600) : new(-19400, 900, -45300);
        Assert.Equal(expected, new FlyingRideVector(Read(state, 0x5c + 0x58),
            Read(state, 0x5c + 0x5c), Read(state, 0x5c + 0x60)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void AllocatorUsesRereadPositionForResourceArguments(int side)
    {
        var (_, calls) = AllocateWithFourthRandomTargetMutation(side);
        Assert.Equal(side == 0 ? new FlyingRideVector(-151, 3, 2) : new(2, 3, -151), calls.CreatedAt);
    }

    private static (FlyingRideIslandState, AllocationBoundary) AllocateWithFourthRandomTargetMutation(int side)
    {
        var state = new FlyingRideIslandState();
        Write(state, 0xc, 1); // Avoid the first-slot island-position override.
        Write(state, 0x28, 300);
        Write(state, 0x54, 77);
        var calls = new AllocationBoundary(new[] { 0, side, 4, 0, 0 });
        int sampledOffset = 0x5c + (side == 0 ? 0x54 : 0x4c);
        calls.BeforeRandom = ordinal =>
        {
            if (ordinal != 4) return;
            Assert.Equal(100, Read(state, sampledOffset));
            Write(state, sampledOffset, 600);
            Write(state, 0x5c + 0x50, 900); // All three target components must be reloaded.
        };
        Assert.True(FlyingRideLifecycleCore.AllocateSlot(state, 1, -300, 700, -300, 700, calls));
        Assert.Equal(600, Read(state, sampledOffset));
        Assert.Equal(new[] { "rng", "rng", "rng", "rng", "resource:77", "rng", "model", "setup:92", "find:1", "find:2", "find:3" }, calls.Log);
        return (state, calls);
    }

    [Fact]
    public void CleanupStillCallsModelReleaseWithZeroAndWrapsCount()
    {
        var s = new FlyingRideIslandState(); Write(s, 0xc, int.MinValue);
        var boundary = new ZeroCleanupBoundary();
        FlyingRideLifecycleCore.CleanupSlot(s, 19, boundary);
        Assert.Equal(1, boundary.Calls);
        Assert.Equal(int.MaxValue, Read(s, 0xc));
    }

    private sealed class ZeroCleanupBoundary : FlyingRideLifecycleBoundary
    {
        public int Calls { get; private set; }
        public override void ReleaseModel(int handle) { Assert.Equal(0, handle); Calls++; }
    }

    [Fact]
    public void ZeroModelPreservesSetupSentinelsAndStopsAtFirstMissingPart()
    {
        var s = new FlyingRideIslandState();
        Write(s, 0xc, 1);
        var boundary = new ZeroModelBoundary();
        Assert.True(FlyingRideLifecycleCore.AllocateSlot(s, 7, 0, 1000, 0, 1000, boundary));
        foreach (int offset in new[] { 0xcc, 0xd0, 0xd4 }) Assert.Equal(-1, Read(s, 0x5c + offset));
        Assert.Equal(0, Read(s, 0x138));
        Assert.Equal(1, boundary.Lookups);
    }

    private sealed class ZeroModelBoundary : FlyingRideLifecycleBoundary
    {
        public int Lookups { get; private set; }
        public override int NextRandom() => int.MinValue;
        public override int CreateResource(int template, FlyingRideVector position) { Assert.Equal(new FlyingRideVector(-150, 46, 0), position); return 0; }
        public override int CreateModel(ushort type) => 0;
        public override int FindModelPart(int model, int category, int ordinal) { Assert.Equal(0, model); Assert.Equal(1, ordinal); Lookups++; return -1; }
    }

    [Fact]
    public void FailedAllocationHasNoInventedRecovery()
    {
        var table = new FlyingRideIslandTable();
        Assert.Throws<NotSupportedException>(() => FlyingRideLifecycleCore.CreateIsland(table, 0, 0, default, 0, 0,
            () => null!, 0, 1, 0, 1, new AllocationBoundary(Array.Empty<int>())));
        Assert.Null(table[1]);
    }

    [Theory]
    [InlineData(0, 0, 0, 0, false)]
    [InlineData(12, 0, 0, 0, false)]
    [InlineData(12, 3, 4, 0, true)]
    [InlineData(12, 3, 4, -7, true)]
    public void SlotModelSetupHonorsZeroHandleEqualityAndBooleanBoundary(int model, int a, int b, int c, bool changed)
    {
        var s = new FlyingRideIslandState();
        Write(s, 0x11c, model);
        var boundary = new ConfigurationBoundary(s);
        FlyingRideLifecycleCore.ConfigureSlotModel(s, 0, a, b, c, boundary);
        Assert.Equal(changed ? 1 : 0, boundary.Calls);
        Assert.Equal(changed ? a : 0, Read(s, 0x128));
        Assert.Equal(changed ? b : 0, Read(s, 0x12c));
        Assert.Equal(changed ? c : 0, Read(s, 0x130));
        if (changed) Assert.Equal(c == 0 ? 0 : 1, boundary.Flag);
    }

    private sealed class ConfigurationBoundary(FlyingRideIslandState state) : FlyingRideLifecycleBoundary
    {
        public int Calls { get; private set; }
        public int Flag { get; private set; }
        public override void ConfigureModel(int model, int a, int b, int c) { Assert.Equal(12, model); Assert.Equal(0, Read(state, 0x128)); Assert.Equal(0, Read(state, 0x130)); Flag = c; Calls++; }
    }

    private sealed class AllocationBoundary(IEnumerable<int> random) : FlyingRideLifecycleBoundary
    {
        private readonly Queue<int> randoms = new(random);
        public List<string> Log { get; } = new();
        public FlyingRideVector CreatedAt { get; private set; }
        public Action<int>? BeforeRandom { get; set; }
        private int randomOrdinal;
        public override int NextRandom() { BeforeRandom?.Invoke(++randomOrdinal); Log.Add("rng"); return randoms.Dequeue(); }
        public override int CreateResource(int template, FlyingRideVector position) { Log.Add($"resource:{template}"); CreatedAt = position; return 91; }
        public override int CreateModel(ushort type) { Log.Add("model"); return 92; }
        public override void ConfigureModel(int model, int a, int b, int c) => Log.Add($"setup:{model}");
        public override int FindModelPart(int model, int category, int ordinal) { Log.Add($"find:{ordinal}"); return ordinal == 3 ? -1 : ordinal * 10; }
    }

    private sealed class CleanupBoundary(FlyingRideIslandState state, List<string> log) : FlyingRideLifecycleBoundary
    {
        public override void ReleaseResource(int handle) { Assert.Equal(11, Read(state, 0x120)); log.Add($"resource:{handle}"); }
        public override void ReleaseModel(int handle) { Assert.Equal(0, Read(state, 0x120)); Assert.Equal(3, Read(state, 0xc)); log.Add($"model:{handle}"); }
        public override void ReleaseTail(int handle) { Assert.Equal(0, Read(state, 0x11c)); Assert.Equal(2, Read(state, 0xc)); log.Add($"tail:{handle}"); }
    }
}
