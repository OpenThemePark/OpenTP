using System.Buffers.Binary;
using OpenTP.Simulation.FlyingRides;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class FlyingRideTourCoreTests
{
    private static void Put(FlyingRideIslandState island, int offset, int value) =>
        BinaryPrimitives.WriteInt32LittleEndian(island.Image.Slice(offset, 4), value);
    private static int Get(FlyingRideIslandState island, int offset) =>
        BinaryPrimitives.ReadInt32LittleEndian(island.Image.Slice(offset, 4));

    [Fact]
    public void PushThenLandingPhaseThenPopReturnsPayloadsLastInFirstOut()
    {
        var table = new FlyingRideIslandTable();
        var island = new FlyingRideIslandState();
        table[1] = island;
        Put(island, 0xdc, 1);
        var engine = new Engine();
        Assert.Equal(1, FlyingRideTourCore.Push(table, 1, 123, engine));
        Assert.Equal(1, FlyingRideTourCore.Push(table, 1, -456, engine));
        Assert.Equal(2, Get(island, 0xe8));
        Assert.Equal(2, Get(island, 0x48));
        Assert.Equal(0, FlyingRideTourCore.Pop(table, 1, engine));
        FlyingRideTourCore.SetActive(table, 1, 0);
        Assert.Equal(-2, Get(island, 0xe8));
        Assert.Equal(-456, FlyingRideTourCore.Pop(table, 1, engine));
        Assert.Equal(123, FlyingRideTourCore.Pop(table, 1, engine));
        Assert.Equal(0, Get(island, 0xe8));
        Assert.Equal(0, Get(island, 0x48));
        Assert.Empty(engine.Calls);
    }

    [Fact]
    public void PushKeepsNativeNinthIndexOverwriteInsteadOfInventingQueueCapacity()
    {
        var table = new FlyingRideIslandTable();
        var island = new FlyingRideIslandState(); table[1] = island;
        Put(island, 0xdc, 1); Put(island, 0xe8, 9);
        Assert.Equal(1, FlyingRideTourCore.Push(table, 1, 0x12345678, new Engine()));
        Assert.Equal(0x12345678, Get(island, 0x110));
        Assert.Equal(10, Get(island, 0xe8));
    }

    [Fact]
    public void FirstIdleSlotBlocksLaterIdleSlotsWhenItsPhaseRejectsPush()
    {
        var table = new FlyingRideIslandTable();
        var island = new FlyingRideIslandState(); table[1] = island;
        Put(island, 0xdc, 1); Put(island, 0xe8, -1); Put(island, 0xdc + 0xe4, 1);
        byte[] before = island.Image.ToArray();
        Assert.Equal(0, FlyingRideTourCore.Push(table, 1, 42, new Engine()));
        Assert.Equal(before, island.Image.ToArray());
    }

    [Fact]
    public void QueueUpdatesAttachmentBeforeAggregateAndRemovesWithoutStateFilter()
    {
        var table = new FlyingRideIslandTable();
        var island = new FlyingRideIslandState(); table[1] = island;
        Put(island, 0xdc, 1); Put(island, 0x11c, 7); Put(island, 0x134, -2); Put(island, 0x138, 3);
        var engine = new Engine();
        Assert.Equal(1, FlyingRideTourCore.Push(table, 1, 55, engine));
        Assert.Equal(new[] { "resolve:7:128:0", "attach:7:73:55" }, engine.Calls);
        Put(island, 0xdc, 9);
        Assert.Equal(55, FlyingRideTourCore.Remove(table, 1, engine));
        Assert.Equal(0, Get(island, 0x48));
        Assert.Equal(0, Get(island, 0xe8));
        Assert.Equal(new[] { "resolve:7:128:0", "attach:7:73:55", "resolve:7:128:0", "detach:7:73" }, engine.Calls);
    }

    [Theory]
    [InlineData(2, "create:39:300:-600:900:0")]
    [InlineData(3, "create:40:1024:-2048:3072:0")]
    public void ModeReleasesOldControllerThenCreatesTheExactResourceClassAndCoordinates(int mode, string create)
    {
        var table = new FlyingRideIslandTable();
        var island = new FlyingRideIslandState(); table[1] = island;
        Put(island, 4, 17); Put(island, 0x34, 1); Put(island, 0x120, 88);
        island.GetSlot(0).Position = new(300, -600, 900);
        var engine = new Engine();
        FlyingRideTourCore.SetMode(table, 1, mode, engine);
        Assert.Equal(mode, Get(island, 0x34));
        Assert.Equal(99, Get(island, 0x120));
        Assert.Equal(new[] { "release:88", create }, engine.Calls);
        byte[] before = island.Image.ToArray();
        FlyingRideTourCore.SetMode(table, 1, mode, engine);
        Assert.Equal(before, island.Image.ToArray());
        Assert.Equal(2, engine.Calls.Count);
    }

    [Fact]
    public void ModeOnePreservesOrderedTransitionSoundRandomAndResourceRelease()
    {
        var table = new FlyingRideIslandTable();
        var island = new FlyingRideIslandState(); table[1] = island;
        Put(island, 4, 7); Put(island, 0x34, 4); Put(island, 0x114, 1);
        Put(island, 0xd8, 5); Put(island, 0x28, 600); Put(island, 0x120, 88);
        island.GetSlot(0).Position = new(301, -601, 901);
        var engine = new Engine();
        FlyingRideTourCore.SetMode(table, 1, 1, engine);
        Assert.Equal(new[] { "transition:1:0:10:0:0", "sound:1:-2:3", "rng", "release:88" }, engine.Calls);
        Assert.Equal(0, Get(island, 0x114)); Assert.Equal(0, Get(island, 0x120));
        Assert.Equal(601, Get(island, 0xd8)); Assert.Equal(7, Get(island, 0));
    }

    [Fact]
    public void ModeFourStopsDrainWhenPayloadZeroIsReturnedEvenIfQueueIsNotEmpty()
    {
        var table = new FlyingRideIslandTable();
        var island = new FlyingRideIslandState(); table[1] = island;
        Put(island, 0x34, 1); Put(island, 0xe8, 3); Put(island, 0x48, 3);
        Put(island, 0xec, 11); Put(island, 0xf0, 22); Put(island, 0xf4, 0);
        FlyingRideTourCore.SetMode(table, 1, 4, new Engine());
        Assert.Equal(2, Get(island, 0xe8)); Assert.Equal(2, Get(island, 0x48));
        Assert.Equal(1, Get(island, 0));
    }

    [Fact]
    public void CompletionQueryClearsOnlyWhenItsOriginalGateAllowsIt()
    {
        var table = new FlyingRideIslandTable();
        var island = new FlyingRideIslandState(); table[1] = island;
        Put(island, 0x3c, 9); Put(island, 0xc, 1);
        Assert.Equal(0, FlyingRideTourCore.ConsumeCompletion(table, 1));
        Assert.Equal(9, Get(island, 0x3c));
        Put(island, 0x38, 1);
        Assert.Equal(1, FlyingRideTourCore.ConsumeCompletion(table, 1));
        Assert.Equal(0, Get(island, 0x3c));
        Assert.Equal(0, FlyingRideTourCore.ConsumeCompletion(table, 0));
    }

    [Theory]
    [InlineData("push", false)]
    [InlineData("push", true)]
    [InlineData("pop", false)]
    [InlineData("pop", true)]
    [InlineData("remove", false)]
    [InlineData("remove", true)]
    public void AttachmentReadsSelectedImageAfterResolveWhileLaterUpdatesReloadTable(string operation, bool mutateSelected)
    {
        const int delta = 19 * 0xe4;
        var table = new FlyingRideIslandTable();
        var selected = new FlyingRideIslandState();
        var replacement = new FlyingRideIslandState();
        table[1] = selected;
        int cursor = operation == "pop" ? -2 : operation == "remove" ? 3 : 0;
        Put(selected, delta + 0xdc, 1); Put(selected, delta + 0xe8, cursor);
        Put(selected, delta + 0x11c, 7); Put(selected, delta + 0x138, 3);
        Put(selected, 0x48, 10);
        Put(replacement, delta + 0x11c, 8); Put(replacement, delta + 0xe8, cursor);
        Put(replacement, 0x48, 20);
        Put(replacement, delta + 0xf0, 111); Put(replacement, delta + 0xf4, 222);
        var engine = new Engine { OnResolve = () =>
        {
            table[1] = replacement;
            if (mutateSelected) Put(selected, delta + 0x11c, 9);
        }};

        int result = operation switch
        {
            "push" => FlyingRideTourCore.Push(table, 1, 55, engine),
            "pop" => FlyingRideTourCore.Pop(table, 1, engine),
            _ => FlyingRideTourCore.Remove(table, 1, engine)
        };

        int asset = mutateSelected ? 9 : 7;
        int ordinal = operation == "push" ? 2 : operation == "pop" ? 3 : 1;
        Assert.Equal(new[] { $"resolve:7:128:{ordinal}", operation == "push" ? $"attach:{asset}:73:55" : $"detach:{asset}:73" }, engine.Calls);
        Assert.Equal(operation == "push" ? 1 : operation == "pop" ? 111 : 222, result);
        Assert.Same(replacement, table[1]);
        Assert.Equal(operation == "push" ? cursor : operation == "pop" ? -1 : 2, Get(replacement, delta + 0xe8));
        Assert.Equal(operation == "push" ? 21 : 19, Get(replacement, 0x48));
        Assert.Equal(operation == "push" ? 1 : cursor, Get(selected, delta + 0xe8));
        Assert.Equal(10, Get(selected, 0x48));
    }

    private sealed class Engine : IFlyingRideTourEnvironment
    {
        public List<string> Calls { get; } = new();
        public int NextRandom() { Calls.Add("rng"); return -101; }
        public Action? OnResolve { get; init; }
        public int ResolveAttachment(int asset, int category, int ordinal)
        { Calls.Add($"resolve:{asset}:{category}:{ordinal}"); OnResolve?.Invoke(); return 73; }
        public void Attach(int asset, int attachment, int payload) => Calls.Add($"attach:{asset}:{attachment}:{payload}");
        public void Detach(int asset, int attachment) => Calls.Add($"detach:{asset}:{attachment}");
        public void ReleaseResource(int handle) => Calls.Add($"release:{handle}");
        public int CreateResource(int type, int x, int y, int z, int flags)
        { Calls.Add($"create:{type}:{x}:{y}:{z}:{flags}"); return 99; }
        public void TransitionSlot(int islandIndex, int slot, int state, int a, int b) => Calls.Add($"transition:{islandIndex}:{slot}:{state}:{a}:{b}");
        public void PlayModeSound(int x, int y, int z) => Calls.Add($"sound:{x}:{y}:{z}");
    }
}
