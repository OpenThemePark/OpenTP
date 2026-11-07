using System.Buffers.Binary;
using OpenTP.Simulation.FlyingRides;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class FlyingRideTourScriptCoreTests
{
    private static int Read(FlyingRideIslandState image, int offset) => BinaryPrimitives.ReadInt32LittleEndian(image.Image.Slice(offset, 4));

    [Fact]
    public void DecodedCommandsCreateBoardFlyUnboardAndDestroyThroughRealDomain()
    {
        var table = new FlyingRideIslandTable();
        var engine = new Engine(table);
        var context = new FlyingRideTourScriptContext(new byte[0xcc]);
        context.WriteInt32(8, 7);
        context.WriteInt32(0xac, 1170);
        context.WriteInt32(0xc8, 22);
        var operands = new Operands(0);
        FlyingRideTourScriptCore.Execute(1, context, operands, table, engine);
        Assert.Equal(1, context.ReadInt32(0x9c));
        Assert.Equal(new FlyingRideVector(60000, 900, 60000), table[1]!.Position);
        Assert.Equal(new[] { "part:22:2048:99", "position:22:17", "truncate:200.9", "truncate:3.9", "truncate:200.9", "angle:22" }, engine.Calls.Take(6));
        operands.Values[0] = 123;
        FlyingRideTourScriptCore.Execute(3, context, operands, table, engine);
        Assert.Equal(1, context.ReadInt32(0x48));
        operands.Values[0] = -456;
        FlyingRideTourScriptCore.Execute(3, context, operands, table, engine);
        FlyingRideTourScriptCore.Execute(11, context, operands, table, engine);
        Assert.Equal(1, context.ReadInt32(0x48));
        operands.Values[0] = 0;
        FlyingRideTourScriptCore.Execute(8, context, operands, table, engine);
        var states = new HashSet<int>();
        bool landed = false;
        for (int tick = 0; tick < 2000; tick++)
        {
            FlyingRideDomainCore.TickAll(table, engine);
            int state = Read(table[1]!, 0xdc);
            states.Add(state);
            if (states.Contains(2) && state == 1) { landed = true; break; }
        }
        Assert.True(landed);
        foreach (int state in new[] { 1, 2, 3, 4, 6, 7, 8 }) Assert.Contains(state, states);
        FlyingRideTourScriptCore.Execute(4, context, operands, table, engine);
        Assert.Equal(-456, operands.Values[0]);
        Assert.Equal(-456, context.ReadInt32(0x48));
        FlyingRideTourScriptCore.Execute(4, context, operands, table, engine);
        Assert.Equal(123, operands.Values[0]);
        Assert.Equal(0, Read(table[1]!, 0x48));
        FlyingRideTourScriptCore.Execute(2, context, operands, table, engine);
        Assert.Null(table[1]);
        // Native destroy leaves the script's owner and previous result untouched.
        Assert.Equal(1, context.ReadInt32(0x9c));
        Assert.Equal(123, context.ReadInt32(0x48));
        Assert.Contains("free", engine.Calls);
    }

    [Fact]
    public void ProvenControlSelectorsReachTheCorrectFieldsAndQueryStorage()
    {
        var table = new FlyingRideIslandTable();
        var engine = new Engine(table);
        var context = new FlyingRideTourScriptContext(new byte[0xcc]);
        context.WriteInt32(8, 7);
        FlyingRideTourScriptCore.Execute(1, context, new Operands(0), table, engine);
        var island = table[1]!;
        var operand = new Operands(2);
        Assert.True(FlyingRideTourScriptCore.Execute(5, context, operand, table, engine));
        Assert.Equal(2, Read(island, 4));
        Assert.Equal(2, Read(island, 0));
        FlyingRideDomainCore.TickAll(table, engine);
        Assert.Equal(2, Read(island, 0xc)); // Population came from the real allocator.
        FlyingRideTourScriptCore.Execute(10, context, operand, table, engine);
        Assert.Equal(Read(island, 0x3c), context.ReadInt32(0x48));
        operand.Values[0] = 3;
        Assert.True(FlyingRideTourScriptCore.Execute(9, context, operand, table, engine));
        Assert.Equal(3, Read(island, 0x34));
        Assert.Contains("controller:40:204800:3072:204800", engine.Calls);
        operand.Values[0] = 0;
        Assert.True(FlyingRideTourScriptCore.Execute(14, context, operand, table, engine));
        Assert.Equal(1, Read(island, 0x38)); // Mode 3 prevents disabling.
        operand.Values[0] = 2;
        FlyingRideTourScriptCore.Execute(9, context, operand, table, engine);
        operand.Values[0] = 0;
        FlyingRideTourScriptCore.Execute(14, context, operand, table, engine);
        Assert.Equal(0, Read(island, 0x38));
        operand.Values[0] = -19;
        Assert.True(FlyingRideTourScriptCore.Execute(12, context, operand, table, engine));
        Assert.Equal(-19, Read(island, 0x44));
        Assert.True(FlyingRideTourScriptCore.Execute(17, context, operand, table, engine));
        Assert.Equal(-19, Read(island, 0x20));
        Assert.True(FlyingRideTourScriptCore.Execute(18, context, operand, table, engine));
        Assert.Equal(-19, Read(island, 0x24));
        Assert.True(FlyingRideTourScriptCore.Execute(15, context, operand, table, engine));
        Assert.Equal(1, context.ReadInt32(0x48)); // Mode 2 does not clear mode 3's +114 latch.
        operand.Calls.Clear();
        Assert.True(FlyingRideTourScriptCore.Execute(16, context, operand, table, engine));
        Assert.Equal(1, operand.Values[0]);
        Assert.Equal(1, context.ReadInt32(0x48));
        Assert.Equal(new[] { "tag:0", "write:0:1", "read:0" }, operand.Calls);
    }

    [Theory]
    [InlineData(0)] [InlineData(6)] [InlineData(7)] [InlineData(13)]
    [InlineData(19)] [InlineData(0x40000001)] [InlineData(0x10001)]
    public void UnsupportedRawSelectorsHaveNoEffects(int selector)
    {
        var table = new FlyingRideIslandTable();
        var engine = new Engine(table);
        byte[] bytes = Enumerable.Repeat((byte)0xa5, 0xcc).ToArray();
        var before = (byte[])bytes.Clone();
        var operands = new Operands(1);
        Assert.False(FlyingRideTourScriptCore.Execute(selector, new(bytes), operands, table, engine));
        Assert.Equal(before, bytes);
        Assert.Empty(operands.Calls);
        Assert.Empty(engine.Calls);
    }

    [Fact]
    public void ConstructionReloadsContextAtEachNativeBoundaryAndStoresOwnerOnlyAfterLifecycle()
    {
        var table = new FlyingRideIslandTable();
        var context = new FlyingRideTourScriptContext(new byte[0xcc]);
        context.WriteInt32(0x9c, 77);
        context.WriteInt32(0xc8, 22);
        var engine = new Engine(table)
        {
            Angle = -91,
            OnPart = () => context.WriteInt32(0xc8, 23),
            OnPosition = () => context.WriteInt32(0xc8, 24),
            OnAngle = () => { context.WriteInt32(8, 91); context.WriteInt32(0xac, 0x12340492); },
            OnResource = () => { Assert.Equal(77, context.ReadInt32(0x9c)); context.WriteInt32(0x9c, 88); }
        };
        FlyingRideTourScriptCore.Execute(1, context, new Operands(-7), table, engine);
        Assert.Equal(new[] { "part:22:2048:99", "position:23:17", "truncate:200.9", "truncate:3.9", "truncate:200.9", "angle:24" }, engine.Calls.Take(6));
        Assert.Equal(1, context.ReadInt32(0x9c));
        Assert.Equal(91, Read(table[1]!, 0x54));
        Assert.Equal(1170, BinaryPrimitives.ReadUInt16LittleEndian(table[1]!.Image.Slice(0x58, 2)));
        Assert.Equal(-7, Read(table[1]!, 0x4c));
        Assert.Equal(2059, Read(table[1]!, 0x40)); // 1024 - trunc((-91 << 12)/360).
    }

    [Fact]
    public void RejectedConstructionPartPreservesOwnerAndDoesNotRequestPositionOrAllocate()
    {
        var table = new FlyingRideIslandTable();
        var context = new FlyingRideTourScriptContext(new byte[0xcc]);
        context.WriteInt32(0x9c, 77);
        var engine = new Engine(table) { Part = -1 };
        Assert.True(FlyingRideTourScriptCore.Execute(1, context, new Operands(0), table, engine));
        Assert.Equal(77, context.ReadInt32(0x9c));
        Assert.Null(table[1]);
        Assert.Equal(new[] { "part:0:2048:99" }, engine.Calls);
    }

    [Theory]
    [InlineData(4)] [InlineData(16)]
    public void DestinationWriteIsFollowedByAValueReloadBeforeResultStorage(int command)
    {
        var table = new FlyingRideIslandTable();
        var context = new FlyingRideTourScriptContext(new byte[0xcc]);
        var operand = new Operands(17);
        operand.OnWrite = () => operand.Values[0] = 777;
        FlyingRideTourScriptCore.Execute(command, context, operand, table, new Engine(table));
        Assert.Equal(777, context.ReadInt32(0x48));
        Assert.Equal(new[] { "tag:0", "write:0:0", "read:0" }, operand.Calls);
    }

    [Theory]
    [InlineData(3)] [InlineData(4)] [InlineData(16)]
    public void NonVariableQueueAndDestinationOperandsAreRejectedWithoutReadingValues(int command)
    {
        var table = new FlyingRideIslandTable();
        var context = new FlyingRideTourScriptContext(new byte[0xcc]);
        context.WriteInt32(0x48, 91);
        var operand = new Operands(17) { Variable = false };
        var engine = new Engine(table);
        FlyingRideTourScriptCore.Execute(command, context, operand, table, engine);
        Assert.Equal(new[] { "tag:0" }, operand.Calls);
        Assert.Equal(91, context.ReadInt32(0x48));
        Assert.Empty(engine.Calls);
    }

    // SHA-bound original 006a9464 opcode execution; goldens were NOT generated by C#.
    [Theory]
    [InlineData(3, 456, true, 1, 1, 456, "3d7540aefefd556c5fc40d3d87d1c8d9b48b76dfe77bef02cba65019ef7b2498")]
    [InlineData(4, 2, true, 1, -456, -456, "46e7676fb9af78f1299e6431f98a4447443eeed9601e1b35c4b3744f6e211b06")]
    [InlineData(5, 2, true, 1, 77, 2, "1299f6a49407cd3de58a0737110d8dcc1904ade62c8b97aed3520532b9648043")]
    [InlineData(8, -19, true, 1, 77, -19, "9d9bfcfd85b693fe66ce239ad389e65feb2498d4288afac4d4aa76d05e9db0fa")]
    [InlineData(9, 2, true, 1, 77, 2, "a6dfcc4e399a0f008c9a870d6f48be412ea74dec338bbe2104616c65efb80d38")]
    [InlineData(10, 2, true, 1, 1, 2, "320cf7021735f4f3a90c79bdb56a4ce74005665dd12974500e396d703916fcd7")]
    [InlineData(11, 2, true, 1, 1, 2, "bb8233f9d0f2aae8d954d53df2814f3ffbe745e36ad1f95ee44061337073a90b")]
    [InlineData(12, -19, true, 1, 77, -19, "f890b76df0e13e4775c647b9441a8e5f12147849ce95b5a0e30c442762007533")]
    [InlineData(14, 0, true, 1, 77, 0, "7742617157942219f5b16a951a4e1dfcf947edd2d7d28f72c40f6b92d7f2852e")]
    [InlineData(15, 2, true, 1, 0, 2, "320cf7021735f4f3a90c79bdb56a4ce74005665dd12974500e396d703916fcd7")]
    [InlineData(16, 2, true, 1, 0, 0, "320cf7021735f4f3a90c79bdb56a4ce74005665dd12974500e396d703916fcd7")]
    [InlineData(17, -19, true, 1, 77, -19, "12bf2079cba024ec77503bfd747b9979722e7b1c2e501eb0f9eb3f5a475610f5")]
    [InlineData(18, -19, true, 1, 77, -19, "efde0b4facf998398930860de8e29290470fac8ad4429394c5d1a0a145a05232")]
    [InlineData(3, 123, false, 1, 77, 123, "320cf7021735f4f3a90c79bdb56a4ce74005665dd12974500e396d703916fcd7")]
    [InlineData(4, 123, false, 1, 77, 123, "5dba55e6df50d289498271c0d5276ed98a5311187af01dca966384f7aaae79bb")]
    [InlineData(16, 123, false, 1, 77, 123, "320cf7021735f4f3a90c79bdb56a4ce74005665dd12974500e396d703916fcd7")]
    [InlineData(5, 2, true, 100, 77, 2, "320cf7021735f4f3a90c79bdb56a4ce74005665dd12974500e396d703916fcd7")]
    [InlineData(8, 2, true, 100, 77, 2, "320cf7021735f4f3a90c79bdb56a4ce74005665dd12974500e396d703916fcd7")]
    [InlineData(9, 2, true, 100, 77, 2, "320cf7021735f4f3a90c79bdb56a4ce74005665dd12974500e396d703916fcd7")]
    [InlineData(10, 2, true, 100, 0, 2, "320cf7021735f4f3a90c79bdb56a4ce74005665dd12974500e396d703916fcd7")]
    [InlineData(11, 2, true, 100, 0, 2, "320cf7021735f4f3a90c79bdb56a4ce74005665dd12974500e396d703916fcd7")]
    [InlineData(12, 2, true, 100, 77, 2, "320cf7021735f4f3a90c79bdb56a4ce74005665dd12974500e396d703916fcd7")]
    [InlineData(14, 2, true, 100, 77, 2, "320cf7021735f4f3a90c79bdb56a4ce74005665dd12974500e396d703916fcd7")]
    [InlineData(15, 2, true, 100, 0, 2, "320cf7021735f4f3a90c79bdb56a4ce74005665dd12974500e396d703916fcd7")]
    [InlineData(16, 2, true, 100, 0, 0, "320cf7021735f4f3a90c79bdb56a4ce74005665dd12974500e396d703916fcd7")]
    [InlineData(17, 2, true, 100, 77, 2, "320cf7021735f4f3a90c79bdb56a4ce74005665dd12974500e396d703916fcd7")]
    [InlineData(18, 2, true, 100, 77, 2, "320cf7021735f4f3a90c79bdb56a4ce74005665dd12974500e396d703916fcd7")]
    [InlineData(8, 65535, false, 1, 77, 65535, "2799cdc50c32878f7967e6a6fc6c7507aa11a1fcf11426755b57114b518e2998")]
    [InlineData(65538, 2, true, 1, 77, 2, "320cf7021735f4f3a90c79bdb56a4ce74005665dd12974500e396d703916fcd7")]
    public void OriginalOpcodeFullAllocationAndResultGoldens(int command, int argument, bool variable,
        int owner, int result, int destination, string imageHash)
    {
        var table = new FlyingRideIslandTable();
        var island = new FlyingRideIslandState();
        table[1] = island;
        foreach (var (offset, value) in new[] { (0,1), (4,1), (0xc,1), (0x38,1), (0x3c,1),
            (0xdc,1), (0x134,1), (0xec,123), (0xf0,-456) })
            BinaryPrimitives.WriteInt32LittleEndian(island.Image.Slice(offset, 4), value);
        if (command == 4)
        {
            BinaryPrimitives.WriteInt32LittleEndian(island.Image.Slice(0xe8, 4), -2);
            BinaryPrimitives.WriteInt32LittleEndian(island.Image.Slice(0x48, 4), 2);
        }
        byte[] bytes = new byte[0xcc];
        var context = new FlyingRideTourScriptContext(bytes);
        foreach (var (offset, value) in new[] { (8,7), (0x9c,owner), (0x48,77), (0xac,1170), (0xc8,22) })
            context.WriteInt32(offset, value);
        byte[] expectedContext = (byte[])bytes.Clone();
        BinaryPrimitives.WriteInt32LittleEndian(expectedContext.AsSpan(0x48, 4), result);
        var operands = new Operands(argument) { Variable = variable };
        var engine = new Engine(table);
        bool handled = FlyingRideTourScriptCore.Execute(command, context, operands, table, engine);
        Assert.Equal(command != 0x10002, handled);
        Assert.Equal(expectedContext, bytes);
        Assert.Equal(destination, operands.Values[0]);
        Assert.Equal(imageHash, Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(island.Image)).ToLowerInvariant());
        Assert.Equal(command == 9 && owner == 1 ? new[] { "controller:39:0:0:0" } : Array.Empty<string>(), engine.Calls);
    }

    private sealed class Operands(params int[] values) : IFlyingRideTourScriptOperands
    {
        public int[] Values = values;
        public bool Variable = true;
        public List<string> Calls = new();
        public Action? OnWrite;
        public bool IsVariableOperand(int index) { Calls.Add($"tag:{index}"); return Variable; }
        public int ReadOperand(int index) { Calls.Add($"read:{index}"); return Variable ? Values[index] : unchecked((short)Values[index]); }
        public void WriteOperand(int index, int value) { Calls.Add($"write:{index}:{value}"); Values[index] = value; OnWrite?.Invoke(); }
    }

    private sealed class Engine : FlyingRideTourScriptEnvironment
    {
        private readonly FlyingRideIslandTable table;
        public Engine(FlyingRideIslandTable table) : base(table) => this.table = table;
        public List<string> Calls = new();
        public int Part = 17;
        public int Angle = 90;
        public Action? OnPart, OnPosition, OnAngle, OnResource;
        public override FlyingRideNavigationMap Map => new(0, 300000, 0, 300000, 100, 100);
        public override int ResolveConstructionPart(int asset, int category, int ordinal) { Calls.Add($"part:{asset}:{category}:{ordinal}"); OnPart?.Invoke(); return Part; }
        public override FlyingRideTourPosition ReadConstructionPosition(int asset, int part) { Calls.Add($"position:{asset}:{part}"); OnPosition?.Invoke(); return new(200.9f, 3.9f, 200.9f); }
        public override int TruncateConstructionCoordinate(float value) { Calls.Add($"truncate:{value.ToString(System.Globalization.CultureInfo.InvariantCulture)}"); return (int)value; }
        public override int ReadConstructionAngle(int asset) { Calls.Add($"angle:{asset}"); OnAngle?.Invoke(); return Angle; }
        public override FlyingRideIslandState AllocateIslandImage() => new();
        public override int NextRandom() => 1;
        public override int ReadSineTable(int index) => 0;
        public override int SqrtTruncated(int squared) => 0;
        public override int AtanScaledTruncated(int z, int x, uint scale) => 0;
        public override int GetDistanceCost(int x, int z) => 0;
        public override int ReadTerrainHeightTruncated(int x, int z) => 0;
        public override int CreateResource(int template, FlyingRideVector position) { OnResource?.Invoke(); return 90; }
        public override int CreateModel(ushort type) { Calls.Add($"model:{type}"); return 80; }
        public override void ConfigureModel(int model, int a, int b, int c) => Calls.Add($"animation:{a}");
        public override int FindModelPart(int model, int category, int ordinal) => ordinal is 1 or 2 ? ordinal : -1;
        public override void RemoveModelPart(int model, int part) => Calls.Add($"detach:{part}");
        public override void AttachModelPart(int model, int part, int payload) => Calls.Add($"attach:{part}:{payload}");
        public override void FreeIslandImage(FlyingRideIslandState image) { Assert.Same(image, table[1]); Calls.Add("free"); }
        public override void ReleaseResource(int handle) => Calls.Add($"release-resource:{handle}");
        public override void ReleaseModel(int handle) => Calls.Add($"release-model:{handle}");
        public override void ReleaseTail(int handle) => Calls.Add($"release-tail:{handle}");
        public override int ResolveResource(int type, int selector) => 100;
        public override int AdjustResource(int handle, int resource, int amount) => handle;
        public override int MoveResource(int handle, int x, int y, int z) => handle;
        public override int CreateController(int type, int x, int y, int z, int flags) { Calls.Add($"controller:{type}:{x}:{y}:{z}"); return 99; }
        public override void PlayModeSound(int x, int y, int z) => Calls.Add("sound");
    }
}
