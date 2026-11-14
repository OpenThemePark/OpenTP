using System.Reflection;
using OpenTP.Simulation.FlyingRides;

namespace OpenTP.Files.Tests;

public sealed class RseNativeDispatchTests
{
    private static uint Op(RseOpcode opcode) => RseTestData.Opcode(opcode);
    private static uint Var(int index) => RseTestData.Variable(index);
    private static RseNativeClockRandomContext Context(RseMachine machine) =>
        Assert.IsType<RseNativeClockRandomContext>(typeof(RseMachine)
            .GetField("_nativeContext", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(machine));

    private sealed class ResultHost(int result) : IRseTourRuntimeHost
    {
        public void ExecuteTour(RseTourOperands operands) => operands.Result = result;
    }

    [Fact]
    public void Faulting_rand_draws_without_publishing_any_result()
    {
        var rng = new FlyingRideMapRandomState(1);
        int draws = 0;
        var machine = new RseMachine(RseTestData.BuildFile([
            Op(RseOpcode.TEST), Var(1),
            Op(RseOpcode.RAND), Var(0), 0xffff,
            Op(RseOpcode.END)
        ], variableCount: 2), nativeServices: new RseNativeClockRandomCore(
            () => throw new Exception("Unexpected clock"), () => { draws++; return rng.Next(); }));
        machine.SetVar(0, 123);
        machine.SetVar(1, -7);
        machine.Advance(0, maxSteps: 1);
        var context = Context(machine);
        // Observe actual result-cell publications, including equal-value writes.
        // No production tracing API is needed for this fault-order regression.
        var publisher = typeof(RseNativeClockRandomContext).GetField("_publishResult",
            BindingFlags.Instance | BindingFlags.NonPublic)!;
        var original = (Action<int>)publisher.GetValue(context)!;
        var publications = new List<int>();
        publisher.SetValue(context, (Action<int>)(value => { publications.Add(value); original(value); }));
        Assert.Throws<DivideByZeroException>(() => machine.Advance(0, maxSteps: 1));
        Assert.Equal(1, draws);
        Assert.Equal(3412190274u, rng.State); // Original seed-1 observation.
        Assert.Equal(123, machine.GetVar(0));
        Assert.Equal(-7, context.Result);
        Assert.Equal(0, context.Deadline);
        Assert.Empty(publications);
    }

    [Fact]
    public void Two_vms_share_one_map_rng_and_absolute_clock_but_not_deadlines()
    {
        int now = 1000;
        var calls = new List<string>();
        var rng = new FlyingRideMapRandomState(1);
        var services = new RseNativeClockRandomCore(
            () => { calls.Add("clock"); return now; },
            () => { calls.Add("rng"); return rng.Next(); });
        RseMachine Create(uint duration) => new(RseProgram.Decode(RseTestData.BuildFile([
            Op(RseOpcode.SETTIMER), duration,
            Op(RseOpcode.RAND), Var(0), 5,
            Op(RseOpcode.GETTIMER), Var(1),
            Op(RseOpcode.GETTIME), Var(2),
            Op(RseOpcode.END)
        ], variableCount: 3)), nativeServices: services);
        var first = Create(100);
        var second = Create(200);
        first.Advance(0, maxSteps: 2);
        second.Advance(0, maxSteps: 2);
        Assert.NotSame(Context(first), Context(second));
        // Retained two-draw original-instruction shared-rng-chain.json.
        Assert.Equal(5, first.GetVar(0));
        Assert.Equal(3, second.GetVar(0));
        Assert.Equal(3050233438u, rng.State);
        now = 1150;
        first.Advance(80);
        second.Advance(0.001);
        Assert.Equal(0, first.GetVar(1));
        Assert.Equal(50, second.GetVar(1));
        Assert.Equal(1100, Context(first).Deadline);
        Assert.Equal(1200, Context(second).Deadline);
        Assert.Equal(1150, first.GetVar(2));
        Assert.Equal(1150, second.GetVar(2));
        Assert.Equal(new[] { "clock", "rng", "clock", "rng", "clock", "clock", "clock", "clock" }, calls);
    }

    [Theory]
    [InlineData(0u, 0)]
    [InlineData(0x40000001u, 1)]
    public void Rand_uses_raw_bound_and_draws_even_for_zero(uint rawBound, int expected)
    {
        var rng = new FlyingRideMapRandomState(1);
        var machine = new RseMachine(RseTestData.BuildFile([
            Op(RseOpcode.RAND), Var(0), rawBound, Op(RseOpcode.END)
        ], variableCount: 2), nativeServices: new RseNativeClockRandomCore(
            () => throw new Exception("Unexpected clock"), rng.Next));
        machine.SetVar(1, 456);
        machine.Advance(0);
        Assert.Equal(expected, machine.GetVar(0));
        Assert.Equal(expected, Context(machine).Result);
        Assert.Equal(3412190274u, rng.State);
    }

    [Theory]
    [InlineData(0x0000ffffu, -1)]
    [InlineData(0xffffffffu, -1)]
    [InlineData(0x41000001u, 1)]
    [InlineData(0x40000001u, 456)]
    public void Timer_scalar_is_signed16_or_exact_40_tag_and_is_read_before_clock(uint rawDuration, int duration)
    {
        RseMachine machine = null!;
        int clocks = 0;
        var file = RseTestData.BuildFile([
            Op(RseOpcode.SETTIMER), rawDuration,
            Op(RseOpcode.GETTIMER), Var(0),
            Op(RseOpcode.END)
        ], variableCount: 2);
        var originalWords = file.Words.ToArray();
        machine = new RseMachine(file, nativeServices: new RseNativeClockRandomCore(
            () => { clocks++; machine.SetVar(1, 999); return 1000; },
            () => throw new Exception("Unexpected RNG")));
        machine.SetVar(1, 456);
        machine.Advance(0, maxSteps: 1);
        Assert.Equal(1000 + duration, Context(machine).Deadline);
        Assert.Equal(0, Context(machine).Result);
        machine.Advance(0);
        Assert.Equal(Math.Max(0, duration), machine.GetVar(0));
        Assert.Equal(2, clocks);
        Assert.Equal(originalWords, file.Words);
        Assert.Single(machine.Program.Instructions[0].Operands);
        Assert.Single(machine.Program.Instructions[1].Operands);
        Assert.Equal(2, machine.Program.Instructions[1].WordOffset);
    }

    public static IEnumerable<object[]> BranchCases()
    {
        foreach (var writer in new[] { RseOpcode.COPY, RseOpcode.TEST, RseOpcode.TOUR })
        {
            yield return [writer, RseOpcode.RAND, 0];
            yield return [writer, RseOpcode.RAND, 5];
            yield return [writer, RseOpcode.GETTIMER, 0];
            yield return [writer, RseOpcode.GETTIMER, 20];
            yield return [writer, RseOpcode.GETTIME, -17];
            yield return [writer, RseOpcode.GETTIME, 0];
            yield return [writer, RseOpcode.GETTIME, 42];
        }
    }

    [Theory]
    [MemberData(nameof(BranchCases))]
    public void Native_result_drives_following_branch_after_other_writer(RseOpcode writer, RseOpcode producer, int expected)
    {
        int prior = expected == 0 ? 7 : 0;
        uint[] prefix = writer switch
        {
            RseOpcode.COPY => [Op(writer), Var(0), (uint)prior],
            RseOpcode.TEST => [Op(writer), Var(0)],
            _ => [Op(writer), 8]
        };
        var words = new List<uint>(prefix);
        if (producer == RseOpcode.GETTIMER)
            words.AddRange([Op(RseOpcode.SETTIMER), (uint)expected]);
        words.AddRange([Op(producer), Var(1)]);
        if (producer == RseOpcode.RAND) words.Add((uint)expected);
        var branch = expected == 0 ? RseOpcode.BRANCH_Z : expected < 0 ? RseOpcode.BRANCH_NV : RseOpcode.BRANCH_NZ;
        int branchOffset = words.Count;
        words.AddRange([Op(branch), RseTestData.Address(branchOffset + 5),
            Op(RseOpcode.COPY), Var(2), 99, Op(RseOpcode.END)]);
        var rng = new FlyingRideMapRandomState(1);
        var file = RseTestData.BuildFile(words.ToArray(), variableCount: 3);
        var originalWords = file.Words.ToArray();
        var machine = new RseMachine(file, tourHost: new ResultHost(prior),
            nativeServices: new RseNativeClockRandomCore(() => producer == RseOpcode.GETTIME ? expected : 1000, rng.Next));
        machine.SetVar(0, prior);
        machine.Advance(27);
        Assert.False(machine.IsRunning);
        Assert.Equal(expected, machine.GetVar(1));
        Assert.Equal(expected, Context(machine).Result);
        Assert.Equal(0, machine.GetVar(2)); // Following branch skipped sentinel COPY.
        Assert.Equal(originalWords, file.Words);
    }

    [Fact]
    public void Omitted_native_provider_retains_legacy_elapsed_clock_and_timer_dictionary()
    {
        var machine = new RseMachine(RseTestData.BuildFile([
            Op(RseOpcode.SETTIMER), 3, 77,
            Op(RseOpcode.GETTIMER), Var(0), 3,
            Op(RseOpcode.GETTIME), Var(1),
            Op(RseOpcode.RAND), Var(2), 0,
            Op(RseOpcode.END)
        ], variableCount: 3));
        machine.Advance(0.25);
        Assert.Equal(77, machine.GetVar(0));
        Assert.Equal(250, machine.GetVar(1));
        Assert.Equal(0, machine.GetVar(2));
        Assert.Null(typeof(RseMachine).GetField("_nativeContext", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(machine));
    }

    [Theory]
    [InlineData(RseOpcode.COPY)]
    [InlineData(RseOpcode.TEST)]
    [InlineData(RseOpcode.TOUR)]
    public void Other_result_writers_synchronize_native_context_immediately(RseOpcode writer)
    {
        uint[] prefix = writer switch
        {
            RseOpcode.COPY => [Op(writer), Var(0), 0xffff],
            RseOpcode.TEST => [Op(writer), Var(0)],
            _ => [Op(writer), 8]
        };
        var machine = new RseMachine(RseTestData.BuildFile([
            .. prefix, Op(RseOpcode.SETTIMER), 10, Op(RseOpcode.END)
        ], variableCount: 1), tourHost: new ResultHost(-1),
            nativeServices: new RseNativeClockRandomCore(() => 1000, () => throw new Exception("Unexpected RNG")));
        machine.SetVar(0, -1);
        machine.Advance(0, maxSteps: 1);
        Assert.Equal(-1, Context(machine).Result);
        machine.Advance(0, maxSteps: 1);
        Assert.Equal(-1, Context(machine).Result); // SETTIMER does not publish a result.
        Assert.Equal(1010, Context(machine).Deadline);
    }
}
