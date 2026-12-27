using System.Text.Json;
using OpenTP.Simulation.World;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class WorldTicketTests
{
	private static readonly WorldTicketTargets Jungle = new( 100, 200, 75, 150, 15000 );

	[Theory]
	[InlineData( 99, 101, 201, 16080, 15001, 0 )]
	[InlineData( 100, 100, 200, 15000, 15000, 0 )]
	[InlineData( 100, 101, 150, 15000, 15000, 1 )]
	[InlineData( 100, 100, 151, 11326, 15000, 4 )]
	[InlineData( 200, 101, 201, 15075, 15001, 19 )]
	[InlineData( 200, 101, 201, 15076, 15001, 23 )]
	public void Strict_thresholds( uint turn, int visits, int people, int sum, int profit, int expected )
		=> Assert.Equal( expected, Jungle.Earned( turn, visits, people, sum, profit ) );

	[Fact]
	public void Key_uses_lifetime_count_even_after_a_purchase()
	{
		var p = new WorldTicketBook().Award( "jungle", 1 );
		Assert.Equal( 1, p.Keys() );
		Assert.Same( p, p.Spend( 2 ) );
		p = p.Spend( 1 );
		Assert.Equal( 0, p.Balance() );
		Assert.Same( p, p.Award( "jungle", 1 ) );
		p = p.Award( "jungle", 18 );
		Assert.Equal( 2, p.Balance() );
		Assert.Equal( 2, p.Keys() );
		p = p.Award( "hallow", 19 );
		Assert.Equal( 3, p.Keys() );
		Assert.Equal( 5, p.Balance() );
		Assert.Equal( 3, p.Spend( 5 ).Keys() );
		Assert.Equal( 0, p.Local( "space" ) );
		Assert.Equal( 5, p.Award( "fantasy", 63 ).Keys() );
	}

	[Fact]
	public void Only_valid_native_flag_ranges_and_purchases_load()
	{
		Assert.True( new WorldTicketBook( Global: 15, Secret: 3, Spent: 6 ).Valid() );
		Assert.False( new WorldTicketBook( Global: 16 ).Valid() );
		Assert.False( new WorldTicketBook( Fantasy: 64 ).Valid() );
		Assert.False( new WorldTicketBook( Spent: 1 ).Valid() );
	}

	[Fact]
	public void Compare_six_local_conditions_and_account_with_French_World()
	{
		using var doc = JsonDocument.Parse( File.ReadAllText( Path.Combine(
			AppContext.BaseDirectory, "Fixtures", "world-tickets.json" ) ) );
		var data = doc.RootElement;
		int count = 0;
		foreach ( var row in data.GetProperty( "cases" ).EnumerateArray() )
		{
			string island = row.GetProperty( "island" ).GetString()!;
			var settings = data.GetProperty( "thresholds" ).GetProperty( island );
			int Target( string name ) => settings.GetProperty( name ).GetInt32();
			var targets = new WorldTicketTargets( Target( "Visitors" ), Target( "PeopleInPark" ),
				Target( "Happiness" ), Target( "AtLeastThisManyHappyPeople" ), Target( "ProfitYear" ),
				Target( "RecentVisitors" ), Target( "RecentVisitorMonths" ) );
			var input = row.GetProperty( "inputs" );
			int Read( string key, int fallback = 0 ) => input.TryGetProperty( key, out var value ) ? value.GetInt32() : fallback;
			var result = row.GetProperty( "result" );
			int mask = result.GetProperty( "mask" ).GetInt32();
			// The native fixture invokes the evaluator directly, after the 100-turn gate.
			var projectsDone = input.TryGetProperty( "researchDone", out var done ) && done.GetBoolean();
			var research = new WorldResearchSurvey( projectsDone ? 0 : 1,
				[new( 0, 0, Read( "builtCount", 1 ) ), new( Read( "category", 4 ), 0, 0 ), new( 0, Read( "mysteryCost", 1 ), 0 )] );
			int? older = input.TryGetProperty( "olderAdmissions", out var old ) ? old.GetInt32() : null;
			int awards = targets.Evaluate( (uint)Read( "turn" ), Read( "admissions" ), Read( "people" ),
				Read( "happinessSum" ), Read( "profit" ), older, research );
			Assert.Equal( mask, Read( "initialMask" ) | awards );
			var book = new WorldTicketBook( Global: Read( "globalMask" ), Secret: Read( "secretMask" ) )
				.Award( island == "jungle" ? "hallow" : "jungle", Read( "otherLocal" ) )
				.Award( island, Read( "initialMask" ) ).Spend( Read( "spent" ) );
			var events = result.GetProperty( "events" ).EnumerateArray().ToArray();
			int index = 0;
			for ( int i = 0; i < 6; ++i )
			{
				if ( (awards & ~book.Local( island ) & (1 << i)) == 0 ) continue;
				int previousKeys = book.Keys();
				book = book.Award( island, 1 << i );
				bool unlock = data.GetProperty( "prices" ).EnumerateObject().Any( p => p.Value.GetInt32() == book.Keys() );
				Assert.Equal( i, events[index][0].GetInt32() );
				Assert.Equal( previousKeys == book.Keys() ? 1 : unlock ? 3 : 2, events[index++][1].GetInt32() );
			}
			Assert.Equal( events.Length, index );
			Assert.Equal( result.GetProperty( "earned" ).GetInt32(), book.Total() );
			Assert.Equal( result.GetProperty( "tickets" ).GetInt32(), book.Balance() );
			Assert.Equal( result.GetProperty( "keys" ).GetInt32(), book.Keys() );
			++count;
		}
		Assert.Equal( 104, count );
	}

	[Fact]
	public void Monthly_samples_survive_save_load_and_rollover()
	{
		var history = new WorldAdmissionHistory();
		Assert.Null( history.Capture() );
		for ( int i = 1; i <= 6; ++i ) history.CloseMonth( i );
		Assert.Null( history.MonthsAgo( 6 ) );
		history.CloseMonth( 7 );
		Assert.Equal( 1, history.MonthsAgo( 6 ) );
		for ( int i = 8; i <= 146; ++i ) history.CloseMonth( i );
		var saved = history.Capture();
		Assert.Equal( 144, saved!.Length );
		Assert.Equal( 3, saved[0] );
		history.CloseMonth( 150 );
		history.Restore( saved, 146 );
		Assert.Equal( 140, history.MonthsAgo( 6 ) );
		Assert.Equal( 3, history.MonthsAgo( 143 ) );
		Assert.Null( history.MonthsAgo( 144 ) );
		Assert.Throws<InvalidDataException>( () => history.Restore( [3, 5, 4], 5 ) );
		Assert.Throws<InvalidDataException>( () => history.Restore( [6], 5 ) );
		Assert.Throws<InvalidDataException>( () => history.Restore( [-1], 0 ) );
		Assert.Throws<InvalidDataException>( () => history.Restore( new int[145], 0 ) );
		history.Restore( null, 150 );
		Assert.Null( history.MonthsAgo( 6 ) );
	}

	[Fact]
	public void Recent_visitors_need_calendar_age_and_a_recorded_baseline()
	{
		var targets = Jungle with { RecentVisitors = 350, RecentVisitorMonths = 6 };
		Assert.Equal( 1, targets.Earned( 4800, 471, 0, 0, 0, 120 ) );
		Assert.Equal( 0, targets.Earned( 4839, 471, 0, 0, 0, 120 ) );
		Assert.Equal( 1, targets.Earned( 4900, 471, 0, 0, 0 ) );
		Assert.Equal( 1, targets.Earned( 4900, 471, 0, 0, 0, 121 ) );
		Assert.Equal( 33, targets.Earned( 4900, 471, 0, 0, 0, 120 ) );
	}
}
