namespace OpenTP.Simulation.Timing;

/// <summary>
/// Exact integer arithmetic preceding FileTimeToSystemTime in
/// GameTime_UpdateCalendar (Game.exe:006083f1-00608433). Conversion and its
/// failure-side effects remain separate.
/// </summary>
public static class GameTimeFunnyClockCore
{
	public const uint DefaultFunnySecondsPerRealSecond = 0x3a98;
	public const long FileTimeTicksPerSecond = 10_000_000;
	public const ulong JanuaryFirst2000FileTime = 125_911_584_000_000_000;

	/// <summary>
	/// The executable zero-extends both 32-bit inputs, multiplies them as a
	/// 64-bit value, then calls signed __alldiv with divisor four.
	/// </summary>
	public static long ComputeElapsedFunnySeconds(
		uint parkTurn,
		uint funnySecondsPerRealSecond = DefaultFunnySecondsPerRealSecond )
	{
		ulong product = unchecked((ulong)parkTurn * funnySecondsPerRealSecond);
		return unchecked((long)product) / 4;
	}

	/// <summary>
	/// Preserves the original divide-before-multiply order, wrapping 64-bit
	/// multiplication, and wrapping FILETIME addition.
	/// </summary>
	public static ulong ComputeFileTime(
		uint parkTurn,
		uint funnySecondsPerRealSecond = DefaultFunnySecondsPerRealSecond,
		ulong funnyTimeStart = JanuaryFirst2000FileTime )
	{
		long elapsedSeconds = ComputeElapsedFunnySeconds( parkTurn, funnySecondsPerRealSecond );
		long elapsedFileTimeTicks = unchecked(elapsedSeconds * FileTimeTicksPerSecond);
		return unchecked(funnyTimeStart + (ulong)elapsedFileTimeTicks);
	}
}
