using OpenTP.Simulation.FlyingRides;
using Xunit;

namespace OpenTP.Files.Tests;

public sealed class RseNativeInstructionTests
{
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
            if(opcode is 1 or 2 or 6 or 44 or 45 or 52) continue;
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
            Mutations("variables",true);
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
            else Step();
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
                var serviceContext=(RseNativeClockRandomContext)typeof(RseMachine).GetField("_nativeContext",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.GetValue(machine)!;
                Assert.Equal(flags,serviceContext.Result);
                Assert.Equal(unchecked((int)memory.Read32(ctx+0xc4)),serviceContext.Deadline);
                Assert.Equal(unchecked((int)memory.Read32(variables)),machine.GetVar(0));
            }
        }
    }

    // Generated ONLY by SHA-bound tools/rse_native_instruction_x86_oracle.py.
    // gzip JSON; compare decoded payload to freshly executed normal and -O reports.
    private const string OriginalInstructionGoldens = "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";
}
