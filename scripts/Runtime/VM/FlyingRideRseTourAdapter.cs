using OpenTP.Simulation.FlyingRides;
using OpenTP.Simulation.Timing;

namespace OpenTP.Runtime;

/// <summary>One admitted Science script. The park clock owns both dispatch boundaries.</summary>
internal sealed class ScienceTourScript
{
    // RseMachine.CheckpointProgramId, Science TourRide.RSE (SHA-256 A0413F44…FB60271).
    internal static ScienceTourFlight.Binding Registry => new( 6, 19, 39 );
    internal const string ProgramId = "945F2941AD92DA705EBF2AAE196E95D26607E8170DA79F60408A7DF885BB68D6";
    internal RseMachine Machine { get; }
    internal ScienceTourFlight Flight { get; }

    private ScienceTourScript(RseMachine machine, ScienceTourFlight flight)
        => (Machine, Flight) = (machine, flight);

    // The station may already be looping on VAR_SPECIAL. Preserve its script,
    // clock and animation host instead of replaying the opening instructions.
    internal static ScienceTourScript? Bind(RseMachine station, ScienceTourFlight flight,
        IRseRuntimeHost? host, Func<int> parkMilliseconds)
    {
        var saved = station.Capture();
        if (saved.ProgramId != ProgramId || station.GetVar("VAR_SPECIAL") != 0 ||
            flight.Context.ReadInt32(0x9c) != 0) return null;
        var tour = new FlyingRideRseTourAdapter(flight.Context, flight.Table, flight.Environment);
        var machine = new RseMachine(station.Program, host, tour);
        machine.BindParkClock(parkMilliseconds);
        machine.Restore(saved);
        return new ScienceTourScript(machine, flight);
    }

    internal void Step(int scriptCounter, int speed)
    {
        if (!Flight.ScriptDue(scriptCounter)) return;
        // 006a6d36..006a6d43 skips seven passes. This RSE has no TURBO.
        // Its saved native instruction budget (+94) is 50. 006b5e60 and
        // 006b5ee0 consume VAR_DURATION and +c0 after execution.
        Machine.Advance(8 * GameLoopFixedStepCore.StepMilliseconds / 1000d, 50);
        Flight.AfterScript(Machine.GetVar("VAR_DURATION"), checked((short)speed));
    }
}

/// <summary>
/// Optional bridge from the shared RSE VM to the reconstructed TOUR domain.
/// Supply a separate context per script and one registry per map. This adapter
/// does not create a Godot engine, choose a seed, or schedule simulation ticks.
/// </summary>
public sealed class FlyingRideRseTourAdapter(
    FlyingRideTourScriptContext context,
    FlyingRideIslandTable table,
    FlyingRideTourScriptEnvironment environment) : IRseNativeTourRuntimeHost
{
    private readonly HashSet<int> admittedEngineCommands = new();

    /// <summary>
    /// Explicit engine-service declaration for native commands 1/2/3/4/9.
    /// The set is copied. Declare a command only when every reachable service is
    /// supplied for the admitted domain. This is not a dry run or a rollback
    /// guarantee: implementations, resource availability and callback mutations
    /// can still fail during the operation. Pure commands need no declaration.
    /// </summary>
    public FlyingRideRseTourAdapter(FlyingRideTourScriptContext context,
        FlyingRideIslandTable table, FlyingRideTourScriptEnvironment environment,
        IEnumerable<int> admittedEngineCommands) : this(context, table, environment)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(environment);
        ArgumentNullException.ThrowIfNull(admittedEngineCommands);
        foreach (int command in admittedEngineCommands)
        {
            if (command is not (1 or 2 or 3 or 4 or 9))
                throw new ArgumentOutOfRangeException(nameof(admittedEngineCommands), command, "Expected an engine-bound TOUR command.");
            this.admittedEngineCommands.Add(command);
        }
    }

    public void AdmitNativeTour(RseNativeInstructionContext live, uint rawSelector)
    {
        ArgumentNullException.ThrowIfNull(live);
        AdmitServices(rawSelector);
        // Inspect the token, never the scalar value. Variable storage remains
        // lazy and is reloaded by the VM at each native read/write boundary.
        if (rawSelector == 2) return;
        uint token = live.Read32(checked(live.Read(0x18) + live.Read(0x3c) * 4u + 8u));
        uint index = token & 0xffffffu;
        if ((token & 0xff000000u) == 0x40000000u &&
            (index >= live.Read(0x8c) || live.Read(0x1c) == 0 ||
             (ulong)live.Read(0x1c) + index * 4ul + 3ul > uint.MaxValue))
            throw new NotSupportedException($"Unadmitted native TOUR variable {index}.");
    }

    private void AdmitServices(uint rawSelector)
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(environment);
        if (!FlyingRideTourScriptCore.IsSupportedCommand(unchecked((int)rawSelector)))
            throw new NotSupportedException($"Unsupported raw TOUR selector 0x{rawSelector:x8}.");
        if ((rawSelector is 1 or 2 or 3 or 4 or 9) && !admittedEngineCommands.Contains((int)rawSelector))
            throw new NotSupportedException("Native TOUR engine services have not been explicitly admitted.");
        // The lifecycle base exposes known throwing placeholders. Reject those
        // structurally, without invoking a service. An override is NOT proof it
        // will succeed for every argument; runtime engine failures stay visible.
        string[] required = rawSelector switch
        {
            1 => ["NextRandom", "CreateResource", "CreateModel", "ConfigureModel", "FindModelPart"],
            2 => ["FindModelPart", "RemoveModelPart", "ReleaseResource", "ReleaseModel", "ReleaseTail", "FreeIslandImage"],
            3 => ["FindModelPart"],
            4 => ["FindModelPart", "RemoveModelPart"],
            9 => ["NextRandom", "ConfigureModel", "ReleaseResource", "FindModelPart", "RemoveModelPart"],
            _ => [],
        };
        foreach (string name in required)
        {
            var method = typeof(FlyingRideLifecycleBoundary).GetMethod(name)!;
            var implementation = environment.GetType().GetMethod(name,
                method.GetParameters().Select(parameter => parameter.ParameterType).ToArray());
            if (implementation is null || implementation.DeclaringType == typeof(FlyingRideLifecycleBoundary) ||
                implementation.GetBaseDefinition().DeclaringType != typeof(FlyingRideLifecycleBoundary))
                throw new NotSupportedException($"Native TOUR {rawSelector} requires lifecycle service {name}.");
        }
    }

    public void ExecuteNativeTour(RseNativeInstructionContext live, RseTourOperands operands)
    {
        if (operands.Count == 0)
            throw new InvalidDataException("TOUR instruction has no raw selector.");
        uint selector = operands.GetRawWord(0);
        ArgumentNullException.ThrowIfNull(live);
        AdmitServices(selector);
        if (operands.Count != (selector == 2 ? 1 : 2))
            throw new InvalidDataException("Native TOUR operand count does not match selector.");
        var view = new FlyingRideTourScriptContext(
            offset => unchecked((int)live.Read(checked((uint)offset))),
            (offset, value) => live.Write(checked((uint)offset), unchecked((uint)value)));
        FlyingRideTourScriptCore.Execute(unchecked((int)selector), view, new NativeOperands(operands), table, environment);
    }

    public void ExecuteTour(RseTourOperands operands)
    {
        if (operands.Count == 0)
            throw new InvalidDataException("TOUR instruction has no raw selector.");
        int selector = unchecked((int)operands.GetRawWord(0));
        if (!FlyingRideTourScriptCore.IsSupportedCommand(selector))
            throw new NotSupportedException($"Unsupported raw TOUR selector 0x{selector:x8}.");
        // Native BRANCH_Z/NZ compare this same register (006a8dac/006a8e78).
        context.WriteInt32(0x48, operands.Result);
        if (!FlyingRideTourScriptCore.Execute(selector, context, new NativeOperands(operands), table, environment))
            throw new NotSupportedException($"Unsupported raw TOUR selector 0x{selector:x8}.");
        operands.Result = context.ReadInt32(0x48);
    }

    // 006ad380: only high byte 0x40 denotes a variable; other tags return a
    // sign-extended low WORD. Do not use RseMachine's general 24-bit literal path.
    private sealed class NativeOperands(RseTourOperands operands) : IFlyingRideTourScriptOperands
    {
        public bool IsVariableOperand(int index) =>
            (operands.GetRawWord(checked(index + 1)) & 0xff000000u) == 0x40000000u;
        public int ReadOperand(int index)
        {
            int position = checked(index + 1);
            return IsVariableOperand(index) ? operands.Read(position) : unchecked((short)operands.GetRawWord(position));
        }
        public void WriteOperand(int index, int value) => operands.Write(checked(index + 1), value);
    }
}
