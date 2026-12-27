namespace OpenTP.Simulation.Staff;

/// <summary>
/// Index order used by StaffStrike_ProcessMonthly (Game.exe:00632c20).
/// StaffStrike_ConsiderAdvance maps these indices to the candidate/staff enum
/// as 1, 0, 3, 2, 4, 5 respectively.
/// </summary>
public enum StaffStrikeCategory
{
	Handyman = 0,
	Mechanic = 1,
	Entertainer = 2,
	Guard = 3,
	Researcher = 4,
	Gardener = 5,
}

/// <summary>One of the six 0x0c-byte records at manager offsets +0x15c..+0x1a3.</summary>
public sealed class StaffStrikeCategoryState
{
	public int StageAt00 { get; set; }
	public int StrikeActiveAt04 { get; set; }
	public int LastProcessedTurnAt08 { get; set; }
}

/// <summary>
/// Object-local state initialized by StaffEventManager_Construct (00632270).
/// </summary>
public sealed class StaffStrikeMonthlyState
{
	public const int CategoryCount = 6;

	public StaffStrikeMonthlyState()
	{
		Categories = Enumerable.Range( 0, CategoryCount )
			.Select( _ => new StaffStrikeCategoryState() )
			.ToArray();
	}

	public IReadOnlyList<StaffStrikeCategoryState> Categories { get; }
	// 00634240. Only the six +04 fields are read, independently of staff count.
	public bool AnyActive => Categories.Any( c => c.StrikeActiveAt04 != 0 );
}

/// <summary>
/// The six ParkMap staff-list heads read in executable order by 00632c35.
/// The non-monotonic offsets are +0x1eab7c, +0x1eab80, +0x1eab82,
/// +0x1eab86, +0x1eab84, and +0x1eab7e.
/// </summary>
public readonly record struct StaffStrikePopulation(
	short Handymen,
	short Mechanics,
	short Entertainers,
	short Guards,
	short Researchers,
	short Gardeners )
{
	public short GetByCategoryIndex( int index ) => index switch
	{
		0 => Handymen,
		1 => Mechanics,
		2 => Entertainers,
		3 => Guards,
		4 => Researchers,
		5 => Gardeners,
		_ => throw new ArgumentOutOfRangeException( nameof(index) ),
	};
}

public interface IStaffStrikeMonthlyEnvironment
{
	/// <summary>The monthly decision at 006330b0.</summary>
	void ConsiderOrAdvanceStrike006330b0( int categoryIndex );

	/// <summary>
	/// Message construction 00435ca0(category, 5, 0), bus creation, and
	/// broadcast from StaffStrike_End (006342b0).
	/// </summary>
	void BroadcastStrikeEnded( int categoryIndex, int messageSubtype, int value );
}

/// <summary>
/// Exact six-category loop from StaffStrike_ProcessMonthly
/// (Game.exe:00632c20-00632ccf), plus the proven monthly false-argument branch
/// of StaffStrike_End (006342b0-0063435d). StaffStrikeRules covers the six decision records.
/// </summary>
public static class StaffStrikeMonthlyCore
{
	public const int StrikeEndedMessageSubtype = 5;

	public static void ProcessMonthChanged(
		StaffStrikeMonthlyState state,
		StaffStrikePopulation population,
		int currentParkTurn,
		IStaffStrikeMonthlyEnvironment environment )
	{
		ArgumentNullException.ThrowIfNull( state );
		ArgumentNullException.ThrowIfNull( environment );

		for ( int index = 0; index < StaffStrikeMonthlyState.CategoryCount; index++ )
		{
			if ( population.GetByCategoryIndex( index ) == 0 )
				continue;

			StaffStrikeCategoryState category = state.Categories[index];
			if ( category.LastProcessedTurnAt08 == currentParkTurn )
				continue;

			category.LastProcessedTurnAt08 = currentParkTurn;
			if ( category.StrikeActiveAt04 == 0 )
			{
				environment.ConsiderOrAdvanceStrike006330b0( index );
			}
			else
			{
				category.StrikeActiveAt04 = 0;
				environment.BroadcastStrikeEnded( index, StrikeEndedMessageSubtype, 0 );
			}
		}
	}
}
