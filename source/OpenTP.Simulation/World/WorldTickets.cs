using System.Numerics;
using OpenTP.Simulation.Timing;

namespace OpenTP.Simulation.World;

/// <summary>World 004d4bc0, per-park GoldenTicketLocal values from Standard.sam.</summary>
public sealed record WorldTicketTargets( int Visitors, int PeopleInPark, int Happiness, int HappyPopulation,
	int ProfitYear, int RecentVisitors = 0, int RecentVisitorMonths = -1 )
{
	// 004d7b40 probes every hundred turns. The tests are independent and strict.
	public int Earned( uint turn, int admissions, int population, int happinessSum, int profit,
		int? olderAdmissions = null, WorldResearchSurvey? research = null )
		=> turn % 100 != 0 ? 0 : Evaluate( turn, admissions, population, happinessSum, profit, olderAdmissions, research );

	// The native evaluator can be replayed independently of the caller's 100-turn gate.
	public int Evaluate( uint turn, int admissions, int population, int happinessSum, int profit,
		int? olderAdmissions, WorldResearchSurvey? research )
	{
		int flags = 0;
		if ( admissions > Visitors ) flags |= 1;
		if ( population > PeopleInPark ) flags |= 2;
		// 004c7bb0 sums individual truncated happiness bytes before x87 division.
		if ( population > 0 && happinessSum > (long)Happiness * population && population > HappyPopulation )
			flags |= 4;
		if ( research?.Complete == true ) flags |= 8;
		if ( profit > ProfitYear ) flags |= 16;
		// 004d4dc6..004d4e18 measures elapsed time in 30-day periods. The sample
		// itself comes from calendar month closes, which have varying lengths.
		if ( RecentVisitorMonths is >= 0 and < WorldAdmissionHistory.Capacity &&
			olderAdmissions is { } past && admissions - past > RecentVisitors &&
			GameTimeFunnyClockCore.ComputeElapsedFunnySeconds( turn ) / (30 * 86400) > RecentVisitorMonths )
			flags |= 32;
		return flags;
	}
}

// 004ca6b0 requires every project and every relevant definition. A type-4
// hidden object is exempt. A category-4 research project is not.
public sealed record WorldResearchSurvey( int IncompleteProjects, WorldConstruction[] Definitions )
{
	// 004db6ca increments the live count at +18. 004dd0dd decrements it
	// when the object leaves the park. A researched tier never adds a copy.
	public static WorldResearchSurvey? Measure( int incompleteProjects,
		IReadOnlyList<(int Id, int WhichUiType, int GoldenTicketCost)> inventory, IEnumerable<int> placed )
	{
		if ( inventory.Count == 0 ) return null;
		if ( incompleteProjects != 0 ) return new( incompleteProjects, [] );
		var count = new Dictionary<int, int>();
		foreach ( int id in placed ) count[id] = count.GetValueOrDefault( id ) + 1;
		return new( 0, inventory.Select( d => new WorldConstruction( d.WhichUiType,
			d.GoldenTicketCost, count.GetValueOrDefault( d.Id ) ) ).ToArray() );
	}

	public bool Complete => IncompleteProjects == 0 && Definitions.All( item =>
		item.WhichUiType == 4 || item.GoldenTicketCost != 0 || item.BuiltCount != 0 );
}

public readonly record struct WorldConstruction( int WhichUiType, int GoldenTicketCost, int BuiltCount );

/// <summary>004c5970, 004c739e, 004c78f8 and 004c94d0. Oldest sample first.</summary>
public sealed class WorldAdmissionHistory
{
	public const int Capacity = 144;
	private readonly List<int> _months = [];

	public void CloseMonth( int admissions )
	{
		if ( _months.Count == Capacity ) _months.RemoveAt( 0 );
		_months.Add( admissions );
	}

	public int? MonthsAgo( int count ) => (uint)count < (uint)_months.Count ? _months[^(count + 1)] : null;
	public int[]? Capture() => _months.Count == 0 ? null : [.. _months];

	public static void Validate( int[]? samples, int admissions )
	{
		if ( samples == null ) return;
		if ( samples.Length > Capacity ) throw new InvalidDataException( "World admission history is too long." );
		int previous = 0;
		foreach ( int sample in samples )
		{
			if ( sample < previous || sample > admissions ) throw new InvalidDataException( "Invalid monthly admissions." );
			previous = sample;
		}
	}

	public void Restore( int[]? samples, int admissions )
	{
		Validate( samples, admissions );
		_months.Clear();
		if ( samples != null ) _months.AddRange( samples );
	}
}

/// <summary>World 005af5d0, 005af680. Spent tickets reduce the wallet, never the number of earned keys.</summary>
public sealed record WorldTicketBook( int Jungle = 0, int Hallow = 0, int Fantasy = 0, int Space = 0,
	int Global = 0, int Secret = 0, int Spent = 0, int BonusKeys = 1 )
{
	private static int Count( int bits ) => BitOperations.PopCount( (uint)bits );
	public int Total() => Count( Jungle ) + Count( Hallow ) + Count( Fantasy ) + Count( Space ) + Count( Global ) + Count( Secret );
	public int Balance() => Total() - Spent;
	public int Keys() => BonusKeys + Total() / 3;
	public bool Valid() => ((Jungle | Hallow | Fantasy | Space) & ~63) == 0 &&
		(Global & ~15) == 0 && (Secret & ~3) == 0 && BonusKeys is >= 0 and <= int.MaxValue - 10 &&
		Spent >= 0 && Spent <= Total();

	public int Local( string park ) => park switch
	{
		"jungle" => Jungle, "hallow" => Hallow, "fantasy" => Fantasy, "space" => Space, _ => 0
	};

	// 005af810 sets each flag once. Crossing several thresholds does not end the scan.
	public WorldTicketBook Award( string park, int flags )
	{
		int bits = Local( park ) | (flags & 63);
		if ( bits == Local( park ) ) return this;
		return park switch
		{
			"jungle" => this with { Jungle = bits }, "hallow" => this with { Hallow = bits },
			"fantasy" => this with { Fantasy = bits }, "space" => this with { Space = bits }, _ => this
		};
	}

	// 005af740 adds to spent only after a successful new catalogue unlock.
	public WorldTicketBook Spend( int price ) => price > 0 && price <= Balance() ? this with { Spent = Spent + price } : this;
}
