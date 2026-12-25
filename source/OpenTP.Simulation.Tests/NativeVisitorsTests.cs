using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using OpenTP.Simulation.Staff;
using OpenTP.Simulation.Visitors;
using OpenTP.Simulation.World;
using Xunit;

namespace OpenTP.Simulation.Tests;

/// <summary>Admission parity with Game.exe and a whole visit on a synthetic park.</summary>
public class NativeVisitorsTests
{
	private static readonly VisitorSettings Settings = new( 400, 60, 15, 10, 6, 20, 0.75f, 1.25f, 2f,
		5, 15, 25, 70, 20, 10, Enumerable.Repeat( new VisitorType( 90, 300, 40 ), 24 ).ToArray(),
		new RideChoiceSettings( PersonCosWeights.OriginalStandard, 30, 5, 5, 15, 40, 25, 15, 5 ) );

	// The bellows as built: speed 60 of 100, red line 60, 5 of 8 riders, wear rate 6.
	[Fact]
	public void AWornOutRideAsksItsScriptToBreakDownAndARepairLeavesItsLifeShort()
	{
		var wear = new RideWear( 6, 100, 60, 8, 5, 5, false );
		Assert.Equal( 4.4475f, NativeRide.WearStep( wear, 60, 5 ), 0.001f );

		var script = new Variables { ["VAR_ONRIDE"] = 5 };
		var tile = new NativeCell( 1, 1 );
		var ride = new NativeRide( 1, new RideSettings( 1, 0, 0, true, 0, 0, 0, 0, Wear: wear ),
			new NativeRideQueue( [tile], tile, tile ), script ) { Open = true };
		uint turn = 0;
		while ( script.Get( "VAR_BREAKSTAT" ) == 0 && turn < 5000 )
			ride.Age( ++turn, 60 );

		// 100 of condition at 4.45 a step is 23 steps of 64 turns.
		Assert.Equal( 23u * 64, turn );
		Assert.Equal( 1, script.Get( "VAR_WORN" ) );
		// 2% of the wear, then 5 for the breakdown.
		Assert.Equal( 100 - 23 * 0.02f * 4.4475f - 5, ride.Life, 0.2f );

		ride.Repair();
		Assert.Equal( 100, ride.Condition );
		Assert.True( ride.Life < 100 );
		Assert.Equal( 0, script.Get( "VAR_BREAKSTAT" ) );
	}

	private sealed class Variables : Dictionary<string, int>, INativeRideScript
	{
		public int Get( string name ) => this.GetValueOrDefault( name );

		public void Set( string name, int value ) => this[name] = value;
	}

	// The settings describe a ride entered from -y; the point turns with the side the queue is on.
	[Theory]
	[InlineData( 0, -1, 127, 25 )]
	[InlineData( -1, 0, 25, 127 )]
	[InlineData( 0, 1, 127, 229 )]
	[InlineData( 1, 0, 229, 127 )]
	public void TheStandPointTurnsWithTheRide( int dx, int dy, int x, int y )
	{
		var tile = new NativeCell( (byte)(20 + dx), (byte)(20 + dy) );
		var ride = new NativeRide( 1, new RideSettings( 1, 0, 0, false, 0, 0, 0, 0, EntryX: 0.5f, EntryY: 0.1f ),
			new NativeRideQueue( [tile], new NativeCell( 20, 20 ), tile ), null! );

		Assert.Equal( new NativeVector( (20 << 16) + (x << 8), (20 << 16) + (y << 8) ), ride.Stand );
	}

	[Theory]
	[InlineData( 30, 40 )]
	[InlineData( 45, 50 )]
	[InlineData( 60, 50 )]
	[InlineData( 10, 30 )]
	public void ExcitementFollowsTheDurationWithinAQuarter( int duration, int expected )
		=> Assert.Equal( expected, NativeRide.Rate( 40, 60, 60, duration, 30 ) );

	[Fact]
	public void TheFeeIsJudgedAsByTheOriginal()
	{
		using var document = JsonDocument.Parse( File.ReadAllText(
			Path.Combine( AppContext.BaseDirectory, "Fixtures", "native-admission.json" ) ) );
		var number = 0;
		foreach ( var values in document.RootElement.GetProperty( "cases" ).EnumerateArray() )
		{
			var data = values.EnumerateArray().Select( value => value.GetInt64() ).ToArray();
			var verdict = NativeVisitors.Judge( (int)data[0], (int)data[1], (uint)data[2], Settings );
			Assert.True( (int)verdict == data[3], $"case {number}: score {data[0]} fee {data[1]} roll {data[2]}" );
			number++;
		}

		Assert.True( number > 2000 );
	}

	private sealed class Park : INativeVisitorPark
	{
		public bool Closed { get; set; }
		public bool GatesOpen => true;
		public int AdmissionFee { get; set; } = 10;
		public int Score => 0;
		public int TransportPhase { get; set; } = 2;
		public bool OtherTransportRunning => false;
		public int Takings;
		public void CollectAdmission() => Takings += AdmissionFee;
		public List<NativeRide> Attractions = [];
		public IReadOnlyList<NativeRide> Rides => Attractions;
		public List<NativeCell> Litterbins = [];
		public IReadOnlyList<NativeCell> Bins => Litterbins;
		public int Sales;
		public void CollectSale( int price, int costOfGoods ) => Sales += price - costOfGoods;
		public void PayPrize( int amount ) => Sales -= amount;
		public List<NativeRide> Repairs = [];
		public void Repaired( NativeRide ride ) => Repairs.Add( ride );
		public List<NativeCell> Schools = [];
		public IReadOnlyList<NativeCell> TrainingRooms => Schools;
		public List<NativeCell> Labs = [];
		public IReadOnlyList<NativeCell> ResearchRooms => Labs;
		public List<NativeStaff> Graduates = [];
		public void Trained( NativeStaff staff ) => Graduates.Add( staff );
		public List<(int Person, int Sound)> Voices = [];
		public void Voice( NativeVisitor person, int sound ) => Voices.Add( (person.Id, sound) );
	}

	// What the bellows script does with its variables: takes the name, keeps the person a
	// few turns, then hands them back.
	private sealed class Bellows : INativeRideScript
	{
		private readonly Dictionary<string, int> _variables = new() { ["VAR_CAPACITY"] = 5, ["VAR_DURATION"] = 30 };
		private readonly List<(int Person, int Turns)> _aboard = [];
		public List<int> Carried = [];
		public int Get( string name ) => _variables.GetValueOrDefault( name );
		public void Set( string name, int value ) => _variables[name] = value;

		public void Tick()
		{
			if ( Get( "VAR_LETMEON" ) is var person && person != 0 )
			{
				_aboard.Add( (person, 40) );
				Carried.Add( person );
				_variables["VAR_LETMEON"] = 0;
			}

			for ( var i = 0; i < _aboard.Count; i++ )
				_aboard[i] = (_aboard[i].Person, _aboard[i].Turns - 1);
			if ( Get( "VAR_LETMEOFF" ) == 0 && _aboard.Count > 0 && _aboard[0].Turns <= 0 )
			{
				_variables["VAR_LETMEOFF"] = _aboard[0].Person;
				_aboard.RemoveAt( 0 );
			}

			_variables["VAR_ONRIDE"] = _aboard.Count;
		}
	}

	// A straight strip of open ground: bus stop, booths, entrance and a path beyond.
	private static (NativeVisitors, Park, NativeParkMap) Build()
	{
		// Attribute 0x80 is the open forecourt of the entrance.
		var ground = new byte[NativeParkMap.MapDataOffset + 128 * 128];
		Array.Fill( ground, (byte)0x80 );
		var map = new NativeParkMap( ground, ( _, _ ) => true );
		for ( var y = 20; y < 30; y++ )
			map.SetPath( 10, y, true );
		var layout = new VisitorLayout( [new( 10, 8 ), new( 11, 8 )], [new( 10, 20 ), new( 11, 20 )], [new( 10, 2 )] );
		var park = new Park();
		return (new NativeVisitors( map, Settings, layout, [4, 2, 2], park, new ParkMapRandom( 1 ) ), park, map);
	}

	[Fact]
	public void AVisitorWalksFromTheStopPaysEntersAndGoesHome()
	{
		var (visitors, park, _) = Build();
		var visitor = visitors.Spawn();
		var seen = new List<NativeVisitorState> { visitor.State };
		uint turn = 0;
		void Run( int turns, Func<bool> done )
		{
			for ( var i = 0; i < turns && !done(); i++ )
			{
				visitors.Tick( ++turn );
				if ( seen[^1] != visitor.State )
					seen.Add( visitor.State );
			}
		}

		Run( 3000, () => visitor.State == NativeVisitorState.Wandering );
		Assert.Equal( 10, park.Takings );
		Assert.True( visitor.Paid );
		Assert.Equal( [NativeVisitorState.ToBooth, NativeVisitorState.AtBooth, NativeVisitorState.Admitted,
			NativeVisitorState.Entering, NativeVisitorState.Deciding], seen.Take( 5 ) );

		// A closed park sends everyone home, and the leaving vehicle takes them.
		park.Closed = true;
		// The walker may stop just short; the waiting state then walks on to the drop off
		// tile or the one beside it. The vehicle only looks at the first.
		(int X, int Y) At() => (visitor.Walker.Position.X >> 16, visitor.Walker.Position.Y >> 16);
		Run( 3000, () => visitor.State == NativeVisitorState.AtBusStop && At() is (10, 2) or (11, 2) );
		Assert.Equal( NativeVisitorState.AtBusStop, visitor.State );
		Assert.True( At() is (10, 2) or (11, 2), $"waiting at {At()}" );
		Assert.Equal( At() == (10, 2), visitors.SomeoneWaitsForTransport );
		park.TransportPhase = 4;
		visitors.Tick( ++turn );
		Assert.Empty( visitors.All );
	}

	[Fact]
	public void VisitorsQueueRideAndComeOutAtTheExit()
	{
		var (visitors, park, map) = Build();
		NativeCell[] tiles = [new( 12, 25 ), new( 11, 25 )];
		var path = new NativeCell( 10, 25 );
		map.SetQueue( tiles, path );
		var script = new Bellows();
		var queue = new NativeRideQueue( tiles, new NativeCell( 13, 25 ), path );
		var ride = new NativeRide( 1, new RideSettings( 7, 65, 130, true, 100, 100, 100, 0 ), queue, script )
		{
			Open = true,
			Exit = new NativeCell( 10, 29 ),
			ExitDoor = new NativeCell( 11, 29 ),
		};
		park.Attractions.Add( ride );
		for ( var i = 0; i < 3; i++ )
			visitors.Spawn();

		var seen = new HashSet<NativeVisitorState>();
		var out_ = new HashSet<int>();
		for ( uint turn = 1; turn < 6000 && out_.Count < 3; turn++ )
		{
			visitors.Tick( turn );
			script.Tick();
			foreach ( var visitor in visitors.All )
			{
				seen.Add( visitor.State );
				if ( visitor.State == NativeVisitorState.LeavingRide )
				{
					// Put down on the exit tile, then walking away from it.
					if ( !out_.Contains( visitor.Id ) )
						Assert.InRange( visitor.Walker.Position.X >> 16, 10, 11 );
					out_.Add( visitor.Id );
				}
			}
		}

		Assert.Equal( 3, out_.Count );
		Assert.All( visitors.All, visitor => Assert.True( visitor.RidesTried > 0 ) );
		Assert.Equal( out_.OrderBy( id => id ), script.Carried.Distinct().OrderBy( id => id ) );
		Assert.Superset( new HashSet<NativeVisitorState>
		{
			NativeVisitorState.ToRide, NativeVisitorState.InQueue, NativeVisitorState.Boarding,
			NativeVisitorState.Admitting, NativeVisitorState.Riding, NativeVisitorState.LeavingRide,
		}, seen );
	}

	[Fact]
	public void ADearParkWithNothingToRideTurnsVisitorsAway()
	{
		var (visitors, park, _) = Build();
		park.AdmissionFee = 25;
		var visitor = visitors.Spawn();
		var thoughts = new HashSet<int>();
		for ( uint turn = 1; turn < 3000 && visitor.State != NativeVisitorState.AtBusStop; turn++ )
		{
			visitors.Tick( turn );
			thoughts.Add( visitor.Thought );
		}

		Assert.Equal( NativeVisitorState.AtBusStop, visitor.State );
		Assert.False( visitor.Paid );
		Assert.Equal( 0, park.Takings );
		// 00615e90: the price is thought about.
		Assert.Contains( NativeThought.Disliked, thoughts );
	}

	[Fact]
	public void ABubbleStaysTwelveTurnsAndWaitsItsGap()
	{
		var (visitors, _, _) = Build();
		var person = visitors.Spawn();

		// Hunger waits twenty turns between two bubbles, but the thought is held all the same.
		NativeThought.Think( person, NativeThought.Hungry, 10 );
		Assert.False( person.ThoughtShown );
		Assert.Equal( NativeThought.Hungry, person.Thought );

		NativeThought.Think( person, NativeThought.Great, 30 );
		Assert.True( person.ThoughtShown );
		NativeThought.Expire( person, 42 );
		Assert.True( person.ThoughtShown );
		NativeThought.Expire( person, 43 );
		Assert.False( person.ThoughtShown );
		Assert.Equal( NativeThought.Great, person.Thought );

		// A mischief stays 120 turns and nothing interrupts it.
		NativeThought.Think( person, NativeThought.Mischief, 100 );
		NativeThought.Think( person, NativeThought.Great, 200 );
		NativeThought.Expire( person, 220 );
		Assert.True( person.ThoughtShown );
		Assert.Equal( NativeThought.Mischief, person.Thought );
		NativeThought.Expire( person, 221 );
		Assert.False( person.ThoughtShown );
	}

	[Fact]
	public void TheStateOfMindFollowsTheNeedsThenTheHappiness()
	{
		var (visitors, _, _) = Build();
		var person = visitors.Spawn();
		var settings = new ThoughtSettings();
		// Just off the bus: happiness 50 and no pressing need.
		Assert.Equal( 0, NativeThought.Mood( person, 0, settings ) );
		Assert.Equal( NativeThought.Dirty, NativeThought.Mood( person, 0.5f, settings ) );
		Assert.Equal( NativeThought.Happy, NativeThought.Mood( person, 0, settings with { Happy = 40 } ) );
		Assert.Equal( NativeThought.Unhappy, NativeThought.Mood( person, 0, settings with { Unhappy = 60 } ) );
		Assert.Equal( NativeThought.Hungry, NativeThought.Mood( person, 1, settings with { Hungry = -1 } ) );
	}

	// Every sheet of thoughts has its picture: 16 of Spr_tb then 14 of Spr_tc.
	[Fact]
	public void EveryThoughtHasItsOwnBubble()
		=> Assert.Equal( Enumerable.Range( 0, 30 ), Enumerable.Range( 1, 30 ).Select( NativeThought.Frame ).Order() );

	[Theory]
	// Top speed, 0x3333 of a tile a turn: a walk frame every 61 ms, twice as long running.
	[InlineData( 13107, false, 61 )]
	[InlineData( 13107, true, 123 )]
	[InlineData( 100, false, 250 )]
	[InlineData( 0, false, 250 )]
	public void TheWalkKeepsPaceWithTheGround( float distance, bool running, int milliseconds )
		=> Assert.Equal( milliseconds, NativeAnimation.FrameMilliseconds( distance, running ) );

	[Fact]
	public void AHungryVisitorBuysFoodAtAShop()
	{
		var (visitors, park, map) = Build();
		var path = new NativeCell( 12, 25 );
		var shop = new NativeRide( 1, new RideSettings( 9, 0, 130, true, 100, 100, 100, 5,
				Stall: new StallSettings( StallKind.Shop, 30, 10, 0, 25, 5, 10, 40 ), Price: 30 ),
			new NativeRideQueue( [path], path, path ), new Bellows() ) { Open = true, Exit = path, ExitDoor = path };
		var script = (Bellows)shop.Script;
		park.Attractions.Add( shop );
		for ( var i = 0; i < 3; i++ )
			visitors.Spawn();

		for ( uint turn = 1; turn < 6000 && shop.Customers == 0; turn++ )
		{
			visitors.Tick( turn );
			script.Tick();
		}

		Assert.True( shop.Customers > 0 );
		Assert.Equal( shop.Customers * 30, shop.Takings );
		Assert.Equal( shop.Customers * 20, park.Sales );
		Assert.Equal( shop.Customers, visitors.All.Sum( visitor => visitor.Purchases ) );
		// The money is heard at each sale.
		Assert.Equal( shop.Customers, park.Voices.Count( voice => voice.Sound == 0xd0 ) );
		Assert.Contains( visitors.All, visitor => visitor.Litter > 0 );
	}

	[Fact]
	public void AMechanicRepairsABrokenRideAndAHandymanCleans()
	{
		var (visitors, park, _) = Build();
		var path = new NativeCell( 12, 25 );
		var broken = new Variables { ["VAR_BREAKSTAT"] = 1 };
		var ride = new NativeRide( 1, new RideSettings( 1, 0, 0, true, 0, 0, 0, 0 ),
			new NativeRideQueue( [path], path, path ), broken );
		park.Attractions.Add( ride );
		var mechanic = visitors.Hire( 1, NativeStaffJob.Mechanic, new NativeCell( 10, 25 ) );
		visitors.Hire( 2, NativeStaffJob.Handyman, new NativeCell( 10, 26 ) );

		for ( uint turn = 1; turn < 2000 && park.Repairs.Count == 0; turn++ )
			visitors.Tick( turn );

		Assert.Equal( [ride], park.Repairs );
		Assert.Equal( 0, broken["VAR_BREAKSTAT"] );
		Assert.Equal( NativeStaffState.Idle, mechanic.State );
		visitors.Fire( 1 );
		Assert.Single( visitors.Staff );
	}

	[Fact]
	public void AnExperiencedEmployeeLearnsAnAbilityInTheTrainingRoom()
	{
		var (visitors, park, _) = Build();
		park.Schools.Add( new NativeCell( 12, 25 ) );
		var gardener = visitors.Hire( 1, NativeStaffJob.Gardener, new NativeCell( 10, 25 ) );
		gardener.Experience = 20000;
		Assert.False( visitors.Train( 1, 10 ) );
		gardener.Experience = 40000;
		gardener.TrainingBonus = 20;
		Assert.False( visitors.Train( 1, 2 ) );
		Assert.True( visitors.Train( 1, 10 ) );

		for ( uint turn = 1; turn < 2000 && park.Graduates.Count == 0; turn++ )
			visitors.Tick( turn );

		Assert.Equal( (10, 0, 54000), (gardener.Ability, gardener.Learning, gardener.Experience) );
	}

	[Fact]
	public void ScientistsAtTheLabFinishAProjectAndItIsPaidFor()
	{
		var (visitors, park, _) = Build();
		park.Labs.Add( new NativeCell( 12, 25 ) );
		var scientist = visitors.Hire( 1, NativeStaffJob.Researcher, new NativeCell( 10, 25 ) );
		(scientist.Experience, scientist.Wage) = (50000, 100);
		for ( uint turn = 1; turn < 500 && !scientist.Researching; turn++ )
			visitors.Tick( turn );
		Assert.True( scientist.Researching );
		Assert.Equal( 4, scientist.ResearchFactor );

		var lab = new OpenTP.Simulation.Research.ResearchLab();
		Assert.True( lab.Start( 7, 100 ) );
		Assert.False( lab.Start( 7, 100 ) );
		var paid = 0;
		for ( uint turn = 1; turn < 2000 && !lab.IsDone( 7 ); turn++ )
			paid += lab.Tick( turn, scientist.ResearchFactor );

		Assert.True( lab.IsDone( 7 ) );
		Assert.Null( lab.Project( 0 ) );
		Assert.InRange( paid, 40, 100 );
	}

	[Fact]
	public void LoadsFollowTheArrivalSettings()
	{
		var settings = new ArrivalSettings( 1, 25, 20, 25 );
		Assert.Equal( 1, NativeArrival.Count( settings, 0, 100, 0 ) );
		// The percentage is a float 0.01, so an exact quotient truncates to one less.
		Assert.Equal( 3, NativeArrival.Count( settings, 80, 100, 0 ) );
		Assert.Equal( 2, NativeArrival.Count( settings, 80, 75, 0 ) );
		Assert.Equal( 2, NativeArrival.Count( settings, 1000, 100, 1498 ) );

		var arrival = new NativeArrival( settings, 0 );
		var spawned = 0;
		var commands = 0;
		for ( uint turn = 1; turn <= 103; turn++ )
			arrival.Tick( turn, 2, false, () => 2, () => spawned++, _ => commands++ );
		Assert.False( arrival.Offloading );
		for ( uint turn = 104; turn <= 108; turn++ )
			arrival.Tick( turn, 2, false, () => 2, () => spawned++, _ => commands++ );
		Assert.Equal( (2, 1, false), (spawned, commands, arrival.Offloading) );
	}
}

public class NativeParkScoreTests
{
	private static ScoredAttraction Ride( int age = 0, int instances = 1, bool usable = true, int category = 0, int track = 0 )
		=> new( category, track, 25, 60, [15, 10, 5], age, age, instances, usable );

	[Fact]
	public void TheScoreSumsUsableRidesWithTheirNewBonus()
	{
		Assert.Equal( 0, NativeParkScore.Compute( [] ) );
		Assert.Equal( 40, NativeParkScore.Compute( [Ride()] ) );
		Assert.Equal( 35, NativeParkScore.Compute( [Ride( age: 60 )] ) );
		Assert.Equal( 25, NativeParkScore.Compute( [Ride( age: 180 )] ) );
		Assert.Equal( 0, NativeParkScore.Compute( [Ride( usable: false ), Ride( category: 1 )] ) );
		// Two of a type share the value; each share truncates.
		Assert.Equal( 40, NativeParkScore.Compute( [Ride( instances: 2 ), Ride( instances: 2 )] ) );
		Assert.Equal( 80, NativeParkScore.Compute( [Ride( instances: 2, track: 1 ), Ride( instances: 2, track: 1 )] ) );
	}
}
