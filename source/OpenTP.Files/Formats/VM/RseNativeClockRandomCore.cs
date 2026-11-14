namespace OpenTP;

/// <summary>Per-VM native context cells +48 (result) and +c4 (single deadline).</summary>
public sealed class RseNativeClockRandomContext
{
    private readonly Action<int>? _publishResult;
    private int _result;

    /// <param name="publishResult">Optional synchronous VM condition/branch flag publisher.</param>
    public RseNativeClockRandomContext(Action<int>? publishResult = null) => _publishResult = publishResult;

    public int Deadline { get; set; }
    public int Result
    {
        get => _result;
        set { _result = value; _publishResult?.Invoke(value); }
    }
}

/// <summary>
/// Explicitly admitted original RSE primitives; no scheduler or default services.
/// Supply the shared absolute clock (00a03bc0), never VM elapsed time, and the
/// shared ParkMap RNG (0040a92f -> 006493e0). Serialize all consumers externally.
/// </summary>
public sealed class RseNativeClockRandomCore
{
    private readonly Func<int> _absoluteNow;
    private readonly Func<int> _nextRandom;

    public RseNativeClockRandomCore(Func<int> absoluteNow, Func<int> nextRandom)
    {
        _absoluteNow = absoluteNow ?? throw new ArgumentNullException(nameof(absoluteNow));
        _nextRandom = nextRandom ?? throw new ArgumentNullException(nameof(nextRandom));
    }

    /// <summary>
    /// Opcode 28, 006a8c47: snapshot both raw words before entry. Bound is NOT
    /// a decoded variable. A zero divisor throws after the shared draw, leaving
    /// result/destination unchanged (native #DE at 006a8c93).
    /// </summary>
    public void Rand(RseNativeClockRandomContext context, uint rawDestination, uint rawBound,
        Action<int, int> writeVariable)
    {
        int draw = (int)(unchecked((uint)_nextRandom()) >> 1);
        int divisor = unchecked((short)rawBound) + 1;
        int value = draw % divisor;
        Publish(context, rawDestination, value, writeVariable);
    }

    /// <summary>
    /// Opcode 95, 006ab2c8: one scalar operand. Decode once BEFORE the clock
    /// callback, then replace the deadline using wrapping addition. No result write.
    /// Variable callbacks take the low-24-bit variable index, not operand position.
    /// </summary>
    public void SetTimer(RseNativeClockRandomContext context, uint rawDuration,
        Func<int, int> readVariable)
    {
        int duration = (rawDuration & 0xff000000u) == 0x40000000u
            ? readVariable((int)(rawDuration ^ 0x40000000u))
            : unchecked((short)rawDuration);
        int now = _absoluteNow();
        context.Deadline = unchecked(now + duration);
    }

    /// <summary>
    /// Opcode 96, 006ab2f7: clock first, THEN reload context+c4. Signed clamp
    /// of the wrapping difference; the deadline itself is never rewritten.
    /// </summary>
    public void GetTimer(RseNativeClockRandomContext context, uint rawDestination,
        Action<int, int> writeVariable)
    {
        int now = _absoluteNow();
        int remaining = unchecked(context.Deadline - now);
        Publish(context, rawDestination, remaining < 0 ? 0 : remaining, writeVariable);
    }

    /// <summary>Opcode 7, 006a75d5: same shared absolute clock and result/destination tail.</summary>
    public void GetTime(RseNativeClockRandomContext context, uint rawDestination,
        Action<int, int> writeVariable)
        => Publish(context, rawDestination, _absoluteNow(), writeVariable);

    private static void Publish(RseNativeClockRandomContext context, uint destination, int value,
        Action<int, int> writeVariable)
    {
        // 006a75f8 precedes the destination gate and store at 006a7612.
        context.Result = value;
        if ((destination & 0xff000000u) == 0x40000000u)
            writeVariable((int)(destination ^ 0x40000000u), value);
    }
}
