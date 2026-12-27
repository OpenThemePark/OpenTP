namespace OpenTP.Simulation.Finance;

/// <summary>
/// What building and demolishing cost, from the ported native paths.
/// </summary>
public static class ConstructionCostCore
{
	/// <summary>One year of FILETIME ticks (0x00011ed1_78c6c000).</summary>
	public const long YearTicks = 0x00011ed178c6c000;

	/// <summary>Thirty days of FILETIME ticks (0x00001792_f8648000).</summary>
	public const long ThirtyDaysTicks = 0x00001792f8648000;

	/// <summary>
	/// ParkObject_ConstructType3 (005db1b0): special objects (SAM +5Ch) and obstacles (+4Ch) are
	/// free, everything else withdraws Upgrades[0].CostOfUpgrade (+2ACh).
	/// </summary>
	public static int ObjectCharge( bool isSpecial, bool isObstacle, int baseCost )
		=> isSpecial || isObstacle ? 0 : baseCost;

	/// <summary>
	/// Inc 00682ee0 / 00684099. Charge for one admissible change on the track layer.
	/// Inputs are native tile types, not Bumper.WhichTrackType. A repeated root only
	/// gains occupancy. Linked tiles and station tiles have no material charge.
	/// The caller checks placement, balance and withdrawal eligibility separately.
	/// </summary>
	public static int TrackCellCharge( ConstructionCosts costs, int previousType, int requestedType,
		bool suppressCharge = false )
		=> suppressCharge || previousType == requestedType ? 0 : requestedType switch
		{
			0x0b => costs.KartTrackCell,
			0x10 => costs.WaterTrackCell,
			_ => 0
		};

	/// <summary>
	/// Placement preview (0065e170) and tiles (0067cb70): refused only when the balance is below
	/// the accumulated cost. The catalogue (0057fb10) uses the same test on the object price.
	/// </summary>
	public static bool CanAfford( int balance, int cost ) => balance >= cost;

	/// <summary>
	/// Refund rate in percent, Ride_ComputeCalendarIndexedValue (005e75f0). Not covered: objects
	/// with UsageInfo.RequiresWatering, whose rate comes from their running script.
	/// </summary>
	/// <param name="condemned">Object state (+A0h) is 4.</param>
	/// <param name="ageTicks">FILETIME ticks since construction.</param>
	/// <param name="recentUsage">Sum of the object's last 144 usage samples.</param>
	/// <param name="scrapByYear">ScrapValueYear1..4 of the current upgrade level.</param>
	/// <param name="firstLevelYear1">ScrapValueYear1 of upgrade level 0.</param>
	public static int RefundRate( bool condemned, long ageTicks, int recentUsage,
		IReadOnlyList<int> scrapByYear, int firstLevelYear1 )
	{
		if ( condemned )
			return 0;

		switch ( ageTicks / YearTicks )
		{
			case 0:
				return ageTicks / ThirtyDaysTicks == 0 && recentUsage == 0 && firstLevelYear1 > 0
					? 100 : scrapByYear[0];
			case 1:
				return scrapByYear[1];
			case 2:
				return scrapByYear[2];
			default:
				return scrapByYear[3];
		}
	}

	/// <summary>
	/// Ride_ComputeBaseCostRefund (005e7890) and the queue tile refunds (0067fde0, 00666da0):
	/// the 32-bit product of the rate and the cost, divided by 100 without sign.
	/// </summary>
	public static int Refund( int ratePercent, int cost )
		=> unchecked((int)((uint)(ratePercent * cost) / 100));
}
