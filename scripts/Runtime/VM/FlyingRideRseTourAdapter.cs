using OpenTP.Simulation.FlyingRides;

namespace OpenTP.Runtime;

/// <summary>
/// Optional bridge from the shared RSE VM to the reconstructed TOUR domain.
/// Supply a separate context per script and one registry per map. This adapter
/// does not create a Godot engine, choose a seed, or schedule simulation ticks.
/// </summary>
public sealed class FlyingRideRseTourAdapter(
    FlyingRideTourScriptContext context,
    FlyingRideIslandTable table,
    FlyingRideTourScriptEnvironment environment) : IRseTourRuntimeHost
{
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
