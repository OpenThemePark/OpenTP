namespace OpenTP.Simulation.Staff;

/// <summary>
/// Index order used by StaffStrike_ProcessMonthly (Game.exe:00632c20).
/// StaffStrike_ConsiderAdvance maps these indices to the candidate/staff enum
/// as 1, 0, 3, 2, 4, 5 respectively.
/// </summary>
public enum StaffStrikeCategory
{
	Mechanic = 0,
	Handyman = 1,
	Guard = 2,
	Entertainer = 3,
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
}

/// <summary>
/// The six ParkMap staff-count shorts read in executable order by 00632c35.
/// The non-monotonic offsets are +0x1eab7c, +0x1eab80, +0x1eab82,
/// +0x1eab86, +0x1eab84, and +0x1eab7e.
/// </summary>
public readonly record struct StaffStrikePopulation(
	short Mechanics,
	short Handymen,
	short Guards,
	short Entertainers,
	short Researchers,
	short Gardeners )
{
	public short GetByCategoryIndex( int index ) => index switch
	{
		0 => Mechanics,
		1 => Handymen,
		2 => Guards,
		3 => Entertainers,
		4 => Researchers,
		5 => Gardeners,
		_ => throw new ArgumentOutOfRangeException( nameof(index) ),
	};
}

public interface IStaffStrikeMonthlyEnvironment
{
	/// <summary>The still-unported full body at 006330b0.</summary>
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
/// of StaffStrike_End (006342b0-0063435d). The complex strike decision and
/// transition body at 006330b0 remains an explicit external boundary.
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
