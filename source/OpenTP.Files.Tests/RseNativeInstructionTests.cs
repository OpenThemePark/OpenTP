using OpenTP.Simulation.FlyingRides;
using Xunit;

namespace OpenTP.Files.Tests;

public sealed class RseNativeInstructionTests
{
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
            if(opcode is 1 or 2 or 3 or 5 or 6 or 7 or 28 or 95 or 96 or 31 or 32 or 33 or 34 or 35 or 38 or 39 or 44 or 45 or 47 or 49 or 50 or 52) continue;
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
        var machine=new RseMachine(RseProgram.Decode(RseTestData.BuildFile(words,variableCount:4),true), nativeServices:new RseNativeClockRandomCore(()=>throw new InvalidOperationException("No duplicate clock"),()=>throw new InvalidOperationException("No invented RNG draw")));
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
    private const string OriginalInstructionGoldens = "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";
}
