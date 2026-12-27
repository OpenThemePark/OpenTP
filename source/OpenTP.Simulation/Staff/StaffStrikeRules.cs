namespace OpenTP.Simulation.Staff;

/// <summary>Decision records consumed by 00634240. No negotiation or sprite state is inferred here.</summary>
public sealed record StaffStrikeRules( int MinMonths, int MinCount, int Energy, int Happiness, int Motivation )
{
	public bool IsValid => MinMonths >= 0 && MinCount > 0 && Energy is >= 0 and <= 100 &&
		Happiness is >= 0 and <= 100 && Motivation is >= 0 and <= 100;

	// 00629076..00629266 maps native class IDs 5,4,6,7,8,20 to the linked lists
	// at ParkMap +1eab7c,80,82,86,84,7e. 00633fc0 indexes those lists in that order.
	public static StaffStrikeCategory Category( SimulationStaffRole role ) => role switch
	{
		SimulationStaffRole.Handyman => StaffStrikeCategory.Handyman,
		SimulationStaffRole.Mechanic => StaffStrikeCategory.Mechanic,
		SimulationStaffRole.Entertainer => StaffStrikeCategory.Entertainer,
		SimulationStaffRole.Guard => StaffStrikeCategory.Guard,
		SimulationStaffRole.Researcher => StaffStrikeCategory.Researcher,
		SimulationStaffRole.Gardener => StaffStrikeCategory.Gardener,
		_ => throw new ArgumentOutOfRangeException( nameof( role ) )
	};

	public readonly record struct Reading( byte Energy, byte Happiness, byte Motivation );

	// 00633740. Truncate each float before summing, then divide as unsigned integers.
	public int Cause( IReadOnlyList<Reading> group, bool forced = false )
	{
		if ( forced ) return 1;
		if ( group.Count < MinCount ) return 0;
		if ( group.Sum( p => p.Energy ) / group.Count <= Energy ) return 4;
		if ( group.Sum( p => p.Happiness ) / group.Count <= Happiness ) return 2;
		return group.Sum( p => p.Motivation ) / group.Count <= Motivation ? 3 : 0;
	}

	// 00633106 divides elapsed FILETIME by exactly 30 days, regardless of the calendar.
	public bool CanStart( long elapsedTicks ) => elapsedTicks / (30L * TimeSpan.TicksPerDay) >= MinMonths;

	// 00633151..00633529. The active branch is handled first by StaffStrikeMonthlyCore.
	public void Advance( StaffStrikeCategoryState record, IReadOnlyList<Reading> group, long elapsedTicks )
	{
		if ( !CanStart( elapsedTicks ) ) return;
		if ( Cause( group ) == 0 )
		{
			record.StageAt00 = record.StrikeActiveAt04 = 0;
			return;
		}
		record.StageAt00 = record.StageAt00 == 4 ? 2 : record.StageAt00 + 1;
		record.StrikeActiveAt04 = record.StageAt00 > 1 ? 1 : 0;
	}
}
