using System.Reflection;
using System.Text.Json;
using OpenTP.Simulation.FlyingRides;

namespace OpenTP.Files.Tests;

public sealed class RseNativeClockRandomDispatchTests
{
    public static IEnumerable<object[]> ExtraRows() => RseNativeClockRandomCoreTests.ExtraRows();

    [Theory]
    [MemberData(nameof(ExtraRows))]
    public void Real_VM_extra_original_mutation_probes(string name, string json)
    {
        Assert.NotEmpty(name);
        Replay(json);
    }

    public static IEnumerable<object[]> GetTimerRows() => RseNativeClockRandomCoreTests.GetTimerRows();

    [Theory]
    [MemberData(nameof(GetTimerRows))]
    public void Real_VM_GetTimer_matches_original_probes(int index, string json)
    {
        Assert.InRange(index, 50, 61);
        Replay(json);
    }

    public static IEnumerable<object[]> TimerRows() => RseNativeClockRandomCoreTests.SetTimerRows();

    [Theory]
    [MemberData(nameof(TimerRows))]
    public void Real_VM_SetTimer_matches_original_probes(int index, string json)
    {
        Assert.InRange(index, 42, 49);
        Replay(json);
    }

    public static IEnumerable<object[]> RandRows() => RseNativeClockRandomCoreTests.RandRows();

    [Theory]
    [MemberData(nameof(RandRows))]
    public void Real_VM_Rand_matches_original_probes(int index, string json)
    {
        Assert.InRange(index, 0, 41);
        Replay(json);
    }

    private static RseNativeClockRandomContext Context(RseMachine machine) =>
        Assert.IsType<RseNativeClockRandomContext>(typeof(RseMachine)
            .GetField("_nativeContext", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(machine));

    private static int Result(RseMachine machine) => (int)typeof(RseMachine)
        .GetField("_conditionResult", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(machine)!;

    private static void Replay(string json)
    {
        using var document = JsonDocument.Parse(json);
        var row = document.RootElement;
        var words = row.GetProperty("words").EnumerateArray().Select(w => Convert.ToUInt32(w.GetString(), 16)).ToArray();
        var file = RseTestData.BuildFile([RseTestData.Opcode(RseOpcode.TEST), RseTestData.Variable(3), .. words], variableCount: 4);
        var rng = new FlyingRideMapRandomState(row.GetProperty("seed").GetUInt32());
        var calls = new List<string>();
        RseMachine machine = null!;
        void Mutate()
        {
            if (!row.TryGetProperty("options", out var options) || !options.TryGetProperty("mutation", out var mutation)) return;
            foreach (var item in mutation.EnumerateObject())
            {
                if (item.Name == "deadline") Context(machine).Deadline = item.Value.GetInt32();
                else if (item.Name.StartsWith("variable", StringComparison.Ordinal)) machine.SetVar(int.Parse(item.Name[8..]), item.Value.GetInt32());
                else if (item.Name.StartsWith("word", StringComparison.Ordinal)) file.Words[2 + int.Parse(item.Name[4..])] = item.Value.GetUInt32();
                else throw new InvalidOperationException(item.Name);
            }
        }
        var services = new RseNativeClockRandomCore(
            () => { calls.Add("clock"); Mutate(); return row.GetProperty("clock").GetInt32(); },
            () => { calls.Add("rng"); Mutate(); return row.TryGetProperty("options", out var options) && options.TryGetProperty("forced_random", out var forced) ? forced.GetInt32() : rng.Next(); });
        machine = new RseMachine(file, nativeServices: services);
        var before = row.GetProperty("variables_before").EnumerateArray().Select(v => v.GetInt32()).ToArray();
        for (int i = 0; i < before.Length; i++) machine.SetVar(i, before[i]);
        // Admit the native probe's initial result and deadline explicitly.
        machine.SetVar(3, 0x12345);
        machine.Advance(0, maxSteps: 1); // actual preceding TEST
        Context(machine).Deadline = row.GetProperty("deadline_before").GetInt32();
        Action execute = () => machine.Advance(123, maxSteps: 1);
        if (row.GetProperty("fault").ValueKind != JsonValueKind.Null) Assert.Throws<DivideByZeroException>(execute);
        else execute();
        Assert.Equal(row.GetProperty("variables_after").EnumerateArray().Select(v => v.GetInt32()), Enumerable.Range(0, 3).Select(machine.GetVar));
        Assert.Equal(row.GetProperty("result").GetInt32(), Result(machine));
        Assert.Equal(row.GetProperty("deadline_after").GetInt32(), Context(machine).Deadline);
        Assert.Equal(Result(machine), Context(machine).Result);
        Assert.Equal(row.GetProperty("rng_state_after").GetUInt32(), rng.State);
        Assert.Equal(row.GetProperty("calls").EnumerateArray().Select(c => c.TryGetProperty("clock", out _) ? "clock" : "rng"), calls);
        Assert.Equal(row.GetProperty("pc").GetInt32(), words.Length);
        Assert.Equal(2, machine.InstructionPointer);
        Assert.Equal(words.Length + 2, machine.Program.Instructions[1].WordOffset + 1 + machine.Program.Instructions[1].Operands.Length);
    }

    [Fact]
    public void Native_services_are_an_explicit_optional_constructor_argument()
    {
        foreach (var sourceType in new[] { typeof(RseFile), typeof(RseProgram) })
        {
            var constructor = typeof(RseMachine).GetConstructor([
                sourceType, typeof(IRseRuntimeHost), typeof(IRseTourRuntimeHost), typeof(RseNativeClockRandomCore)]);
            Assert.NotNull(constructor);
            var parameter = constructor.GetParameters()[3];
            Assert.Equal("nativeServices", parameter.Name);
            Assert.True(parameter.IsOptional);
            Assert.Null(parameter.DefaultValue);
        }
    }
}
