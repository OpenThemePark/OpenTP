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

// The expectations marked with an address are executed on Game.exe by
// tools/native_prank_events.py, native_guard_pursuit.py and native_prank_effects.py.
public partial class NativeVisitorsTests
{
	private static readonly IncPrankSettings Rules = new( 15, 10, 25, 10, 75, 25, 25, new( 10, 27 ), new( 10, 21 ) );
	private static readonly VisitorSettings Pranksters = Settings with { Pranks = Rules };

	// The first decision draw of this seed, whose last two digits are below the 10 percent of the SAM.
	private static uint Seed( Func<uint, bool> wanted, int skip = 0 )
		=> Enumerable.Range( 1, 100000 ).Select( i => (uint)i ).Where( seed =>
			wanted( new ParkMapRandom( seed ).Next() ) ).Skip( skip ).First();

	private static readonly uint Low = Seed( roll => roll % 100 < 10 && (roll & 3) == 3 );

	private sealed record Scene( NativeVisitors Visitors, Park Park, List<(int Generation, bool Caught)> Reports )
	{
		public NativeVisitor this[int id] => Visitors.All.Single( v => v.Id == id );
	}

	// Visitors at rest inside, restored from a synthetic checkpoint. Id 4 skips the need tick of turn 1.
	private static Scene Stage( uint seed, VisitorSettings? settings, params (int Prank, int Generation, NativeCell At)[] guests )
	{
		var (source, _, _) = Build( settings ?? Pranksters );
		foreach ( var guest in guests ) source.Admit( source.Spawn(), guest.At );
		var saved = source.Capture() with { Random = seed };
		for ( int i = 0; i < guests.Length; i++ )
			saved.People[i] = saved.People[i] with { Prank = guests[i].Prank, Generation = guests[i].Generation, Happiness = 14.9f,
				LastEmote = 0, LastChoice = 1000, Hunger = 0, Thirst = 0, Toilet = 0 };
		var (copy, park, _) = Build( settings ?? Pranksters );
		copy.Restore( saved );
		var reports = new List<(int, bool)>();
		copy.PrankReported += ( generation, caught ) => reports.Add( (generation, caught) );
		return new( copy, park, reports );
	}

	private static NativeStaff Guard( Scene scene, NativeCell at, int id = 900 )
	{
		var guard = scene.Visitors.Hire( id, NativeStaffJob.Guard, at );
		(guard.Experience, guard.Wage) = (20000, 180);
		// Already on a round, so that no route draw comes before the visitors' decisions.
		Assert.True( guard.Walker.SetDestination( NativeVector.TileCentre( at.X, at.Y - 1 ) ) );
		guard.State = NativeStaffState.Walking;
		return guard;
	}

	private static string Save( Scene scene ) => JsonSerializer.Serialize( scene.Visitors.Capture() ) +
		string.Concat( scene.Visitors.Staff.Select( s => JsonSerializer.Serialize( scene.Visitors.CaptureStaff( s.Id ) ) ) );

	// A cold process: a new park, the guests, then the roster.
	private static Scene Reload( Scene old, VisitorSettings? settings = null )
	{
		var (copy, park, _) = Build( settings ?? Pranksters );
		copy.Restore( JsonSerializer.Deserialize<NativeVisitors.Snapshot>( JsonSerializer.Serialize( old.Visitors.Capture() ) )! );
		foreach ( var staff in old.Visitors.Staff )
			copy.Hire( staff.Id, staff.Job, new( 10, 25 ) );
		foreach ( var staff in old.Visitors.Staff.Select( s => (s.Id, Saved: old.Visitors.CaptureStaff( s.Id )!) ).OrderByDescending( s => s.Saved.ChainIndex ) )
			copy.RestoreStaff( staff.Id, JsonSerializer.Deserialize<NativeVisitors.StaffSnapshot>( JsonSerializer.Serialize( staff.Saved ) )! );
		park.Hazards = old.Park.Hazards;
		park.Attractions = old.Park.Attractions;
		var reports = new List<(int, bool)>();
		copy.PrankReported += ( generation, caught ) => reports.Add( (generation, caught) );
		return new( copy, park, reports );
	}

	[Fact] // 0060c7d8..0060c82c.
	public void TheAssignedPrankFollowsGenerationIdAndTheDrawAlreadyMade()
	{
		int[] kids = [1, 1, 2, 2, 3, 3, 4, 4, 6, 6], adults = [8, 8, 8, 8, 7, 7, 7, 7, 6, 6];
		for ( int generation = 0; generation < 3; generation++ )
			for ( int id = 0; id < 10; id++ )
			{
				Assert.Equal( (generation == 0 ? kids : adults)[id], IncPrankSettings.Assign( generation, 100 + id, 109, 10 ) );
				Assert.Equal( 0, IncPrankSettings.Assign( generation, id, 10, 10 ) );
			}
	}

	[Fact]
	public void AssigningPranksDoesNotMoveTheRandomStreamAndWorldNeverAssignsAny()
	{
		var (inc, _, _) = Build( Pranksters );
		var (world, _, _) = Build();
		for ( int i = 0; i < 300; i++ )
		{
			var (a, b) = (inc.Spawn(), world.Spawn());
			Assert.Equal( 0, b.Prank );
			Assert.Equal( (a.Generation, a.Type, a.Cash, a.SpriteVariant), (b.Generation, b.Type, b.Cash, b.SpriteVariant) );
		}
		Assert.Equal( world.Capture().Random, inc.Capture().Random );
		Assert.InRange( inc.All.Count( v => v.Prank != 0 ), 12, 60 );
		Assert.DoesNotContain( "Prank", JsonSerializer.Serialize( world.Capture() ) );
	}

	[Theory] // 00614e56..00614ec6: byte of the happiness, then roll % 100 against 10.
	[InlineData( 14.9f, true )]
	[InlineData( 15f, false )]
	public void TheMoodThresholdIsStrictOnTheTruncatedByte( float happiness, bool played )
	{
		var scene = Stage( Low, null, (1, 0, new( 10, 25 )) );
		scene[1].Happiness = happiness;
		scene.Visitors.Tick( 2 );
		Assert.Equal( played ? 1 : 0, scene.Visitors.Litter.Count );
		Assert.Empty( scene.Reports );
		Assert.Equal( 0, scene.Visitors.PranksEver );
	}

	[Theory]
	[InlineData( 7, true )]
	[InlineData( 9, true )]
	[InlineData( 10, false )]
	[InlineData( 11, false )]
	public void TheDecisionDrawIsReusedForTheLikelihood( int percent, bool played )
	{
		var scene = Stage( Seed( roll => roll % 100 == percent ), null, (1, 0, new( 10, 25 )) );
		uint before = scene.Visitors.Capture().Random;
		scene.Visitors.Tick( 2 );
		var expected = new ParkMapRandom( before );
		expected.Next();
		if ( played ) { expected.Next(); expected.Next(); } // 005d8e14, 005d8e42.
		// A roll of 9 also picks a walk, whose own draws follow.
		if ( percent != 9 ) Assert.Equal( expected.State, scene.Visitors.Capture().Random );
		Assert.Equal( played, scene.Visitors.Litter.GetValueOrDefault( new NativeCell( 10, 25 ) ) == 8 );
		Assert.Equal( played ? 15.9f : 14.9f, scene[1].Happiness, 0.001f );
		Assert.Equal( played ? NativeThought.Mischief : 0, scene[1].Thought );
	}

	[Fact]
	public void AStinkbombSpreadsOverThreeTilesAndIsNotOrdinaryLitter()
	{
		// -3, 3 and -1, divided by one plus the Manhattan distance and truncated.
		foreach ( var (y, happiness, nausea, hunger) in new[] { (25, 47f, 53f, 49f), (26, 49f, 51f, 50f), (27, 49f, 51f, 50f), (28, 50f, 50f, 50f) } )
		{
			var scene = Stage( 5, null, (0, 0, new( 10, (byte)y )) );
			var saved = scene.Visitors.Capture();
			saved.People[0] = saved.People[0] with { Happiness = 50, Nausea = 50, Hunger = 50, State = NativeVisitorState.AtBusStop };
			var (copy, park, _) = Build( Pranksters );
			park.TransportPhase = -1;
			copy.Restore( saved with { Litter = [new( new( 10, 25 ), 8 )] } );
			copy.Tick( 1 );
			var guest = Assert.Single( copy.All );
			Assert.Equal( (happiness, nausea, hunger), (guest.Happiness, guest.Nausea, guest.Hunger) );
		}
	}

	[Fact] // 00615021..00613d60.
	public void TheBalloonOfAnotherGuestOnTheTileBurstsIntoItsOwnLitter()
	{
		var at = new NativeCell( 10, 25 );
		var scene = Stage( Low, null, (6, 1, at), (0, 0, at) );
		scene.Visitors.Tick( 2 );
		Assert.Empty( scene.Visitors.Litter );
		scene = Stage( Low, null, (6, 1, at), (0, 0, at) );
		var saved = scene.Visitors.Capture();
		saved.People[0] = saved.People[0] with { Balloon = new( 0, 50 ) };
		saved.People[1] = saved.People[1] with { Balloon = new( 2, 50 ), Happiness = 45, State = NativeVisitorState.AtBusStop };
		var (copy, park, _) = Build( Pranksters );
		park.TransportPhase = -1;
		copy.Restore( saved );
		copy.Tick( 4 );
		Assert.Equal( 11, copy.Litter[at] );
		Assert.Null( copy.All[1].Balloon );
		Assert.Equal( 30, copy.All[1].Happiness );
		Assert.NotNull( copy.All[0].Balloon );
	}

	[Fact] // 006323f9: without a guard the prank succeeds and nobody hears of it.
	public void APrankWithoutAGuardOrOutOfSightIsNeverReported()
	{
		var scene = Stage( Low, null, (1, 0, new( 10, 25 )) );
		var far = Stage( Low, null, (1, 0, new( 10, 25 )) );
		var guard = Guard( far, new( 60, 60 ) );
		foreach ( var s in new[] { scene, far } )
		{
			for ( uint turn = 2; turn < 6; turn++ ) s.Visitors.Tick( turn );
			Assert.Single( s.Visitors.Litter );
			Assert.Empty( s.Reports );
			Assert.Equal( 0, s.Visitors.PranksEver );
		}
		Assert.Equal( 0, guard.Suspect );
	}

	private static Scene Chase( IncPrankSettings? rules = null )
	{
		var scene = Stage( Low, Pranksters with { Pranks = rules ?? Rules }, (1, 0, new( 10, 25 )) );
		Guard( scene, new( 10, 22 ) );
		scene.Visitors.Tick( 2 );
		return scene;
	}

	[Fact] // 005d4100, 00614560, 005d4620, 00614520.
	public void AGuardCatchesOnceEscortsAndLetsGoBeforeReturningToPatrol()
	{
		var scene = Chase();
		var guard = scene.Visitors.Staff[0];
		Assert.Equal( (NativeStaffState.Chasing, 1), (guard.State, guard.Suspect) );
		Assert.Empty( scene.Reports );
		uint turn = 3;
		for ( ; turn < 400 && scene.Reports.Count == 0; turn++ ) scene.Visitors.Tick( turn );
		Assert.Equal( [(0, true)], scene.Reports );
		Assert.Equal( 1, scene.Visitors.PranksEver );
		Assert.Equal( (NativeStaffState.Escorting, NativeVisitorState.Escorted), (guard.State, scene[1].State) );
		for ( ; turn < 800 && guard.State == NativeStaffState.Escorting; turn++ ) scene.Visitors.Tick( turn );
		Assert.Equal( (NativeStaffState.Returning, 0), (guard.State, guard.Suspect) );
		Assert.Equal( NativeThought.Unhappy, scene[1].Thought );
		for ( ; turn < 1200 && guard.State == NativeStaffState.Returning; turn++ ) scene.Visitors.Tick( turn );
		Assert.Contains( guard.State, new[] { NativeStaffState.Idle, NativeStaffState.Walking } );
		Assert.Single( scene.Reports, r => r.Caught );
	}

	[Fact] // 005d42cc falls through to 005d431a.
	public void ACaptureWithoutAnyReleaseRouteIsReportedTwice()
	{
		// 0062eac0 refuses these two gate tiles while the park is closed.
		var scene = Chase( Rules with { ReleaseA = new( 47, 17 ), ReleaseB = new( 48, 17 ) } );
		scene.Park.Closed = true;
		(scene[1].State, scene[1].BeforeEmote, scene[1].LastEmote) = (NativeVisitorState.Emote, NativeVisitorState.Deciding, 1000);
		for ( uint turn = 3; turn < 400 && scene.Reports.Count == 0; turn++ ) scene.Visitors.Tick( turn );
		Assert.Equal( [(0, true), (0, false)], scene.Reports );
		Assert.Equal( 2, scene.Visitors.PranksEver );
		Assert.Equal( (NativeStaffState.Idle, 0), (scene.Visitors.Staff[0].State, scene.Visitors.Staff[0].Suspect) );
	}

	[Fact] // 00614720 accepts a gesture, 0061a906 does not leave the queue.
	public void AnArrestDuringAGestureInAQueueKeepsThePlaceUntilTheVisitorIsDeleted()
	{
		var scene = Chase();
		var path = new NativeCell( 12, 25 );
		var ride = new NativeRide( 1, new RideSettings( 7, 0, 130, true, 100, 100, 100, 0 ),
			new NativeRideQueue( [path], path, path ), new Bellows() ) { Open = true, Exit = path, ExitDoor = path };
		scene.Park.Attractions.Add( ride );
		ride.Queue.Add( 1 );
		(scene[1].RideId, scene[1].State, scene[1].BeforeEmote, scene[1].LastEmote) =
			(ride.Id, NativeVisitorState.Emote, NativeVisitorState.InQueue, 1000);
		for ( uint turn = 3; turn < 400 && scene.Reports.Count == 0; turn++ ) scene.Visitors.Tick( turn );
		Assert.Equal( [(0, true)], scene.Reports );
		Assert.Equal( (NativeVisitorState.Escorted, 0), (scene[1].State, scene[1].RideId) );
		Assert.Equal( [1], ride.Queue.People );
		var saved = scene.Visitors.Capture().People[0];
		Assert.True( NativeVisitors.KeepsPlaceInQueue( saved ) );
		Assert.False( NativeVisitors.KeepsPlaceInQueue( saved with { Prank = 0 } ) );
		Assert.False( NativeVisitors.KeepsPlaceInQueue( saved with { RideId = 2 } ) );
		Assert.False( NativeVisitors.KeepsPlaceInQueue( saved with { State = NativeVisitorState.InQueue } ) );
		scene.Park.TransportPhase = 4;
		scene[1].State = NativeVisitorState.AtBusStop;
		scene.Visitors.Tick( 500 );
		Assert.Empty( scene.Visitors.All );
		Assert.Empty( ride.Queue.People );
	}

	[Fact] // 005d42d9.
	public void AnExhaustedChaseIsReportedAsAnEscape()
	{
		var scene = Chase();
		scene.Visitors.Staff[0].Timer = 1;
		scene.Visitors.Tick( 3 );
		Assert.Empty( scene.Reports );
		scene.Visitors.Tick( 4 );
		Assert.Equal( [(0, false)], scene.Reports );
		Assert.Equal( 0, scene.Visitors.Staff[0].Suspect );
	}

	[Fact] // 0061508b, 0061326f, then 00612fe1 for the next user.
	public void AToiletTrapSendsAGuardOnlyWhenTheNextGuestSuffersIt()
	{
		var scene = Stage( Low, null, (2, 0, new( 10, 25 )), (0, 1, new( 10, 23 )) );
		Guard( scene, new( 10, 22 ) );
		var path = new NativeCell( 12, 25 );
		var toilet = new NativeRide( 1, new RideSettings( 7, 0, 130, true, 100, 100, 100, 0,
				Stall: new StallSettings( StallKind.Toilet, 0, 0, 0, 0, 0, 0, 0 ) ),
			new NativeRideQueue( [path], path, path ), new Bellows() ) { Open = true, Exit = path, ExitDoor = path };
		scene.Visitors.Tick( 4 );
		Assert.True( scene[1].ToiletPrank );
		Assert.Equal( 80, scene[1].Toilet );
		Assert.Equal( 0, scene.Visitors.Staff[0].Suspect );
		scene.Park.Attractions.Add( toilet );
		void Use( int id )
		{
			var guest = scene[id];
			guest.RideId = toilet.Id;
			guest.State = NativeVisitorState.Riding;
			toilet.Script.Set( "VAR_LETMEOFF", id );
			scene.Visitors.Tick( 5 );
		}
		Use( 1 );
		Assert.Equal( (false, 1), (scene[1].ToiletPrank, toilet.PrankedBy) );
		Assert.Equal( NativeThought.Mischief, scene[1].Thought );
		Assert.Equal( 0, scene.Visitors.Staff[0].Suspect );
		Assert.Equal( 1, JsonSerializer.Deserialize<NativeRide.Snapshot>( JsonSerializer.Serialize( toilet.Capture() ) )!.PrankedBy );
		scene[2].Happiness = 90;
		Use( 2 );
		Assert.Equal( 0, toilet.PrankedBy );
		Assert.Equal( 0, toilet.Cleanliness );
		// 25 for the trap, then the ordinary 50 of a sick visitor.
		Assert.Equal( (15f, 0f), (scene[2].Happiness, scene[2].Nausea) );
		Assert.Equal( 1, scene.Visitors.Staff[0].Suspect );
		Assert.Empty( scene.Reports );
		toilet.PrankedBy = 0;
		Assert.DoesNotContain( "Pranked", JsonSerializer.Serialize( toilet.Capture() ) );
	}

	[Theory] // 00618d10, 00617140, 00618ef0, 00617440.
	[InlineData( 3, false )]
	[InlineData( 4, true )]
	public void AFireIsLitOnArrivalUnlessSomeoneWasFaster( int prank, bool plant )
	{
		foreach ( bool late in new[] { false, true } )
		{
			var scene = Stage( Low, null, (prank, 0, new( 10, 25 )) );
			Guard( scene, new( 10, 21 ) );
			scene.Park.Cameras.Add( new( 10, 28 ) );
			int lit = 0;
			bool busy = false;
			var at = new NativeCell( 11, 28 );
			scene.Park.Hazards.Add( new( new( 11, 25 ), !plant, [new( 10, 25 )], () => true, () => throw new Exception() ) );
			scene.Park.Hazards.Add( new( new( 16, 25 ), plant, [new( 10, 25 )], () => true, () => throw new Exception() ) );
			scene.Park.Hazards.Add( new( at, plant, [new( 10, 28 )], () => !busy, () => lit++ ) );
			scene.Visitors.Tick( 2 );
			Assert.Equal( plant ? NativeVisitorState.ToPlantFire : NativeVisitorState.ToBinFire, scene[1].State );
			Assert.Equal( at, scene[1].FireTarget );
			busy = late;
			uint turn = 3;
			for ( ; turn < 300 && scene[1].FireTarget != null; turn++ )
			{
				Assert.Equal( 0, scene.Visitors.Staff[0].Suspect );
				if ( turn == 4 ) Assert.Equal( Save( scene ), Save( Reload( scene ) ) );
				scene.Visitors.Tick( turn );
			}
			Assert.True( turn < 300 );
			Assert.Equal( late ? 0 : 1, lit );
			Assert.Equal( late ? 0 : NativeThought.Mischief, scene[1].Thought );
			// The staff act before the guests: the chase starts, its first step is next turn.
			Assert.Equal( late ? 0 : 1, scene.Visitors.Staff[0].Suspect );
		}
	}

	[Fact] // 0061515b, 006161c0, 00616520, 00628363.
	public void AWhingerHoldsStaffUpAndCallsTheGuardOnce()
	{
		var at = new NativeCell( 10, 25 );
		var scene = Stage( Low, null, (8, 1, at) );
		Guard( scene, new( 10, 21 ) );
		var sweeper = scene.Visitors.Hire( 901, NativeStaffJob.Handyman, at );
		sweeper.State = NativeStaffState.Working;
		sweeper.Timer = 7;
		sweeper.Litter = new( 10, 26 );
		scene.Visitors.Tick( 2 );
		Assert.Equal( (NativeVisitorState.Whingeing, 180, NativeThought.Complaint), (scene[1].State, scene[1].ComplaintTurns, scene[1].Thought) );
		Assert.Equal( 0, scene.Visitors.Staff[0].Suspect );
		int left = sweeper.Timer;
		scene.Visitors.Tick( 3 );
		left--;
		Assert.Equal( (NativeStaffState.Upset, NativeStaffState.Working, 10), (sweeper.State, sweeper.BeforeUpset, sweeper.UpsetTurns) );
		Assert.Equal( 1, scene.Visitors.Staff[0].Suspect );
		Assert.Equal( Save( scene ), Save( Reload( scene ) ) );
		for ( uint turn = 4; turn < 13; turn++ ) scene.Visitors.Tick( turn );
		Assert.Equal( left, sweeper.Timer );
		Assert.Equal( NativeStaffState.Upset, sweeper.State );
		// The guard arrives through the block of tiles and is held up like the others. The chase
		// resumes once the complaint is over, on someone who can then be caught.
		for ( uint turn = 13; turn < 182; turn++ ) scene.Visitors.Tick( turn );
		Assert.Equal( (NativeStaffState.Upset, NativeStaffState.Chasing), (scene.Visitors.Staff[0].State, scene.Visitors.Staff[0].BeforeUpset) );
		Assert.Empty( scene.Reports );
		NativeVisitors.ValidateStaff( scene.Visitors.CaptureStaff( 900 )! );
		Assert.Equal( Save( scene ), Save( Reload( scene ) ) );
		for ( uint turn = 182; turn < 400 && scene.Reports.Count == 0; turn++ ) scene.Visitors.Tick( turn );
		Assert.Equal( [(1, true)], scene.Reports );
		Assert.True( scene[1].ComplaintReported );
	}

	[Fact] // 0061519b, 00616100, 00616280, 0061a9f6 and 0061a2c8.
	public void RumoursUpsetAdultsNearbyForTenTurnsButNeverChildren()
	{
		var at = new NativeCell( 10, 25 );
		var scene = Stage( Low, null, (7, 2, at), (0, 1, at), (0, 0, at), (0, 2, new( 10, 26 )) );
		foreach ( int id in new[] { 2, 3, 4 } )
		{
			scene[id].State = NativeVisitorState.AtBusStop;
			scene[id].Happiness = 50;
		}
		scene.Park.TransportPhase = -1;
		scene.Visitors.Tick( 4 );
		Assert.Equal( NativeVisitorState.SpreadingRumours, scene[1].State );
		scene[1].ComplaintTurns = 3;
		scene.Visitors.Tick( 6 );
		Assert.Equal( [NativeVisitorState.SpreadingRumours, NativeVisitorState.Upset, NativeVisitorState.AtBusStop, NativeVisitorState.AtBusStop],
			scene.Visitors.All.Select( v => v.State ) );
		scene.Visitors.Tick( 7 );
		scene.Visitors.Tick( 8 );
		Assert.NotEqual( NativeVisitorState.SpreadingRumours, scene[1].State );
		// The speaker comes first in the list: nine of the last ten turns cost one point each.
		Assert.Equal( Save( scene ), Save( Reload( scene ) ) );
		uint turn = 9;
		for ( ; scene[2].State == NativeVisitorState.Upset; turn++ ) scene.Visitors.Tick( turn );
		Assert.InRange( turn, 15u, 19u );
		Assert.Empty( scene.Reports );
	}

	[Theory]
	[InlineData( 0 )]
	[InlineData( 1 )]
	public void AChaseAndAnEscortResumeIdenticallyAfterAColdStart( int reportsBefore )
	{
		var live = Chase();
		uint turn = 3;
		for ( ; turn < 400 && live.Reports.Count < reportsBefore; turn++ ) live.Visitors.Tick( turn );
		Assert.Equal( reportsBefore == 0 ? NativeStaffState.Chasing : NativeStaffState.Escorting, live.Visitors.Staff[0].State );
		var copy = Reload( live );
		Assert.Equal( Save( live ), Save( copy ) );
		int already = live.Reports.Count;
		for ( uint end = turn + 600; turn < end; turn++ )
		{
			live.Visitors.Tick( turn );
			copy.Visitors.Tick( turn );
			Assert.Equal( Save( live ), Save( copy ) );
		}
		Assert.Equal( live.Reports.Skip( already ), copy.Reports );
		Assert.Equal( live.Visitors.PranksEver, copy.Visitors.PranksEver );
	}

	[Fact] // 005d33e5..005d342d, 0061a317.
	public void DismissingTheEscortReleasesTheDetaineeWithoutTheOrdinaryMood()
	{
		var scene = Chase();
		for ( uint turn = 3; turn < 400 && scene.Reports.Count == 0; turn++ ) scene.Visitors.Tick( turn );
		float happiness = scene[1].Happiness;
		var where = scene.Visitors.Staff[0].Walker.Position;
		scene.Visitors.Fire( 900 );
		Assert.Equal( (NativeVisitorState.Leaving, happiness), (scene[1].State, scene[1].Happiness) );
		Assert.Equal( (where.X >> 16, where.Y >> 16), (scene[1].Walker.Position.X >> 16, scene[1].Walker.Position.Y >> 16) );
		Assert.Single( scene.Reports );
	}

	[Fact]
	public void TrainingAGuardWaitsForTheEndOfThePursuit()
	{
		var scene = Chase();
		scene.Park.Schools.Add( new( 10, 28 ) );
		Assert.True( scene.Visitors.Train( 900, 9 ) );
		Assert.Equal( (NativeStaffState.Chasing, 1), (scene.Visitors.Staff[0].State, scene.Visitors.Staff[0].Suspect) );
		NativeVisitors.ValidateStaff( scene.Visitors.CaptureStaff( 900 )! );
		scene.Visitors.CancelTraining( 900 );
		Assert.Equal( NativeStaffState.Chasing, scene.Visitors.Staff[0].State );
	}

	[Fact] // 005d3493: deleting the visitor clears the guard's target.
	public void AVisitorWhoLeavesTheParkDuringAChaseIsNotReported()
	{
		var scene = Chase();
		scene[1].State = NativeVisitorState.AtBusStop;
		scene.Park.TransportPhase = 4;
		for ( uint turn = 3; turn < 6; turn++ ) scene.Visitors.Tick( turn );
		Assert.Empty( scene.Visitors.All );
		Assert.Empty( scene.Reports );
		Assert.Equal( 0, scene.Visitors.Staff[0].Suspect );
		Assert.NotEqual( NativeStaffState.Chasing, scene.Visitors.Staff[0].State );
	}

	[Fact]
	public void AnOldSaveGivesNoPrankToThoseAlreadyPresentAndInvalidOnesAreRefused()
	{
		var (source, _, _) = Build();
		for ( int i = 0; i < 20; i++ ) source.Spawn();
		var json = JsonSerializer.Serialize( source.Capture() );
		foreach ( var field in new[] { "Prank", "Complaint", "Upset", "FireTarget" } ) Assert.DoesNotContain( field, json );
		var (copy, _, _) = Build( Pranksters );
		copy.Restore( JsonSerializer.Deserialize<NativeVisitors.Snapshot>( json )! );
		Assert.All( copy.All, v => Assert.Equal( 0, v.Prank ) );
		Assert.Equal( 0, copy.PranksEver );
		var bad = copy.Capture();
		foreach ( var person in new[] { bad.People[0] with { Prank = 9 }, bad.People[0] with { ComplaintTurns = -1 },
			bad.People[0] with { UpsetTurns = -1 }, bad.People[0] with { FireTarget = new( 200, 1 ) } } )
			Assert.Throws<InvalidDataException>( () => NativeVisitors.Validate( bad with { People = [person] } ) );
		var guard = Chase().Visitors.CaptureStaff( 900 )!;
		foreach ( var staff in new[] { guard with { Suspect = -1 }, guard with { State = NativeStaffState.Idle },
			guard with { Job = NativeStaffJob.Handyman }, guard with { UpsetTurns = -1 },
			guard with { State = NativeStaffState.Upset, BeforeUpset = NativeStaffState.Upset } } )
			Assert.Throws<InvalidDataException>( () => NativeVisitors.ValidateStaff( staff ) );
	}
}
