using System.Buffers.Binary;
using OpenTP.Runtime;
using OpenTP.Simulation.FlyingRides;

namespace OpenTP.Files.Tests;

public sealed class FlyingRideRseTourAdapterTests
{
    [Fact]
    public void PackedScriptCreatesBoardsAndDestroysThroughActualVmAndSimulationCores()
    {
        var table = new FlyingRideIslandTable();
        var engine = new FixtureEngine(table);
        var context = new FlyingRideTourScriptContext(new byte[0xcc]);
        context.WriteInt32(8, 7);
        context.WriteInt32(0xac, 1170);
        context.WriteInt32(0xc8, 22);
        var adapter = new FlyingRideRseTourAdapter(context, table, engine);
        var machine = new RseMachine(RseTestData.BuildFile([
            RseTestData.Opcode(RseOpcode.TOUR), 1, 0,
            RseTestData.Opcode(RseOpcode.TOUR), 3, RseTestData.Variable(0),
            RseTestData.Opcode(RseOpcode.ENDSLICE),
            RseTestData.Opcode(RseOpcode.TOUR), 17, 0x00018001,
            RseTestData.Opcode(RseOpcode.ENDSLICE),
            RseTestData.Opcode(RseOpcode.TOUR), 2,
            RseTestData.Opcode(RseOpcode.END)
        ], variableCount: 1), tourHost: adapter);
        machine.SetVar(0, 0x12345678);
        machine.Advance(0);
        Assert.Equal(1, context.ReadInt32(0x9c));
        Assert.Equal(1, context.ReadInt32(0x48));
        Assert.Equal(1, Read(table[1]!, 0x48));
        Assert.Equal(0x12345678, Read(table[1]!, 0xec));
        Assert.Contains("attach:305419896", engine.Calls);
        machine.Advance(0);
        Assert.Equal(-32767, Read(table[1]!, 0x20));
        machine.Advance(0);
        Assert.Null(table[1]);
        Assert.Equal(1, context.ReadInt32(0x9c));
        Assert.Equal(1, context.ReadInt32(0x48));
        Assert.Contains("free", engine.Calls);
        Assert.False(machine.IsRunning);
    }

    [Theory]
    [InlineData(0x00008000u, -32768)]
    [InlineData(0x00018001u, -32767)]
    [InlineData(0x41008000u, -32768)]
    [InlineData(0x2000ffffu, -1)]
    public void NonVariableScalarUsesNativeSignedLowWordNotGeneralVmLiteral(uint token, int expected)
    {
        var table = new FlyingRideIslandTable();
        table[1] = new();
        var context = new FlyingRideTourScriptContext(new byte[0xcc]);
        context.WriteInt32(0x9c, 1);
        var adapter = new FlyingRideRseTourAdapter(context, table, new FixtureEngine(table));
        var machine = new RseMachine(RseTestData.BuildFile([
            RseTestData.Opcode(RseOpcode.TOUR), 17, token,
            RseTestData.Opcode(RseOpcode.END)
        ], variableCount: 1), tourHost: adapter);
        machine.SetVar(0, 7);
        machine.Advance(0);
        Assert.Equal(expected, Read(table[1]!, 0x20));
    }

    [Fact]
    public void QueryDestinationIsWrittenBackIntoTheExecutingMachineAndContext()
    {
        var table = new FlyingRideIslandTable(); table[1] = new();
        var context = new FlyingRideTourScriptContext(new byte[0xcc]); context.WriteInt32(0x9c, 1);
        var adapter = new FlyingRideRseTourAdapter(context, table, new FixtureEngine(table));
        var machine = new RseMachine(RseTestData.BuildFile([
            RseTestData.Opcode(RseOpcode.TOUR), 16, RseTestData.Variable(0),
            RseTestData.Opcode(RseOpcode.COPY), RseTestData.Variable(1), RseTestData.Variable(0),
            RseTestData.Opcode(RseOpcode.END)
        ], variableCount: 2), tourHost: adapter);
        machine.SetVar(0, -99);
        machine.Advance(0);
        Assert.Equal(1, machine.GetVar(0));
        Assert.Equal(1, machine.GetVar(1));
        Assert.Equal(1, context.ReadInt32(0x48));
    }

    [Fact]
    public void TaggedSelectorIsNotVariableResolvedOrLowWordTruncated()
    {
        var table = new FlyingRideIslandTable(); table[1] = new();
        var context = new FlyingRideTourScriptContext(new byte[0xcc]); context.WriteInt32(0x9c, 1);
        var adapter = new FlyingRideRseTourAdapter(context, table, new FixtureEngine(table));
        var machine = new RseMachine(RseTestData.BuildFile([
            RseTestData.Opcode(RseOpcode.TOUR), RseTestData.Variable(0), 99,
            RseTestData.Opcode(RseOpcode.END)
        ], variableCount: 1), tourHost: adapter);
        machine.SetVar(0, 17);
        Assert.Throws<NotSupportedException>(() => machine.Advance(0));
        Assert.Equal(0, Read(table[1]!, 0x20));
        Assert.Equal(0, context.ReadInt32(0x48));
    }

    [Theory]
    [InlineData("science/rides/tourride", "a0413f444d8e37c14db5e340618626c632dded517c0b7c5aaaad3f521fb60271")]
    [InlineData("water/rides/TourRide", "5de4b7faf6252cca07c1a8f320b76b46021844d7c5fa9461c336bc98bda66573")]
    [InlineData("arabian/rides/tourride", "dd3e9c1a709ce397c87e809ec4eacde94072c371a95679e4201ae56d259339c7")]
    public void UnmodifiedShippedTourProgramReachesRealConstructorThroughVm(string package, string sha256)
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !Directory.Exists(Path.Combine(root.FullName, "OGData"))) root = root.Parent;
        Assert.NotNull(root);
        string path = Path.Combine(root.FullName, "extracted/Data/levels", package, "TourRide.RSE");
        byte[] bytes = File.ReadAllBytes(path);
        Assert.Equal(sha256, Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)).ToLowerInvariant());
        var table = new FlyingRideIslandTable();
        var context = new FlyingRideTourScriptContext(new byte[0xcc]);
        context.WriteInt32(8, 7);
        context.WriteInt32(0xac, 1170); // Explicit construction-registry fixture, not the package's real registry.
        context.WriteInt32(0xc8, 22);
        var machine = new RseMachine(new RseFile(new MemoryStream(bytes)), tourHost:
            new FlyingRideRseTourAdapter(context, table, new FixtureEngine(table)));
        // Explicit startup input: the science script waits for variable 10 to become nonzero.
        machine.SetVar(10, 1);
        for (int step = 0; step < 100 && context.ReadInt32(0x9c) == 0; step++) machine.Advance(1, 1);
        Assert.Equal(1, context.ReadInt32(0x9c));
        Assert.Equal(new FlyingRideVector(60000, 900, 60000), table[1]!.Position);
        Assert.Equal(RseOpcode.TOUR, machine.Program.Instructions[machine.InstructionPointer - 1].Opcode);
        Assert.Equal(1u, machine.Program.Source.Words[machine.Program.Instructions[machine.InstructionPointer - 1].WordOffset + 1]);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 99)]
    public void QueryResultDrivesFollowingVmBranchInsteadOfStaleTestFlags(int completion, int expectedMarker)
    {
        var table = new FlyingRideIslandTable(); table[1] = new();
        BinaryPrimitives.WriteInt32LittleEndian(table[1]!.Image.Slice(0x3c, 4), completion);
        var context = new FlyingRideTourScriptContext(new byte[0xcc]); context.WriteInt32(0x9c, 1);
        var words = new List<uint> {
            RseTestData.Opcode(RseOpcode.TEST), RseTestData.Variable(0),
            RseTestData.Opcode(RseOpcode.TOUR), 10, 0,
            RseTestData.Opcode(RseOpcode.BRANCH_Z), 0,
            RseTestData.Opcode(RseOpcode.COPY), RseTestData.Variable(1), 99
        };
        words[6] = RseTestData.Address(words.Count);
        words.Add(RseTestData.Opcode(RseOpcode.END));
        var machine = new RseMachine(RseTestData.BuildFile(words.ToArray(), variableCount: 2), tourHost:
            new FlyingRideRseTourAdapter(context, table, new FixtureEngine(table)));
        machine.SetVar(0, completion == 0 ? 1 : 0);
        machine.Advance(0);
        Assert.Equal(completion, context.ReadInt32(0x48));
        Assert.Equal(expectedMarker, machine.GetVar(1));
    }

    [Fact]
    public void NonResultCommandPreservesVmConditionRegisterInScriptContext()
    {
        var table = new FlyingRideIslandTable(); table[1] = new();
        var context = new FlyingRideTourScriptContext(new byte[0xcc]); context.WriteInt32(0x9c, 1);
        context.WriteInt32(0x48, 77);
        var machine = new RseMachine(RseTestData.BuildFile([
            RseTestData.Opcode(RseOpcode.TEST), RseTestData.Variable(0),
            RseTestData.Opcode(RseOpcode.TOUR), 17, 9,
            RseTestData.Opcode(RseOpcode.END)
        ], variableCount: 1), tourHost: new FlyingRideRseTourAdapter(context, table, new FixtureEngine(table)));
        machine.SetVar(0, -123);
        machine.Advance(0);
        Assert.Equal(-123, context.ReadInt32(0x48));
        Assert.Equal(9, Read(table[1]!, 0x20));
    }

    [Fact]
    public void CopyResultIsRetainedAcrossTheNextNonResultTourCommand()
    {
        var table = new FlyingRideIslandTable(); table[1] = new();
        var context = new FlyingRideTourScriptContext(new byte[0xcc]); context.WriteInt32(0x9c, 1);
        var machine = new RseMachine(RseTestData.BuildFile([
            RseTestData.Opcode(RseOpcode.COPY), RseTestData.Variable(0), RseTestData.Variable(1),
            RseTestData.Opcode(RseOpcode.TOUR), 17, 9,
            RseTestData.Opcode(RseOpcode.END)
        ], variableCount: 2), tourHost: new FlyingRideRseTourAdapter(context, table, new FixtureEngine(table)));
        machine.SetVar(1, -123);
        machine.Advance(0);
        Assert.Equal(-123, context.ReadInt32(0x48));
    }

    [Fact]
    public void MissingSelectorRejectsBeforeContextOrRegistryEffects()
    {
        var table = new FlyingRideIslandTable();
        var context = new FlyingRideTourScriptContext(new byte[0xcc]); context.WriteInt32(0x48, 77);
        var machine = new RseMachine(RseTestData.BuildFile([
            RseTestData.Opcode(RseOpcode.TOUR), RseTestData.Opcode(RseOpcode.END)
        ]), tourHost: new FlyingRideRseTourAdapter(context, table, new FixtureEngine(table)));
        Assert.Throws<InvalidDataException>(() => machine.Advance(0));
        Assert.Null(table[1]);
        Assert.Equal(77, context.ReadInt32(0x48));
    }

    [Fact]
    public void MissingScalarRejectsRatherThanInventingAnOperand()
    {
        var table = new FlyingRideIslandTable(); table[1] = new();
        var context = new FlyingRideTourScriptContext(new byte[0xcc]); context.WriteInt32(0x9c, 1);
        var machine = new RseMachine(RseTestData.BuildFile([
            RseTestData.Opcode(RseOpcode.TOUR), 17, RseTestData.Opcode(RseOpcode.END)
        ]), tourHost: new FlyingRideRseTourAdapter(context, table, new FixtureEngine(table)));
        Assert.Throws<IndexOutOfRangeException>(() => machine.Advance(0));
        Assert.Equal(0, Read(table[1]!, 0x20));
    }

    [Theory]
    [InlineData(4)]
    [InlineData(16)]
    public void LiteralDestinationDoesNotConsumeQueueOrWriteVariables(int selector)
    {
        var table = new FlyingRideIslandTable(); table[1] = new();
        BinaryPrimitives.WriteInt32LittleEndian(table[1]!.Image.Slice(0xdc, 4), 1);
        BinaryPrimitives.WriteInt32LittleEndian(table[1]!.Image.Slice(0xe8, 4), -2);
        BinaryPrimitives.WriteInt32LittleEndian(table[1]!.Image.Slice(0x48, 4), 2);
        byte[] before = table[1]!.Image.ToArray();
        var context = new FlyingRideTourScriptContext(new byte[0xcc]); context.WriteInt32(0x9c, 1);
        var machine = new RseMachine(RseTestData.BuildFile([
            RseTestData.Opcode(RseOpcode.TEST), RseTestData.Variable(0),
            RseTestData.Opcode(RseOpcode.TOUR), (uint)selector, 0,
            RseTestData.Opcode(RseOpcode.END)
        ], variableCount: 1), tourHost: new FlyingRideRseTourAdapter(context, table, new FixtureEngine(table)));
        machine.SetVar(0, 123);
        machine.Advance(0);
        Assert.Equal(before, table[1]!.Image.ToArray());
        Assert.Equal(123, machine.GetVar(0));
        Assert.Equal(123, context.ReadInt32(0x48));
    }

    [Fact]
    public void SeparateMachinesRetainOwnContextAndVariablesInOneSharedRegistry()
    {
        var table = new FlyingRideIslandTable(); var engine = new FixtureEngine(table);
        var first = new FlyingRideTourScriptContext(new byte[0xcc]);
        var second = new FlyingRideTourScriptContext(new byte[0xcc]);
        uint[] prefix = [RseTestData.Opcode(RseOpcode.TOUR), 1, 0,
            RseTestData.Opcode(RseOpcode.TOUR), 3, RseTestData.Variable(0),
            RseTestData.Opcode(RseOpcode.ENDSLICE)];
        var a = new RseMachine(RseTestData.BuildFile([
            ..prefix, RseTestData.Opcode(RseOpcode.TOUR), 2, RseTestData.Opcode(RseOpcode.END)
        ], variableCount: 1), tourHost: new FlyingRideRseTourAdapter(first, table, engine));
        var b = new RseMachine(RseTestData.BuildFile([
            ..prefix, RseTestData.Opcode(RseOpcode.END)
        ], variableCount: 1), tourHost: new FlyingRideRseTourAdapter(second, table, engine));
        a.SetVar(0, 111); b.SetVar(0, 222);
        a.Advance(0); b.Advance(0);
        Assert.Equal(1, first.ReadInt32(0x9c));
        Assert.Equal(2, second.ReadInt32(0x9c));
        Assert.Equal(111, Read(table[1]!, 0xec));
        Assert.Equal(222, Read(table[2]!, 0xec));
        a.Advance(0);
        Assert.Null(table[1]);
        Assert.NotNull(table[2]);
        Assert.Equal(2, second.ReadInt32(0x9c));
        Assert.Equal(1, second.ReadInt32(0x48));
        Assert.Equal(222, b.GetVar(0));
    }

    private static int Read(FlyingRideIslandState image, int offset) =>
        BinaryPrimitives.ReadInt32LittleEndian(image.Image.Slice(offset, 4));

    // Explicit resource/construction fixtures. No movement, terrain or angle service is faked.
    private sealed class FixtureEngine(FlyingRideIslandTable table) : FlyingRideTourScriptEnvironment(table)
    {
        public readonly List<string> Calls = new();
        private uint randomState;
        public override FlyingRideNavigationMap Map => new(0, 300000, 0, 300000, 100, 100);
        public override int ResolveConstructionPart(int asset, int category, int ordinal) => 17;
        public override FlyingRideTourPosition ReadConstructionPosition(int asset, int part) => new(200.9f, 3.9f, 200.9f);
        public override int TruncateConstructionCoordinate(float value) => FlyingRideNumericCore.FtolLowEax(value);
        public override int ReadConstructionAngle(int asset) => 90;
        public override FlyingRideIslandState AllocateIslandImage() => new();
        public override int NextRandom() => FlyingRideRandomCore.Next(ref randomState);
        public override int ReadSineTable(int index) => FlyingRideNumericCore.ReadSineTable(index);
        public override int SqrtTruncated(int squared) => FlyingRideNumericCore.SqrtTruncated(squared);
        public override int AtanScaledTruncated(int z, int x, uint scale) => throw new NotSupportedException();
        public override int GetDistanceCost(int x, int z) => throw new NotSupportedException();
        public override int ReadTerrainHeightTruncated(int x, int z) => throw new NotSupportedException();
        public override int CreateResource(int template, FlyingRideVector position) => 90;
        public override int CreateModel(ushort type) => 80;
        public override void ConfigureModel(int model, int a, int b, int c) { }
        public override int FindModelPart(int model, int category, int ordinal) => ordinal is 1 or 2 ? ordinal : -1;
        public override void RemoveModelPart(int model, int part) { }
        public override void AttachModelPart(int model, int part, int payload) => Calls.Add($"attach:{payload}");
        public override void FreeIslandImage(FlyingRideIslandState image) => Calls.Add("free");
        public override void ReleaseResource(int handle) { }
        public override void ReleaseModel(int handle) { }
        public override void ReleaseTail(int handle) { }
        public override int ResolveResource(int type, int selector) => throw new NotSupportedException();
        public override int AdjustResource(int handle, int resource, int amount) => throw new NotSupportedException();
        public override int MoveResource(int handle, int x, int y, int z) => throw new NotSupportedException();
        public override int CreateController(int type, int x, int y, int z, int flags) => throw new NotSupportedException();
        public override void PlayModeSound(int x, int y, int z) => throw new NotSupportedException();
    }
}
