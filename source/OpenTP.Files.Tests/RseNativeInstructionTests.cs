using OpenTP.Simulation.FlyingRides;
using Xunit;

namespace OpenTP.Files.Tests;

public sealed class RseNativeInstructionTests
{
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

    [Fact]
    public void Actual_tick_VM_NAME_SPAWNSOUND_and_explicit_companion_opportunity_use_original_bytes()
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
            var original=native.RootElement.GetProperty("registry_connections").EnumerateArray().Single(x=>x.GetProperty("theme").GetString()==row.GetProperty("theme").GetString());
            void Snapshot(string phase)
            {
                var expected=original.GetProperty(phase);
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
    [InlineData(47,65835)]
    [InlineData(5,-65235)]
    [InlineData(49,300)]
    [InlineData(50,300)]
    public void Legacy_arithmetic_values_and_nonpublication_are_unchanged(uint opcode,int expected)
    {
        uint[] words=opcode==47 ? [0x80000000u|opcode,0x40000000,0xffff,0x80000034]
            : [0x80000000u|opcode,0x40000000,300,opcode==5?0xffffu:0,0x80000034];
        var machine=new RseMachine(RseProgram.Decode(RseTestData.BuildFile(words,variableCount:4)));
        machine.SetVar(0,300);
        machine.Advance(0,1);
        Assert.Equal(expected,machine.GetVar(0));
        Assert.Equal(0,(int)typeof(RseMachine).GetField("_conditionResult",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.GetValue(machine)!);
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

    public static IEnumerable<object[]> NativeRows()
    {
        using var input = new MemoryStream(Convert.FromBase64String(OriginalInstructionGoldens));
        using var gzip = new System.IO.Compression.GZipStream(input,System.IO.Compression.CompressionMode.Decompress);
        using var document = System.Text.Json.JsonDocument.Parse(gzip);
        Assert.Equal("6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7",document.RootElement.GetProperty("sha256").GetString());
        foreach (var item in document.RootElement.GetProperty("cases").EnumerateArray())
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
            var context=new RseNativeInstructionContext(ctx,memory.Read32,memory.Write32,()=> {
                events.Add($"clock:{spec.GetProperty("now").GetUInt32()}");
                Mutations("clock_mutations",false);
                Mutations("clock_variables",true);
                MutateWords("clock_words");
                return spec.GetProperty("now").GetUInt32();
            },true) { NextRandom=item.TryGetProperty("clock_rng",out _) ? Draw : null };
            void Step() { events.Add($"instruction:{memory.Read32(ctx+0x3c)}"); machine.ExecuteNativeInstruction(context); }
            int watchdog=0;
            if(tick) FlyingRideScriptTickCore.Tick(memory,(address,args)=> {
                if(++watchdog>100) throw new InvalidOperationException("Acceptance watchdog failed; not a yield");
                if(address==0x6a73a0) Step();
                else if(address==0x6af510) { events.Add($"cleanup:{args[0]}:{args[1]}"); memory.Write32(0xb8c5c8,0); }
                else throw new InvalidOperationException($"Unadmitted {address:x8}");
            });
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
    private const string OriginalInstructionGoldens = "H4sIAAAAAAACA+3da3PjRp7n++d+FYx6bO0iccfuI6/dO+E4M+6Obs92nNjecPACVmmtkupQKru7J+a9H1AkRRIXCgQzkZl/fBUx4y5KggCQ+OCfv7zgP76ZzT48f5qHSfrhv80+pMt1qYooW5ereZGviiyO02W5Uqvq1WCVq7nKl1GilqlalkG6yIt5UC6KMF8uslWcLrIP375ub/n0pdxu7mlz//H+cf4wW90/f5m/LD+Vm//6cr/89b+uX54eZn/6Polm88fVrPr7m3I1+zz/MvvzT//y32f3j/+3XL5Urywfnpa/fjv7/PVl/nL/9Pj87WxTfrx/ftn8Y/ZcPlQ/U734uoXlQzl//Prlv88en2Z/vX9cPf3+PNt8fXy5/1zOnjazf3laPb3s9m05fy6fq33739U/ZrP/eP3/1cuP88+ve/zX7378efb8Mt+8zL6Uj6v7x4+z8v/7On+4f/nH6++//vDvT5vVcRvbr1DFWZxHaRF++/ZaFATf1n8gC4L9S//nbWvL+cPD+db+4+1/bffs6ffqmyp4+83Z7D+/vfijYVF8e/ryb/PN/Xzx8HrYpz9ffSuoXiqK4uTF/+z7V6LTHWoc1KZ6B7qP6f7xy9eX5t60HOrZbmxP1tPjS/n37e9+CGpf2SJ45yvc/zcKTHylWZycbdrMn3n/K679u2j/MRUHyVXbVef/jPanM8uTNIpVaOpwPnR+mD+Ey/pOXfrVjw9Pi/lD9XtB7SNVQVFuGq9/Kuer6sU4KNKz18vfyseX8w/39uv8X68f8gqqr69Gne3H9is4+/f/+fbyll4ZbGyjdp1Um/mm7X93XcaXr8GaIRcVaXXkVBIuYi7i7ou4zC6fZNkXcVi7anRexJHjN9LQ02uwuHG7XINuXYNRvxvpN6ev7K+m9gbEer58qZodwbVNBhVkURarPIz1thzO36btSfjlvUbBOR09GwW7j+6FZsFWnc3T2Ufn1qZCrUx57+haj49iZZRipfqx9BYo3867PSjzeMpQGmxx1OigXHG2XOEqtHsVNq4UfQVLQsXSXbEklCzkKx627ShZKFlIWLgKZZYsiprlQs2iKFomWLRkZeMnr+KySOGSooWixW7RwlUotmi5iwuKls6ipTo7FC3TS1qyrLiFy+V69wWXFC0ULbaKFq5CuUVLoihauouWRFG0TK5oWeR5ueVuMJcruKRo4SrkKqRoMVK0RGGWZpQtnWXL6/mhcJkcmWV+5R7WyKywXBNOU7iQtthMW7gK5aYt2ztzTuXSHbi8niBKF0qXK9EMgjygtUfpQulis3ThKpQ7JJeqpXtALgXL5AqWKL5x2vP+31BJwULBYq1g4SqUWrAwGvdCxcJg3AmWLCq7cdozWFKyULJYLlm4CuWu1ELI0l2yMBR3iiWLurFkicCSkoWSxXLJwlUotluImOVSxxA5ywSLlptXakngkqKFosVu0cJVKKpo2cx/nz19KTfbB4vF8Sz4+9UrzFl68NflWmNVvYsP94+lzsX3qRHM1wi3jnflOV2Cn9NFheBHrME16MU1OKw+2K95s762TIjDIi7SLCwS6gXqBW31Qka9QL1AvUC9wDXoZr2Q109hz3rh8FqcUy9QL5AvYBX1AvUC1+AU6oVra4Wz1TEoEygTbi8T8uiWRRYhijKBa5BrkGvQVJmghmQKaZJEKXUCRhEnYBRxAnEC16D0OiHendgBM0iLIFFFECvqBeoFbfVCQb1AvcA1yDXINehovRAMG954qBeiwvF6Yft5pWTwh6tVdcrgipKBa5BrkGvQgZLhn+XmafZcHVh1P32oigaL8yV7VwfX/1xjh24oFTBqBKOIQf02ylyRwNU3wtWnuPq8rhCmefXRBcjV58vV16s4//r4fP/xsVzNvpSPq/vHjwPqcxNJ3ttkpqzvYmpvs596pnqN2VK3FOwtu0vtYLhyz9HL1xWZ2q4WvaujNTWgmqCa4Hq8fD3m2sqK7U1+MV/+OtuUD0/z1YCqIgoC48u6fv76Mt+e1ZZlXdPtqqdxbbFU9fpqGDRWUVVFWn0jy2ovZ2H1ap4PWBtWRX27J1Wir3uydW3Y7pPUcZounKjOU9V6slxfZrYDqqRemUyksyZemT0c+LbQYRq53WG6DlZ525wn56/BgmvQlWsw1Fb1rO83zy+zt9rn+XH+5fnT08ugTMWZte2LohuA96ooVYS7EqW1kCpq2zbTmXrDovdnu1c7+H71UccJ6DoFLKw/SsWj4tueBlSk1hus763jR8UzaERr0ntB74gFvbHJgE3MkKU1xgxZAm2uQVfrg6sW9I5Y0Jt6wWi9wILe1AvUC9QLXIOO1gtXLegdsaA39QL5AlZRL1AvcA1OtV64tlZgQW/KBM1lAosJUyZwDXINcg26WSb0X9A7YkFvjCJOwCjqBOIErsGJ1QlXLegdsaA39YLReoHFhKkXuAa5BrkGXa0XgmHDG1nQG66McMViwpQMXINcg1yDjpQMtQW9E4vzJVnQG6OIQVnQmwW9rV99LOjtd4XAgt50AXL1uXz1DVzQO3EhyWNBb2oHFvQWqhcLelNNcD1Oa0Hvq6sKFvRmQW8W9Paps4bFhAV2mLKg9yglFNegvWtwhAW9B2QqLOjNgt4ESGYqHhb0ZnjKsalaXVebp4eZmu3O0qzXLNm4uHkESmMDzXdJ7iAS1VMS5XbdNt3oS7kmiU4ClHUCFARAAASMTkB4VRWQBFQBUyQggABH2xM6CVDWCaAKgAAIGJ+A9LoqIKYKgAAIkEmAsk4AVQAEkAWMT0ByVRigY1LqlMuArqEc5IGUAS4YoKwboDAAA6gDRjPg5X756+yv3/348+wPP/3QawRXaHD8et+R4+HJiKKbBplvD7/6qepEl2+vLb6uPpZbIkKWxDq9Xh3haH/Yh0fOvuly43gneSWJYoR3mxdcg1yDo12DoV/XYFgbqcssC+evQeK5967BqO0aDNy8AKPgus1cMefj3R0q549fv7SYEBluffzrH7//f3ZNkH//6fV/92yJxM21ON5tnaSJpRZLNPBHr2uxqEm0WPp2pCSOSN2xv9OtlpRnLZZLW1LMbr3t4xXJuJqpu+y1fZSR0mtC12Ds5zVYzx+4Bnu1fYxcg5HeRkHVBvjLv/74/R9m/3P+8Fz2G540/hradrsWZFTpoSOmhJjieL+CvhuyjCTSsSvn5sp4mhVxYL0cthX8vd3jf67ukUMTP277bt32fVvvk26U6YRzFBBuX4MUEG4UEL70HD6/zD9+rE7MlcMWAweexsmP9qqcXr5uFk9nU0Oey+ry2l4jmWMDNt9f3HLag8W0zScjWNkDb+lBoXzQ+aCP2zPIB50P+iS63/ig80H38oMe80Hngz6FD3rCB50P+hQ+6CkfdAkf9PpwljK/bQ/lfdAzpslyDXINWr0G8+E3m169RdWuv3z6XL7cL2dxNvtt/vC1nAWzzfz3WfD3XstfFsnl5xZp7FIKOs96y5OLGg8dqvdNX+hvOZ6Ueq/LLYNTajv07gOIWp4aVDsG1x8YFA3UwZZKctfzue5X/VjT6+xvbcovD/Nl+bn6i7/ccOTr+deH7TXz+PXhQaOkSoekCkmR9LI0SGpeUoWkFiXdthZ0YJomSZQAKqCefzXmOAGqaVDfm1YGqEZBzU//0A2gRmGW5oAKqPWvPADUkdv6tVMOqKO29QNNom5L1BRREZX0lPR06m1+Xe3+OCziIs3CgsY/stL4p/E/+ca/rnL1bSkKUgBkpWalZp20rLHa1RNaOv6rj2eSx0lGzYqs1KzUrJOWNXztU9BTsybVjwRRmjNIFVjpuKLjapKwKgnD/VWLpMorSVWrpIpBqkg6fJCqQlILkno93B9J3ZU0RNKxJQ2R1KKkEob7Ayr9UoDaYAVQbYAqYbg/oDrc1ic1Hb2tvz/lgGqlra9r/JTN4f6ISnqKqKSnzrT5xQz3R1Ya/8hK49+Zxr+uctX6cH9kpWZFVmpWJ2QVNdwfWalZkZWa1QlZJQ33B1Y6roCVjiursN6JGO9/12bpnV+Y3rVreqeYlgqnV3O6rn3B6bicej3oH05p9sNpGypwaodTCSP/UdXtIrWkSB27SC0pUm2qKmH4P6o63vTPUHXspn+Gqjab/roGVdmcAwCrJKqwSqLqVgQgZiIAvJIFwCtZgFtZgK7C1fpsAHileoVXqld3eBU1JQBeqV7hlerVHV4lzQtAV3q00JUeLeu6VheAhMkB1WG0gBoFfj1apXEUrcfhqanhsqYOppo29XDKG6ceU8cx1esZApjqvqkrTB3b1BWmWjVVwjQBaHWf1gW0jk3rAlqt0iphrgC0epAE5Ip0deQkYHfKodVWEqBr3JXNCQPYSsqKraSsDiYCYmYNYCzRAMYSDTgYDegqYa1PHcBY6liMpY51zFhR8wcwljoWY6ljHTNW0iQCiKWrC2Lp6nKD2DBLMxFTCbYH0ubq9nW/ZG0eScexeDxNiwJ2VF0Pp7xx6tF1LF39nlSArv48giAP0HVUXQ+nHF2t6SpiegHI+rOOCyXs2CVsSQlrGVkREw1AlrUIQbYzJzh8gaytnEDXeC2rUw5QljQWZUljXc4L5Ew+QFuCA7QlOHA5ONBV1tqfhoC21LZoS23rqrayJiSgLbUt2lLbuqqtqKkJYEvnGNjSOebUk2RehwtImKNwVxv48GbS7ht+PUam5Vi6jsbjkbQQO/pI2t0pr516iB2NWK8nKkCsX8QqiB2bWAWxtomVMFsBab3rCkPa0bvCkNautBKmLCCtZ7FBQE07dmwQUNPajg10DfCyOW8BaklooZaE1v34QMzkBcglR4BccgT3cwRdBa71GQyQS5ULuVS5bpMrahoD5FLlQi5VrtvkSprLgLj0miEuvWbOifvW/Bfx3IXj0bRQe/ymV9x2HdOlo/J6GlkGu2MWurtT3jWVDHbHYdfreQ6w6321e/agBtgdo9o9VLqwa49dCXMf0NfzhWooescuekuKXhf0lTAfAn0F9K2h7+h9a+hrPXLQNYTM5hwJ+CXxhV8SXz+jBzHzJmCYDAKGySD8zCB0FcLW51LAMNUwDFMN+8ewqPkVMEw1DMNUw/4xLGnOBQrTM4fC9My5P+vtmBuIeLBEWwxynCJ2/K5fs966juricTEiGHuvGxHcOPXYO669fj9xAnu9t1dh79j2Kux1wl4Rj6KAYPrhIHhgPxwEWyZYxDMqINj/BCIPIHjkBOL0lEOwvQRC13g0qw+vwGBSYAwmBfY3iZDzVAssJpLAYiIJfyMJXSWx/cddYDF1MRZTF/tpsaznYGAxdTEWUxf7abGoB2RAMV12UEyXnesU7/dhNn+4nz9X+6KlDu7MKUbCt/BL1cJ/LMtyzTPdxsWyccrBchwsZ5tPw51MXXIyClRLdVrUXgur11Tm2TPd6kfWfmxtR+erwPFu0QEEHk3gVbQ/5UX7W4DAmgWuztT848dyNVuVzy/3j/PtwQ2ZXhzUQltVBFGhEeHRffQRrDSLk7PvAZZpsMJlfacoGW2ANXQ0VtvIKwADMAADsFEBGzqEqa3/AMAADMAAbFTAYjV0DOYOq5gmJIABGIDZAiwcWIElUZpnQaFC/MIv/MIv0369nqvd8JLZpnx4mq9m/yw3T7rmg4em+k4X5fppUza5CfPtOxxGqUsdoh0727G7hns486UyNCDvHbVsfaElWmrS8svT/fZcnXmpZUxeGKaBHSpVGHdq87n8/LT5R/M3VRrlcfVylmU+MXt+qLWD7T7czgM2PhQlNgN1UfsOZS1QG4O6uFwvmIA62c9hCa5Z3z6Jeg6bTuyveR+0DAsMvBoBGLQO/ws8GufXF80EXA3jet2vUgXrxVWZwlWBK7iefx0GZoHraLg2Tjm4johr31GIQ3y1uWo9xrpbwCoK2LELWEUBa8/YvmtaDDHW5rL0GOtwSJBj7NghQY6x9kKCwCCyNtedB1mSWJAliXUlLDAZGFhfWB5sSQ3AltTAldTAZFFrfeV4sKWyBVsqWxewvWYZ+EFDDWwvDQ+2VLZgS2XrArbXrPM+BFvba79jLf1iWEu/mE1rldSZCW0LFiuvcG1fmFhRyILr8EJWgev4uIqbmQCuRLLg2iAGXC3gKnVmAsa6a2yIsWMbG2KsPWOlzkzAWIdDAhLY0UOCHGPthQQmB3HZnJkAsiSxIEsS60pYIHpmAtiSGoAtqYErqYHJotb6zASwpbIFWypbF7AVPzMBbKlswZbK1gVspc9MwFr6xbCWfjGb1t6JnZpw18brnV++3rUDe6dY2xthrxZ2XftC2FGFFTc/AWHdFrZE2LGFLRHWorBSJykALZPBgLaNG6C1Aq3UmQpA63hmkK2BduTMYHfKgdZOZmByZJfN6QpISzqLtKSzTmUHoucsIC4hAuISIjgVIpgsb61PXEBcalzEpcZ1RlzxsxcQlxoXcalxnRFX+hQGwKXDDHDpMLMNbnX5SJ3HUB1ai7FR4NczbBpH0XocnjIbLmsQwaxpZg+nvHHqYXYUZsVNZoBZ95ldwOzYzC5g1iazUmc0oK372q7QdmxtV2hrU1up0xrQ1oMIIUfbsSOEHG1tRggmB3/ZnNsAtyS2cEti616UIHqCA+ySKcAumYJ7mYLJQtf6LAfYpdqFXapdt9gVP9UBdql2YZdq1y12pc93QF160lCXnjQn1A2zNBM762F7cG3Ubl/3C9vmkXQcC5PMALcfuMdJZtkacG2AK2/+A+D682AHwB0b3BJw7YIrdiYE7vqzfA0PhRzZ3cMpx11b7oqdE4G7Pi3UiLsjBwxr6l27AYPJQWNWZ0cAL8ku8JLsOhw0yJ4nAcAkDgBM4uBw4mCy+LU/YwKAqYABmArYUYDlz50AYCpgAKYCdhRg8bMo8Je+N/yl782lR/a8DkaQOp3irjbU4o2p3Tf8el5Py7F0HY3HVS+Pphy96t2d8jzguT1W1BU3pwJ1vQt7UXf0sBd1raordWIF+PpV8ipK3rFLXkXJaxlfqbMrwNezvCGgl23svKEj6gHf0fIGk6PMbE6xQF/SXvQl7XU+dxA9zwKFCSBQmADC+QDCZBlsfbIFClMLozC1sNMKi59xgcLUwihMLey0wtKnXYAwnXIgTKecawi/ZQRin2ZxPMIWfY/f9ErgrmO6dFQeT4I7m42FxOYHBu9OeePUI/GYEoubkoHEfktcIvHYEpdI7IDEUqdpALKAkCInpBg7pMgDQLYKstSpG4Ds/SRmQB45q8jWgGw/qzA5js3mdA5EJj1GZNJjLzML0VM8kJnwApkJL7wML0yWy9anfSAzNTMyUzN7J7P4qSDITM2MzNTM3sksfXoIMNPxB8x0/Dk/Z+8YLoh9XEdbfnKc4Hb8rl9z9rqO6uJxUSfD8XV1cuPUw/GoHMt7jgccEyjD8cBAGY7tciz2AR+o7H2RrCiSxy6SFUWyCyqLffIHKvsfXeSoPHZ0kaOyC9GFyUFxVh8JAsskyrBMouxthCH7WSHwTJYBz2QZ3mYZJgtn+w8RgWeqZ3imevaSZ/lPF4Fnqmd4pnr2kmfxjx1BZ3oE0ZkeQcd13u/CbP5wP3+udkUnx++8Nq7HhV/QFjzKCT8Hhg99fxU/dfk523waTmc6OBse6wl6gWqpYYvaa2H1mso8e55e/cjaj63t6DxFeTnfPdoClEdDeRXtT3nR/haAsl6UqxM1//ixXM1W5fPL/eN8e2xD5kufnOjqWjz+o9Do8OhE+mhWGNWuaswybVa4rO8UhaQFs4YOAWsb2oVhGIZhGDa2YUPHSbV1NWAYhmEYho1tWKyGjvUsgkQV1QcWwzAMwzDMnmHhwDosidI8CwoVQhiEQRiEjUDYpnyuNrQblKJlSMrJSsjGulEX5fppUzapCfPtu6tSp4b6dexsx+4a7uyMc2VmBMqSEShIKVjKuNgPsA6uWRS6yPxZFDpoGXkSeDXIJGgdYRIwvg9dGd/nl67KlK4KXdEVXdF1yrr2HegyBFibSzaDLMiCLMg6gWzfOddDkLW5AjPIgizIgqwbOUFgUFmbCyqjLMqiLMo6kxeYzAysr4+MtmiLtmjrTHBgsqy1vtwx2qIt2qKtE9pes3rxoAEHtlcvRlu0RVu0dULbaxYjHqKt7cWIwRZswRZsrWKrpE5RaFscU3mla/simApd0XW4rgpdLegqbooCujr++CJ0HVNXha4WdZU6RQFknUX2MMoFZEdD9u2Ug6wNZKVOUQBZcgKQJSdwIycwOZbL5hQFlEVZlEVZZ/IC0VMU0JbgAG0JDpwJDkyWtdanKKAttS3aUts6oa34KQpoS22LttS2TmgrfYoC2FLagi2lrVVs78TOUbhr8/XOL2Dv2oW9g1iIHU5soykBsaMQK26iAsQSGUBsW2QAsXaIlTpbAWmZFoa0bdPCkNaOtFKnLCAtsQHSEhs4FBuYHOBlc94C1EIt1EKtW/GB6MkLkEuOALnkCG7lCCYLXOszGCCXKhdyqXLdIVf8NAbIpcqFXKpcd8iVPpcBcSlyEZci17q41fUjdUJDdWgtyEaBX4+1aRxF63HgLM5e52y4bJ85hrOGnRU3qwFnnXe2cbHjrGlnD6ccZy05K3VqA9w6z+0qXpdMJBuV28Mph1tL3Eqd3wC3pAhwS4rgWopgcgyYzUkOeIu3eIu3DqYJomc64C6xAu4SKzgYK5gsda1Pd8Bd6l3cpd51zF3xcx5wl3oXd6l3HXNX+sQH2KXchV3KXTfYDbM0Ezv9YXtwbdZuX/dL2+aRdBwL4iLudeKu19kaca2IK28iBOL686iH2mWPuKbFPZxyxLUmrtgpEcDrz1o2eUCmO26puz/lwGsNXrGTI4CXjAF4yRiczRhMjh2zOk0CeZEXeZHX5axB9oQJBCZ0QGBCB5dDB5Plr/2pEwhMDYzA1MCuCix/EgUCUwMjMDWwqwKLn04BwJTAAEwJ7NRTfF6HJEidV3FXG3Dx5tTuG349wqflWLqOBnZh9zp2t6UXj/Kxw664yRWw6xm7xA2js3s45bBri12pMyzQ1zt9KXpH15ei166+UqdZoK9nXW1EDqN3tRE5WI8cTA42sznXAn5JfOGXxNf96EH0hAsYJoOAYTII9zMIk4Ww9VkXMEw1DMNUw24zLH7qBQxTDcMw1bDbDEuff4HC9MyhMD1zzin8FhOIfb7F8Qhb+D1+0yuCu47p0lGRS0DxdblE15xkKB6HYnFzM6DYa4obHkCxaYoPpxyK7VIsdb4GIgvIKXKK47Fzipzi2LLIUudwILL3IjOfeXSR129fiGwtrjA5nM3mvA5IJkGGZBJkP2ML0XM9oJn8AprJL/zML0wWzNbnf0AzVTM0UzX7R7P4OSHQTNUMzVTN/tEsfZ4IMtP7h8z0/rk/e++YL4h9gEdbhHKc6nb8rl+z97qO6uJxEWLg8XUhxu4rD/DYksfynuyBxzI8JrkY3eMcj217LPaRH6OxfHiL0iKPwySCa9Ncp1mcnG0aruHaLa73FhgRW+xjQiikRRTSCpnHllkRbNgPNkwOm7P6/BBcJnDGZQJnfwMO2Q8WIekg6cBtkg6RSYfJqtr+w0gorSmtIZrS2s/SWv5TSiitKa1xm9JaXGkt/skmVNZ0JiI0nYluV9bP9x8fy9XsbVdmd1GgZnfFYJaTwSnIWE+cClQbyIVnz5qqH0XbcXjqbshTpsZ2dxWty21DunHqcXdMdyfHrhB1BaC72vdSg+7o6DZOPeiOiW4wNXQDGegG9N2B7mB0+/0q6JpKGI5B4eSiBl+z387MgeEUkAzJvpN8XHBsaiJ7uoBcJ8ist4zHeOyxx8L74ER0wUnugSMMHh3dcLXbKcJgm+hOzVwZ5DLmAXGHi8uYB5viBhMTNxAhLn1viDtcXIIFq8HCBLreZPW80fGGx3gs1eMJ9LuJ6naj1w2MwVjiKIiTScqSZ8BdnplcyJqQLCAbzssyivKgBOPRMN6f+OapB2MLGE/VYlkUC5A4C9Vyma0VEo8ucePUI7EFiYOJShyIkpjeOyQeLjEBhRMBxRQm0LGGmvdOM67NmtOMa3PA6SnMqrvItK+T695RWlJv35rpHraQXjPdwxLSxwtYcmff8Sj97+vrOhZBXX0EzKNLvPM3WxMwOyDxRCEW5TAjLmB4OMOMuHCA4WCaDAeSGKaTD4aHM0wnnwu5xAT6+C4HFJ528b2XVDBvD6RBWgbSE+jgu2i0p/177xAtajIfYzCsCc0YjHGErs7U/OPHyujV/W//LDdP11och0VcpFlYnBhbXY3Hf+h8jujoOFJXolYPtcIlU5BHVevh0/NsU52X59n99px9Llf385dy9qfvr+UreKeCNFU4Lsr106ZsuhPm27daJalLNWHHznbsruFiL1oqM2xGsAmbstk8tsPnD/fz52pfdD5E/p3Xxh1a69kU4ILWMoBePxhWXfOrAKoN0Nnm03A7U08fOVx7LaxeU0Ie/FM0Xm0cHU+kQOV+Kr89BqhofwtQ2ViGWT6/3D/Otwc3C/4e3BAGnEWYBRHmuGjxUAfa4hNF6zCvTXs/DIiBGIiB2BiI5fW/2hOxtqnjIAZiIAZioyMWq2GIqeozmaii+sSCGIiBGIhZRCwcWIklUZpnQaFCDMMwDMOwMQzblM/VlnZjU7SMTDkFzdJIvjT3aiRfOuLEujhnJB9UQuUQKn/84cf/NXv6rdysH55+nwU6hj2fCJkmSWRj9InuqcuH050WeRwm0ehjTsTNWU6zODnbNLSOS2sOre/Qur/WNep6LC21DpfGW7zFW7ydurdJMPtt/vC1nAWzzfz33uP28uuZDSwNqA68XzItYKU0gNUE7HW/CrC3ZQUNXZUpXRW6oiu6ouuUde09dDv3JyUAWZAFWZB1Btm874CmAchGYZbmIAuyIAuyk84JAoPKbkvZFGVRFmVRdup5gcnMoG1aONqiLdqi7TSDA5Nlbdv8dbRFW7RF2+lpu51Ab7K2fZ1on8dJRm2LtmiLtpPWNtyPVjalbVL9WhClOYNowRZswXaS2CqpUxTaFnxXXunavrC7Qld0Ha4rT6G0oau4KQroiq7oiq5O6Cp1igLIgizIgqwTyEqdogCyPH8TZBvP3wRZKzmBybFcNqcooCylLMpSyjqTF4ieooC2aIu2aOtMcGCyrLU+RQFt0RZt0dYJbcVPUUBbtEVbtHVCW+lTFMCWzjGwpXPMKrZ3Yuco3LX5eucXsHftwt5Rz0Ls8Hr20EUDseMSK26iAsRCLMRCrDvESp2tgLRIi7RI6460UqcsIK3T0jYud6Q1Le269oW0I8cGJgd42Zy3ALUUtVBLUetWfCB68gLkQi7kQq5bOYLJAtf6DAbIhVzIhVx3yBU/jQFyIRdyIdcdcqXPZUBces0Ql14z6+JW14/UCQ3VobUgGwV+PdamcRStx0Fli7PXVbbhsn3mGM4adlbcrAacxVmcxVnHnJU6tQFu4RZu4dYxbqXOb4Bb57ltXPNwa5rbwymHW1spgskxYDYnOeAt5S3eUt46mCaInumAu7iLu7jrYKxgstS1Pt0Bd3EXd3HXMXfFz3nAXdzFXdx1zF3pEx9gl+402KU7zQ12wyzNxE5/2B5cm7Xb1/3StnkkHcdCoYu41xW663W2Rlwr4sqbCIG4iIu4iOuquGKnRAAv8AIv8LoKr9jJEcDrz5I2tasfeE3DezjlwGsvYzA5dszqNAnkpeRFXkpel7MG2RMmEBiBERiBXQ4dTJa/9qdOIDACIzACuyqw/EkUCIzACIzArgosfjoFANMBB8B0wDn1FJ/XIQlS51Xc1QZcvDm1+4Zfj/BpOZauo6Huhd3r6t5t6cWjfOywK25yBezCLuzCrtvsSp1hgb7oi77o67a+UqdZoC/6oi/6Oh45mBxsZnOuBfzCL/zCr/vRg+gJFzAMwzAMw+5nECYLYeuzLmAYhmEYht1mWPzUCxiGYRiGYbcZlj7/AoVRGIVR2DmF32ICsc+3OB5hC7/Hb3pFcNcxXToqKIbi6yje9RNlUGyJYnFzM6AYiqEYiv2jWOp8DURGZERGZP9EljqHA5G9FpnVe0YX+bh6DyJbjStMDmezOa8DkimSIZki2c/YQvRcD2iGZmiGZj/zC5MFs/X5H9AMzdAMzf7RLH5OCDRDMzRDs380S58ngsz0/iEzvX/uz9475gtiH+DRFqEcp7odv+vX7L2uo7p4XFTKeHxdpbz7ygM8tuSxvCd74DEe4zEe++mx2Ed+jMby4S2qTlEcJxlcm+Y6zeLkbNNwPQ7XOVz35HpvgRGxxT4mhEKaQhqZKaQ9DTZMDpuz+vwQXMZlXMZlfwMO2Q8WIekg6cBtkg6RSYfJqtr+w0gorSmtIZrS2s/SWv5TSiitKa1xm9JaXGkt/skmVNZU1ghNZe12Zf18//GxXM3edmV2FwVqdlcMZjkZnIKM9cSpQLWBXHj2rKn6UbQdh6+zBZe7DhPcHc3dVbQuX895/dTj7pjuTo5dIeqCLuiCrqfoBlNDN5CBbkDCALqD0e33q6BrKmE4BoWTixp8zX47MwdJoW/DB0gei+QumiF5FJKPC45NTWRPF5DrBFnS0nF4jMeT81h4H5yILjjJPXCN10HXNLrhar9TMbmEPXSnZq4MchEXcRHXT3GDiYkbiBCXvjfEvUFc+t5sBgsT6HqT1fM2iY63Bg54PJbHXS7j8RgeT6DfTVS32xR63cAYjKc3CuJkkrLkGXCXZyYXsiYkS5iaUTI1Y2SMdz+QN089GFvAeKoWy6IYiZEYif2WOJioxIEoiem9Q+LhEtN750RAMYUJdKyhhtM4jdMeOz2FWXUXmfZ1ct07Skvq7Ts8oQakx4811sQadpA+XsCSO/uOR+l/X1/XsUiaeKcol0eWeOdvtu4amozEI0o8UYhFOQzDMAzDXjMcTJPhQBLDdPLB8A0MEx47kEtMoI/vckDhaRffe0mFpB6+hhggPRbSXViD9IhIT6CD76LRnvbvvUO0pO49ymjKaOlCV2dq/vFjZfTq/rd/lpunay2OwyIu0iwsToytrsbjP3Q+R3R0HFELtXqoFS5Zn2dUtR4+Pc821Xl5nt1vz9nncnU/fylnf/r+Wr6CdypIU4Xjolw/bcqmO2G+fatVkrpUE3bsbMfuGi72oqWCTdiEzUHPlD+0w+cP9/Pnal90PkT+ndfGHVrr2RTggtYygA4cDAugowM623wabmfq6SOHa6+F1WtKyIN/isarjaPj8cSo3E/lt8f/FO1vASobyzDL55f7x/n24GbB34MbwoCzCLMgwhy5lIwoJWmLTxKtw7w27f0wIAZiIAZiYyCW1/9qT8Tapo6DGIiBGIiNjlishiGmqs9koorqEwtiIAZiIGYRsXBgJZZEaZ4FhQoxDMMwDMPGMGxTPldb2o1N0TIy5WSKQmJpJF+aezWSLx1xYl2cGxrJF0IlVMqm8scffvxfs6ffys364en3WaBj2POJkGmSRDZGn+ieunw43dWxx3GSjT7mRNyc5TSLk7NNQ+u4tObQ+g6t+2tdo67H0lLrcGm8xVu8xdupe7slbTFf/jr763c//jwr//7lfvOP2Xc//DD7y7//j9kW4n/74w+zP/z0w1/+9cfv/9BL4K7Q8u0H3lk3op3jNIkGLEHR8teznmPCk0tx6zXlfMtvJ/GwW4s6O6Hb33p4Wv76y+evL6+J83NHDqLSKI+7AX7dxvuj0vsuM7eqrrKH+8eytr8fqk/br/Vb1uLr6mP5cjoE3EwSUz9xPU5d18mrnb4eJ7D9FBq/J8a33Ro69F8vzodTm7tLDLsndq1MT7xzuCcqW/fEby9v6fUyamxD1a+a9zZzaYdCbVtKtG2p0LYlFenbVHZrOXOYhrEK9/9dX5qGcUMyt9jMH5efZpE6dGAEs5f5prqrzPbXatSnasmKZu9rWxESj92RkYVXrPA6Sl9FY49cb91Ft7UCad3RUdG3dff0paw4Wv3yujrKu3+yakVEgWrMiczV+RG8TjDo3gFtXl4z+eHUy7bJD4DpL5jrYJX3KqEBEzCnDGaoBhaYyTYfV5HCS7zES7yU7aWS1yBXznmpBDTIFV7iJV4qgQ1ywDRRYAImYALmSYEppkGOl3iJl3hpxMs7gS3yO/fEvBPQJm8Mp4JMyJw0mYIa5ZhppMzETMzEzLMyU0y7HDIhEzIh0xCZJw9oFtdCv/qJy+MR6uVjky+22DMohVIoPaNUUMsdS0csS7EUS7G0VpaKadFDKZRCKZSOFYoeF8gS2Al/9WpmI8akXq5MdvHXc0YyoSmanmsqqX8eTkcaGAqncAqnrcWpnK57NEVTNEVTw5qGNy1ElwcsRHeNnCxEh5d4qcPLLHDFy2ua8KdeshDdjIWVABMwpwbmNY30swKThejwEi/xchpeKnkNctYJueUr7OcJXuLlpL0U1CAHTMAETMA0XGCKaZDjJV7iJV4a8fJOYIucFUKMkMkKIZAJmUMXonO8UY6ZmImZmGm+zBTTLodMyIRMyDRE5m0L0bndQmfFjxEpZcUPKIXS4QvROd5yx1IsxVIstVeWimnRQymUQimUjhWK3rYQneOd8Kz1MdJIptcv1vpAUzS9YSE61/vn4RRO4RRObRancrru0RRN0RRNDWsa3bYQnWIhumvkDKR4GeAlXlr0MsxiV7y8qgmvWIgOMAETMCcM5lWNdMVCdHiJl3g5OS+VvAY564Tc8hX18wQv8XLSXgpqkAPmDV+dKx0DJmAC5sCF6BQL0eElXuLl5Ly8E9giZ4UQI21yVgiBTMgcvBCdYiE6uWZ2lZmYiZmYOXghOsVCdJAJmZA5QTJvXIhOsRDddFb8uNhiZ8UPKIXSGxaiUyxENx1LL5elWIqlWHrDQnSKheigFEqhFEpvXohOsRDdlNb6uPjrrPWBpmh6y0J0ioXopsRp58BQOIVTOL15ITrFQnRoiqZoOmVN49sWogtZiO4aOVknBC/xUoOXKspd8fKqJnzIQnSACZiAOWEwr2qkhyxEh5d4iZeT81LJa5CzTogJL1knBC/xcuBCdCEL0QEmYALmlAtMMQ1yvMRLvMRLI17eCWyRs0LIbdcwC9FBJmT2IFNQoxwzjQzExEzMxMzBC9GFLEQHmZAJmRMk88aF6EIWopvOQnThpRY7K35AKZTesBBdyEJ0WIqlWIqlNy9EF7IQHZRCKZRC6c0L0YUsRMdCdPsv1vpAUzS9ZSG6kIXoWDoJTuEUTnUsRBeyEB2aoimaTlnT5LaF6CIWortGTtYJwUu81OBlGKSueHlVEz5iITrABEzAnDCYVzXSIxaiw0u8xMvJeankNchZJ8RE7zrrhOAlXg5ciC5iITqpYHb2+AAmYALmwIXoIhaiw0u8xMvJeXknsEXOCiFGMkxWCIFMyBy8EF3EQnSYiZmYOfEyU0y7HDIhEzIh0xCZNy5EF7EQ3XRW/Li4dDwrfkAplN6wEF3EQnTTsfTy+shYiqVYesNCdBEL0UEplEIplN68EF3EQnRTWojuohus9YGmaHrLQnQRC9HBKZzCKZzqWIguYiE6NEVTNJ2ipl82T6uvy3Izi2a/zR++lrNgtpn/Pgv6yJmcMKmCLMpilYcnTAamxDz9FNUgC1oYU1esFVJt+eXT5/Llfln9UvUBKE242r3/7UfQcgxer0UfoOx4yl73qx4quym/PMyX5efqL/5yw5Gv51UxWf3a49eHBz2I9m3Qv+doWpWlCZZiKcNPLVvaOOVYOpKl+enfuMHSKMzSHEuxtNnyx9KR69LaKcfSEetSXbXphQ4oUKVApUClQJ1OgRpoKlKP/SqgCqokqCSoE0U1VrsqQgeqqvpkJnmcZFSqoEqlSqU6WVT3Hwk9qO5fA1VQpVKlUp0eqsr/AVOqBVHlFaKqFVEFoiA6HFEFouMiKmHAFJbSysfSRisfS0e2VMKAKSxlwBSWNgZMYamFulTMgClQpUAFVQpUFwpUMQOmQJUEFVRJUG2jKmrAFKhSqYIqlap1VCUNmAJVdytVnvQ8eqWqqFTHRvVOwIipuzZG7/xy9K4d0jva/Eg6vM3fNa4fSY1JKmHYFKDS3gfUtvY+oI4OqoSxU4DK+ClAbRs/BahWKlQxA6iQlVIVWSlVnSlVxYyiQlZSVWQlVXVCVlFDqZCVmhVZqVndkFXSeCpkRVZkRVa7sr413TP/x1Ydj6VF1uM3vRK265guHRUpAeIOSQkyxB1fXAljsICXUhd4h5e6wGsBXgljtYCXsVzAO3wsF/BaqnjFjOlCYEpfBKb09a70FTP2C4FJfRGY1NcrgUWNEUNgamAEpgb2S2BJY8kQWIDAGQKPLXCGwGOO4j1mBQIW8moLPo4jYI/f9WtAb9dRXTwuogfYvS56OPR+wu747IpY9Qt9iR3Qd2DsgL729BWxRBj6MvQMfQcOPUNfu7WvnPXEYJgiGIYpgr0sgsUMQINhkmAYJgn2j2FZK5XBMNUwDFMN+8ewpKFoMCykGs6phseuhnOqYXMMf//HP/2/sy9P99tTNJs/3M+fZ5vy4ak6NTrYDcPU2Ei0Rbl+2pRNy8J8+66qMO5E5nP5+Wnzj+ZvqjTK4+rlLHNqTHDHgXYcau1guw+384AN+1zG4Zq0QoTP4bLrQb/ifS4ufwz1+vx6irTrbEnmMEp90vV8dw3bmC+V7CQ3wEZqVwMRwqZ8rjazI1JrYBBbKl/T3KsSNB2xgR/nZpBMszg5+x4FJEgKQjLfB61B/2lmeTomie9kqEFLchp4lZcGrSlp4FE2Gt5GLHQaGikAnSPS2XdwAHqiJ3qiJ3qe6tl3qhd6oid6oid61mtP6k8ERVAERdCh9WdADYqgCIqgCDpA0GsmSCEogiIogiLomaD7zwSCIiiCIiiC9hdUeTp8SbXQqbyiU7XSqQTQqaBzbDpVx6mHTtN0etl0R0/0RE/0tK6nl8OX0BM90RM9nag9qT8RFEERFEGH1p8BNSiCIiiCIugAQb0dvoSgCIqgCGpfUF+HLyEogiIogloU9M7X8Ut3bXje+aXnXTufdwL8bDwlBD9N+7mufeHneH562YCHUAiFUAh1g1AvRzJBKIRCKIS6U4VSicIojMIojN5UiQZUozAKozAKo0MZ9XZgE4zCKIzCqCOM+jq6CUZhFEZh1DKjBxvjzNORTscDaPH0+E2vXO06pktH5bWzGc6O7Wy2bpx6nB3NWS9b/lALtVALtX5R6+XIKaiFWqiFWv+qWipbuIVbuIXbUSrbgOoWbuEWbuHWNLfejtiCW7iFW7j1jFtfR3bBLdzCLdy6PoD27aLNfV3k6ngEbWNpj9/1a1Bt11FdPC6vn4OaB2A7GrbnpzwPwNYCtn7O/MJbvMVbvPXPWz+Xz8JbvMVbvPWzvqXGxVzMxVzMHa/GDahzMRdzMRdzRzHX31W8MBdzMRdzPTTX14FhmIu5mIu5Tptbnaf5x4/l6lpd47CIizQLi8SCrq/OFN6w2dhdTzVMszg52zQamtYwXO526jBaFg2Nargpn6vtzOYP9/Nn9+rNRbl+2pRNksJ8+y6q1KlCsmNnO3bXsIhxrhBRloj9fhURbxTxT997qmGSeqXh2e4a1jBamtGw8ToaoqEgDYt9QhlcMYEqu0xiYCmbDFoSycCrHDJoTR8Dj1rZ0UDNUNRM5oiiFhTt3Zv+DqRpkkQJmILpZWzAFEzlYtp72tM7mEZhluZgCqYXesLBFEzFV6a6qlOrveWoSomKqqjqTIkaaCpT20YioiqqkqKi6rRUvWpe0juqquqjmeRxklGroiq1KqpOV9X9Z0KPqvvXUBVVqVVRdYKqKv/HTakWRZVXiqpWRRW1KYper6jqOPUoalpRCeOmwNRdTEMwBdOpYCph3BSYOlyZMm4KTKdUmYoZN4WqlKioiqpOlKhixk2hKikqqqKqdVVFjZtCVWpVVEVV+6pKGjeFqoybQlVUtajqnYCBU3dtjt75Beldu6R3Aig9hPZQOhql69oXlI5HqYTRU4hKcYqoiOqGqBKGUCGq4zVqtkZURJ1QjSpmHBW0UqxCK7S6U6yKGUwFrSSr0AqtbtAqakQVtFK1Qiu0OkKrpGFV0Aqt0Aqtlml9a71n/g+xOh5LC63Hb3pFbNcxXToqr4OCjKBgbHKzdePUQ+5o5EoYioW8AordnGIXeackr4QhW8grYEgX8iLv5GpeMUO7IJjiF4Ih2L/iV8wQMAgm+YVgCPaLYFFDxSCYKhiCIdgzgiUNKYNghpxBMAS7Ppr3GBcIWNarLfs4joQ9ftevgb1dR3XxuCh9cbefu+enPA9w14K7ItYAg1/v+VXwC7/T41fEgmHw63/1m8Mv/E6y+pWzuhgOUwbjMA77WQaLGYeGw6TBOIzDHjosa90yHKYexmEc9tBhSSPScJhRaTiMw047XJ2n+ceP5epacdtSX6vivtpTeENpY3c9FTLN4uTsewhpWshwudupw9BdhDQq5KZ8rrYzmz/cz5+11qWxKSUX5fppUzaZCvPtO6tSpwrOjp3t2F3DSsa5oo6UpWS/X0XJG5X80/cahbQEY5J6BePZ7hqGMVoagjEERmCUBuP3//an2dNv5Wb98PT7WcZpOthM8/D4WrLdVFCo5niANImdzEQ7HgDx7cU/731iqgSuYZPB+Fg5qYLx6xn/dsiF7/SVmXBlcmXedmVGfhZYJ6ua3E2+wLq4DMqdzALrnWVS5DyR66Q3FMZNM36+PArdLFMvsFKuTK7MSRZYpwnW8V5LlHUpynpvxTnhmZaopenq7TiEH6sJzdJ01F4Xwi2uTK7MCYVbx3suKdellOu9mRXC4y5JEzAaTTyEH6t13Qg2qL3IvbgyuTIl117VBfdYLl/K1eyv3/348+x4w58dBrs+zxab+ePyU/ncs7exOKmlqkuxpYpSQ5aYTfOgUaOFYc+tn7zFRdH8ndZJXRcH6KZJdLmy7LmZIru8t62bbtlM3vIr72w67FUGx0NOcUvpnKeX9/Dqn2t+GhJ1/a5G4Q27oJq7kA/YheiGXWi+YWkyYBfiG3YhauxCNuAz03rFZ5d3Iej1sciDAZ/glgPNiuamkyH+FGYbltv7eM+2nwqLou+PRv23evajjYOobi6/1puTi6+rj+XLbufNtj7Pzo6L5WdXVVqbdxov3Cg/07i9PFZxZ4jpS/mpeeKAstUw/PbylpYPT9UFWd9G7Trxqn15xhrXONf4aNd46Nc1fn6d+HWNR27fx+N5xzVe+7i5fo2L6cI7HtrhLWgsCt7vGo/8usaj4LrNXNqhUNuWEm1byrRtSek7USrStyl9BxgqfZvS9wZG+k57pO8DGsX6NpXq21ShbVOxvg9DrO8Aa324NxGj7xpM9H3aE32Xc6rvwkn1natU37lK9X0YsohC10yhuw5WeVvB6Hqhm97ahhdf6MZthW6gvcrN4ivL3HL++PVLS2M28ncBjau6YYNRemEDemDpgaUHlh5YemDpgaUHlt4ZemDpgaUHlmucHlh6YH3ugW38HD2wxoOp2i6F0U3XOD2wTvXA0m9qpd80zOiC9bzfNJLeBRvQm+t5by5dsP52wbpe6UrsgtVb6dIF62YX7DgTYRVdsHTB0gVLFyxdsHTB0gVL9wxdsHTB0gXLNU4XLF2wTIKlC/aaYCo837W3t0DRBcskWDpz6cxlPi3zaSfdmct8WjpzmU9LZ66pmpnO3PE6c7fNgNnm8eMsm23mv8+CWXXx95s4mySX+laGP+7hQmfA697+Uu1tPeI38/wFp1PBvtd55IZ+gldf15wKBl4lBr2pe/z4y/PL/KVs9G0sn1blL/ef5x9fQdo9LeC4hH0U7/79wQs4ozK3SOd5X65lPZ3vOu2gosxrGwZQAHWk63QShub1PzM+pC0PyrLNafujy/yqSnNQBdVRUO140t3UaW2sbzY+rXFYxEWahUXiDK0tu+QRrY0ueGiFVoO0tl4tU6Z1e/ENS03bn99GckpyCqQkp0P9PBQD3vk5IDzVLCgBKgEqjhKgek/p0AxVs6fkqOSo2EqOKlDYoVGqZmGJU4lTEZY4VY6w2+JmWJwahVmaE6cSpwIpcarG7qg88NLPAXGqZkGJU4lTcZQ41XtKh8apmj0lTiVOxVbiVIHCDo1TNQtLnEqcirDEqXKEPVyAwyLV4+kkVyVXRVRyVa39UtsvLyEdkK2aoJSAlYAVUAlYRZg6NGQ1AStJK0kryJK0CqV2aNpqgloiVyJXqCVylUPtocoZFrke71xErkSuiErkqnlllTzwEtIBkasJSolciVwBlchVhKlDI1cTsBK5ErmCLJGrUGqHRq4mqCVyJXKFWiJXOdTGancRDotcVXV9JHmcZIxyJXJFVCJX3auvxMpLSAdEriYoJXIlcgVUIlcRpg6NXE3ASuRK5AqyRK5CqR0auZqglsiVyBVqiVwFUXvTKFcVZFEWqzyMiVyJXKcq6nW/SuR6Rd9VHHgJ6aDIVT+lRK5Erj6C2jjlRK6YOjxy1Q8rkSuRq4yqNSdyhdo6tcMjV/3UErkSufpObeOUE7lOlNoteYv59p/lw1P1vjkSEpyf5VdMP3+t3oLqM/HcVDDMt7+WRnl8/l5/UEW6/U52vsHqG1lYvV4URbeXr3/z9P2p/c2guQGnko3aAb93Di+cxQvnsf1M1s5lj7PZej5Pz6iR21lMPKPxdjaPg9Tk4dCD6Es8c11apqvNUD5X25nNH+7nz07exRbl+mlTdty8YpXmvtxKOg6k41AMKx7nCsUZB4LiEpojRfIa/fQf+5HF0XEvAoZ8OJLopFmcnG16Inia/gLPcYZ8JOvzngjP5Ow32MOUnYzxQNDBgr7XdERQb8pPzxG9YnSHKUkZ1IGqGuvSHFWlDOrw3NYrhnOYspVRHNiqxdb3hlJgq2ejOLy19aqFys5cTZMkYo0yJEVS0lN9gB7eS/8AHRCgaiaUEBVIh4eoGSGqsBDVX0uH5qiaQSVLBVeNVWpGlSotS/WX2KFxqmZiiVQhVg+xJUGAyEjVO2K3xeuwSDUKs5Qn7SKp7Y7/40WHpBIGpOaBn4AOiFQ1E0qkCqQ3jEvNIyAVNi7VV0uHRqqaQSVSBVeNVSqRqsDhqb4SOzRS1UwskSrEauq1yohUZY5S9YzYg6zDYtXj+SRbhVSGq5Ktau2c2n75KemAfNWEpYSsiMq4VUJWGagODVpNyErairIMYCVtlWrt0MTVhLXErljLSFZiV0HWHkrZYbHr8d5F7AqplgcLmP2CVBtrrOaBn5IOiF1NWErsiqg3jG0ldp1JXHPVV1SHxq4mZCV2RVmNdStrsApdg9VXa4fGriasJXbFWoZmEbsKsjZWu0/jsNhVVRdIksdJxmhXSIVUYlfdS7HEyk9JB8SuJiwldkVURrsSu8pAdWjsakJWYleUZbQrsatUa4fGriasJXbFWka7ErtKsvam0a4qyKoXVB7GxK6QapXU91yDVB9Hu8aBn5IOil31W0rsiqiDRVVxkCCqwNGuvqI6PHbVLyuxK8pqrFsZ7Sp0tKuv1g6PXfVbS+yKtXqsXZARCB7t6om1W/MW8+2/y4en6o1zJCc4P82vmn7+Wr0H1YfiuclgmG9/LY3y+PzN/qCKdPud7HyD1TeysHq9KIpuMF//5ukbVPubQXMDToUbtQN+7xxeOIsXzmP7maydyx5ns/V8np5RI/ez2Mj9rDFAjISG+9mkEpr3hkgaajWUz9WGZvOH+/mzk7exRbl+2pQdd69Ypbkv95KOA+k4FMOMx7miWaKR8XgdFyaPFcYJ2rsZT1/Dn2sGgJyIHTDuw5FMJ8uTNIpVODU8G8cNnl6O+0iDUzkD3+TsO+DDjJ2M89AgaBEkIYIiqMflp+eIXjXAw4ykjOvQrGrjC1VR1cdxHZ7betWADjO2Mo5Dd5u/oM2PrQLGcXhr65Urlp24miZJxGJlpKdISnqqD9DDpHL/AB0QoGomlBCVEBVICVH9t3RojqoZVLJUslRwJUuVSOzQOFUzsUSqRKoQS6QqiNht8TosUo3CLOWxu0SqSEqkqrNPKg/8BHRApKqZUCJVIlUgJVL139KhkapmUIlUiVTBlUhVIrFDI1XNxBKpEqlCLJGqIGIPsg6LVY/nk2yVbBVSyVa1dk5tv/yUdEC+asJSQlZCVkQlZJWB6tCg1YSspK2krShL2irV2qGJqwlriV2JXbGW2FWQtYdSdljserx3EbsSu0IqsavmZVbywE9JB8SuJiwldiV2RVRiVxmoDo1dTchK7ErsirLErlKtHRq7mrCW2JXYFWuJXQVZG1cfhuGjXdW2TZrHScZoV2JXSCV21b0US6z8lHRA7GrCUmJXYldEJXaVgerQ2NWErMSuxK4oS+wq1dqhsasJa4ldiV2xlthVkrU3jXZVQVa9oPIwJnYldp0qqe/9aWLXwR1YceCnpINiV/2WErsSu/ooauOUE7uC6g2xq35ZiV2JXX1X9rpfJXadkrXDY1f91hK7Ert6nxEUE84IRhrt6om1W/MW8+2/y4en6o1zJCc4P82vmn7+Wr0H1YfiuclgmG9/LY3y+PzN/qCKdPud7HyD1TeysHq9KIpuMF//5ukbVPubQXMDToUbtQN+7xxeOIsXzmP7maydyx5ns/V8np5RI/ez2Mj9bLGsfWci97N5HKQmD4duRF8SmsYVME6roXyuNjSbP9zPn528jS3K9dOm7Lh7xSrNfbmXdBxIx6EYZjzOFUE7o0FgXEKD5M/f/fTD7LksV7NgtqjeyO1/V+Xzy1sc1AP2NEsvwx44Ozxke+SnH1y540WigfiBLrn7IHS312F9C5GO4SPhVtk0K5LigsRqeS7x2/vvr8hXZPJnIrct/IvIiIzIEyuD3RD5wJgAka8YkXImctuaQIiMyIiMyNZq5NzrGlnpTy0UIiMyIpNaWEwtlPci60wtEBmREZka2WZq4b/IOlMLREZkREZkm6mFxyJn22WOtAcXUZilGTC7CnMcByUwjwpz45QDs/nwYr3O1v7DrDO/AGZgBmYqZssZhgyYdcYYwAzMwAzMlqMMn2HeHoWZKCMHZmdhnmcRMI8bZdRPOTCPMXskD/yHWXeUAczADMxUzFYnkUiAWXeUAczADMzAbHUuib8wV/eVUn+UkSZJFAMzw+WAmSklFkdllOu1/zDrjDKAGZiBmYrZ9qgMETDrjDKAGZiBGZhtj8rwG+a1mSgj8Qfmw7lNizzMg2iyYKdZnJx9D7ABW+TEkxHB3qNixGzdKQdmYzZmY7aTc1KEmK07AMFszMZszHZyuor3ZpvJR9rqb/AGb/AGb5dCku2XCLx1BiXgDd7gDd6upyVi8NaZmIA3eIM3eLsem3iM9+FA9McmbaAz6I9BfxNH+rpfBemZvufF5t5OLD8KrTMbQWiERmjKaDeW/pAitM4ABKERGqER2o01QPwVOjaWclxIPhAaoUk5EHrklCMWILTWx8wiNEIjNDW0MymHBKG1PnYWoREaoRHamZTDU6Grj4uZKTCqurySPE4yBuIxEA+5kdvZdUJi5elAvHO89QYg4A3e4A3eri8YIgRvvdkIeIM3eIO36yuHeIe32uNtYFRI4DrWiiAblBkMMj7KagDK27dNFUGYxVcPBvFrneuayDpDEERGZESmTLYg8vngD69F1plsIDIiIzIiW6uRc69rZGVglAciOyuyQuSxUwtFajF+aqG8F1nr0A1ERmREpka2mFr4L7LW8RiIjMiIjMgWUwuPRc6MTE+JwizNgNlVmFfrYAXMo8LcOOXAbD68WK+ztf8w68wvgBmYgZmK2XKGIQNmnTEGMAMzMAOz5SjDZ5i3R2EmysiB2VWYs1UcAvOoMDdOOTCPMXskD/yHWXeUAczADMxUzFYnkUiAWXeUAczADMzAbHUuib8wV/eVUn+UkSZJFAMzk/yAmYUwLI7KKNdr/2HWGWUAMzADMxWz7VEZImDWGWUAMzADMzDbHpXhN8xrM1FG4g/MLMC8+2IBZsCexsSTEcHWvwCzmceeYDZmYzZmOzsnRYjZugMQzMZszMZsJ6ereG+2mXykrf4Gb/AGb/B2KSTZfonAW2dQAt7gDd7g7XpaIgZvnYkJeIM3eIO367GJx3gfDkR/bNIGOoP+GPQ3caSv+1WQnul7Xmzu7cTyo9A6sxGERmiEpox2Y+kPKULrDEAQGqERGqHdWAPEX6FjYynHheQDoRGalAOhR045YgFCa33MLEIjNEJTQzuTckgQWutjZxEaoREaoZ1JOTwVuvq4mJkCo6rLK8njJGMgHgPxkBu5nV0nJFaeDsQ7x1tvAALe4A3e4O36giFC8NabjYA3eIM3eLu+coh3eL8N29sZbmBwSOC62c07DsE2SDM4ZDykj1fgAK3DtHo/o+odjq4eJeLXAtjtVOsMSaAaqqGaetoJqs+Hi0igWmckAtVQDdVQ7VBVnUuoqpWBcSNQDdVQTQDiVACipFCtdZQIVEM1VFNVOxWAiKFa65gQqIZqqIZqpwIQ/6nOjMydicIszRDbebHjOCgRe1SxG6ccsUfMQdbrbC1GbJ1RCGIjNmJTYzsXh4gSW2cigtiIjdiI7VwqIkDs7T/NpCI5YrsvdppFiD1uKlI/5Yg96vSYPBAjtu5UBLERG7GpsR2bJSNIbN2pCGIjNmIjtmOTZbwXu7rvlPpTkTRJohixGd2H2MyZcWqsSLleixFbZyqC2IiN2NTY7o0VkSS2zlQEsREbsRHbvbEiIsRem0lFEg/FZh3s3RfrYCP5xGbWjCi5sQWxzTyNBszBHMzB3KNJN7Iw152lgDmYgzmYezIfRwrmZqKWtood1VEd1VHd7bxl+yVJdZ2ZC6qjOqqjun/BizTVdYYvqI7qqI7q/iUw/qv+9k/tCUyb9IxRZIwiejMPyJWHB+e+z7U/0q0zZoFu6IZuCm+XHyYsiG6dWQp0Qzd0Q7fLDxf2mu7YWGByIUSBbugmMCEwsR6YxHLo1vrMYeiGbuim6nY4MBFEt9ZnEEM3dEM3dDscmPhNd/XxMTPHR1WXW5LHSca4QcYNQjqke7SmSqz8Hjd4rrreLAXVUR3VUd2/xVVkqa43ZkF1VEd1VPdvlRXvVH+bqrlT3cBYlcB1xZstC8JytGaIynhaH6/AAVqrLM+KOEnj+OohKn6tO95Otc48BaqhGqoprJ2g+nxIigSqdYYkUA3VUA3VDlXVuYSqWhkYewLVUA3VBCBOBSBKCtVaB5RANVRDNVW1UwGIGKq1jhKBaqiGaqh2KgDxn+rMyPybKMzSDLGdFztJM4XYo4rdOOWIPWIOsl5nazFi64xCEBuxEZsa27k4RJTYOhMRxEZsxEZs51IRAWJvD8ZMKpIjtvNil3myQOxRxW6ccsQedXpMHogRW3cqgtiIjdjU2I7NkhEktu5UBLERG7ER27HJMt6LXf2vUn8qkiZJFCM2o/sQmzkzTo0VKddrMWLrTEUQG7ERmxrbvbEiksTWmYogNmIjNmK7N1ZEhNhrM6lI4qHYLIi9+2JBbCSf2MyaESU3tiC2mQfXgDmYgzmYezTpRhbmurMUMAdzMAdzT+bjSMHcTNTSVrGjOqqjOqq7nbdsvySprjNzQXVUR3VU9y94kaa6zvAF1VEd1VHdvwTGf9XfngivPYFpk54xioxRRG/mAbny8ODc97n2R7p1xizQDd3QTeHt8sOEBdGtM0uBbuiGbuh2+eHCXtMdGwtMLoQo0A3dBCYEJtYDk1gO3VqfOQzd0A3dVN0OByaC6Nb6DGLohm7ohm6HAxO/6a4+Pmbm+KjqckvyOMkYN8i4QUiHdI/WVImV3+MGz1XXm6WgOqqjOqr7t7iKLNX1xiyojuqojur+rbLinerhIg2TdZnsVTcwViVwXfEszPI0i1KycrBmhIoFrN8uwAFWtxWQPQeo+LXqeDvUOtMUoAZqoKaqdgDq8+EoEqDWGZAANVADNVA7U1HnEipqZWDUCVADNVATfTgUfSgpUGsdSALUQA3UVNQORR9ioNY6NgSogRqogdqh6MN/qDMjc26iMEszvMZrvCYBcScBWa+ztRivdYYgeI3XeE197VgQIsprnVkIXuM1XuO1Y3mIAK+3B2MmD8nx2nmvFV6PnYco8hCLk2HyQIzXuvMQvMZrvKa+dmpOjCCvdecheI3XeI3XTk2N8d7r6q5T6s9D0iSJYrwmv8Zrxoc4ND6kXK/FeK0zD8FrvMZr6mvXxodI8lpnHoLXeI3XeO3a+BARXq/N5CGJf16z4vXuixWvcXxa82hGdNzYgtdmHkwD5VAO5VDuzRQbWZTrTlGgHMqhHMq9mH0jhXIzIUtbtY7pmI7pmO5y0rL9kmS6zrQF0zEd0zHdt8hFmuk6YxdMx3RMx3Tfshf/TT8cj/7spe2kMiqRUYnYzawfNx4JnPs+q/4It86ABbiBG7gput19RLAguHWmKMAN3MAN3O4+MthruGNjUcmF+AS4gZuohKjEclQSy4Fb65OEgRu4gZuK29moRBDcWp8sDNzADdzA7WxU4jfc1afHzIweVV1tSR4nGSMFGSkI6IDuzdopsfJ7pOC56XpTFEzHdEzHdN8WUZFlut6ABdMxHdMx3bfVVHwyfcvmYr59pXx4qt5cV6ftNN6nz1+rN6r6HD03wQzz6jWVRnl8/oH4kIXVN4qiqL2sinSreJZ1Erv9g6fvWO0PBrvNnv663hvNLfeN2sFePncXzl7n+es4g7Vz+O5ZbD2Pp2fSyH0vNnLfm2qHQ7XdyOThcN/rdd9TA+5323JFFUGYxXJnQb3d7F43OfuyKZ/LzW/l8+wIoqtLhk37/meiPcV9cfz7YpnVvsN9kfuiwPviwJUdGpfHKO3A7HhffH2fZ/8sN099boSJ4XGs28/t+Ul/vXNcuPOpOGihfaewOu6HWy20+mH2ONCuQ+06WOO3ixt16wjKyry24Shw48vw7WIeB6ml20XjlMu8XbxeYI1tbN+OAbcIdeHOEGS+Dckq0oH3gyyOuR9wPzB4P1gsa9/hfmD6ftA45dwPbrofpL4M0X16fCyXL+Vq9tfvfvx5trs9/Pmnf5ktNvPH5afZH376Ydarm78Ij7sUncL2dteI+nUntcZu/RYdam+ppN/2u4Nlze3lJ/ucVP/MgiJs+7Pq8qGdRUY67o7ftJDe9qNRcGkkxKq6LB/uH8vT6/VDdY/7tX6TW3xdfSy3H7AosHivdPpOFvQbGKGUG0GYKnf/PZ8CVr0eBwkDI07vZGrqd7Jwn3kdzmuyPr+zvWVi6ryv6K1FFO5ef7sjRrt/h9Hu3+pwGUbn2z2EZBbunN8OESpyW6h1sMpPr/S3rdcuF9eEUpmZWrv6c7Zq7cYp36N7eP1KocI2oQI3eYqC6zZzaYdC13YovrknI3unJ+OGnctcO1uFazuk9J1slV55cOX88euX5mbC6J2rUF/X1gRv89oayNuPIW1kl9rIvRu+6uR9cLXtS2VJZWmlslRUllSWVJZUllSWBirL50/zTVVW7u/gz6/d7/vZli+fysfd4GUdA5WD6wtI82Obj4VL396Mrt9XN/5+cN1ou5smkr6+5b8c3vKOeabKxLjntvPt89JemRvFJIvpMqL4ZGNfynLzy6XLaNn7MjLSWmpM1OYyMnAZvX4KbuiU1DRfK2iUVqM+ifD2PrXue5gadA8b6+LjHsY9zL172FESXTczasJJ3syu+/2zm1mQVM32KI5ybmYdDdALTVAXm2splya3uttuddHNt7q0sck3Z3xrt3GrE3KrC+Oo2vU0TQvfbnUD5xm/jZN4+f3pGGp3DppgvIRjcwpuTOcvbEJdMV3h1r2I+uxF4yQZHPgxYuTfNqHQk9S/Z1zJ9InRh5DcWEaKnT7hW9Lv2qVD0s8kHP2TcC7dAd3uM+AOKPQO2Do9p2ochuLvgBSPE7h0uAM6Nw3VzzYg0wjOL2M50wgiphEwjYBpBEwjID+herQ8UpIy8vYy0ukghTJSahkZU0aKLSO7xqZST06snoyN1ZPEGBO4/7xfT16+CV09WJnJze8/dmJTvswrPGbr8mX5qVy9PkL2/nF+Bol7j5847FB9qfFtJfI2O9qvhcXbD+nSQfFACa3YCh5+zgMlrl8+o88DJSzOcrn+gRK3SW/rwRJI76/0RZCEZ+IhvWnpG6cc6W+S/lD6+yP960NWD9Yvnl4+vYG/c0fDmkVGn6naC/yaq9tHf1ZNkSjx5unfPe8BjScJtR2p63eHrl9P3lGau4Puu8N7vZCsGnT5TnHVei/rky+X06BtE+C3cvbp6fll9tN3//aHWfB3Vf8bF24W+endIM3jKImT1NQNYlGunzZly91BtTw9+8INQKPmHbvUsVOeVvKNpamo5MfuoPXV6m/a/veNMqlwoExZjEzI1AuEEJmQ6SqZdqXe1TLlSajCNFPIhEy9BjGs24YwIBMydch0aIReK5P5dcahSVhzrrhyS9A0bZryoUFT95pQ0ARN0ARNt9IUD6TJxNgYaIImaIKmQ9SkBobgu6ipCJAJmZAJmfTJ9Jc/fffXn/7yx3//6YfZ/cfHp+2z817mH68LnzIVGg6fDJEDGfToQ4Y2Mq4Ihc7IMBIKQQZkQIbrZMQDyTAS1kAGZECG62RcEaKcVxkGQhTEQAzEcESMn//473+eqdkhuJh9/rqd/TH7n/OH57IPFsHpw4GcGE2TvAad9Tlz1Rv7387WPbqUyO5O0C/bE2RlztyFGLft6FqPz9N5cg0RXZ0nlxkSsUBEM/PkXp6+bpoLyIVhFsbBu/PnGj8RBnHeWFat6DvLzqlpcB23gJ8r3GTfAc62tv14/PJ66NVHrWVKdphvJ8+nUV5bF+5Dtp2lnOe1T8N+L1RRf7nY98O17947+3f6Yant3/bX4zie1h2uttV33sML72Ln+9j5Tna/l+3vZsfedr+jre+p8bt6bOSuntWXZHL0rq4ivXf1Q5dyGnFXn+5dfXHVW6H3rn7oXtLVsLM4FpmGHQ07GnbcAmjY3XYLuLFh58EdgIYdDTsadjTsaNhxV5fasIs1N+wszuSiYUfDjoYdtwAadrfdAm5s2HlwB6BhR8OOhh0NOxp23NXFNuzU7ulq+hp2RZAkKg/osaNhR8OOhh23AOcbdrVbwM0NO+fvADTsaNjRsKNhR8OOu7rMhl04u61FF9J6o/V2aTPvtd4iWm84b9D5KA3TpuL1FzJ/22Ungg9pkIU0vmh80fiaRuMr7Nn4imh8cVP2/6Zsr1mV6Fm6JGHpElpc9JfR4vIJ9zgLw+TdZC1r/uIBOH/bYomW5UoSliuhmUYzjT4y+shopk36Tm6zAadliZKEJUpowNGAowE3AfYDn9ttOlYjSViNhHYb7TbabbTbaLdN8QZus7kWa26usfAIzTWaazTXxGofBV432GK9DTZWGaHBRoONBhsNNhpsU7qFW22y6VhSJGFJEZpsNNlosk1lYEUUJ2HudctNwzIiCcuI0HKj5UbLjZYbLbdJ38n1N+C+2f/tD+Xfy+XXg3DFbsJetSMf76tz+o9fKgUey+Xh2//7/Pb/8qnc3f+fl/fl4/Lk/v55fv/4y/OnefiK3Yd5EKtoXdmzyssoW6p4tUjKKA5SladhukyjcLUqV4nKlsEiWybz6msVrZNQrRdpEGbquOHXj8TJlrNVlBZ59Wt5WkZFNl+vyyiPonWWL5NyUW06z9J4keWLcLupZfWfJFqvkzQMymVUhMlxy+v7zfP5DWf/Ma5/AM8+u6r7H6qIasvInM19DFWaHz+cJ5+DD4uHp+Wv9b96/lHdLlBTuwmGcb2UOHw4FkHyClXXY++TbPd6EiT7D1mirmEj3W8/3//3wOJhlkzX7y1vZVtd9+NlddvY/p/a/55a1+5W73xdOpaLbAf9t9/2N7b7fOlvf+jypP6ZyaL0/COS5h0fGdtfvQ8pV7VDyhoVdZjsPpyH92j3qcuD3aWg9v/Nt9fJeQ2T7l+f7z7T4f73du3zMNh9jPJm7bPcvX64Zb79XFL7tIS11/cfn+iwv/WP0+H1ZcfPFx2vl43rdbd/h+NL98e3388w3B1f4/cP21Wnr8f7yyd++/tRWDsvte8fzmO0P4/hura9+v53nB91VnXFzePZ/5047Tie4JSB6ueKy8f9tv34fPtp/XwV59Xr2+vrtho531fT4f7nD5+v43kIs/O/e+Dq7f2ad/z9+Pz4Dj/3dhx57TgWHdsJz7eT5R0/Vz9P2fn2D7+XrM4/34frZZHvrsC375+1Ak7OS/16mLef18bxqvPPeR7UjiM+PY7jfudl7XOa7L5/IPlwXg7bO+yvCmrXx+F9XO23vz7/t9q/00H4zvW5P65AnZ6Xk+snqf17v/3Dv8P99heL2vkJzo+7qF83Ua3pE53/3rF51u846+fz7fOwPj9/h/N8OP7Gfi06nMxPPz/x23mtXw997zWq+rvnt5ZI1W41SZDm6TpN0jItsrz6qMfpOkuqxkOQhGmRxmm1a3GSpdufyKpqOFVZEJZZWN2Yk+CKHYlqq2jU7+sf4rjadPV/ybIqgXd/cJlFSfV/aVUvv+5g9Serf+936/V7+509vJYsr9mlPuVo0lp2dpZrQZLsy9dkSA2xrv3ee+XozevhqJ5/p1aONj6/usrRwO1ytGof1T62nS0YW+WlKurVpArru5ieq3K4B/X9E9s3xcbF3NrynD9UTc/XuPOX521qf7kRWtvv2j937d+0byHfaM+qyW8us7O5Fsv921z+7mf96Uv5WP98f/hh/jL/298eyt/Kh+e//W0fa/3tb5v7VVn9e5sObv/n3/72c/W//lz9r//y57/84Tx767uFP2yDrH+bf/kvm+fyQ+sOtqaf7771weAPTdh+yr6pdQ58WD59/jJ/3GatN4VlIWEZYdkI1YkiLCMsIywjLCMsIywjLCMsIyy7FJb1DbEcC8ve247vfbeEZYRlhGWEZYRlw8Oy5tkIekZer2PDfnmNml6HL57EXtuR7L982Q5uPsHvw2b++y9PX5ZPq+3wuMMyUenhI/+frYPp30bT/T7fDpLsGkuXrMp4ka3n6zRMwuVyHmRLNc/X1Q1rkaWLqv0WqryqlrJlsp4XFYTLKEoXyyJfrObplrvusXSLKKvKiDgrl/Moj1SepMkiyZbLdbhO13lVla2jIlmpdZgsl9VfWS2CVRll81VaLlQ5P92yhbF0Jx9ik/FgYTgejPfbT6+MBxdz4kHG0umOB+Or48G+MV/YHvPZjvNUPk6cF66ujPP23782zouW/eK8aD0szkvyG+M8dWOcF/SM84J34jzVL85Ly2Fx3uH3RovzgstxXpb2jPPifnHeYXuNOK+4LuZ6N84LNMV56nKcly/djPMa+zU0zruy4a2S+u2tLc6rmtpVAzpKVVqai/MaCUDcNwHIXl+vdum89X/Y0WRQlFd/UPDtUd5yH8UVA6O8qvRMrxn3FmrqWWbcW9+cLIidj/KSelDQ3McagcWqdsva30ryde31sOP1qOP1uOP1pOP1tOP1rOP1vOP1ouP1fQ/3W4unlmmG6tpMs0jHFo08kzyz9w3Nv81pyTNfU7i3LPKQYfZPM7t+n4F/JHskewz8I9kj2SPZI9kj2SPZI9kj2bsi2Qs7Br2ptdvJnvxBeu8me4eU7JAq3frfw1tOskeyR7JHskey53uy1zwTweBzGA3+zXTwbxaDf1OFw381Gf6r+fCPqLqhmBz+q8OvqeiGj1I07ljZpN9Y2flmvrifP3aOll2torJYqnkWFMvtApHLPKuqvaJcxuV8uSqLOMjCZZSpeZGkWVHGYaDmZZKuwqSIomKZyRwtm2fhKJl6tm/omMrUw/3240ODqmemvmYyPaNldWfqRZaOnKnvfjU/fowOH4NF7d/1nwt7/lzU8+fid34uOv8YL9dvl6FyoW8gUj0z8loGnxyyUSnvg6Y+kN365Ob7QLJ3FivYNehPPlf7fx+O9y3jHriYQXHjYgbzGxcziIp+fSSHn+vqIyl6LmYwH7iYwXzkxQwax1vrI1kE/fpIFj0XMzhsz3QfyeG4bu0jKd9ZzGDp6GIGS02LGRzOY+/QNCtCNxYzOHty6VXzn6tXw1Sl251RaalxMYOqLaG7n2S+v7NmtZHMvUf8Vn+BEdDuNgdCFeaOj4CurvmUfpKR+kmqz6cN1egroa+k903Nv81p6SvZ56s3rOrQvQVGQpPaktoyEprUltSW1JbUltSW1JbUltSW1HbSqS2j271NbW2Pbie1JbUltSW1JbV1PbVtno1g8HmMBv9mOvg3i8G/2X+Ue/NXk+G/mg//mKobisrhvzr8uopu+CjZHeX+zfZP/ec3/z8wMIGNWrgUAA==";
}
