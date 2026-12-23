using OpenTP.Simulation.FlyingRides;
using Xunit;

namespace OpenTP.Files.Tests;

public sealed class RseNativeInstructionTests
{
    [Fact]
    public void Native_TRIGANIM_matches_original_instruction_image_and_boundaries()
    {
        // Controlled callback inputs; expected state and ordered engine boundaries
        // come from the SHA-pinned original Game.exe Unicorn differential oracle.
        const uint contextAddress = 0x1000, code = 0x2000, variables = 0x3000, model = 0x4000;
        var memory = new FlyingRideScriptTickMemory(new byte[0xc00000]);
        uint[] words = [0x80000010, 5, 0, 0x40000000, 0x80000034];
        for (int i = 0; i < words.Length; i++) memory.Write32(code + (uint)i * 4, words[i]);
        foreach (var cell in new (uint Address, uint Value)[]
        {
            (contextAddress + 0x08, 123), (contextAddress + 0x18, code),
            (contextAddress + 0x1c, variables), (contextAddress + 0x48, 0x34567),
            (contextAddress + 0x50, (uint)words.Length), (contextAddress + 0x8c, 4),
            (contextAddress + 0x94, 9), (contextAddress + 0x98, 9),
            (contextAddress + 0xc0, 50), (contextAddress + 0xc4, 0x12345678),
            (contextAddress + 0xc8, 7), (contextAddress + 0xb8, 1),
            (0xa327c0, model), (0xb8c5b8, 1), (0xb8c5c8, contextAddress),
        }) memory.Write32(cell.Address, cell.Value);
        memory.Write32(variables, 300);
        var trace = new List<string> { "instruction:0" };
        var host = new AnimationBoundary((context, resolved, id, section, flags, speed, channel) =>
        {
            trace.Add($"animation:{context.Read(0x3c)}:{resolved}:{id}:{section}:{flags}:{speed}:{channel}");
            return 1400;
        });
        var machine = new RseMachine(RseProgram.Decode(RseTestData.BuildFile(words, variableCount: 4), true));
        var context = new RseNativeInstructionContext(contextAddress, memory.Read32, memory.Write32, () =>
        {
            trace.Add("clock:1000");
            return 1000;
        }, true) { AnimationHost = host };

        machine.ExecuteNativeInstruction(context);

        Assert.Equal(new[]
        {
            "instruction:0", "animation:4:16384:5:0:0:1065353216:0", "clock:1000",
        }, trace);
        Assert.Equal(
            "00000000000000007b0000000000000000000000000000000020000000300000000000000000000000000000000000000000000000000000000000000400000000000000000000004c0400000000000005000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000004000000000000000900000009000000000000000000000034080000ffff00000000000000000000000000000100000000000000320000007856341207000000000000000000000000000000000000000000000000000000e8030000000000000000000000000000",
            Convert.ToHexString(memory.Image.AsSpan((int)contextAddress, 0xf4)).ToLowerInvariant());
        Assert.Equal("4c040000000000000000000000000000",
            Convert.ToHexString(memory.Image.AsSpan((int)variables, 16)).ToLowerInvariant());
        Assert.Equal(0x1000u, memory.Read32(0xb8c5c8));
    }

    [Theory]
    [InlineData(0x10000012u, 18u)]
    [InlineData(0x10ffffffu, 0xffffffu)]
    [InlineData(0xffffffffu, 777u)]
    [InlineData(0x80000000u, 777u)]
    public void Native_NAME_preserves_raw_pool_offset_not_string_index(uint operand, uint expected)
    {
        var memory = new FlyingRideScriptTickMemory(new byte[0xc00000]);
        uint[] words = [0x80000025, operand, 0x80000034];
        for (int i=0;i<words.Length;i++) memory.Write32(0x2000+(uint)i*4,words[i]);
        memory.Write32(0x1018,0x2000); memory.Write32(0x1050,3);
        memory.Write32(0x1074,777); memory.Write32(0x1048,123);
        var machine = new RseMachine(RseProgram.Decode(RseTestData.BuildFile(words),true));
        machine.ExecuteNativeInstruction(new RseNativeInstructionContext(0x1000,memory.Read32,memory.Write32,()=>throw new Exception("clock")));
        Assert.Equal(expected,memory.Read32(0x1074));
        Assert.Equal(123u,memory.Read32(0x1048));
        Assert.Equal(2u,memory.Read32(0x103c));
        Assert.Equal(1,machine.InstructionPointer);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Actual_tick_VM_NAME_SPAWNSOUND_and_explicit_companion_opportunity_use_original_bytes(bool animation)
    {
        string fixture = (string)typeof(RseNativeContextRegistryTests).GetField("Fixture",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static)!.GetRawConstantValue()!;
        using var stream = new MemoryStream(Convert.FromBase64String(fixture));
        using var gzip = new System.IO.Compression.GZipStream(stream,System.IO.Compression.CompressionMode.Decompress);
        using var evidence = System.Text.Json.JsonDocument.Parse(gzip);
        using var nativeStream=new MemoryStream(Convert.FromBase64String(OriginalInstructionGoldens));
        using var nativeGzip=new System.IO.Compression.GZipStream(nativeStream,System.IO.Compression.CompressionMode.Decompress);
        using var native=System.Text.Json.JsonDocument.Parse(nativeGzip);
        foreach (var row in evidence.RootElement.GetProperty("results").EnumerateArray())
        {
            var memory = new FlyingRideScriptTickMemory(new byte[0xc00000]);
            uint heap=0x5000;
            var files=new Dictionary<string,byte[]> {
                [row.GetProperty("main_path").GetString()!]=Convert.FromBase64String(row.GetProperty("main_base64").GetString()!),
                [row.GetProperty("event_path").GetString()!]=Convert.FromBase64String(row.GetProperty("event_base64").GetString()!) };
            var opens=new List<string>();
            var allocations=new List<(uint Address,uint Size)>();
            var allocationStates=new List<uint[]>();
            var trace=new List<uint[]>();
            var original=native.RootElement.GetProperty(animation ? "animation_connections" : "registry_connections").EnumerateArray().Single(x=>x.GetProperty("theme").GetString()==row.GetProperty("theme").GetString());
            void Snapshot(string phase,System.Text.Json.JsonElement? image=null)
            {
                var expected=image ?? original.GetProperty(phase);
                Assert.Equal(expected.GetProperty("globals").EnumerateArray().Select(x=>x.GetUInt32()),
                    new uint[]{0xb8c5b4,0xb8c5b8,0xb8c5bc,0xb8c5c0,0xb8c5c4,0xb8c5c8}.Select(memory.Read32));
                Assert.Equal(expected.GetProperty("blocks").GetArrayLength(),allocations.Count);
                for(int i=0;i<allocations.Count;i++)
                {
                    var block=expected.GetProperty("blocks")[i];
                    Assert.Equal(block[0].GetUInt32(),allocations[i].Address);
                    Assert.Equal(block[1].GetUInt32(),allocations[i].Size);
                    Assert.Equal(block[2].GetString(),Convert.ToHexString(memory.Image.AsSpan((int)allocations[i].Address,(int)allocations[i].Size)).ToLowerInvariant());
                    Assert.Equal(expected.GetProperty("allocation_states")[i].EnumerateArray().Select(x=>x.GetUInt32()),allocationStates[i]);
                }
                Assert.Equal(expected.GetProperty("opens").EnumerateArray().Select(x=>x.GetString()),opens);
                Assert.Equal(expected.GetProperty("events").EnumerateArray().Select(x=>string.Join(":",x.EnumerateArray().Select(v=>v.ToString()))),trace.Select(x=>string.Join(":",x)));
            }
            var registry=new RseNativeContextRegistry(a=>memory.Image[a],(a,b)=>memory.Image[a]=b,
                size=> {
                    uint p=heap; heap=(heap+size+15)&~15u;
                    allocations.Add((p,size)); allocationStates.Add([memory.Read32(0xb8c5c8),memory.Read32(0xb8c5c4),memory.Read32(0xb8c5c0)]);
                    memory.Image.AsSpan((int)p,(int)size).Fill(0xa5); return p;
                },
                path=> { opens.Add(path); return files.GetValueOrDefault(path); });
            memory.Write32(RseNativeContextRegistry.Gate,1); memory.Write32(RseNativeContextRegistry.Counter,0x123456);
            string mainPath=row.GetProperty("main_path").GetString()!;
            Assert.Equal(0x123456u,registry.Load(mainPath));
            uint main=memory.Read32(RseNativeContextRegistry.Head);
            var machine=new RseMachine(RseProgram.Decode(new RseFile(new MemoryStream(files[mainPath])),true));
            RseNativeInstructionContext Bind(uint address) => registry.CreateInstructionContext(address,()=>1000u,true);
            memory.Write32(main+0x94,2); memory.Write32(main+0xb8,1); // explicit opportunity/budget admission
            int instructions=0;
            FlyingRideScriptTickCore.Tick(memory,(address,args)=> {
                Assert.Equal(0x6a73a0u,address); trace.Add([main,memory.Read32(main+0x3c)]); instructions++; machine.ExecuteNativeInstruction(Bind(main));
            });
            Assert.Equal(2,instructions); Assert.Equal(4u,memory.Read32(main+0x3c));
            Assert.Equal(0u,memory.Read32(main+0x74));
            Assert.Equal(0x123457u,memory.Read32(main+0x14));
            Assert.Equal(new[]{mainPath,row.GetProperty("event_path").GetString()!},opens);
            Snapshot("first");
            uint child=memory.Read32(RseNativeContextRegistry.Head);
            Assert.Equal(main,memory.Read32(child)); Assert.Equal(0u,registry.Resolve(0x123456,10));
            var companion=new RseMachine(RseProgram.Decode(new RseFile(new MemoryStream(files[opens[1]])),true));
            // Explicitly admit the companion's first opportunity; do not run the old bounded interpreter.
            memory.Write32(main+0xec,1); memory.Write32(child+0xb8,1); trace.Clear();
            FlyingRideScriptTickCore.Tick(memory,(address,args)=> {
                Assert.Equal(0x6a73a0u,address); trace.Add([child,memory.Read32(child+0x3c)]); companion.ExecuteNativeInstruction(Bind(child));
            });
            Snapshot("companion");
            Assert.Equal(row.GetProperty("theme").GetString()=="science" ? RseOpcode.LOOPANIM:RseOpcode.WAITANIM,machine.Program.Instructions[2].Opcode);
            uint expected=row.GetProperty("theme").GetString()=="science" ? 0u:31u;
            Assert.Equal(expected,registry.Resolve(0x123456,10));
            Assert.Equal(expected==0 ? 0u:157u,registry.Resolve(0x123456,0));
            if(animation)
            {
                memory.Write32(main+0xec,0); memory.Write32(child+0xec,1); memory.Write32(main+0x94,1); memory.Write32(main+0xc8,7);
                memory.Write32(0xa327a4+28,0x12345678);
                memory.Write32(0x93ad04,0x3c23d70a); memory.Write32(0x93aa78,0x3f000000); memory.Write32(0x93abe8,0x3a83126f);
                uint now=1000;
                var animationHost=new AnimationBoundary((c,model,id,section,flags,speed,channel)=> {
                    trace.Add([0x4022a7,main,c.Read(0x3c),model,unchecked((uint)id),unchecked((uint)section),flags,speed,channel]);
                    return 1000;
                });
                var live=new RseNativeInstructionContext(main,memory.Read32,memory.Write32,()=> { trace.Add([0x40519b,now]); return now; },true) { AnimationHost=animationHost };
                uint[] opportunities=row.GetProperty("theme").GetString()=="science" ? [1000,1000,1000] : [1000,1699,1700,1700,2000,2000];
                int phase=0;
                foreach(uint clock in opportunities)
                {
                    now=clock; trace.Clear();
                    FlyingRideScriptTickCore.Tick(memory,(address,args)=> {
                        if(address==0x6a73a0) { trace.Add([main,memory.Read32(main+0x3c)]); machine.ExecuteNativeInstruction(live); }
                        else if(address==0x4e0a70) trace.Add([0x40299b,args[0],args[1]]);
                        else throw new Exception($"Unprovided {address:x8}");
                    },true);
                    // Reuse the full allocation/global/ordered-call comparator unchanged.
                    Snapshot("animation",original.GetProperty("animation")[phase++]);
                }
                Assert.Equal(original.GetProperty("next_word").GetUInt32(),memory.Read32(main+0x3c));
                Assert.Equal(original.GetProperty("last_word").GetUInt32(),trace[0][1]);
                if(row.GetProperty("theme").GetString()=="science") {
                    Assert.Equal(7u,memory.Read32(main+0x3c)); Assert.Equal(0,machine.GetVar(10));
                    // No invented external writer: TEST10/BZ remains a real supported loop.
                    continue;
                }
            }
            // Full original main continuation stays fail-closed at the next unsupported producer.
            var before=(byte[])memory.Image.Clone();
            Assert.Throws<NotSupportedException>(()=>machine.ExecuteNativeInstruction(Bind(main)));
            Assert.Equal(before,memory.Image);
        }
    }

    [Theory]
    [InlineData(37,1)]
    [InlineData(64,1)]
    [InlineData(53,2)]
    public void Native_host_fixed_arities_retain_high_bit_operands_and_reject_every_truncation(uint opcode,int arity)
    {
        uint[] words=opcode==53 ? [0x80000035,1,0x80000000,0x80000034] : [0x80000000|opcode,0xffffffff,0x80000034];
        var file=RseTestData.BuildFile(words);
        var program=RseProgram.Decode(file,true,nativeTourMode:true);
        Assert.Equal(new[]{0,arity+1},program.Instructions.Select(i=>i.WordOffset));
        Assert.Equal(arity,program.Instructions[0].Operands.Length);
        for(int n=1;n<=arity;n++)
            Assert.Throws<InvalidDataException>(()=>RseProgram.Decode(RseTestData.BuildFile(words[..n]),true,nativeTourMode:true));
    }

    [Theory]
    [InlineData(0u,1)]
    [InlineData(2u,1)]
    [InlineData(6u,1)]
    [InlineData(7u,1)]
    [InlineData(13u,1)]
    [InlineData(0x40000001u,1)]
    [InlineData(0x80000001u,1)]
    [InlineData(18u,2)]
    public void Native_TOUR_selector_is_exact_raw_word_not_a_scalar(uint selector,int arity)
    {
        uint[] words=arity==1 ? [0x80000035,selector,0x80000034] : [0x80000035,selector,0xffffffff,0x80000034];
        var program=RseProgram.Decode(RseTestData.BuildFile(words),true,nativeTourMode:true);
        Assert.Equal(arity,program.Instructions[0].Operands.Length);
        Assert.Equal(arity+1,program.Instructions[1].WordOffset);
    }

    [Theory]
    [InlineData(53u)]
    [InlineData(64u)]
    public void Native_missing_live_host_or_registry_rejects_before_effects(uint opcode)
    {
        var memory=new FlyingRideScriptTickMemory(new byte[0xc00000]);
        uint[] words=opcode==53 ? [0x80000035,1,0,0x80000034] : [0x80000040,0x10000012,0x80000034];
        for(int i=0;i<words.Length;i++) memory.Write32(0x2000+(uint)i*4,words[i]);
        memory.Write32(0x1018,0x2000); memory.Write32(0x1050,(uint)words.Length);
        var legacy=new LegacyTourBoundary();
        var machine=new RseMachine(RseProgram.Decode(RseTestData.BuildFile(words),true),tourHost:legacy);
        var before=(byte[])memory.Image.Clone();
        Assert.Throws<NotSupportedException>(()=>machine.ExecuteNativeInstruction(new RseNativeInstructionContext(0x1000,memory.Read32,memory.Write32,()=>throw new Exception("clock"))));
        Assert.Equal(before,memory.Image); Assert.Equal(0,machine.InstructionPointer);
        Assert.False(legacy.Called);
        machine.Advance(0,0); // rejection did not bind native mode
    }
    private sealed class LegacyTourBoundary : IRseTourRuntimeHost
    {
        public bool Called;
        public void ExecuteTour(RseTourOperands operands) => Called=true;
    }

    private sealed class OracleTourBoundary(Action<RseNativeInstructionContext,RseTourOperands> execute) : IRseNativeTourRuntimeHost
    {
        public void ExecuteTour(RseTourOperands operands) => throw new Exception("legacy host");
        public void AdmitNativeTour(RseNativeInstructionContext context,uint selector) { }
        public void ExecuteNativeTour(RseNativeInstructionContext context,RseTourOperands operands) => execute(context,operands);
    }

    private sealed class NativeTourBoundary(Action<RseNativeInstructionContext,RseTourOperands> execute) : IRseNativeTourRuntimeHost
    {
        public void ExecuteTour(RseTourOperands operands) => throw new Exception("Legacy snapshot must not be used");
        public void AdmitNativeTour(RseNativeInstructionContext context,uint selector) { Assert.Equal(1u,selector); }
        public void ExecuteNativeTour(RseNativeInstructionContext context,RseTourOperands operands) => execute(context,operands);
    }

    [Fact]
    public void Native_TOUR_explicit_boundary_sees_raw_lazy_signed_operands_and_preserves_live_callback_writes()
    {
        var memory=new FlyingRideScriptTickMemory(new byte[0xc00000]);
        uint[] words=[0x80000035,1,0xffffffff,0x80000035,1,0x40000000,0x80000034];
        for(int i=0;i<words.Length;i++) memory.Write32(0x2000+(uint)i*4,words[i]);
        memory.Write32(0x1018,0x2000); memory.Write32(0x1050,(uint)words.Length);
        memory.Write32(0x101c,0x3000); memory.Write32(0x108c,4); memory.Write32(0x3000,123);
        int calls=0;
        var host=new NativeTourBoundary((context,operands)=> {
            calls++;
            Assert.Equal(1u,operands.GetRawWord(0));
            Assert.Equal(calls==1 ? 3u:6u,memory.Read32(0x103c));
            Assert.Equal(calls==1 ? 0xffffffffu:0x40000000u,operands.GetRawWord(1));
            Assert.Equal(calls==1 ? -1:123,operands.Read(1));
            memory.Write32(0x101c,0x4000); memory.Write32(0x4000,777);
            if(calls==2) { Assert.Equal(777,operands.Read(1)); operands.Write(1,888); }
            operands.Result=-99;
            Assert.Equal(unchecked((uint)-99),memory.Read32(0x1048));
            memory.Write32(0x109c,17); // explicit constructor-boundary response, not a production constructor
            memory.Write32(0x10c4,909); memory.Write32(0x10c8,404);
            memory.Write32(0x1098,3);
        });
        var machine=new RseMachine(RseProgram.Decode(RseTestData.BuildFile(words,variableCount:4),true,nativeTourMode:true),tourHost:host);
        var binding=new RseNativeInstructionContext(0x1000,memory.Read32,memory.Write32,()=>throw new Exception("clock"));
        machine.ExecuteNativeInstruction(binding);
        Assert.Equal(17u,memory.Read32(0x109c)); Assert.Equal(909u,memory.Read32(0x10c4));
        Assert.Equal(404u,memory.Read32(0x10c8)); Assert.Equal(3u,memory.Read32(0x1098));
        memory.Write32(0x101c,0x3000);
        machine.ExecuteNativeInstruction(binding);
        Assert.Equal(888,machine.GetVar(0)); Assert.Equal(2,calls);
        Assert.Equal(-99,(int)typeof(RseMachine).GetField("_conditionResult",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)!.GetValue(machine)!);
    }

    [Fact]
    public void Native_GETTIME_publishes_live_result_after_clock_replaces_variable_storage()
    {
        var memory = new FlyingRideScriptTickMemory(new byte[0xc00000]);
        uint[] words = [0x80000007,0x40000000,0x80000034];
        for(int i=0;i<words.Length;i++) memory.Write32(0x2000+(uint)i*4,words[i]);
        memory.Write32(0x1018,0x2000); memory.Write32(0x101c,0x3000);
        memory.Write32(0x1050,3); memory.Write32(0x108c,4);
        var machine = new RseMachine(RseProgram.Decode(RseTestData.BuildFile(words,variableCount:4),true));
        machine.ExecuteNativeInstruction(new RseNativeInstructionContext(0x1000,memory.Read32,memory.Write32,()=> {
            Assert.Equal(2u,memory.Read32(0x103c));
            memory.Write32(0x101c,0x4000); memory.Write32(0x10c4,777);
            return 0x80000000;
        }));
        Assert.Equal(0x80000000u,memory.Read32(0x1048));
        Assert.Equal(0x80000000u,memory.Read32(0x4000));
        Assert.Equal(0u,memory.Read32(0x3000));
        Assert.Equal(777u,memory.Read32(0x10c4));
        Assert.Equal(int.MinValue,machine.GetVar(0));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Native_RAND_preserves_boundary_exception_without_fabricating_a_CPU_fault(bool faultBound)
    {
        var memory=new FlyingRideScriptTickMemory(new byte[0xc00000]);
        uint[] words=[0x8000001c,0x40000000,faultBound ? 0xffffffffu:0u,0x80000034];
        for(int i=0;i<words.Length;i++) memory.Write32(0x2000+(uint)i*4,words[i]);
        memory.Write32(0x1018,0x2000); memory.Write32(0x101c,0x3000);
        memory.Write32(0x1050,4); memory.Write32(0x108c,4); memory.Write32(0x1048,77);
        var machine=new RseMachine(RseProgram.Decode(RseTestData.BuildFile(words,variableCount:4),true));
        var boundaryError=new DivideByZeroException("injected engine boundary failure, not IDIV");
        var context=new RseNativeInstructionContext(0x1000,memory.Read32,memory.Write32,()=>throw new Exception("clock")) {
            NextRandom=()=>throw boundaryError
        };
        Assert.Same(boundaryError,Assert.Throws<DivideByZeroException>(()=>machine.ExecuteNativeInstruction(context)));
        Assert.Equal(77u,memory.Read32(0x1048));
        Assert.Equal(0u,memory.Read32(0x3000));
        Assert.Equal(3u,memory.Read32(0x103c));
    }

    [Fact]
    public void Native_RAND_without_explicit_shared_boundary_rejects_before_effects_even_with_legacy_services()
    {
        var memory=new FlyingRideScriptTickMemory(new byte[0xc00000]);
        uint[] words=[0x8000001c,0xffffffff,0,0x80000034];
        for(int i=0;i<words.Length;i++) memory.Write32(0x2000+(uint)i*4,words[i]);
        memory.Write32(0x1018,0x2000); memory.Write32(0x1050,4);
        var machine=new RseMachine(RseProgram.Decode(RseTestData.BuildFile(words),true),nativeServices:new RseNativeClockRandomCore(()=>throw new Exception("clock"),()=>throw new Exception("not the context boundary")));
        var before=(byte[])memory.Image.Clone();
        Assert.Throws<NotSupportedException>(()=>machine.ExecuteNativeInstruction(new RseNativeInstructionContext(0x1000,memory.Read32,memory.Write32,()=>throw new Exception("clock"))));
        Assert.Equal(before,memory.Image);
        Assert.Equal(0,machine.InstructionPointer);
    }

    [Fact]
    public void Native_ADD_uses_signed_low16_and_publishes_destination_to_flags()
    {
        var memory = new FlyingRideScriptTickMemory(new byte[0xc00000]);
        uint[] words = [0x8000002f, 0x40000000, 0xffffffff, 0x80000034];
        for (int i=0;i<words.Length;i++) memory.Write32(0x2000+(uint)i*4,words[i]);
        memory.Write32(0x1018,0x2000); memory.Write32(0x101c,0x3000);
        memory.Write32(0x1050,4); memory.Write32(0x108c,4); memory.Write32(0x3000,300);
        var machine = new RseMachine(RseProgram.Decode(RseTestData.BuildFile(words,variableCount:4),true));
        machine.ExecuteNativeInstruction(new RseNativeInstructionContext(0x1000,memory.Read32,memory.Write32,()=>throw new Exception("Unexpected clock")));
        Assert.Equal(299u,memory.Read32(0x3000));
        Assert.Equal(299u,memory.Read32(0x1048));
        Assert.Equal(1,machine.InstructionPointer);
        Assert.Equal(299,(int)typeof(RseMachine).GetField("_conditionResult",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.GetValue(machine)!);
    }

    [Fact]
    public void Callback_VM_variable_access_uses_live_context_not_a_stale_array()
    {
        var memory = new FlyingRideScriptTickMemory(new byte[0xc00000]);
        const uint ctx = 0x1000, code = 0x2000, variables = 0x3000;
        uint[] words = [0x8000002c, 0x40000000, 0x80000034];
        for (int i = 0; i < words.Length; i++) memory.Write32(code+(uint)i*4, words[i]);
        foreach (var (offset,value) in new (uint,uint)[] { (0x18,code),(0x1c,variables),(0x50,3),(0x8c,4),(0xc0,50) }) memory.Write32(ctx+offset,value);
        memory.Write32(variables,300);
        var machine = new RseMachine(RseProgram.Decode(RseTestData.BuildFile(words,variableCount:4),true));
        var context = new RseNativeInstructionContext(ctx,memory.Read32,memory.Write32,() => {
            Assert.Equal(300,machine.GetVar(0));
            machine.SetVar(0,999);
            Assert.Equal(999u,memory.Read32(variables));
            memory.Write32(variables+4,777);
            Assert.Equal(777,machine.GetVar(1));
            memory.Write32(ctx+0x1c,0x4000);
            memory.Write32(0x4000,999);
            memory.Write32(0x4004,777);
            Assert.Equal(777,machine.GetVar(1));
            machine.SetVar(2,321);
            Assert.Equal(321u,memory.Read32(0x4008));
            Assert.Equal(0u,memory.Read32(variables+8));
            return 1000;
        },true);
        machine.ExecuteNativeInstruction(context);
        Assert.Equal(1300u,memory.Read32(ctx+0xa0));
        Assert.Equal(999,machine.GetVar(0));
        Assert.Equal(777,machine.GetVar(1));
    }

    [Fact]
    public void Actual_VM_WAIT_END_runs_through_raw_tick_three_opportunities_four_instructions()
    {
        var step = typeof(RseMachine).GetMethod("ExecuteNativeInstruction");
        Assert.NotNull(step);
        var memory = new FlyingRideScriptTickMemory(new byte[0xc00000]);
        const uint ctx = 0x1000, code = 0x2000;
        uint[] words = [0x8000002c, 300, 0x80000034];
        for (int i = 0; i < words.Length; i++) memory.Write32(code + (uint)i * 4, words[i]);
        foreach (var (address, value) in new (uint, uint)[] { (0xb8c5b8,1),(0xb8c5c8,ctx),(ctx+8,123),(ctx+0x18,code),(ctx+0x50,3),(ctx+0x94,2),(ctx+0xc0,50),(ctx+0xb8,1) }) memory.Write32(address,value);
        var machine = new RseMachine(RseProgram.Decode(RseTestData.BuildFile(words), nativeMode:true));
        uint now = 1000;
        int instructions = 0, clocks = 0, cleanups = 0;
        var type = typeof(RseMachine).Assembly.GetType("OpenTP.RseNativeInstructionContext");
        Assert.NotNull(type);
        var context = Activator.CreateInstance(type, ctx, (Func<uint,uint>)memory.Read32, (Action<uint,uint>)memory.Write32, (Func<uint>)(() => { clocks++; return now; }), true)!;
        foreach (var (clock, pc, budget, deadline) in new (uint,int,int,uint)[] { (1000,0,-1,1300),(1299,0,-1,1300),(1300,-10000,0,0) })
        {
            now = clock;
            FlyingRideScriptTickCore.Tick(memory, (address,args) => {
                if (address == 0x6a73a0) { instructions++; step.Invoke(machine,[context]); }
                else if (address == 0x6af510) { Assert.Equal(new uint[]{123,0},args); cleanups++; memory.Write32(0xb8c5c8,0); }
                else throw new InvalidOperationException($"Unadmitted {address:x8}");
            });
            Assert.Equal(pc, unchecked((int)memory.Read32(ctx+0x3c)));
            Assert.Equal(budget, unchecked((int)memory.Read32(ctx+0x98)));
            Assert.Equal(deadline, memory.Read32(ctx+0xa0));
            Assert.Equal(0u,memory.Read32(0xb8c5b4));
        }
        Assert.Equal(4,instructions);
        Assert.Equal(3,clocks);
        Assert.Equal(1,cleanups);
        Assert.False(machine.IsRunning);
        Assert.Equal(-10000,machine.InstructionPointer);
        Assert.Equal(0,machine.ElapsedMilliseconds);
    }

    [Fact]
    public void Native_mode_cannot_fall_back_to_legacy_Advance_after_binding()
    {
        var memory = new FlyingRideScriptTickMemory(new byte[0xc00000]);
        uint[] words=[0x80000006,0x80000034];
        memory.Write32(0x1018,0x2000); memory.Write32(0x1050,2);
        memory.Write32(0x2000,words[0]); memory.Write32(0x2004,words[1]);
        var machine=new RseMachine(RseProgram.Decode(RseTestData.BuildFile(words),true));
        machine.ExecuteNativeInstruction(new RseNativeInstructionContext(0x1000,memory.Read32,memory.Write32,()=>throw new InvalidOperationException()));
        Assert.Throws<InvalidOperationException>(()=>machine.Advance(1,1));
        Assert.Equal(0,machine.ElapsedMilliseconds);
        Assert.Equal(1u,memory.Read32(0x103c));
    }

    [Fact]
    public void Native_instruction_cannot_publish_an_unmapped_successor_before_rejecting()
    {
        var memory=new FlyingRideScriptTickMemory(new byte[0xc00000]);
        uint[] words=[0x80000006,123,0x80000034];
        memory.Write32(0x1018,0x2000); memory.Write32(0x1050,3); memory.Write32(0x1098,9);
        for(int i=0;i<words.Length;i++) memory.Write32(0x2000+(uint)i*4,words[i]);
        var machine=new RseMachine(RseProgram.Decode(RseTestData.BuildFile(words),true));
        var before=(byte[])memory.Image.Clone();
        Assert.Throws<NotSupportedException>(()=>machine.ExecuteNativeInstruction(new RseNativeInstructionContext(0x1000,memory.Read32,memory.Write32,()=>0,true)));
        Assert.Equal(before,memory.Image);
    }

    [Fact]
    public void Every_unadmitted_opcode_throws_before_any_context_global_clock_or_RNG_effect()
    {
        var memory=new FlyingRideScriptTickMemory(new byte[0xc00000]);
        for(uint opcode=0;opcode<=105;opcode++)
        {
            if(opcode is 1 or 2 or 3 or 5 or 6 or 7 or 28 or 37 or 64 or 95 or 96 or 31 or 32 or 33 or 34 or 35 or 38 or 39 or 44 or 45 or 47 or 49 or 50 or 52) continue;
            uint[] words=[0x80000000|opcode,0,0,0,0,0x80000034];
            Array.Clear(memory.Image);
            memory.Write32(0x1018,0x2000);memory.Write32(0x1050,(uint)words.Length);memory.Write32(0x1098,9);memory.Write32(0xb8c5b4,7);
            for(int i=0;i<words.Length;i++) memory.Write32(0x2000+(uint)i*4,words[i]);
            var before=memory.Image.AsSpan(0x1000,0xf4).ToArray();
            var machine=new RseMachine(RseProgram.Decode(RseTestData.BuildFile(words),true),nativeServices:new RseNativeClockRandomCore(()=>throw new Exception("clock"),()=>throw new Exception("RNG")));
            Assert.Throws<NotSupportedException>(()=>machine.ExecuteNativeInstruction(new RseNativeInstructionContext(0x1000,memory.Read32,memory.Write32,()=>throw new Exception("clock"),true)));
            Assert.Equal(before,memory.Image.AsSpan(0x1000,0xf4).ToArray());
            Assert.Equal(7u,memory.Read32(0xb8c5b4));
            Assert.Equal(0,machine.InstructionPointer);
        }
    }

    [Theory]
    [InlineData("operand-pc")]
    [InlineData("negative-pc")]
    [InlineData("past-end-pc")]
    [InlineData("near-zero-factor")]
    [InlineData("conversion-overflow")]
    [InlineData("missing-PC53")]
    [InlineData("invalid-variable")]
    [InlineData("wrong-code")]
    [InlineData("wrong-count")]
    [InlineData("wrong-high-byte")]
    public void Unadmitted_PC_image_and_numeric_domains_fail_before_effects(string kind)
    {
        var memory=new FlyingRideScriptTickMemory(new byte[0xc00000]);
        uint[] words=[kind=="wrong-high-byte" ? 0x8100002cu:0x8000002cu,kind is "invalid-variable" or "conversion-overflow" ? 0x40000000u:300u,0x80000034];
        foreach(var (offset,value) in new (uint,uint)[] { (0x18,0x2000),(0x1c,0x3000),(0x50,3),(0xc0,50),(0x8c,4),(0x98,9) }) memory.Write32(0x1000+offset,value);
        for(int i=0;i<words.Length;i++) memory.Write32(0x2000+(uint)i*4,words[i]);
        if(kind=="operand-pc") memory.Write32(0x103c,1);
        if(kind=="negative-pc") memory.Write32(0x103c,unchecked((uint)-10000));
        if(kind=="past-end-pc") memory.Write32(0x103c,3);
        if(kind=="near-zero-factor") memory.Write32(0x10c0,unchecked((uint)-50));
        if(kind=="conversion-overflow") {memory.Write32(0x10c0,unchecked((uint)-49));memory.Write32(0x3000,int.MaxValue);}
        if(kind=="invalid-variable") memory.Write32(0x108c,0);
        if(kind=="wrong-code") memory.Write32(0x2004,301);
        if(kind=="wrong-count") memory.Write32(0x1050,2);
        var before=memory.Image.AsSpan(0x1000,0xf4).ToArray();
        var machine=new RseMachine(RseProgram.Decode(RseTestData.BuildFile(words),true));
        Assert.Throws<NotSupportedException>(()=>machine.ExecuteNativeInstruction(new RseNativeInstructionContext(0x1000,memory.Read32,memory.Write32,()=>throw new Exception("clock"),kind!="missing-PC53")));
        Assert.Equal(before,memory.Image.AsSpan(0x1000,0xf4).ToArray());
    }

    [Fact]
    public void Native_fixed_arity_is_opt_in_and_retains_full_width_WAIT_operands()
    {
        uint[] words=[0x8000002c,0xffffffff,0x8000002d,0x80000000,0x80000034];
        var file=RseTestData.BuildFile(words);
        var native=RseProgram.Decode(file,true);
        var legacy=RseProgram.Decode(file);
        Assert.Equal(new[]{0,2,4},native.Instructions.Select(i=>i.WordOffset));
        Assert.Single(native.Instructions[0].Operands);
        Assert.Single(native.Instructions[1].Operands);
        Assert.Empty(legacy.Instructions[0].Operands);
        Assert.Equal(new[]{0,1,2,3,4},legacy.Instructions.Select(i=>i.WordOffset));
        Assert.Throws<InvalidDataException>(()=>RseProgram.Decode(RseTestData.BuildFile([0x8000002c]),true));
        Assert.Empty(RseProgram.Decode(RseTestData.BuildFile([0x8000002c])).Instructions[0].Operands);
    }

    [Theory]
    [InlineData(17,2)]
    [InlineData(18,2)]
    [InlineData(3,2)]
    [InlineData(38,1)]
    [InlineData(39,2)]
    [InlineData(31,1)]
    [InlineData(32,1)]
    [InlineData(33,1)]
    [InlineData(34,1)]
    [InlineData(35,1)]
    [InlineData(47,2)]
    [InlineData(5,3)]
    [InlineData(49,3)]
    [InlineData(50,3)]
    public void Native_arithmetic_fixed_arity_retains_high_bits_and_rejects_every_truncation(uint opcode,int arity)
    {
        uint[] words = Enumerable.Repeat(0xffffffffu,arity+2).ToArray();
        words[0]=0x80000000u|opcode; words[^1]=0x80000034;
        var file=RseTestData.BuildFile(words);
        var native=RseProgram.Decode(file,true);
        Assert.Equal(new[]{0,arity+1},native.Instructions.Select(i=>i.WordOffset));
        Assert.Equal(arity,native.Instructions[0].Operands.Length);
        Assert.Empty(RseProgram.Decode(file).Instructions[0].Operands);
        for(int length=1;length<=arity;length++)
            Assert.Throws<InvalidDataException>(()=>RseProgram.Decode(RseTestData.BuildFile(words[..length]),true));
    }

    [Theory]
    [InlineData(47,2)]
    [InlineData(5,3)]
    [InlineData(49,3)]
    [InlineData(50,3)]
    public void Native_arithmetic_invalid_consumed_variables_reject_before_effects(uint opcode,int arity)
    {
        for(int invalid=1;invalid<=arity;invalid++)
        {
            var memory=new FlyingRideScriptTickMemory(new byte[0xc00000]);
            uint[] words = Enumerable.Repeat(0x40000000u,arity+2).ToArray();
            words[0]=0x80000000u|opcode; words[^1]=0x80000034; words[invalid]=0x40ffffff;
            for(int i=0;i<words.Length;i++) memory.Write32(0x2000+(uint)i*4,words[i]);
            memory.Write32(0x1018,0x2000);memory.Write32(0x101c,0x3000);
            memory.Write32(0x1050,(uint)words.Length);memory.Write32(0x108c,4);
            memory.Write32(0x1048,17);memory.Write32(0xb8c5b4,7);
            var machine=new RseMachine(RseProgram.Decode(RseTestData.BuildFile(words,variableCount:4),true));
            var before=(byte[])memory.Image.Clone();
            Assert.Throws<NotSupportedException>(()=>machine.ExecuteNativeInstruction(new RseNativeInstructionContext(0x1000,memory.Read32,memory.Write32,()=>throw new Exception("Clock"))));
            Assert.Equal(before,memory.Image);
            Assert.Equal(0,machine.InstructionPointer);
            machine.Advance(0,0); // Rejection did not bind or poison the legacy machine.
        }
    }

    [Theory]
    // ADD 006a907f, SUB 006a751c, DIV 006a91a7, MOD 006a926f: literals are sign-extended
    // (006ad3a1), a division by zero gives zero, and the result is published.
    [InlineData(47,299)]
    [InlineData(5,301)]
    [InlineData(49,0)]
    [InlineData(50,0)]
    public void Legacy_arithmetic_follows_the_original_handlers(uint opcode,int expected)
    {
        uint[] words=opcode==47 ? [0x80000000u|opcode,0x40000000,0xffff,0x80000034]
            : [0x80000000u|opcode,0x40000000,300,opcode==5?0xffffu:0,0x80000034];
        var machine=new RseMachine(RseProgram.Decode(RseTestData.BuildFile(words,variableCount:4)));
        machine.SetVar(0,300);
        machine.Advance(0,1);
        Assert.Equal(expected,machine.GetVar(0));
        Assert.Equal(expected,(int)typeof(RseMachine).GetField("_conditionResult",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.GetValue(machine)!);
    }

    [Theory]
    [InlineData(31,0)]
    [InlineData(32,0)]
    [InlineData(33,1)]
    [InlineData(34,-1)]
    [InlineData(35,1)]
    public void Taken_tag20_targets_require_exact_mapped_word_boundaries_before_effects(uint opcode,int condition)
    {
        foreach(uint raw in new uint[]{0x20000001,0x20000004,0x20ffffff,0x20010003})
        {
            var memory=new FlyingRideScriptTickMemory(new byte[0xc00000]);
            uint[] words=[0x80000000|opcode,raw,0x80000006,0x80000034];
            for(int i=0;i<words.Length;i++) memory.Write32(0x2000+(uint)i*4,words[i]);
            memory.Write32(0x1018,0x2000);memory.Write32(0x1050,4);
            memory.Write32(0x1048,unchecked((uint)condition));memory.Write32(0x1098,9);
            var machine=new RseMachine(RseProgram.Decode(RseTestData.BuildFile(words),true));
            var before=(byte[])memory.Image.Clone();
            Assert.Throws<NotSupportedException>(()=>machine.ExecuteNativeInstruction(new RseNativeInstructionContext(0x1000,memory.Read32,memory.Write32,()=>throw new Exception("clock"))));
            Assert.Equal(before,memory.Image);
            machine.Advance(0,0); // No binding on rejected address.
        }
    }

    [Theory]
    [InlineData(32,1)]
    [InlineData(33,0)]
    [InlineData(34,0)]
    [InlineData(35,-1)]
    public void Untaken_branch_fetches_and_skips_even_an_unmapped_tag20_operand(uint opcode,int condition)
    {
        var memory=new FlyingRideScriptTickMemory(new byte[0xc00000]);
        uint[] words=[0x80000000|opcode,0x20ffffff,0x80000034];
        for(int i=0;i<words.Length;i++) memory.Write32(0x2000+(uint)i*4,words[i]);
        memory.Write32(0x1018,0x2000);memory.Write32(0x1050,3);memory.Write32(0x1048,unchecked((uint)condition));
        var machine=new RseMachine(RseProgram.Decode(RseTestData.BuildFile(words),true));
        machine.ExecuteNativeInstruction(new RseNativeInstructionContext(0x1000,memory.Read32,memory.Write32,()=>throw new Exception("clock")));
        Assert.Equal(2u,memory.Read32(0x103c));
        Assert.Equal(unchecked((uint)condition),memory.Read32(0x1048));
        Assert.Equal(1,machine.InstructionPointer);
    }

    [Theory]
    [InlineData(3,0xffffffff,0x40ffffff)]
    [InlineData(3,0x40ffffff,1)]
    [InlineData(3,0x40000000,0x40ffffff)]
    [InlineData(38,0x40ffffff,0)]
    [InlineData(39,0x40ffffff,1)]
    [InlineData(39,0xffffffff,0x40ffffff)]
    public void Producer_unadmitted_destinations_or_consumed_variables_reject_before_effects(uint opcode,uint first,uint second)
    {
        var memory=new FlyingRideScriptTickMemory(new byte[0xc00000]);
        uint[] words=opcode==38 ? [0x80000000|opcode,first,0x80000034] : [0x80000000|opcode,first,second,0x80000034];
        for(int i=0;i<words.Length;i++) memory.Write32(0x2000+(uint)i*4,words[i]);
        memory.Write32(0x1018,0x2000);memory.Write32(0x101c,0x3000);memory.Write32(0x108c,4);memory.Write32(0x1050,(uint)words.Length);
        var machine=new RseMachine(RseProgram.Decode(RseTestData.BuildFile(words,variableCount:4),true));
        var before=(byte[])memory.Image.Clone();
        Assert.Throws<NotSupportedException>(()=>machine.ExecuteNativeInstruction(new RseNativeInstructionContext(0x1000,memory.Read32,memory.Write32,()=>throw new Exception("clock"))));
        Assert.Equal(before,memory.Image);
        machine.Advance(0,0);
    }

    [Theory]
    [InlineData(17u)]
    [InlineData(18u)]
    public void Native_animation_admission_is_explicit_passive_and_fail_closed(uint opcode)
    {
        foreach(string domain in new[]{"missing-host","missing-pc53","bad-first","bad-second","pending-bad-variable","host-reject"})
        {
            var memory=new FlyingRideScriptTickMemory(new byte[0xc00000]);
            uint[] words=[0x80000000|opcode,domain=="bad-first" ? 0x40ffffffu:0u,domain is "bad-second" or "pending-bad-variable" ? 0x40ffffffu:0u,0x80000034];
            for(int i=0;i<words.Length;i++) memory.Write32(0x2000+(uint)i*4,words[i]);
            memory.Write32(0x1018,0x2000);memory.Write32(0x101c,0x3000);memory.Write32(0x1050,4);memory.Write32(0x108c,4);memory.Write32(0x10c0,50);
            if(domain=="pending-bad-variable") memory.Write32(0x10a0,2000);
            var machine=new RseMachine(RseProgram.Decode(RseTestData.BuildFile(words),true));
            IRseNativeAnimationRuntimeHost host=domain=="host-reject" ? new RejectAnimationBoundary() : new AnimationBoundary((_,_,_,_,_,_,_)=>throw new Exception("request before admission"));
            var context=new RseNativeInstructionContext(0x1000,memory.Read32,memory.Write32,()=>throw new Exception("clock before admission"),domain!="missing-pc53") {
                AnimationHost=domain=="missing-host" ? null:host
            };
            var before=(byte[])memory.Image.Clone();
            Assert.Throws<NotSupportedException>(()=>machine.ExecuteNativeInstruction(context));
            Assert.Equal(before,memory.Image);Assert.Equal(0,machine.InstructionPointer);
            machine.Advance(0,0); // rejected execution did not bind or poison the machine
        }
    }
    private sealed class RejectAnimationBoundary : IRseNativeAnimationRuntimeHost
    {
        public void AdmitNativeAnimation(RseNativeInstructionContext context,RseOpcode opcode)=>throw new NotSupportedException("unprovided engine");
        public uint RequestNativeAnimation(RseNativeInstructionContext context,uint model,int id,int section,uint flags,uint speed,uint channel)=>throw new Exception("request");
    }

    private sealed class AnimationBoundary(Func<RseNativeInstructionContext,uint,int,int,uint,uint,uint,uint> request) : IRseNativeAnimationRuntimeHost
    {
        public void AdmitNativeAnimation(RseNativeInstructionContext context,RseOpcode opcode) { }
        public uint RequestNativeAnimation(RseNativeInstructionContext context,uint model,int id,int section,uint flags,uint speed,uint channel)
            => request(context,model,id,section,flags,speed,channel);
    }

    public static IEnumerable<object[]> NativeRows()
    {
        using var input = new MemoryStream(Convert.FromBase64String(OriginalInstructionGoldens));
        using var gzip = new System.IO.Compression.GZipStream(input,System.IO.Compression.CompressionMode.Decompress);
        using var document = System.Text.Json.JsonDocument.Parse(gzip);
        Assert.Equal("6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7",document.RootElement.GetProperty("sha256").GetString());
        foreach (var item in document.RootElement.GetProperty("cases").EnumerateArray().Concat(document.RootElement.GetProperty("animation_cases").EnumerateArray()))
            yield return [item.GetProperty("name").GetString()!,item.GetRawText()];
    }

    [Theory]
    [MemberData(nameof(NativeRows))]
    public void Actual_VM_matches_complete_original_instruction_context_and_ordered_calls(string name,string json)
    {
        Assert.NotEmpty(name);
        using var document = System.Text.Json.JsonDocument.Parse(json);
        var item = document.RootElement;
        static uint Option(System.Text.Json.JsonElement element,string name,uint fallback) => element.TryGetProperty(name,out var value) ? unchecked((uint)value.GetInt64()) : fallback;
        var memory = new FlyingRideScriptTickMemory(new byte[0xc00000]);
        uint ctx=0x1000,variables=0x3000;
        const uint code=0x2000;
        uint[] words=item.GetProperty("words").EnumerateArray().Select(w=>w.GetUInt32()).ToArray();
        for (int i=0;i<words.Length;i++) memory.Write32(code+(uint)i*4,words[i]);
        foreach (var (address,value) in new (uint,uint)[] { (ctx+0x18,code),(ctx+0x1c,variables),(ctx+0x50,(uint)words.Length),(ctx+0x8c,4),(ctx+0x94,Option(item,"budget",9)),(ctx+0x98,9),(ctx+0xc0,Option(item,"control",50)),(ctx+0xa0,Option(item,"deadline",0)),(ctx+0xc4,0x12345678),(ctx+0x48,0x34567),(ctx+8,Option(item,"serial",123)),(ctx+0xb8,Option(item,"turbo",1)),(variables,300),(0xb8c5b8,1),(0xb8c5c8,ctx),(0xb8c5bc,Option(item,"counter",0)),(0xb8c5b4,Option(item,"global",0)) }) memory.Write32(address,value);
        var events=new List<string>();
        if(item.TryGetProperty("animation",out _)) {
            memory.Write32(0x93ad04,0x3c23d70a); memory.Write32(0x93aa78,0x3f000000); memory.Write32(0x93abe8,0x3a83126f);
        }
        var machine=new RseMachine(RseProgram.Decode(RseTestData.BuildFile(words,variableCount:4),true,nativeTourMode:true), nativeServices:new RseNativeClockRandomCore(()=>throw new InvalidOperationException("No duplicate clock"),()=>throw new InvalidOperationException("No invented RNG draw")));
        System.Text.Json.JsonElement currentTourSpec=default;
        if(item.TryGetProperty("native_host",out _))
            machine=new RseMachine(machine.Program,tourHost:new OracleTourBoundary((context,operands)=> {
                uint selector=operands.GetRawWord(0);
                uint address=selector==1 ? 0x4080a8u : selector==2 ? 0x40a3e4u : 0x40ceb9u;
                // Fixture engine boundaries only: original native handler supplies goldens.
                uint[] arguments=selector==1 ? [0,0x800,99] // admitted null asset-table entry, not the +c8 index
                    : selector==2 ? [context.Read(0x9c)] : [context.Read(0x9c),unchecked((uint)operands.Read(1))];
                if(selector==1) _=operands.Read(1); // scalar is evaluated before resolver, even if part fails
                events.Add("tour:"+address+":"+context.Read(0x3c)+":"+string.Join(":",arguments));
                if(currentTourSpec.TryGetProperty("tour_mutations",out var changes))
                    foreach(var change in changes.EnumerateObject()) context.Write(uint.Parse(change.Name),unchecked((uint)change.Value.GetInt64()));
                if(currentTourSpec.TryGetProperty("tour_variables",out var tourVariables))
                    foreach(var change in tourVariables.EnumerateObject()) context.Write32(context.Read(0x1c)+uint.Parse(change.Name)*4,unchecked((uint)change.Value.GetInt64()));
            }),nativeServices:new RseNativeClockRandomCore(()=>throw new Exception("clock"),()=>throw new Exception("RNG")));
        var firstMachine=machine;
        RseMachine? secondMachine=null;
        if(item.TryGetProperty("shared_contexts",out _))
        {
            memory.Image.AsSpan(0x1000,0xf4).CopyTo(memory.Image.AsSpan(0x1100,0xf4));
            memory.Write32(0x111c,0x3100);
            memory.Write32(0x1108,124);
            memory.Image.AsSpan(0x3000,16).CopyTo(memory.Image.AsSpan(0x3100,16));
            secondMachine=new RseMachine(machine.Program,nativeServices:new RseNativeClockRandomCore(()=>throw new Exception("duplicate clock"),()=>throw new Exception("duplicate RNG")));
        }
        uint rngState=Option(item,"seed",1);
        Func<RseNativeInstructionContext,uint,int,int,uint,uint,uint,uint> currentAnimation=null!;
        var sharedAnimationHost=new AnimationBoundary((c,model,id,section,flags,speed,channel)=>currentAnimation(c,model,id,section,flags,speed,channel));
        foreach (var row in item.GetProperty("rows").EnumerateArray())
        {
            events.Clear();
            var spec=row.GetProperty("input");
            currentTourSpec=spec;
            bool second=Option(spec,"context",0)==1;
            ctx=second ? 0x1100u:0x1000u;
            variables=second ? 0x3100u:0x3000u;
            machine=second ? secondMachine! : firstMachine;
            bool tick=item.TryGetProperty("tick",out var tickValue) && tickValue.GetBoolean();
            if(tick && secondMachine is not null) memory.Write32(0xb8c5c8,ctx);
            void Mutations(string field,bool variable)
            {
                if (!spec.TryGetProperty(field,out var mutations)) return;
                foreach(var mutation in mutations.EnumerateObject())
                    memory.Write32((variable ? memory.Read32(ctx+0x1c) : ctx)+uint.Parse(mutation.Name)*(variable ? 4u:1u),unchecked((uint)mutation.Value.GetInt64()));
            }
            if(!tick) { memory.Write32(ctx+0x98,Option(spec,"budget",9)); memory.Write32(0xb8c5b4,Option(spec,"global",Option(item,"global",0))); }
            Mutations("before",false);
            if (spec.TryGetProperty("variables",out var variableMutations))
                foreach(var mutation in variableMutations.EnumerateObject())
                    memory.Write32(variables+uint.Parse(mutation.Name)*4,unchecked((uint)mutation.Value.GetInt64()));
            if (spec.TryGetProperty("memory",out var memoryMutations))
                foreach(var mutation in memoryMutations.EnumerateObject())
                    memory.Write32(uint.Parse(mutation.Name),unchecked((uint)mutation.Value.GetInt64()));
            void MutateWords(string field) {
                if(spec.TryGetProperty(field,out var mutations))
                    foreach(var mutation in mutations.EnumerateObject())
                        memory.Write32(code+uint.Parse(mutation.Name)*4,mutation.Value.GetUInt32());
            }
            int Draw() {
                events.Add($"rng:{memory.Read32(ctx+0x3c)}:{rngState}");
                Mutations("rng_mutations",false);
                Mutations("rng_variables",true);
                MutateWords("rng_words");
                return FlyingRideRandomCore.Next(ref rngState);
            }
            currentAnimation=(c,model,id,section,flags,speed,channel)=> {
                events.Add($"animation:{c.Read(0x3c)}:{model}:{unchecked((uint)id)}:{unchecked((uint)section)}:{flags}:{speed}:{channel}");
                Mutations("animation_mutations",false); Mutations("animation_variables",true); MutateWords("animation_words");
                return Option(spec,"animation_return",1000);
            };
            var context=new RseNativeInstructionContext(ctx,memory.Read32,memory.Write32,()=> {
                events.Add($"clock:{spec.GetProperty("now").GetUInt32()}");
                Mutations("clock_mutations",false);
                Mutations("clock_variables",true);
                MutateWords("clock_words");
                return spec.GetProperty("now").GetUInt32();
            },true) {
                NextRandom=item.TryGetProperty("clock_rng",out _) ? Draw : null,
                AnimationHost=item.TryGetProperty("animation",out _) ? sharedAnimationHost : null
            };
            void Step() { events.Add($"instruction:{memory.Read32(ctx+0x3c)}"); machine.ExecuteNativeInstruction(context); }
            int watchdog=0;
            if(tick) FlyingRideScriptTickCore.Tick(memory,(address,args)=> {
                if(++watchdog>100) throw new InvalidOperationException("Acceptance watchdog failed; not a yield");
                if(address==0x6a73a0) Step();
                else if(address==0x6af510) { events.Add($"cleanup:{args[0]}:{args[1]}"); memory.Write32(0xb8c5c8,0); }
                else if(address==0x4e0a70 && item.TryGetProperty("animation",out _)) events.Add($"animation-speed:{args[0]}:{args[1]}");
                else throw new InvalidOperationException($"Unadmitted {address:x8}");
            },admitStartupPc53:item.TryGetProperty("animation",out _));
            else if (row.TryGetProperty("fault",out var fault) && fault.ValueKind != System.Text.Json.JsonValueKind.Null)
            {
                var exception=fault.GetUInt32()==0x6a8c93
                    ? (Exception)Assert.Throws<DivideByZeroException>(Step)
                    : Assert.Throws<OverflowException>(Step);
                Assert.Contains(fault.GetUInt32().ToString("x8"),exception.Message);
            }
            else Step();
            if(row.TryGetProperty("code_image",out var codeImage)) Assert.Equal(codeImage.GetString(),Convert.ToHexString(memory.Image.AsSpan((int)code,words.Length*4)).ToLowerInvariant());
            if(row.TryGetProperty("peer_context",out var peer))
            {
                Assert.Equal(peer.GetString(),Convert.ToHexString(memory.Image.AsSpan(second ? 0x1000:0x1100,0xf4)).ToLowerInvariant());
                Assert.Equal(row.GetProperty("peer_variables").GetString(),Convert.ToHexString(memory.Image.AsSpan(second ? 0x3000:0x3100,16)).ToLowerInvariant());
            }
            if(row.TryGetProperty("rng_state",out var state)) Assert.Equal(state.GetUInt32(),rngState);
            if(row.TryGetProperty("replacement_variables",out var replacement))
                Assert.Equal(replacement.GetString(),Convert.ToHexString(memory.Image.AsSpan(0x4000,16)).ToLowerInvariant());
            Assert.Equal(row.GetProperty("context").GetString(),Convert.ToHexString(memory.Image.AsSpan((int)ctx,0xf4)).ToLowerInvariant());
            Assert.Equal(row.GetProperty("variables").GetString(),Convert.ToHexString(memory.Image.AsSpan((int)variables,16)).ToLowerInvariant());
            Assert.Equal(row.GetProperty("global").GetUInt32(),memory.Read32(0xb8c5b4));
            Assert.Equal(row.GetProperty("counter").GetUInt32(),memory.Read32(0xb8c5bc));
            Assert.Equal(row.GetProperty("head").GetUInt32(),memory.Read32(0xb8c5c8));
            Assert.Equal(row.GetProperty("events").EnumerateArray().Select(e=>string.Join(":",e.EnumerateArray().Select(v=>v.ToString()))),events);
            Assert.Equal(0,machine.ElapsedMilliseconds);
            if(events.Any(e=>e.StartsWith("instruction:",StringComparison.Ordinal)))
            {
                int pc=unchecked((int)memory.Read32(ctx+0x3c));
                Assert.Equal(pc>=0,machine.IsRunning);
                Assert.Equal(pc<0 ? pc : pc==words.Length ? machine.Program.Instructions.Count : machine.Program.TryGetInstructionIndexForWordOffset(pc,out int index) ? index : throw new InvalidOperationException("PC boundary"),machine.InstructionPointer);
                var flags=(int)typeof(RseMachine).GetField("_conditionResult",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.GetValue(machine)!;
                Assert.Equal(unchecked((int)memory.Read32(ctx+0x48)),flags);
                Assert.Equal(flags==0,(bool)typeof(RseMachine).GetField("_flagZero",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.GetValue(machine)!);
                Assert.Equal(flags<0,(bool)typeof(RseMachine).GetField("_flagSign",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.GetValue(machine)!);
                var serviceContext=(RseNativeClockRandomContext)typeof(RseMachine).GetField("_nativeContext",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.GetValue(machine)!;
                Assert.Equal(flags,serviceContext.Result);
                Assert.Equal(unchecked((int)memory.Read32(ctx+0xc4)),serviceContext.Deadline);
                if(memory.Read32(ctx+0x8c)>0)
                    Assert.Equal(unchecked((int)memory.Read32(memory.Read32(ctx+0x1c))),machine.GetVar(0));
                else Assert.Throws<NotSupportedException>(()=>machine.GetVar(0));
            }
        }
    }

    // Generated ONLY by SHA-bound tools/rse_native_instruction_x86_oracle.py.
    // gzip JSON; compare decoded payload to freshly executed normal and -O reports.
    private const string OriginalInstructionGoldens = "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";
}
