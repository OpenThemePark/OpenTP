using OpenTP.Simulation.FlyingRides;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class FlyingRideProvenServicesEnvironmentTests
{
    [Fact]
    public void TwoOwnerEnvironmentsConsumeOneOriginalPinnedMapSequence()
    {
        var table = new FlyingRideIslandTable();
        var cell = new FlyingRideMapRandomState(1u);
        var owners = new[] { new FixtureHost(table, cell), new FixtureHost(table, cell) };
        // Original seed=1 corpus, flyingride-rea-random.md / FlyingRideRandomCoreTests.
        int[] outputs = [882777022, 1244733858, 1859330627, 532749348, 912502851, 1875137738];
        uint[] states = [3412190274u, 3050233438u, 2435636669u, 532749348u, 3382464445u, 1875137738u];
        for (int i = 0; i < outputs.Length; i++)
        {
            Assert.Equal(outputs[i], owners[i % 2].NextRandom());
            Assert.Equal(states[i], cell.State);
        }
    }

    [Theory]
    [InlineData(FlyingRideNumericAdmission.MaskedExceptionsPrecision53)]
    [InlineData(FlyingRideNumericAdmission.MaskedExceptionsPrecision64)]
    public void AdmittedNumericsBindOriginalTableSqrtAndExactFloatPromotion(FlyingRideNumericAdmission admission)
    {
        var host = new FixtureHost(new(), new(0u), admission);
        for (int index = 0; index < 4096; index++)
            Assert.Equal(FlyingRideNumericCore.ReadSineTable(index), host.ReadSineTable(index));
        Assert.Throws<ArgumentOutOfRangeException>(() => host.ReadSineTable(4096));
        Assert.Throws<ArgumentOutOfRangeException>(() => host.ReadSineTable(-1));
        Assert.Equal(46340, host.SqrtTruncated(int.MaxValue));
        Assert.Equal(0, host.SqrtTruncated(-1));
        Assert.Equal(3, host.SqrtTruncated(15));
        float[] values = [200.9f, -200.9f, 0f, -0f, float.NaN, float.PositiveInfinity,
            float.NegativeInfinity, 2147483648f, 4294967296f, -4294967296f, float.MaxValue];
        foreach (float value in values)
            Assert.Equal(FlyingRideNumericCore.FtolLowEax((double)value), host.TruncateConstructionCoordinate(value));
        Assert.Equal(int.MinValue, host.TruncateConstructionCoordinate(2147483648f));
        Assert.Equal(0, host.TruncateConstructionCoordinate(float.NaN));
    }

    [Fact]
    public void MissingSharedCellAndUnadmittedPrecisionAreRejected()
    {
        Assert.Throws<ArgumentNullException>(() => new FixtureHost(new(), null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => new FixtureHost(new(), new(0u), (FlyingRideNumericAdmission)0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new FixtureHost(new(), new(0u), (FlyingRideNumericAdmission)24));
    }

    [Fact]
    public void ConstructorAndPopulationConsumeFiveOriginalCallsEachAcrossOwners()
    {
        var table = new FlyingRideIslandTable();
        var cell = new FlyingRideMapRandomState(1u);
        var first = new FixtureHost(table, cell);
        var second = new FixtureHost(table, cell);
        var context = new FlyingRideTourScriptContext(new byte[0xcc]);
        context.WriteInt32(8, 123);
        Assert.True(FlyingRideTourScriptCore.Execute(1, context, new FixtureOperands(), table, first));
        Assert.Equal(1, context.ReadInt32(0x9c));
        Assert.Equal(3382464445u, cell.State); // Native seed=1, step 5.
        Assert.Equal(912502851, Read(table[1]!, 0x5c + 0xd8));
        Assert.Equal(new FlyingRideVector(60000, 900, -60000), table[1]!.Position);
        Assert.Single(first.ResourceCalls);
        Assert.Equal(123, first.ResourceCalls[0].Template);

        // A different owner environment creates the next island using the SAME cell.
        Assert.True(FlyingRideTourScriptCore.Execute(1, context, new FixtureOperands(), table, second));
        Assert.Equal(2, context.ReadInt32(0x9c));
        Assert.Equal(1196916022u, cell.State); // Native step 10, not owner's own seed.
        Assert.Equal(1196916022, Read(table[2]!, 0x5c + 0xd8));
        Assert.Single(second.ResourceCalls);

        // Domain population enters the actual AllocateSlot path, not a mocked RNG loop.
        first.Populate(1, table[1]!);
        Assert.Equal(1831881886u, cell.State); // Native step 15.
        Assert.Equal(1831881886, Read(table[1]!, 0x5c + 0xe4 + 0xd8));
        Assert.Equal(2, first.ResourceCalls.Count);
        Assert.Equal(1529614014, second.NextRandom()); // Native step 16.
    }

    [Fact]
    public void UnprovenEngineAndFpatAnServicesDoNotGetNumericFallbacks()
    {
        var type = typeof(FlyingRideProvenServicesEnvironment);
        Assert.True(type.IsAbstract);
        Assert.Equal(typeof(FlyingRideTourScriptEnvironment), type.BaseType);
        foreach (string method in new[] { "AtanScaledTruncated", "GetDistanceCost", "ReadTerrainHeightTruncated",
            "ResolveResource", "ReadConstructionPosition", "AllocateIslandImage" })
            Assert.True(type.GetMethod(method)!.IsAbstract);
        var host = new FixtureHost(new(), new(0u));
        Assert.Throws<NotImplementedException>(() => host.AtanScaledTruncated(1, 1, 0x8de740));
        Assert.Throws<NotImplementedException>(() => host.ReadTerrainHeightTruncated(0, 0));
        Assert.Throws<NotImplementedException>(() => host.ReleaseResource(90));
    }

    private static int Read(FlyingRideIslandState island, int offset) =>
        System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(island.Image.Slice(offset, 4));

    private sealed class FixtureOperands : IFlyingRideTourScriptOperands
    {
        public bool IsVariableOperand(int index) => false;
        public int ReadOperand(int index) => 0;
        public void WriteOperand(int index, int value) => throw new NotImplementedException();
    }

    // A fixture, NOT a native resource/terrain/FPATAN implementation. Unused
    // services deliberately throw; only lifecycle calls under test get sentinels.
    private sealed class FixtureHost(FlyingRideIslandTable table, FlyingRideMapRandomState state,
        FlyingRideNumericAdmission admission = FlyingRideNumericAdmission.MaskedExceptionsPrecision53)
        : FlyingRideProvenServicesEnvironment(table, state, admission)
    {
        public List<(int Template, FlyingRideVector Position)> ResourceCalls { get; } = new();
        public override FlyingRideNavigationMap Map => new(0, 300000, 0, 300000, 100, 100);
        public override int ResolveConstructionPart(int asset, int category, int ordinal) => 17;
        public override FlyingRideTourPosition ReadConstructionPosition(int asset, int part) => new(200.9f, 3.9f, -200.9f);
        public override int ReadConstructionAngle(int asset) => 90;
        public override FlyingRideIslandState AllocateIslandImage() => new();
        public override int CreateResource(int template, FlyingRideVector position)
        { ResourceCalls.Add((template, position)); return 90; }
        public override int CreateModel(ushort type) => 80;
        public override void ConfigureModel(int model, int a, int b, int c) { }
        public override int FindModelPart(int model, int category, int ordinal) => -1;
        public override int AtanScaledTruncated(int z, int x, uint scaleAddress) => throw new NotImplementedException("fixture FPATAN");
        public override int GetDistanceCost(int x, int z) => throw new NotImplementedException("fixture terrain");
        public override int ReadTerrainHeightTruncated(int cellX, int cellZ) => throw new NotImplementedException("fixture terrain");
        public override int ResolveResource(int type, int selector) => throw new NotImplementedException();
        public override int AdjustResource(int handle, int resource, int amount) => throw new NotImplementedException();
        public override int MoveResource(int handle, int x, int y, int z) => throw new NotImplementedException();
        public override void AttachModelPart(int model, int attachment, int payload) => throw new NotImplementedException();
        public override int CreateController(int type, int x, int y, int z, int flags) => throw new NotImplementedException();
        public override void PlayModeSound(int x, int y, int z) => throw new NotImplementedException();
    }

    [Fact]
    public void ExplicitMapSeedCreatesRestorableRawCellWithoutConsumingIt()
    {
        var type = typeof(FlyingRideRandomCore).Assembly.GetType(
            "OpenTP.Simulation.FlyingRides.FlyingRideMapRandomState");
        Assert.NotNull(type);
        Assert.Null(type.GetConstructor(Type.EmptyTypes));
        var cell = Activator.CreateInstance(type, new object[] { 0u })!;
        Assert.Equal(0u, type.GetProperty("State")!.GetValue(cell));
        Assert.Equal(1694899337, type.GetMethod("Next")!.Invoke(cell, null));
        Assert.Equal(2600067959u, type.GetProperty("State")!.GetValue(cell));
        type.GetMethod("Seed")!.Invoke(cell, new object[] { 0u });
        Assert.Equal(0u, type.GetProperty("State")!.GetValue(cell));
        Assert.Equal(1694899337, type.GetMethod("Next")!.Invoke(cell, null));
    }
}
