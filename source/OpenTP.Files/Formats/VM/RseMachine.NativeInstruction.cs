namespace OpenTP;

public sealed partial class RseMachine
{
    private RseNativeInstructionContext? _nativeInstructionBinding;
    /// <summary>
    /// One original-dispatch instruction, never a slice or Advance(delta, 1).
    /// Admitted handlers: 1, 2, 6, 44, 45, 52 only. See rse-native-instruction-tick.md.
    /// Caller owns scheduler budget decrement, cleanup, shared clock and all services.
    /// </summary>
    public void ExecuteNativeInstruction(RseNativeInstructionContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        int pc = unchecked((int)context.Read(0x3c));
        if (!Program.TryGetInstructionIndexForWordOffset(pc, out int index))
            throw new NotSupportedException($"Native PC {pc} is not an exact decoded instruction boundary");
        var instruction = Program.Instructions[index];
        int arity = instruction.Opcode switch
        {
            RseOpcode.WAIT or RseOpcode.WAITABS => 1,
            RseOpcode.CRIT_LOCK or RseOpcode.CRIT_UNLOCK or RseOpcode.ENDSLICE or RseOpcode.END => 0,
            _ => throw new NotSupportedException($"Native single-instruction opcode {instruction.Opcode} is not admitted"),
        };
        // Validate all admission before publishing PC or making a boundary call.
        if (instruction.Operands.Length != arity || context.Read(0x50) != Program.Source.Words.Length || context.Read(0x18) == 0)
            throw new NotSupportedException("Native program shape does not match the decoded program");
        uint code = context.Read(0x18);
        for (int i = 0; i <= arity; i++)
            if (context.Read32(checked(code + (uint)(pc + i) * 4)) != Program.Source.Words[pc + i])
                throw new NotSupportedException("Native instruction image differs from decoded words");
        if (Program.Source.Words[pc] != (0x80000000u | (uint)instruction.Opcode))
            throw new NotSupportedException("Native opcode requires exact high byte 80");

        int successor = checked(pc + 1 + arity);
        if (instruction.Opcode != RseOpcode.END && successor != Program.Source.Words.Length &&
            !Program.TryGetInstructionIndexForWordOffset(successor, out _))
            throw new NotSupportedException("Native successor is not an exact decoded instruction boundary");
        bool waiting = arity == 1;
        bool first = waiting && context.Read(0xa0) == 0;
        int duration = 0;
        if (first)
        {
            uint raw = Program.Source.Words[pc + 1];
            duration = (raw & 0xff000000u) == 0x40000000u
                ? context.ReadVariable((int)(raw & 0xffffffu)) : unchecked((short)raw);
            if (instruction.Opcode == RseOpcode.WAIT)
            {
                if (!context.AdmitStartupPc53)
                    throw new NotSupportedException("WAIT requires explicit PC53/nearest startup admission");
                // Separate PC53 operations; original binary32 constants, then FSTP float.
                double product = unchecked((short)context.Read(0xc0)) * (double)BitConverter.UInt32BitsToSingle(0x3c23d70a);
                float factor = (float)(product + 0.5d);
                double scaled = duration / (double)factor;
                if (factor == 0 || !double.IsFinite(scaled) || scaled < int.MinValue || scaled >= 2147483648d)
                    throw new NotSupportedException("WAIT duration/factor outside admitted signed-int32 ftol domain");
                duration = (int)scaled;
            }
        }

        _nativeInstructionBinding = context;
        SetFlags(unchecked((int)context.Read(0x48)));
        if (_nativeContext is not null) _nativeContext.Deadline = unchecked((int)context.Read(0xc4));
        context.Write(0x3c, unchecked((uint)(pc + 1 + arity)));
        switch (instruction.Opcode)
        {
            case RseOpcode.CRIT_LOCK:
                context.Write32(0xb8c5b4, 1);
                break;
            case RseOpcode.CRIT_UNLOCK:
                context.Write32(0xb8c5b4, 0);
                context.Write(0x98, 0);
                break;
            case RseOpcode.ENDSLICE:
                context.Write(0x98, 0);
                break;
            case RseOpcode.END:
                context.Write(0x3c, unchecked((uint)-10000));
                break;
            default:
                uint now = context.AbsoluteClock();
                if (first)
                    context.Write(0xa0, unchecked(now + (uint)duration));
                // Pending comparison and rewind reload live cells AFTER the callback.
                if (first || now < context.Read(0xa0))
                {
                    context.Write(0x3c, unchecked(context.Read(0x3c) - 2));
                    context.Write(0x98, 0);
                }
                else context.Write(0xa0, 0);
                break;
        }
        PublishNativeInstructionState(context);
    }

    private void PublishNativeInstructionState(RseNativeInstructionContext context)
    {
        int pc = unchecked((int)context.Read(0x3c));
        if (pc < 0) InstructionPointer = pc;
        else if (Program.TryGetInstructionIndexForWordOffset(pc, out int index)) InstructionPointer = index;
        else if (pc == Program.Source.Words.Length) InstructionPointer = Program.Instructions.Count;
        else throw new NotSupportedException($"Native callback produced non-boundary PC {pc}");
        IsRunning = pc >= 0;
        SetFlags(unchecked((int)context.Read(0x48)));
        if (_nativeContext is not null) _nativeContext.Deadline = unchecked((int)context.Read(0xc4));
        // Variables are accessed through the live binding, including pointer reloads.
        // No variable/context snapshot is copied back after an external boundary.
    }
}
