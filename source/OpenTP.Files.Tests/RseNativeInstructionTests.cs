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
            if(opcode is 1 or 2 or 5 or 6 or 44 or 45 or 47 or 49 or 50 or 52) continue;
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
