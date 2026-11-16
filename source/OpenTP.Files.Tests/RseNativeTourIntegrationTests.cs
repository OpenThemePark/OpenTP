using System.Buffers.Binary;
using OpenTP.Runtime;
using OpenTP.Simulation.FlyingRides;

namespace OpenTP.Files.Tests;

public sealed class RseNativeTourIntegrationTests
{
    [Fact]
    public void NativeDispatchUsesLiveOwnerAndResultNotLegacySnapshot()
    {
        var table = new FlyingRideIslandTable(); table[1] = new(); table[2] = new();
        var snapshot = new FlyingRideTourScriptContext(new byte[0xcc]);
        snapshot.WriteInt32(0x9c, 1); snapshot.WriteInt32(0x48, 777);
        var host = new FlyingRideRseTourAdapter(snapshot, table, new Engine(table));
        var (machine, memory, live) = Bind([0x80000035,17,0xffff,0x80000034], host);
        live.Write(0x9c,2); live.Write(0x48,123);
        machine.ExecuteNativeInstruction(live);
        Assert.Equal(-1, Read(table[2]!,0x20));
        Assert.Equal(0, Read(table[1]!,0x20));
        Assert.Equal(123u,live.Read(0x48));
        Assert.Equal(777,snapshot.ReadInt32(0x48));
        Assert.Equal(3u,live.Read(0x3c));
    }

    [Fact]
    public void ConstructorPublishesRealOwnerAndReloadsLiveCallbackFieldsBeforeDestroy()
    {
        var table=new FlyingRideIslandTable(); var engine=new Engine(table);
        var host=new FlyingRideRseTourAdapter(new FlyingRideTourScriptContext(new byte[0xcc]),table,engine,new[]{1,2});
        var (machine,memory,live)=Bind([0x80000035,1,0x40000000,0x80000035,2,0x80000034],host);
        live.Write(8,7); live.Write(0xac,1170); live.Write(0xc8,22); memory.Write32(0x3000,4);
        engine.Part = asset => {
            Assert.Equal(22,asset); Assert.Equal(3u,live.Read(0x3c)); Assert.Equal(0u,live.Read(0x9c));
            live.Write(0xc8,23); live.Write(8,9); live.Write(0xac,1171); live.Write(0x48,876);
            live.Write(0x1c,0x4000); memory.Write32(0x4000,99); return 17;
        };
        engine.Position = asset => { Assert.Equal(23,asset); live.Write(0xc8,24); return new(200.9f,3.9f,200.9f); };
        engine.Angle = asset => { Assert.Equal(24,asset); live.Write(8,10); live.Write(0xac,1172); return 90; };
        engine.Allocate = () => {
            Assert.Equal(0u,live.Read(0x9c));
            live.Write(0x9c,88); live.Write(8,11); live.Write(0xac,1173);
            return new(); // native lifecycle arguments were already captured
        };
        machine.ExecuteNativeInstruction(live);
        Assert.Equal(1u,live.Read(0x9c)); Assert.Equal(876u,live.Read(0x48));
        Assert.Equal(10,Read(table[1]!,0x54)); Assert.Equal(4,Read(table[1]!,0x4c)); // mode cached before callbacks
        Assert.Equal(1172,BinaryPrimitives.ReadUInt16LittleEndian(table[1]!.Image.Slice(0x58,2)));
        Assert.Equal(new FlyingRideVector(60000,900,60000),table[1]!.Position);
        Assert.Equal(99,machine.GetVar(0));
        machine.ExecuteNativeInstruction(live);
        Assert.Null(table[1]); Assert.Equal(1u,live.Read(0x9c)); Assert.Equal(876u,live.Read(0x48));
        Assert.Equal(new[]{"resource:10","model:1172","configure","release-model:80","release-tail:90","free"},engine.Calls);
    }

    [Theory]
    [InlineData("push",3)]
    [InlineData("pop",4)]
    public void NativeVmReusesOriginalTourQueueGoldensIncludingRegistryReplacement(string operation,int selector)
    {
        using var document=System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoRoot(),"source/OpenTP.Simulation.Tests/Fixtures/FlyingRideTourOracle.json")));
        Assert.Equal("6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7",document.RootElement.GetProperty("source_sha256").GetString());
        int count=0;
        foreach(var test in document.RootElement.GetProperty("cases").EnumerateArray().Where(t=>t.GetProperty("operation").GetString()==operation))
        {
            count++;
            var selected=Image(test); byte[] before=selected.Image.ToArray();
            FlyingRideIslandState? replacement=null;
            if(test.TryGetProperty("resolve_mutation",out var mutation) && mutation.TryGetProperty("replacement",out var definition)) replacement=Image(definition);
            byte[]? replacementBefore=replacement?.Image.ToArray();
            var table=new FlyingRideIslandTable(); int owner=test.GetProperty("owner_index").GetInt32();
            if(owner>0 && owner<100 && test.GetProperty("present").GetBoolean()) table[owner]=selected;
            var engine=new Engine(table);
            engine.Resolve = (asset,category,ordinal) => {
                engine.Calls.Add($"resolve:{asset}:{category}:{ordinal}");
                if(test.TryGetProperty("resolve_mutation",out var changes)) {
                    Apply(selected,changes.GetProperty("selected_writes"));
                    if(replacement is not null) table[owner]=replacement;
                }
                return test.GetProperty("attachment").GetInt32();
            };
            var host=new FlyingRideRseTourAdapter(new FlyingRideTourScriptContext(new byte[0xcc]),table,engine,new[]{selector});
            var (machine,memory,live)=Bind([0x80000035,(uint)selector,0x40000000,0x80000034],host);
            live.Write(0x9c,unchecked((uint)owner)); memory.Write32(0x3000,unchecked((uint)test.GetProperty("argument").GetInt32()));
            var error=Record.Exception(()=>machine.ExecuteNativeInstruction(live));
            if(test.TryGetProperty("expected_exception",out _)) Assert.IsType<OverflowException>(error);
            else {
                Assert.Null(error);
                int expected=test.GetProperty("expected_return").GetInt32();
                Assert.Equal(expected,unchecked((int)live.Read(0x48)));
                if(selector==4) Assert.Equal(expected,machine.GetVar(0));
            }
            VerifyImage(selected,before,test,"expected_writes","expected_sha256");
            if(replacement is not null) {
                VerifyImage(replacement,replacementBefore!,test,"replacement_expected_writes","replacement_expected_sha256");
                Assert.Same(replacement,table[owner]);
            }
            Assert.Equal(test.GetProperty("expected_calls").EnumerateArray().Select(x=>x.GetString()),engine.Calls);
        }
        Assert.Equal(312,count);
    }

    [Theory]
    [InlineData(1u)] [InlineData(2u)] [InlineData(3u)] [InlineData(4u)] [InlineData(9u)]
    [InlineData(6u)] [InlineData(0x40000001u)]
    public void UnadmittedSelectorOrServicesRejectBeforePcContextRegistryOrCallbacks(uint selector)
    {
        var table=new FlyingRideIslandTable(); var engine=new Engine(table);
        var host=new FlyingRideRseTourAdapter(new FlyingRideTourScriptContext(new byte[0xcc]),table,engine);
        uint[] words=selector==2 || selector==6 || selector==0x40000001 ? [0x80000035,selector,0x80000034] : [0x80000035,selector,0,0x80000034];
        var (machine,memory,live)=Bind(words,host); byte[] before=(byte[])memory.Image.Clone();
        Assert.Throws<NotSupportedException>(()=>machine.ExecuteNativeInstruction(live));
        Assert.Equal(before,memory.Image); Assert.Empty(engine.Calls); Assert.Null(table[1]);
        Assert.Equal(0,machine.InstructionPointer);
    }

    [Theory]
    [InlineData(3)] [InlineData(4)] [InlineData(16)] [InlineData(17)]
    public void InvalidVariableRejectsBeforePublishingSuccessor(int selector)
    {
        var table=new FlyingRideIslandTable(); var engine=new Engine(table);
        var host=new FlyingRideRseTourAdapter(new FlyingRideTourScriptContext(new byte[0xcc]),table,engine,new[]{3,4});
        var (machine,memory,live)=Bind([0x80000035,(uint)selector,0x40ffffff,0x80000034],host);
        byte[] before=(byte[])memory.Image.Clone();
        Assert.Throws<NotSupportedException>(()=>machine.ExecuteNativeInstruction(live));
        Assert.Equal(before,memory.Image); Assert.Empty(engine.Calls);
    }

    [Fact]
    public void QueryReloadsVariablePointerAfterDestinationWriteAndFollowingNativeBranchUsesResult()
    {
        var table=new FlyingRideIslandTable(); table[1]=new();
        var host=new FlyingRideRseTourAdapter(new FlyingRideTourScriptContext(new byte[0xcc]),table,new Engine(table));
        var (machine,memory,initial)=Bind([0x80000035,16,0x40000000,0x80000021,0x20000008,0x80000003,0x40000001,99,0x80000006],host);
        initial.Write(0x9c,1); initial.Write(0x48,0);
        var live=new RseNativeInstructionContext(initial.Address,memory.Read32,(address,value)=> {
            memory.Write32(address,value);
            if(address==0x3000) { initial.Write(0x1c,0x4000); memory.Write32(0x4000,777); }
        },()=>throw new Exception("clock"));
        machine.ExecuteNativeInstruction(live);
        Assert.Equal(1u,memory.Read32(0x3000)); Assert.Equal(777u,live.Read(0x48));
        Assert.Equal(777,machine.GetVar(0));
        machine.ExecuteNativeInstruction(live); Assert.Equal(8u,live.Read(0x3c));
        Assert.Equal(0,machine.GetVar(1));
    }

    [Theory]
    [InlineData(0,9u)] [InlineData(1,5u)]
    public void NativeQueryDrivesTakenAndUntakenBranchInsteadOfStaleCondition(int completion,uint nextPc)
    {
        var table=new FlyingRideIslandTable(); table[1]=new();
        BinaryPrimitives.WriteInt32LittleEndian(table[1]!.Image.Slice(0x3c,4),completion);
        var host=new FlyingRideRseTourAdapter(new FlyingRideTourScriptContext(new byte[0xcc]),table,new Engine(table));
        var (machine,memory,live)=Bind([0x80000035,10,0,0x80000020,0x20000009,0x80000003,0x40000000,99,0x80000006,0x80000006],host);
        live.Write(0x9c,1); live.Write(0x48,completion==0 ? 1u:0u);
        machine.ExecuteNativeInstruction(live); Assert.Equal((uint)completion,live.Read(0x48));
        machine.ExecuteNativeInstruction(live); Assert.Equal(nextPc,live.Read(0x3c));
    }

    [Fact]
    public void DeclaredConstructorWithKnownMissingLifecycleServiceRejectsBeforeEffects()
    {
        var table=new FlyingRideIslandTable(); var engine=new EngineBase(table); // inherited unimplemented NextRandom
        var host=new FlyingRideRseTourAdapter(new FlyingRideTourScriptContext(new byte[0xcc]),table,engine,new[]{1});
        var (machine,memory,live)=Bind([0x80000035,1,0,0x80000006],host);
        byte[] before=(byte[])memory.Image.Clone();
        Assert.Throws<NotSupportedException>(()=>machine.ExecuteNativeInstruction(live));
        Assert.Equal(before,memory.Image); Assert.Null(table[1]); Assert.Empty(engine.Calls);
    }

    [Fact]
    public void EngineFailureAfterAdmissionPreservesOriginalPartialEffectsWithoutRollback()
    {
        var table=new FlyingRideIslandTable(); var engine=new Engine(table);
        var failure=new InvalidOperationException("controlled model allocation failure");
        engine.Model = type => throw failure;
        var host=new FlyingRideRseTourAdapter(new FlyingRideTourScriptContext(new byte[0xcc]),table,engine,new[]{1});
        var (machine,memory,live)=Bind([0x80000035,1,0,0x80000006],host);
        live.Write(0x9c,77); live.Write(0x48,123);
        Assert.Same(failure,Assert.Throws<InvalidOperationException>(()=>machine.ExecuteNativeInstruction(live)));
        Assert.NotNull(table[1]); Assert.Equal(77u,live.Read(0x9c)); Assert.Equal(123u,live.Read(0x48));
        Assert.Equal(3u,live.Read(0x3c)); Assert.Equal(90,Read(table[1]!,0x13c));
    }

    [Fact]
    public void ImmutableWaterStartupExtendsOriginalAnimationPrefixThroughRealTourConstructor()
    {
        // Reuse the original-loader corpus bytes, not a rewritten startup program.
        string fixture=(string)typeof(RseNativeContextRegistryTests).GetField("Fixture",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static)!.GetRawConstantValue()!;
        using var input=new MemoryStream(Convert.FromBase64String(fixture));
        using var gzip=new System.IO.Compression.GZipStream(input,System.IO.Compression.CompressionMode.Decompress);
        using var evidence=System.Text.Json.JsonDocument.Parse(gzip);
        var row=evidence.RootElement.GetProperty("results").EnumerateArray().Single(r=>r.GetProperty("theme").GetString()=="water");
        string mainPath=row.GetProperty("main_path").GetString()!;
        var files=new Dictionary<string,byte[]> {
            [mainPath]=Convert.FromBase64String(row.GetProperty("main_base64").GetString()!),
            [row.GetProperty("event_path").GetString()!]=Convert.FromBase64String(row.GetProperty("event_base64").GetString()!) };
        Assert.Equal("5de4b7faf6252cca07c1a8f320b76b46021844d7c5fa9461c336bc98bda66573",Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(files[mainPath])).ToLowerInvariant());
        var memory=new FlyingRideScriptTickMemory(new byte[0xc00000]); uint heap=0x5000;
        var registry=new RseNativeContextRegistry(a=>memory.Image[a],(a,b)=>memory.Image[a]=b,
            size=> { uint p=heap; heap=(heap+size+15)&~15u; memory.Image.AsSpan((int)p,(int)size).Fill(0xa5); return p; },
            path=>files.GetValueOrDefault(path));
        memory.Write32(RseNativeContextRegistry.Gate,1); memory.Write32(RseNativeContextRegistry.Counter,0x123456);
        Assert.Equal(0x123456u,registry.Load(mainPath)); uint main=memory.Read32(RseNativeContextRegistry.Head);
        var table=new FlyingRideIslandTable(); var engine=new Engine(table);
        var host=new FlyingRideRseTourAdapter(new FlyingRideTourScriptContext(new byte[0xcc]),table,engine,new[]{1,2});
        var machine=new RseMachine(RseProgram.Decode(new RseFile(new MemoryStream(files[mainPath])),true,nativeTourMode:true),tourHost:host);
        memory.Write32(main+0x94,2); memory.Write32(main+0xb8,1);
        FlyingRideScriptTickCore.Tick(memory,(address,args)=> { Assert.Equal(0x6a73a0u,address); machine.ExecuteNativeInstruction(registry.CreateInstructionContext(main,()=>1000u,true)); });
        uint child=memory.Read32(RseNativeContextRegistry.Head);
        Assert.Equal(main,memory.Read32(child));
        memory.Write32(main+0xec,1); memory.Write32(child+0xb8,1);
        var companion=new RseMachine(RseProgram.Decode(new RseFile(new MemoryStream(files[row.GetProperty("event_path").GetString()!])),true));
        FlyingRideScriptTickCore.Tick(memory,(address,args)=> { Assert.Equal(0x6a73a0u,address); companion.ExecuteNativeInstruction(registry.CreateInstructionContext(child,()=>1000u,true)); });
        Assert.Equal(157u,registry.Resolve(0x123456,0)); Assert.Equal(31u,registry.Resolve(0x123456,10));
        memory.Write32(main+0xec,0); memory.Write32(child+0xec,1); memory.Write32(main+0x94,1);
        memory.Write32(main+0xc8,7); memory.Write32(0xa327a4+28,0x12345678);
        // Explicit construction registry fixture, not a proven shipped asset/type binding.
        memory.Write32(main+0xac,1170);
        memory.Write32(0x93ad04,0x3c23d70a); memory.Write32(0x93aa78,0x3f000000); memory.Write32(0x93abe8,0x3a83126f);
        uint now=1000; var words=new List<uint>(); int animations=0;
        var live=new RseNativeInstructionContext(main,memory.Read32,memory.Write32,()=>now,true) {
            AnimationHost=new Animation((c,model,id,section,flags,speed,channel)=> {
                animations++; Assert.Equal(0x12345678u,model); return 1000; // controlled duration only
            }) };
        void Tick() => FlyingRideScriptTickCore.Tick(memory,(address,args)=> {
            if(address==0x6a73a0) { words.Add(live.Read(0x3c)); machine.ExecuteNativeInstruction(live); }
            else if(address!=0x4e0a70) {
                Assert.Equal(0x6b5e60u,address); Assert.Equal(1u,args[0]); Assert.NotNull(table[1]);
                throw new NotSupportedException($"Unprovided scheduler boundary {address:x8}");
            }
            // 004e0a70 animation-maintenance fixture only, not a Godot/engine claim.
        },true);
        foreach(uint clock in new uint[]{1000,1699,1700,1700,2000,2000}) { now=clock; Tick(); }
        Assert.Equal(12u,live.Read(0x3c)); Assert.Equal(2,animations); Assert.Null(table[1]);
        Assert.Equal(0x80000035u,machine.Program.Source.Words[12]); Assert.Equal(1u,machine.Program.Source.Words[13]);
        Assert.Equal("Unprovided scheduler boundary 006b5e60",Assert.Throws<NotSupportedException>(Tick).Message);
        Assert.Equal(12u,words[^1]); Assert.Equal(15u,live.Read(0x3c));
        Assert.Equal(1u,live.Read(0x9c)); Assert.NotNull(table[1]);
        Assert.Equal(0x123456,Read(table[1]!,0x54));
        Assert.Equal(new FlyingRideVector(60000,900,60000),table[1]!.Position);
        // This is the next real engine requirement: do not install no-op resource/audio services.
        Assert.Throws<NotSupportedException>(()=>FlyingRideDomainCore.TickAll(table,engine));
    }

    [Fact]
    public void LiveMemorySliceAndDelegateViewsPreserveUnrelatedBytes()
    {
        byte[] bytes=Enumerable.Repeat((byte)0xa5,0x100).ToArray();
        var slice=new FlyingRideTourScriptContext(bytes.AsMemory(0x10,0xcc));
        slice.WriteInt32(0x48,123);
        Assert.Equal(123,BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(0x58,4)));
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(0xac,4),7);
        Assert.Equal(7,slice.ReadInt32(0x9c));
        Assert.Equal(0xa5,bytes[0]); Assert.Equal(0xa5,bytes[^1]);
        Assert.Throws<ArgumentException>(()=>new FlyingRideTourScriptContext(new byte[0xcb]));
        Assert.Throws<ArgumentNullException>(()=>new FlyingRideTourScriptContext((byte[])null!));
    }

    private sealed class Animation(Func<RseNativeInstructionContext,uint,int,int,uint,uint,uint,uint> request) : IRseNativeAnimationRuntimeHost
    {
        public void AdmitNativeAnimation(RseNativeInstructionContext context,RseOpcode opcode) { }
        public uint RequestNativeAnimation(RseNativeInstructionContext context,uint model,int id,int section,uint flags,uint speed,uint channel) => request(context,model,id,section,flags,speed,channel);
    }

    private static string RepoRoot()
    {
        var root=new DirectoryInfo(AppContext.BaseDirectory);
        while(root is not null && !Directory.Exists(Path.Combine(root.FullName,"OGData"))) root=root.Parent;
        return root?.FullName ?? throw new DirectoryNotFoundException("OpenTPI corpus root required");
    }
    private static void Apply(FlyingRideIslandState island,System.Text.Json.JsonElement writes)
    {
        foreach(var cell in writes.EnumerateArray()) BinaryPrimitives.WriteInt32LittleEndian(island.Image.Slice(cell[0].GetInt32(),4),cell[1].GetInt32());
    }
    private static FlyingRideIslandState Image(System.Text.Json.JsonElement definition)
    {
        var island=new FlyingRideIslandState(); int fill=definition.GetProperty("fill").GetInt32();
        for(int i=0;i<island.Image.Length;i++) island.Image[i]=unchecked((byte)(i*37+fill));
        Apply(island,definition.GetProperty("initial")); return island;
    }
    private static void VerifyImage(FlyingRideIslandState island,byte[] before,System.Text.Json.JsonElement test,string writes,string digest)
    {
        foreach(var cell in test.GetProperty(writes).EnumerateArray()) BinaryPrimitives.WriteInt32LittleEndian(before.AsSpan(cell[0].GetInt32(),4),cell[1].GetInt32());
        Assert.Equal(before,island.Image.ToArray());
        Assert.Equal(test.GetProperty(digest).GetString(),Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(island.Image)).ToLowerInvariant());
    }

    private static int Read(FlyingRideIslandState island,int offset) => BinaryPrimitives.ReadInt32LittleEndian(island.Image.Slice(offset,4));
    private static (RseMachine, FlyingRideScriptTickMemory, RseNativeInstructionContext) Bind(uint[] words, IRseTourRuntimeHost host)
    {
        var memory=new FlyingRideScriptTickMemory(new byte[0xc00000]);
        for(int i=0;i<words.Length;i++) memory.Write32(0x2000+(uint)i*4,words[i]);
        memory.Write32(0x1018,0x2000); memory.Write32(0x1050,(uint)words.Length);
        memory.Write32(0x101c,0x3000); memory.Write32(0x108c,4);
        return (new RseMachine(RseProgram.Decode(RseTestData.BuildFile(words,variableCount:4),true,nativeTourMode:true),tourHost:host),memory,
            new RseNativeInstructionContext(0x1000,memory.Read32,memory.Write32,()=>throw new Exception("unprovided clock"),true));
    }

    // Explicit controlled resource/model responses, not native engine allocation or Godot.
    private sealed class Engine(FlyingRideIslandTable table) : EngineBase(table)
    {
        private uint randomState = 123; // explicit controlled map seed
        public override int NextRandom() => FlyingRideRandomCore.Next(ref randomState);
    }

    private class EngineBase(FlyingRideIslandTable table) : FlyingRideTourScriptEnvironment(table)
    {
        public readonly List<string> Calls = new();
        public Func<int,int>? Part;
        public Func<int,FlyingRideTourPosition>? Position;
        public Func<int,int>? Angle;
        public Func<FlyingRideIslandState>? Allocate;
        public override int CreateResource(int template,FlyingRideVector position) { Calls.Add($"resource:{template}"); return 90; }
        public Func<ushort,int>? Model;
        public override int CreateModel(ushort type) { Calls.Add($"model:{type}"); return Model?.Invoke(type) ?? 80; }
        public override void ConfigureModel(int model,int a,int b,int c) => Calls.Add("configure");
        public Func<int,int,int,int>? Resolve;
        public override int FindModelPart(int model,int category,int ordinal) => Resolve?.Invoke(model,category,ordinal) ?? -1;
        public override void RemoveModelPart(int model,int part) => Calls.Add($"detach:{model}:{part}");
        public override void FreeIslandImage(FlyingRideIslandState image) => Calls.Add("free");
        public override void ReleaseResource(int handle) => Calls.Add($"release-resource:{handle}");
        public override void ReleaseModel(int handle) => Calls.Add($"release-model:{handle}");
        public override void ReleaseTail(int handle) => Calls.Add($"release-tail:{handle}");
        public override FlyingRideNavigationMap Map => new(0,300000,0,300000,100,100);
        public override int ResolveConstructionPart(int asset,int category,int ordinal) => Part?.Invoke(asset) ?? 17;
        public override FlyingRideTourPosition ReadConstructionPosition(int asset,int part) => Position?.Invoke(asset) ?? new(200.9f,3.9f,200.9f);
        public override int TruncateConstructionCoordinate(float value) => FlyingRideNumericCore.FtolLowEax(value);
        public override int ReadConstructionAngle(int asset) => Angle?.Invoke(asset) ?? 90;
        public override FlyingRideIslandState AllocateIslandImage() => Allocate?.Invoke() ?? new();
        public override int ReadSineTable(int index) => throw new NotSupportedException();
        public override int SqrtTruncated(int squared) => throw new NotSupportedException();
        public override int AtanScaledTruncated(int z,int x,uint scale) => throw new NotSupportedException();
        public override int GetDistanceCost(int x,int z) => throw new NotSupportedException();
        public override int ReadTerrainHeightTruncated(int x,int z) => throw new NotSupportedException();
        public override int ResolveResource(int type,int selector) => throw new NotSupportedException();
        public override int AdjustResource(int handle,int resource,int amount) => throw new NotSupportedException();
        public override int MoveResource(int handle,int x,int y,int z) => throw new NotSupportedException();
        public override void AttachModelPart(int model,int part,int payload) => Calls.Add($"attach:{model}:{part}:{payload}");
        public override int CreateController(int type,int x,int y,int z,int flags) => throw new NotSupportedException();
        public override void PlayModeSound(int x,int y,int z) => throw new NotSupportedException();
    }
}
