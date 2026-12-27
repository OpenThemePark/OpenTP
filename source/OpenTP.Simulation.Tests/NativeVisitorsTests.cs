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
public partial class NativeVisitorsTests
{
	private static readonly VisitorSettings Settings = new( 400, 60, 15, 10, 6, 20, 0.75f, 1.25f, 2f,
		5, 15, 25, 70, 20, 10, Enumerable.Repeat( new VisitorType( 90, 300, 40 ), 24 ).ToArray(),
		new RideChoiceSettings( PersonCosWeights.OriginalStandard, 30, 5, 5, 15, 40, 25, 15, 5 ) );

	[Fact]
	public void ResearchResumesBothTeamsWithOneSharedUnpaidFraction()
	{
		var live = new OpenTP.Simulation.Research.ResearchLab { WorkRate = 85 };
		Assert.True( live.Start( 99, 1 ) );
		for ( uint i = 1; i <= 18; i++ ) live.Tick( i, 1 );
		Assert.True( live.IsDone( 99 ) );
		Assert.True( live.Start( 1703, 100 ) );
		Assert.True( live.Start( 1105, 50 ) );
		for ( uint i = 19; i <= 101; i++ ) live.Tick( i, 3 );
		var state = live.Capture();
		Assert.InRange( state.Owed, 0.001f, 0.999f );
		var copy = new OpenTP.Simulation.Research.ResearchLab();
		copy.Restore( JsonSerializer.Deserialize<OpenTP.Simulation.Research.ResearchLab.Snapshot>(
			JsonSerializer.Serialize( state ) )! );
		Assert.False( copy.Start( 99, 1 ) );
		for ( uint i = 102; i <= 2000; i++ )
			Assert.Equal( live.Tick( i, 3 ), copy.Tick( i, 3 ) );
		Assert.True( copy.IsDone( 1703 ) && copy.IsDone( 1105 ) );
		Assert.Equal( live.Paid, copy.Paid );
		Assert.Equal( live.Capture().Owed, copy.Capture().Owed );
		Assert.InRange( copy.Paid + copy.Capture().Owed, 150.999f, 151.001f );
	}

	[Fact]
	public void AWornOutRideAsksItsScriptToBreakDownAndARepairLeavesItsLifeShort()
	{
		// The bellows as built: speed 60 of 100, red line 60, 5 of 8 riders, wear rate 6.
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
		public int WhichTrackType { get; init; }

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
		public List<NativeCell> Cameras = [];
		public IEnumerable<NativeCell> SecurityCameras => Cameras;
		public List<NativeFlammable> Hazards = [];
		public IEnumerable<NativeFlammable> Flammables => Hazards;
		public List<NativeCell> Litterbins = [];
		public IReadOnlyList<NativeCell> Bins => Litterbins;
		public int Sales;
		public void CollectSale( int price, int costOfGoods ) => Sales += price - costOfGoods;
		public List<(int RideId, bool Photo)> Boardings = [];
		public void Boarded( NativeRide ride, bool photo ) => Boardings.Add( (ride.Id, photo) );
		public void PayPrize( int amount ) => Sales -= amount;
		public List<NativeRide> Repairs = [];
		public List<NativeRideUpgrade.Completion> Upgrades = [];
		public void Upgraded( NativeRide ride, NativeRideUpgrade.Completion work ) => Upgrades.Add( work );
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
	[Fact]
	public void WorldUsesAllEightChildTypesWithoutAnIncGenerationTable()
	{
		var children = Settings with { Types = Settings.Types.Take( 8 ).ToArray(),
			PercentageOfKids = 100, PercentageOfParents = 0, PercentageOfGrandparents = 0 };
		var (visitors, _, _) = Build( children );
		var arrivals = Enumerable.Range( 0, 64 ).Select( _ => visitors.Spawn() ).ToArray();
		Assert.All( arrivals, p => Assert.Equal( 0, p.Generation ) );
		Assert.Equal( Enumerable.Range( 0, 8 ), arrivals.Select( p => p.Type ).Distinct().Order() );
	}

	private static (NativeVisitors, Park, NativeParkMap) Build( VisitorSettings? settings = null )
	{
		// Attribute 0x80 is the open forecourt of the entrance.
		var ground = new byte[NativeParkMap.MapDataOffset + 128 * 128];
		Array.Fill( ground, (byte)0x80 );
		var map = new NativeParkMap( ground, ( _, _ ) => true );
		for ( var y = 20; y < 30; y++ )
			map.SetPath( 10, y, true );
		var layout = new VisitorLayout( [new( 10, 8 ), new( 11, 8 )], [new( 10, 20 ), new( 11, 20 )], [new( 10, 2 )] );
		var park = new Park();
		return (new NativeVisitors( map, settings ?? Settings, layout, [4, 2, 2], park, new ParkMapRandom( 1 ) ), park, map);
	}

	[Fact]
	public void TransportUsesTheSavedMapSeedOnlyForAnUnspecifiedVehicle()
	{
		// Game.exe 6cfe1937, x86 0064fcb1..0064fcf6. EDX is zero-based.
		var (park, _, _) = Build();
		foreach ( int type in new[] { 1, 2, 3 } )
			Assert.Equal( type, park.ChooseTransport( type ) );
		Assert.Equal( 1u, park.Capture().Random );
		Assert.Equal( 2, park.ChooseTransport( 0 ) );
		Assert.Equal( 0xcb61e442u, park.Capture().Random );
		var (copy, _, _) = Build();
		copy.Restore( park.Capture() );
		foreach ( int type in new[] { 1, 3, 1, 1, 3, 1, 2 } )
		{
			Assert.Equal( type, park.ChooseTransport( 0 ) );
			Assert.Equal( type, copy.ChooseTransport( 0 ) );
		}
		Assert.Equal( 0x82428a80u, copy.Capture().Random );
	}

	[Fact]
	public void ColdRestartKeepsCrowdOrderRoutesCashAndRandomStream()
	{
		var (visitors, park, _) = Build();
		for ( int i = 0; i < 6; i++ ) visitors.Spawn();
		for ( uint turn = 1; turn <= 78; turn++ ) visitors.Tick( turn );
		var (loaded, other, _) = Build();
		string Save( NativeVisitors people ) => JsonSerializer.Serialize( people.Capture() );
		var snapshot = JsonSerializer.Deserialize<NativeVisitors.Snapshot>( Save( visitors ) )!;
		Assert.NotEmpty( snapshot.People );
		loaded.Restore( snapshot );
		other.Takings = park.Takings;
		for ( uint elapsed = 0; elapsed <= 1000; elapsed++ )
		{
			if ( elapsed is 0 or 1 or 100 or 1000 )
			{
				Assert.Equal( Save( visitors ), Save( loaded ) );
				Assert.Equal( park.Takings, other.Takings );
			}
			if ( elapsed == 250 ) Assert.Equal( visitors.Spawn().Id, loaded.Spawn().Id );
			visitors.Tick( 79 + elapsed );
			loaded.Tick( 79 + elapsed );
		}
	}

	[Fact]
	public void CorruptVisitorCannotPartiallyPopulateThePark()
	{
		var (visitors, _, _) = Build();
		visitors.Spawn();
		var s = visitors.Capture();
		var (loaded, _, _) = Build();
		Assert.Throws<InvalidDataException>( () => loaded.Restore( s with { People = [s.People[0], s.People[0]] } ) );
		Assert.Empty( loaded.All );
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

	[Theory]
	[InlineData( NativeVisitorState.InQueue )]
	[InlineData( NativeVisitorState.MovingUp )]
	[InlineData( NativeVisitorState.Boarding )]
	[InlineData( NativeVisitorState.Admitting )]
	[InlineData( NativeVisitorState.Emote )]
	public void DemolitionReturnsRidersWithoutSellingAndForgetsMatchingHistory( NativeVisitorState waiting )
	{
		var (seed, _, _) = Build();
		for ( int i = 0; i < 8; i++ ) seed.Spawn();
		var s = seed.Capture();
		s.People[0] = s.People[0] with { RideId = 7, State = NativeVisitorState.Riding, ChainIndex = -1,
			Owed = 10, Happiness = 60, Walker = s.People[0].Walker with { Velocity = new NativeVector( 4, 5 ) } };
		s.People[1] = s.People[1] with { RideId = 8, Ridden = [7, 8, 7, 1], Refused = [5, 7, 9, 2] };
		s.People[7] = s.People[7] with { RideId = 7, State = waiting, BeforeEmote = NativeVisitorState.InQueue,
			QueueIndex = 3, Called = true, Happiness = 60 };
		var (live, park, _) = Build();
		live.Restore( s );
		live.RemoveRide( 7 );
		var after = live.Capture().People;
		Assert.Equal( 8, after.Length );
		Assert.DoesNotContain( after, v => v.RideId == 7 );
		Assert.Equal( NativeVisitorState.Deciding, after[0].State );
		Assert.Equal( s.People[0].Walker.Position, after[0].Walker.Position );
		Assert.Equal( default, after[0].Walker.Velocity );
		Assert.Equal( 60 - Settings.SmallHappinessChange, after[0].Happiness );
		Assert.Equal( (s.People[0].Cash, s.People[0].Spent, 0), (after[0].Cash, after[0].Spent, park.Sales) );
		Assert.Equal( 8, after[1].RideId );
		Assert.Equal( new[] { 0, 8, 0, 1 }, after[1].Ridden );
		Assert.Equal( new[] { 0, 7, 0, 2 }, after[1].Refused );
		Assert.Equal( (NativeVisitorState.Deciding, 0, false), (after[7].State, after[7].QueueIndex, after[7].Called) );
		Assert.Equal( 60 - Settings.MediumHappinessChange - Settings.SmallHappinessChange, after[7].Happiness );
		live.RemoveRide( 7 );
		Assert.Equal( new[] { (1, 0x80), (8, 0x80) }, park.Voices );
	}

	[Fact]
	public void PendingEngineerCallSurvivesUntilTheRepair()
	{
		var (visitors, _, _) = Build();
		var tile = new NativeCell( 10, 25 );
		NativeRide MakeRide() => new( 1, new RideSettings( 7, 65, 130, true, 100, 100, 100, 0 ),
			new NativeRideQueue( [tile], tile, tile ), new Bellows() );
		var ride = MakeRide();
		visitors.ToggleMechanicRequest( ride );
		var copy = MakeRide();
		copy.Restore( JsonSerializer.Deserialize<NativeRide.Snapshot>( JsonSerializer.Serialize( ride.Capture() ) )! );
		Assert.True( copy.MechanicRequested );
		copy.Repair();
		Assert.False( copy.Capture().MechanicRequested );
	}

	// Game.exe SHA-256 6cfe1937, x86 00613448..0061356e with +0x4a
	// set to the access tile. EAX at 00613547, before the signed JLE.
	[Theory]
	[InlineData( 2, 0, 8f, 116 )]
	[InlineData( 2, 1, 8f, 115 )]
	[InlineData( 2, 1, 8.49f, 115 )]
	[InlineData( 2, 1, 8.5f, 116 )]
	[InlineData( 15, 15, 58f, 116 )]
	[InlineData( 50, 20, 57.5f, 115 )]
	[InlineData( 2, 1, -80.25f, -61 )]
	public void PhotoScoreTruncatesTheDistanceThenTheWeightedSum( int dx, int dy, float satisfaction, int expected )
		=> Assert.Equal( expected, Settings.PhotoScore( new( 20, 20 ), new( (byte)(20 + dx), (byte)(20 + dy) ), satisfaction ) );

	private static (NativeVisitors Visitors, Park Park, NativeRide Ride, NativeRide Booth) PhotoPark( int effect )
	{
		var (visitors, park, _) = Build();
		var front = new NativeCell( 10, 25 );
		var access = new NativeCell( 10, 27 );
		var ride = new NativeRide( 7, new RideSettings( 2102, 65, 130, true, 100, 100, 100, effect ),
			new NativeRideQueue( [front], new( 11, 25 ), front ), new Variables { ["VAR_CAPACITY"] = 5 } )
			{ Open = true, ExitDoor = new( 11, 29 ), Exit = new( 10, 29 ), PhotoBoothId = 3 };
		var booth = new NativeRide( 3, new RideSettings( 2500, 0, 130, true, 100, 100, 100, 15,
				Stall: new StallSettings( StallKind.Shop, 40, 15, 0, 0, 0, 0, 0 ), Price: 40 ) { IsPhotoBooth = true },
			new NativeRideQueue( [access], new( 11, 27 ), access ), new Variables { ["VAR_CAPACITY"] = 1 } )
			{ Open = true, ExitDoor = new( 11, 27 ), Exit = access, PhotoParentId = 7 };
		park.Attractions.AddRange( [ride, booth] );
		return (visitors, park, ride, booth);
	}

	// Game.exe 005e5670. 005e5767 calls the head, 005e57e1 waits,
	// 005e5814 evicts. Reproduce the boundary with an actual queue.
	[Theory]
	[InlineData( 0, 3, 2, 0, 0, false, NativeVisitorState.Boarding )]
	[InlineData( 0, 3, 3, 0, 0, true, NativeVisitorState.InQueue )]
	[InlineData( 1, 3, 3, 0, 0, true, NativeVisitorState.InQueue )]
	[InlineData( 2, 3, 3, 0, 0, true, NativeVisitorState.Boarding )]
	[InlineData( 2, 3, 6, 0, 1, true, NativeVisitorState.Boarding )]
	[InlineData( 2, 3, 3, 0, 1, false, NativeVisitorState.InQueue )]
	[InlineData( 2, 3, 3, 9, 0, true, NativeVisitorState.InQueue )]
	[InlineData( 2, 0, 0, 0, 0, true, NativeVisitorState.Deciding )]
	[InlineData( 3, 3, 3, 0, 0, false, NativeVisitorState.Boarding )]
	public void ScriptedTracksCallTheNextVehicleEvenAtCapacity( int type, int capacity, int aboard,
		int pending, int running, bool continuous, NativeVisitorState expected )
	{
		var (visitors, park, _) = Build();
		var front = new NativeCell( 10, 25 );
		var script = new Variables { WhichTrackType = type, ["VAR_CAPACITY"] = capacity,
			["VAR_ONRIDE"] = aboard, ["VAR_LETMEON"] = pending, ["VAR_RUNNING"] = running };
		var ride = new NativeRide( 7, new RideSettings( 1160, 65, 130, continuous, 100, 100, 100, 0 ),
			new NativeRideQueue( [front], new( 11, 25 ), front ), script ) { Open = true, Exit = new( 10, 29 ) };
		park.Attractions.Add( ride );
		var s = AcceptedRider();
		s.People[0] = s.People[0] with { State = NativeVisitorState.InQueue, QueueIndex = 0 };
		visitors.Restore( s );
		ride.Queue.Add( 1 );
		visitors.Tick( 1 );
		Assert.Equal( expected, Assert.Single( visitors.All ).State );
		Assert.Equal( pending, script.Get( "VAR_LETMEON" ) );
		Assert.Empty( park.Boardings );
	}

	private static NativeVisitors.Snapshot AcceptedRider( int previous = 0 )
	{
		var (seed, _, _) = Build();
		seed.Admit( seed.Spawn(), new( 10, 25 ) );
		var s = seed.Capture();
		s.People[0] = s.People[0] with { State = NativeVisitorState.Admitting, RideId = 7,
			Happiness = 98, PhotoTargetId = previous };
		return s;
	}

	[Theory]
	[InlineData( 3, 0, 0 )]
	[InlineData( 3, 99, 99 )]
	[InlineData( 0, 99, 0 )]
	public void PhotoOfferAtExactly115DoesNotOverwriteThePreviousChoice( int link, int previous, int expected )
	{
		// 5 + 3 raw, d² = 5 from the door, only 4 from the landing.
		var (visitors, park, ride, _) = PhotoPark( 3 );
		ride.PhotoBoothId = link;
		visitors.Restore( AcceptedRider( previous ) );
		ride.Queue.Add( 1 );
		visitors.Tick( 1 );
		ride.Script.Set( "VAR_LETMEOFF", 1 );
		visitors.Tick( 2 );
		var person = Assert.Single( visitors.All );
		Assert.Equal( NativeVisitorState.LeavingRide, person.State );
		Assert.Equal( expected, person.PhotoTargetId );
		Assert.Equal( (7, false), Assert.Single( park.Boardings ) );
	}

	[Fact]
	public void PhotoDetourAndBoardingResumeOnceAcrossBothCheckpoints()
	{
		// 5 + 4 raw, despite happiness already being 98. The booth is
		// offered on release and reached only after the exit walk.
		var (live, first, ride, booth) = PhotoPark( 4 );
		live.Restore( AcceptedRider() );
		ride.Queue.Add( 1 );
		live.Tick( 1 );
		Assert.Equal( (7, false), Assert.Single( first.Boardings ) );
		Assert.Equal( 0, ride.Customers );
		ride.Script.Set( "VAR_LETMEOFF", 1 );
		live.Tick( 2 );
		var exiting = Assert.Single( live.All );
		Assert.Equal( (NativeVisitorState.LeavingRide, 7, 3), (exiting.State, exiting.RideId, exiting.PhotoTargetId) );
		Assert.Equal( 100f, exiting.Happiness );
		Assert.Single( first.Boardings );

		static T Copy<T>( T value ) => JsonSerializer.Deserialize<T>( JsonSerializer.Serialize( value ) )!;
		var (next, second, parent, counter) = PhotoPark( 4 );
		parent.PhotoBoothId = counter.PhotoParentId = 0;
		parent.Restore( Copy( ride.Capture() ) );
		counter.Restore( Copy( booth.Capture() ) );
		Assert.Equal( (3, 7), (parent.PhotoBoothId, counter.PhotoParentId) );
		next.Restore( Copy( live.Capture() ) );
		var visitor = Assert.Single( next.All );
		uint turn = 2;
		while ( visitor.State == NativeVisitorState.LeavingRide && turn < 100 ) next.Tick( ++turn );
		Assert.Equal( (NativeVisitorState.ToRide, 3), (visitor.State, visitor.RideId) );
		while ( visitor.State != NativeVisitorState.Admitting && turn < 500 ) next.Tick( ++turn );
		Assert.Equal( visitor.Id, counter.Script.Get( "VAR_LETMEON" ) );
		Assert.Empty( second.Boardings );
		counter.Script.Set( "VAR_LETMEON", 0 );
		next.Tick( ++turn );
		Assert.Equal( NativeVisitorState.Riding, visitor.State );
		Assert.Equal( (7, true), Assert.Single( second.Boardings ) );
		Assert.Equal( (0, 0, 0), (counter.Customers, counter.Takings, second.Sales) );

		var (last, third, restoredRide, restoredBooth) = PhotoPark( 4 );
		restoredRide.Restore( Copy( parent.Capture() ) );
		restoredBooth.Restore( Copy( counter.Capture() ) );
		last.Restore( Copy( next.Capture() ) );
		last.Tick( ++turn );
		restoredBooth.Script.Set( "VAR_LETMEOFF", 1 );
		last.Tick( ++turn );
		Assert.Empty( third.Boardings );
		Assert.Equal( (1, 40, 25), (restoredBooth.Customers, restoredBooth.Takings, third.Sales) );
		Assert.Equal( 0, Assert.Single( last.All ).PhotoTargetId );
	}

	[Fact]
	public void AnUnlinkedPhotoBoothIsNotAnOrdinaryShop()
	{
		var (visitors, park, ride, booth) = PhotoPark( 4 );
		park.Attractions.Remove( ride );
		booth.PhotoParentId = 0;
		Assert.DoesNotContain( "PhotoParentId", JsonSerializer.Serialize( booth.Capture() ) );
		visitors.Admit( visitors.Spawn(), booth.Queue.Back );
		Assert.DoesNotContain( "PhotoTargetId", JsonSerializer.Serialize( visitors.Capture() ) );
		for ( uint turn = 1; turn <= 500; turn++ )
		{
			visitors.Tick( turn );
			Assert.DoesNotContain( visitors.All, person => person.RideId == booth.Id );
		}
		Assert.Empty( park.Boardings );
	}

	[Theory]
	[InlineData( true )]
	[InlineData( false )]
	public void ABoothThatDisappearsOrLosesAccessDuringTheExitWalkDoesNotSellAPhoto( bool remove )
	{
		var (visitors, park, ride, booth) = PhotoPark( 4 );
		visitors.Restore( AcceptedRider() );
		ride.Queue.Add( 1 );
		visitors.Tick( 1 );
		ride.Script.Set( "VAR_LETMEOFF", 1 );
		visitors.Tick( 2 );
		var visitor = Assert.Single( visitors.All );
		Assert.Equal( booth.Id, visitor.PhotoTargetId );
		if ( remove )
		{
			visitors.RemoveRide( booth );
			park.Attractions.Remove( booth );
		}
		else
			booth.Queue.Reshape( [], booth.Queue.Entrance, booth.Queue.Path );
		for ( uint turn = 3; turn < 100 && visitor.State == NativeVisitorState.LeavingRide; turn++ )
			visitors.Tick( turn );
		Assert.Equal( (NativeVisitorState.Deciding, 0), (visitor.ShownState, visitor.RideId) );
		Assert.Equal( (7, false), Assert.Single( park.Boardings ) );
		Assert.Equal( 0, park.Sales );
	}

	[Fact]
	public void FailedDisembarkationClosesOnceAndRetriesWithoutASecondSale()
	{
		var (visitors, park, map) = Build();
		NativeCell[] tiles = [new( 12, 25 ), new( 11, 25 )];
		var path = new NativeCell( 10, 25 );
		map.SetQueue( tiles, path );
		var script = new Bellows();
		var queue = new NativeRideQueue( tiles, new NativeCell( 13, 25 ), path );
		var ride = new NativeRide( 1, new RideSettings( 7, 65, 130, true, 100, 100, 100, 0 ), queue, script )
			{ Open = true, ExitDoor = new NativeCell( 11, 29 ) };
		park.Attractions.Add( ride );
		var person = visitors.Spawn();
		uint turn = 0;
		while ( ride.Open && turn < 6000 )
		{
			visitors.Tick( ++turn );
			script.Tick();
		}
		Assert.False( ride.Open );
		Assert.Equal( 1, script.Get( "VAR_RIDECLOSED" ) );
		for ( int i = 0; i < 10; i++ ) visitors.Tick( ++turn );
		Assert.Equal( person.Id, script.Get( "VAR_LETMEOFF" ) );
		Assert.Equal( NativeVisitorState.Riding, person.State );
		Assert.Equal( 0, park.Sales );
		ride.Exit = new NativeCell( 10, 29 );
		visitors.Tick( ++turn );
		Assert.Equal( 0, script.Get( "VAR_LETMEOFF" ) );
		Assert.Equal( NativeVisitorState.LeavingRide, person.State );
		Assert.False( ride.Open );
		int paid = park.Sales;
		for ( int i = 0; i < 10; i++ ) visitors.Tick( ++turn );
		Assert.Equal( paid, park.Sales );
		Assert.Single( script.Carried );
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

	[Theory]
	[InlineData( true, null, 100 )]
	[InlineData( false, null, 100 )]
	[InlineData( true, 60, 120 )]
	[InlineData( false, 80, 160 )]
	[InlineData( false, 60, 120 )]
	[InlineData( false, 40, 80 )]
	[InlineData( false, 30, 60 )]
	[InlineData( false, 20, 40 )]
	public void RideWorkIsReservedOnceAndBilledOnlyAfterTheLastTurn( bool cancel, int? worldDuration, int turns )
	{
		var (visitors, park, _) = Build();
		var path = new NativeCell( 12, 25 );
		var ride = new NativeRide( 1, new RideSettings( 1, 0, 0, true, 0, 0, 0, 0 ),
			new NativeRideQueue( [path], path, path ), new Variables() )
		{
			UpgradeTiers = [default, new( 250, 2, 75, 5, 0 ), new( 250, 4, 90, 6, 0 )],
			Open = true,
		};
		park.Attractions.Add( ride );
		var staff = visitors.Hire( 1, NativeStaffJob.Mechanic, new NativeCell( 10, 25 ) );
		staff.Experience = 50000;
		staff.Wage = 150;
		staff.WorldWorkDuration = worldDuration;
		Assert.False( ride.RequestUpgrade( -1, 0, true, 1000 ) );
		Assert.False( ride.RequestUpgrade( -1, 1, true, 250 ) );
		Assert.True( ride.RequestUpgrade( -1, 1, true, 251 ) );
		Assert.False( ride.Open );
		Assert.False( ride.RequestUpgrade( -1, 2, true, 500 ) );
		uint turn = 1;
		while ( turn < 500 && staff.State != NativeStaffState.Working ) visitors.Tick( turn++ );
		Assert.Equal( NativeStaffState.Working, staff.State );
		Assert.Equal( turns, visitors.CaptureStaff( 1 )!.Timer );
		for ( int i = 0; i < turns; i++ ) visitors.Tick( turn++ );
		Assert.Equal( 0, visitors.CaptureStaff( 1 )!.Timer );
		Assert.Empty( park.Upgrades );
		var snapshot = JsonSerializer.Deserialize<NativeRide.Snapshot>( JsonSerializer.Serialize( ride.Capture() ) )!;
		Assert.True( snapshot.Upgrade.Requested );
		ride.Restore( snapshot );
		if ( cancel )
		{
			visitors.CancelUpgrade( ride );
			Assert.Equal( NativeStaffState.Idle, staff.State );
			Assert.Equal( 0, visitors.CaptureStaff( 1 )!.RideId );
		}
		visitors.Tick( turn++ );
		Assert.False( ride.Upgrade.Requested );
		Assert.Empty( park.Repairs );
		if ( cancel )
		{
			Assert.Empty( park.Upgrades );
			Assert.Equal( 0, ride.Upgrade.Level );
			return;
		}
		Assert.Equal( 250, Assert.Single( park.Upgrades ).Cost );
		Assert.Equal( 1, ride.Upgrade.Level );
		Assert.Equal( 5, ride.Script.Get( "VAR_CAPACITY" ) );
		Assert.False( ride.RequestUpgrade( -2, 1, true, 1000 ) );
		Assert.True( ride.RequestUpgrade( -2, 2, true, 1000 ) );
		for ( int i = 0; i < 500; i++ ) visitors.Tick( turn++ );
		Assert.Equal( 500, park.Upgrades.Sum( w => w.Cost ) );
		Assert.Equal( 2, ride.Upgrade.Level );
		Assert.Equal( 6, ride.Script.Get( "VAR_CAPACITY" ) );
		Assert.False( ride.RequestUpgrade( -3, 3, true, 1000 ) );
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
		gardener.Experience = 9999;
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
