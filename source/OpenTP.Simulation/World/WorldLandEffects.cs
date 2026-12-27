using OpenTP.Simulation.Finance;

namespace OpenTP.Simulation.World;

/// <summary>World FR tp.exe. Effects of the two dispatches in 0052bdd0.</summary>
public static class WorldLandEffects
{
	/// <summary>005367a0..005367e6, ordinary play with 0081d7a8 zero.
	/// A stale lock without any remaining links is cleared before removal.</summary>
	public static bool CanRemovePath( ushort flags, byte links )
		=> (flags & 0x20) == 0 || links == 0;

	/// <summary>004e2290 and 004dd175..004dd19f. No Inc condemnation test.
	/// The upgrade selects the rates only. The cost and first-year guard use level zero.</summary>
	public static int Refund( int baseCost, long ageTicks, int useCount, IReadOnlyList<int> currentRates,
		int initialRate )
	{
		int rate = ConstructionCostCore.RefundRate( false, ageTicks, useCount, currentRates, initialRate );
		return ConstructionCostCore.Refund( rate, baseCost );
	}
}
