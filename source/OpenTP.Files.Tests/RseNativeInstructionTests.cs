using OpenTP.Simulation.FlyingRides;
using Xunit;

namespace OpenTP.Files.Tests;

public sealed class RseNativeInstructionTests
{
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
            if(opcode is 1 or 2 or 3 or 5 or 6 or 31 or 32 or 33 or 34 or 35 or 38 or 39 or 44 or 45 or 47 or 49 or 50 or 52) continue;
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
        const uint ctx=0x1000,code=0x2000,variables=0x3000;
        uint[] words=item.GetProperty("words").EnumerateArray().Select(w=>w.GetUInt32()).ToArray();
        for (int i=0;i<words.Length;i++) memory.Write32(code+(uint)i*4,words[i]);
        foreach (var (address,value) in new (uint,uint)[] { (ctx+0x18,code),(ctx+0x1c,variables),(ctx+0x50,(uint)words.Length),(ctx+0x8c,4),(ctx+0x94,Option(item,"budget",9)),(ctx+0x98,9),(ctx+0xc0,Option(item,"control",50)),(ctx+0xa0,Option(item,"deadline",0)),(ctx+0xc4,0x12345678),(ctx+0x48,0x34567),(ctx+8,Option(item,"serial",123)),(ctx+0xb8,Option(item,"turbo",1)),(variables,300),(0xb8c5b8,1),(0xb8c5c8,ctx),(0xb8c5bc,Option(item,"counter",0)),(0xb8c5b4,Option(item,"global",0)) }) memory.Write32(address,value);
        var events=new List<string>();
        var machine=new RseMachine(RseProgram.Decode(RseTestData.BuildFile(words,variableCount:4),true), nativeServices:new RseNativeClockRandomCore(()=>throw new InvalidOperationException("No duplicate clock"),()=>throw new InvalidOperationException("No invented RNG draw")));
        foreach (var row in item.GetProperty("rows").EnumerateArray())
        {
            events.Clear();
            var spec=row.GetProperty("input");
            bool tick=item.TryGetProperty("tick",out var tickValue) && tickValue.GetBoolean();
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
            var context=new RseNativeInstructionContext(ctx,memory.Read32,memory.Write32,()=> {
                events.Add($"clock:{spec.GetProperty("now").GetUInt32()}");
                Mutations("clock_mutations",false);
                Mutations("clock_variables",true);
                return spec.GetProperty("now").GetUInt32();
            },true);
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
                var exception=Assert.Throws<OverflowException>(Step);
                Assert.Contains(fault.GetUInt32().ToString("x8"),exception.Message);
            }
            else Step();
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
