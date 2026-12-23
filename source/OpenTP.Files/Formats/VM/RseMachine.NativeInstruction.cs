namespace OpenTP;

public sealed partial class RseMachine
{
    private RseNativeInstructionContext? _nativeInstructionBinding;
    /// <summary>
    /// One original-dispatch instruction, never a slice or Advance(delta, 1).
    /// Admitted handlers: 1, 2, 3, 5, 6, 7, 16, 17, 18, 28, 31..35, 37..39, 44, 45, 47, 49, 50, 52, 53, 64, 95, 96. See rse-native-instruction-tick.md.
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
            RseOpcode.TOUR => pc + 1 < Program.Source.Words.Length ? RseProgram.NativeTourOperandCount(Program.Source.Words[pc + 1]) : 1,
            RseOpcode.SPAWNSOUND or RseOpcode.NAME or RseOpcode.GETTIME or RseOpcode.SETTIMER or RseOpcode.GETTIMER or RseOpcode.WAIT or RseOpcode.WAITABS or RseOpcode.TEST
                or RseOpcode.BRANCH or RseOpcode.BRANCH_Z or RseOpcode.BRANCH_NZ
                or RseOpcode.BRANCH_NV or RseOpcode.BRANCH_PV => 1,
            RseOpcode.WAITANIM or RseOpcode.LOOPANIM or RseOpcode.RAND or RseOpcode.ADD or RseOpcode.COPY or RseOpcode.CMP => 2,
            RseOpcode.TRIGANIM or RseOpcode.SUB or RseOpcode.DIV or RseOpcode.MOD => 3,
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
        bool waiting = instruction.Opcode is RseOpcode.WAIT or RseOpcode.WAITABS;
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

        bool Tagged(uint raw) => (raw & 0xff000000u) == 0x40000000u;
        void ValidateVariable(uint raw)
        {
            uint index = raw & 0xffffffu;
            if (index >= context.Read(0x8c) || context.Read(0x1c) == 0 ||
                (ulong)context.Read(0x1c) + index * 4ul > uint.MaxValue)
                throw new NotSupportedException($"Unadmitted native variable {index}");
        }
        if (instruction.Opcode == RseOpcode.ADD && Tagged(Program.Source.Words[pc + 1]))
        {
            ValidateVariable(Program.Source.Words[pc + 1]);
            if (Tagged(Program.Source.Words[pc + 2])) ValidateVariable(Program.Source.Words[pc + 2]);
        }

        if (instruction.Opcode is RseOpcode.SUB or RseOpcode.DIV or RseOpcode.MOD)
            for (int operand = 1; operand <= 3; operand++)
                if (Tagged(Program.Source.Words[pc + operand])) ValidateVariable(Program.Source.Words[pc + operand]);
        int Scalar(uint raw) => Tagged(raw) ? context.ReadVariable((int)(raw & 0xffffffu)) : unchecked((short)raw);

        bool branch = instruction.Opcode is RseOpcode.BRANCH or RseOpcode.BRANCH_Z
            or RseOpcode.BRANCH_NZ or RseOpcode.BRANCH_NV or RseOpcode.BRANCH_PV;
        int condition = unchecked((int)context.Read(0x48));
        bool take = instruction.Opcode switch
        {
            RseOpcode.BRANCH => true,
            RseOpcode.BRANCH_Z => condition == 0,
            RseOpcode.BRANCH_NZ => condition != 0,
            RseOpcode.BRANCH_NV => condition < 0,
            RseOpcode.BRANCH_PV => condition > 0,
            _ => false,
        };
        int targetPc = successor;
        if (branch && take)
        {
            uint raw = Program.Source.Words[pc + 1];
            // 006a8d71..006a8e99: only exact tag20; bad tags terminate.
            targetPc = (raw & 0xff000000u) == 0x20000000u ? (int)(raw & 0xffffffu) : -10000;
            if (targetPc >= 0 && !Program.TryGetInstructionIndexForWordOffset(targetPc, out _))
                throw new NotSupportedException("Native branch target is not an exact decoded instruction boundary");
        }
        if (instruction.Opcode is RseOpcode.COPY or RseOpcode.TEST or RseOpcode.CMP)
        {
            uint firstRaw = Program.Source.Words[pc + 1];
            // COPY stops after fetching a non-variable destination, leaving PC in
            // the fixed-arity operand. That original state has no managed boundary.
            if (instruction.Opcode == RseOpcode.COPY && !Tagged(firstRaw))
                throw new NotSupportedException("Native COPY requires a tagged destination for mapped continuation");
            if (Tagged(firstRaw)) ValidateVariable(firstRaw);
            if (instruction.Opcode == RseOpcode.CMP || instruction.Opcode == RseOpcode.COPY)
            {
                uint secondRaw = Program.Source.Words[pc + 2];
                if (Tagged(secondRaw)) ValidateVariable(secondRaw);
            }
        }

        if (instruction.Opcode == RseOpcode.RAND && context.NextRandom is null)
            throw new NotSupportedException("Native RAND requires an explicit shared map RNG boundary");
        if (instruction.Opcode is RseOpcode.GETTIME or RseOpcode.GETTIMER or RseOpcode.SETTIMER or RseOpcode.RAND)
            if (Tagged(Program.Source.Words[pc + 1])) ValidateVariable(Program.Source.Words[pc + 1]);

        bool animation = instruction.Opcode is RseOpcode.TRIGANIM or RseOpcode.WAITANIM or RseOpcode.LOOPANIM;
        float animationFactor = 0;
        IRseNativeAnimationRuntimeHost? animationHost = null;
        if (animation)
        {
            animationHost = context.AnimationHost
                ?? throw new NotSupportedException("Native animation requires an explicit matching live engine contract");
            if (!context.AdmitStartupPc53)
                throw new NotSupportedException("Native animation requires explicit PC53/nearest startup admission");
            for (int operand = 1; operand <= 2; operand++)
                if (Tagged(Program.Source.Words[pc + operand])) ValidateVariable(Program.Source.Words[pc + operand]);
            if (instruction.Opcode == RseOpcode.TRIGANIM && Tagged(Program.Source.Words[pc + 3]))
                ValidateVariable(Program.Source.Words[pc + 3]);
            // 006a73b3..006a73d8: cached before operand fetches or callbacks.
            double product = unchecked((short)context.Read(0xc0)) * (double)BitConverter.UInt32BitsToSingle(0x3c23d70a);
            animationFactor = (float)(product + 0.5d);
            // All signed-short controls have nonzero finite factors. Even the
            // smallest (-50) keeps uint32/factor inside signed64 ftol's domain.
            animationHost.AdmitNativeAnimation(context, instruction.Opcode);
        }

        IRseNativeTourRuntimeHost? nativeTourHost = null;
        if (instruction.Opcode == RseOpcode.TOUR)
        {
            uint selector = Program.Source.Words[pc + 1];
            if (selector is not (1 or 2 or 3 or 4 or 5 or 8 or 9 or 10 or 11 or 12 or 14 or 15 or 16 or 17 or 18))
                throw new NotSupportedException($"Unadmitted raw TOUR selector {selector:x8}");
            nativeTourHost = _tourHost as IRseNativeTourRuntimeHost
                ?? throw new NotSupportedException("Native TOUR requires an explicitly live-context host; legacy snapshots are not admissible");
            nativeTourHost.AdmitNativeTour(context, selector);
        }

        string? spawnPath = null;
        if (instruction.Opcode == RseOpcode.SPAWNSOUND &&
            (Program.Source.Words[pc + 1] & 0xff000000u) == 0x10000000u)
        {
            if (context.Registry is null)
                throw new NotSupportedException("SPAWNSOUND requires a live shared registry binding");
            spawnPath = context.Registry.PrepareSpawnSound(context.Address, Program.Source.Words[pc + 1]);
        }

        _nativeInstructionBinding = context;
        SetFlags(unchecked((int)context.Read(0x48)));
        if (_nativeContext is not null) _nativeContext.Deadline = unchecked((int)context.Read(0xc4));
        context.Write(0x3c, unchecked((uint)(pc + 1 + arity)));
        switch (instruction.Opcode)
        {
            case RseOpcode.TRIGANIM:
            {
                // 006a7dbf: two decoded selectors, then a raw optional result
                // destination. The trigger starts a native request but does not
                // rewind/yield like WAITANIM (17).
                context.Write(0x3c, unchecked((uint)(pc + 2)));
                int triggerAnimationId = Scalar(Program.Source.Words[pc + 1]);
                context.Write(0x3c, unchecked((uint)(pc + 3)));
                int triggerSection = Scalar(Program.Source.Words[pc + 2]);
                context.Write(0x3c, unchecked((uint)successor));
                uint triggerDestination = Program.Source.Words[pc + 3];

                // Native WORD store at context+e4; retain the adjacent high word.
                context.Write(0xe4, (context.Read(0xe4) & 0xffff0000u) | 1000u);
                uint asset = context.Read(0xc8);
                uint returned = asset == 0 ? 0 : animationHost!.RequestNativeAnimation(context,
                    context.Read32(unchecked(0xa327a4u + asset * 4u)), triggerAnimationId, triggerSection,
                    0, BitConverter.SingleToUInt32Bits(animationFactor), 0);

                // 006a7e84..006a7e9a: signed subtract/clamp; result is also
                // optionally copied to the raw tagged variable destination.
                int triggerDuration = unchecked((int)(returned - 300u));
                if (triggerDuration < 300) triggerDuration = 300;
                context.Write(0x48, unchecked((uint)triggerDuration));
                if (Tagged(triggerDestination)) context.WriteVariable((int)(triggerDestination & 0xffffffu), triggerDuration);

                // Native clock callback precedes FILD of the live +48 cell.
                uint start = context.AbsoluteClock();
                int liveDuration = unchecked((int)context.Read(0x48));
                long delay = (long)(liveDuration / (double)animationFactor);
                context.Write(0xa4, unchecked(start + (uint)delay));
                context.Write(0xa8, 0xffff);
                break;
            }
            case RseOpcode.WAITANIM:
            case RseOpcode.LOOPANIM:
                // 006a7eee / 006a8045: first scalar is read with PC at
                // the second operand, including when polling an existing wait.
                context.Write(0x3c, unchecked((uint)(pc + 2)));
                int animationId = Scalar(Program.Source.Words[pc + 1]);
                context.Write(0x3c, unchecked((uint)successor));
                int section = Scalar(Program.Source.Words[pc + 2]);
                uint key = unchecked((uint)animationId + ((uint)section << 16));
                bool loop = instruction.Opcode == RseOpcode.LOOPANIM;
                if (loop && context.Read(0xa8) == key) break;
                bool initializeAnimation = loop || context.Read(0xa0) == 0;
                if (initializeAnimation)
                {
                    // WORD store: preserve adjacent high16, not a DWORD1000.
                    context.Write(0xe4, (context.Read(0xe4) & 0xffff0000u) | 1000u);
                    uint asset = context.Read(0xc8);
                    uint returned = asset == 0 ? 0 : animationHost!.RequestNativeAnimation(context,
                        context.Read32(unchecked(0xa327a4u + asset * 4u)), animationId, section,
                        loop ? 1u : 0u, BitConverter.SingleToUInt32Bits(animationFactor), 0);
                    if (loop)
                    {
                        context.Write(0xa4, 0);
                        context.Write(0xa8, key); // retained across callback mutations
                        break;
                    }
                    // 006a7fd2: wrapping subtract, then zero-extended FILD QWORD.
                    // PC53 division and signed64 truncation; retain only low EAX.
                    uint elapsed = unchecked(returned - 300u);
                    uint delay = unchecked((uint)(long)(elapsed / (double)animationFactor));
                    context.Write(0xa0, delay < 300u ? 300u : delay); // unsigned clamp
                    uint start = context.AbsoluteClock();
                    context.Write(0xa0, unchecked(context.Read(0xa0) + start));
                    context.Write(0x3c, unchecked(context.Read(0x3c) - 3));
                    context.Write(0x98, 0);
                    context.Write(0xa4, 0);
                    context.Write(0xa8, 0xffff);
                }
                else
                {
                    uint poll = context.AbsoluteClock();
                    if (poll < context.Read(0xa0))
                    {
                        context.Write(0x3c, unchecked(context.Read(0x3c) - 3));
                        context.Write(0x98, 0);
                    }
                    else context.Write(0xa0, 0);
                }
                break;
            case RseOpcode.TOUR:
                ReadOnlyMemory<uint> rawTourWords = Program.Source.Words.AsSpan(pc + 1, arity).ToArray();
                nativeTourHost!.ExecuteNativeTour(context, new RseTourOperands(rawTourWords,
                    operand => Scalar(rawTourWords.Span[operand]),
                    (operand, value) => {
                        uint raw = rawTourWords.Span[operand];
                        if (Tagged(raw)) context.WriteVariable((int)(raw & 0xffffffu), value);
                    },
                    () => unchecked((int)context.Read(0x48)),
                    value => { context.Write(0x48, unchecked((uint)value)); SetFlags(value); }));
                break;
            case RseOpcode.SPAWNSOUND:
                if (spawnPath is not null) context.Registry!.SpawnSoundPrepared(context.Address, spawnPath);
                break;
            case RseOpcode.NAME:
                uint name = Program.Source.Words[pc + 1];
                if ((name & 0xff000000u) == 0x10000000u) context.Write(0x74, name & 0xffffffu);
                break;
            case RseOpcode.GETTIME:
            case RseOpcode.SETTIMER:
            case RseOpcode.GETTIMER:
            case RseOpcode.RAND:
                // Reuse the proven primitive core. This adapter publishes at the
                // original store, never copying a stale snapshot over the raw image.
                var clockContext = new RseNativeClockRandomContext(value => context.Write(0x48, unchecked((uint)value)));
                bool drawReturned = false;
                var clockCore = new RseNativeClockRandomCore(() => {
                    int now = unchecked((int)context.AbsoluteClock());
                    // GETTIMER 006ab30c reads c4 AFTER the clock callback.
                    clockContext.Deadline = unchecked((int)context.Read(0xc4));
                    return now;
                }, () => {
                    int draw = context.NextRandom!();
                    drawReturned = true;
                    return draw;
                });
                void StoreClockVariable(int target, int value) =>
                    context.Write32(checked(context.Read(0x1c) + (uint)target * 4), unchecked((uint)value));
                uint rawClockOperand = Program.Source.Words[pc + 1];
                if (instruction.Opcode == RseOpcode.GETTIME)
                    clockCore.GetTime(clockContext, rawClockOperand, StoreClockVariable);
                else if (instruction.Opcode == RseOpcode.GETTIMER)
                    clockCore.GetTimer(clockContext, rawClockOperand, StoreClockVariable);
                else if (instruction.Opcode == RseOpcode.SETTIMER)
                {
                    clockCore.SetTimer(clockContext, rawClockOperand, context.ReadVariable);
                    context.Write(0xc4, unchecked((uint)clockContext.Deadline));
                }
                else
                {
                    uint rawBound = Program.Source.Words[pc + 2];
                    try { clockCore.Rand(clockContext, rawClockOperand, rawBound, StoreClockVariable); }
                    catch (DivideByZeroException error) when (drawReturned && unchecked((short)rawBound) == -1)
                    {
                        // Both operands were fetched and the shared draw consumed;
                        // no result/destination store has occurred at native #DE.
                        PublishNativeInstructionState(context);
                        throw new DivideByZeroException("Native IDIV zero divisor at 006a8c93", error);
                    }
                }
                break;
            case RseOpcode.BRANCH:
            case RseOpcode.BRANCH_Z:
            case RseOpcode.BRANCH_NZ:
            case RseOpcode.BRANCH_NV:
            case RseOpcode.BRANCH_PV:
                context.Write(0x3c, unchecked((uint)targetPc));
                break;
            case RseOpcode.COPY:
                int copyTarget = (int)(Program.Source.Words[pc + 1] & 0xffffffu);
                context.WriteVariable(copyTarget, Scalar(Program.Source.Words[pc + 2]));
                // 006a74ba/006a74d7 reload pointer and destination after store.
                context.Write(0x48, context.Read32(checked(context.Read(0x1c) + (uint)copyTarget * 4)));
                break;
            case RseOpcode.TEST:
                uint test = Program.Source.Words[pc + 1];
                if (Tagged(test)) context.Write(0x48, unchecked((uint)Scalar(test)));
                break;
            case RseOpcode.CMP:
                // 006a938d..006a93cc: decode rhs even when lhs is untagged;
                // subtract wraps int32, branches inspect stored sign, not CPU OF.
                int compareRight = Scalar(Program.Source.Words[pc + 2]);
                uint compareLeft = Program.Source.Words[pc + 1];
                if (Tagged(compareLeft))
                    context.Write(0x48, unchecked((uint)(Scalar(compareLeft) - compareRight)));
                break;
            case RseOpcode.ADD:
                uint destination = Program.Source.Words[pc + 1];
                if (Tagged(destination))
                {
                    uint source = Program.Source.Words[pc + 2];
                    int value = Tagged(source) ? context.ReadVariable((int)(source & 0xffffffu)) : unchecked((short)source);
                    int target = (int)(destination & 0xffffffu);
                    context.WriteVariable(target, unchecked(context.ReadVariable(target) + value));
                    // 006a90f4 reloads the variable pointer AND destination after writing.
                    // Admission checked the destination before execution; the original reload
                    // does not revalidate a count cell that the destination itself can alias.
                    context.Write(0x48, context.Read32(checked(context.Read(0x1c) + (uint)target * 4)));
                }
                break;
            case RseOpcode.SUB:
            case RseOpcode.DIV:
            case RseOpcode.MOD:
                uint output = Program.Source.Words[pc + 1];
                // DIV/MOD read lhs before fetching rhs; SUB fetches all three first.
                if (instruction.Opcode != RseOpcode.SUB) context.Write(0x3c, unchecked((uint)(pc + 3)));
                int left = Scalar(Program.Source.Words[pc + 2]);
                if (instruction.Opcode != RseOpcode.SUB) context.Write(0x3c, unchecked((uint)successor));
                int right = Scalar(Program.Source.Words[pc + 3]);
                if (instruction.Opcode != RseOpcode.SUB && left == int.MinValue && right == -1)
                {
                    // Original IDIV faults before result/destination writes, including MOD.
                    PublishNativeInstructionState(context);
                    throw new OverflowException($"Native IDIV overflow at {(instruction.Opcode == RseOpcode.DIV ? 0x006a923d : 0x006a9309):x8}");
                }
                int result = instruction.Opcode == RseOpcode.SUB ? unchecked(left - right)
                    : right == 0 ? 0 : instruction.Opcode == RseOpcode.DIV ? left / right : left % right;
                context.Write(0x48, unchecked((uint)result));
                if (Tagged(output)) context.WriteVariable((int)(output & 0xffffffu), result);
                break;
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
