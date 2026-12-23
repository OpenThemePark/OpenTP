namespace OpenTP.Simulation.Finance;

/// <summary>
/// The overdraft test that ends Finance_CloseAccountingPeriod (Game.exe:005c0b10), run after
/// the loan instalments.
/// </summary>
public static class BankruptcyCore
{
	private const long ThirtyDaysInTicks = 0x1792_f864_8000;

	/// <summary>
	/// True when the balance (+0x14) is negative and more than five whole 30-day periods have
	/// passed since the turn it went negative (+0x128). +0x124 is the balance of the last
	/// withdrawal: when it is not negative, no time is counted.
	/// </summary>
	public static bool IsBankrupt( int balance, int lastBalance, int turnEnteredRed, uint currentTurn,
		int funnySecondsPerRealSecond )
	{
		if ( balance >= 0 || lastBalance >= 0 )
			return false;
		// GameTime_ElapsedSinceTurn (00608d50): turns are quarter real seconds.
		long elapsed = unchecked(
			(long)(currentTurn - (uint)turnEnteredRed) * (uint)funnySecondsPerRealSecond / 4 * 10_000_000 );
		return elapsed / ThirtyDaysInTicks > 5;
	}
}
