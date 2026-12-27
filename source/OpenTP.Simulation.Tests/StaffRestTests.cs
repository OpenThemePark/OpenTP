using System.Text.Json;
using OpenTP.Simulation.Staff;
using OpenTP.Simulation.Visitors;
using OpenTP.Simulation.World;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class StaffRestTests
{
	private static readonly NativeStaffRoom Room = new( new( 10, 30 ), new( 10, 30 ), new( 10, 29 ) );
	private static readonly StaffCandidateTuning Inc = StaffCandidateTuning.OriginalStandard;

	private sealed class School : INativeVisitorPark
	{
		public bool Closed => false;
		public bool GatesOpen => true;
		public int AdmissionFee => 0;
		public int Score => 0;
		public int TransportPhase => -1;
		public bool OtherTransportRunning => false;
		public IReadOnlyList<NativeRide> Rides => [];
		public IReadOnlyList<NativeCell> Bins => [];
		public IReadOnlyList<NativeCell> TrainingRooms => [];
		public IReadOnlyList<NativeCell> ResearchRooms { get; set; } = [];
		public StaffCandidateTuning? EmployeeTuning { get; set; } = Inc;
		public IReadOnlyList<NativeStaffRoom> RestRooms { get; set; } = [Room];
		public void Trained( NativeStaff staff ) => throw new InvalidOperationException();
		public void CollectAdmission() => throw new InvalidOperationException();
		public void CollectSale( int price, int costOfGoods ) => throw new InvalidOperationException();
		public void PayPrize( int amount ) => throw new InvalidOperationException();
		public void Repaired( NativeRide ride ) => throw new InvalidOperationException();
	}

	private static NativeVisitors Build( School school, ParkMapRandom? random = null )
	{
		var ground = new byte[NativeParkMap.MapDataOffset + 128 * 128];
		Array.Fill( ground, (byte)0x80 );
		var map = new NativeParkMap( ground, ( _, _ ) => true );
		for ( int y = 20; y < 30; y++ )
			map.SetPath( 10, y, true );
		var layout = new VisitorLayout( [new( 10, 8 )], [new( 10, 20 )], [new( 10, 2 )] );
		var settings = new VisitorSettings( 400, 60, 15, 10, 6, 20, 0.75f, 1.25f, 2f,
			5, 15, 25, 70, 20, 10, Enumerable.Repeat( new VisitorType( 90, 300, 40 ), 24 ).ToArray(),
			new RideChoiceSettings( PersonCosWeights.OriginalStandard, 30, 5, 5, 15, 40, 25, 15, 5 ) );
		return new NativeVisitors( map, settings, layout, [4, 2, 2], school, random ?? new ParkMapRandom( 1 ) );
	}

	private static NativeStaff Hire( NativeVisitors sim, float energy = 1.5f, int y = 20,
		NativeStaffJob job = NativeStaffJob.Guard, int id = 1 )
	{
		var worker = sim.Hire( id, job, new( 10, (byte)y ) );
		worker.Experience = 20000;
		worker.Morale.Restore( 20 );
		worker.Morale.Condition = StaffCondition.Restore( Inc, 45, energy );
		return worker;
	}

	// native_inc_staff_rest.py: 0062a1c0 updates only in state 3.
	[Theory]
	[InlineData( 0, 224 )]
	[InlineData( 1, 206 )]
	[InlineData( 2, 190 )]
	[InlineData( 3, 165 )]
	public void RecoveryStartsAfterArrivalAndEndsOnTheNativeTurn( int tier, int turns )
	{
		var sim = Build( new() );
		var worker = Hire( sim );
		worker.AgencyTier = tier;
		uint turn = 1;
		sim.Tick( turn );
		Assert.Equal( NativeStaffState.ToRest, worker.State );
		Assert.Equal( Room.Entrance, worker.RestEntrance );
		while ( turn < 500 && worker.State == NativeStaffState.ToRest ) sim.Tick( ++turn );
		Assert.Equal( NativeStaffState.Resting, worker.State );
		var condition = worker.Morale.Condition!;
		Assert.Equal( (1.5f, 45f, 20f), (condition.Energy, condition.Happiness, worker.Motivation) );
		for ( int i = 1; i < turns; ++i ) sim.Tick( ++turn );
		Assert.Equal( NativeStaffState.Resting, worker.State );
		Assert.True( condition.Energy < 100 );
		sim.Tick( ++turn );
		Assert.Null( worker.RestEntrance );
		Assert.NotEqual( NativeStaffState.Resting, worker.State );
		Assert.Equal( (100f, 100f, 100f), (condition.Energy, condition.Happiness, worker.Motivation) );
	}

	[Theory]
	[InlineData( 49.99f, 11, NativeStaffState.ToRest )]
	[InlineData( 50f, 11, NativeStaffState.Walking )]
	[InlineData( 2f, 12, NativeStaffState.Walking )]
	[InlineData( 1.99f, 12, NativeStaffState.ToRest )]
	public void NearbyBreakUsesSquaredDistanceAndTruncatedEnergy( float energy, int x, NativeStaffState expected )
	{
		var sim = Build( new() { RestRooms = [Room with { Origin = new( (byte)x, 30 ) }] } );
		var worker = Hire( sim, energy, 27 );
		worker.Zone = (new( 10, 22 ), new( 10, 22 ));
		sim.Tick( 1 );
		Assert.Equal( expected, worker.State );
	}

	[Fact]
	public void ClosestInaccessibleRoomSuppressesFartherOneAndTiesPreferNewest()
	{
		var blocked = new NativeStaffRoom( new( 10, 30 ), new( 11, 30 ), new( 11, 29 ) );
		var school = new School { RestRooms = [Room, blocked], ResearchRooms = [new( 10, 23 )] };
		for ( uint seed = 1; seed <= 16; ++seed )
		{
			var oracle = new ParkMapRandom( seed );
			float expected = (oracle.Next() & 15) == 0 ? 43 : 45;
			var rng = new ParkMapRandom( seed );
			var sim = Build( school, rng );
			var worker = Hire( sim, job: NativeStaffJob.Researcher );
			sim.Tick( 1 );
			Assert.Equal( NativeStaffState.Going, worker.State );
			Assert.Equal( expected, worker.Morale.Condition!.Happiness );
			Assert.Equal( oracle.State, rng.State );
		}
		school.RestRooms = [blocked, Room];
		var other = Build( school );
		var next = Hire( other );
		other.Tick( 1 );
		Assert.Equal( Room.Entrance, next.RestEntrance );
	}

	[Fact]
	public void ScientistChecksTheRestThresholdAfterDebitingResearch()
	{
		var sim = Build( new() { ResearchRooms = [new( 10, 27 )] } );
		var worker = Hire( sim, 2.05f, 27, NativeStaffJob.Researcher );
		sim.RestoreStaff( 1, sim.CaptureStaff( 1 )! with { State = NativeStaffState.Working } );
		Assert.True( worker.Researching );
		sim.Tick( 1 );
		Assert.False( worker.Researching );
		Assert.Equal( NativeStaffState.ToRest, worker.State );
		Assert.Equal( 1, worker.Morale.Condition!.EnergyPercent );
	}

	[Theory]
	[InlineData( NativeStaffState.ToRest )]
	[InlineData( NativeStaffState.Resting )]
	public void RestoresTheRouteAndTheRoomAcrossJson( NativeStaffState state )
	{
		var sim = Build( new() );
		var worker = Hire( sim, 1 );
		uint turn = 0;
		while ( turn < 500 && worker.State != state ) sim.Tick( ++turn );
		Assert.Equal( state, worker.State );
		var json = JsonSerializer.Serialize( sim.CaptureStaff( 1 ) );
		var other = Build( new() );
		other.Restore( sim.Capture() );
		var restored = Hire( other, 1 );
		var checkpoint = JsonSerializer.Deserialize<NativeVisitors.StaffSnapshot>( json )!;
		other.RestoreStaff( 1, checkpoint );
		Assert.Equal( json, JsonSerializer.Serialize( other.CaptureStaff( 1 ) ) );
		Assert.Throws<InvalidDataException>( () => NativeVisitors.ValidateStaff( checkpoint with { RestEntrance = null } ) );
		Assert.Throws<InvalidDataException>( () => NativeVisitors.ValidateStaff( checkpoint with { RestEntrance = new( 128, 22 ) } ) );
		Assert.Throws<InvalidDataException>( () => NativeVisitors.ValidateStaff( checkpoint with { State = NativeStaffState.Idle } ) );
		for ( int i = 0; i < 500 && worker.RestEntrance != null; ++i )
		{
			sim.Tick( ++turn );
			other.Tick( turn );
			Assert.Equal( worker.State, restored.State );
			Assert.Equal( worker.Morale.Condition!.Energy, restored.Morale.Condition!.Energy );
		}
		Assert.Null( restored.RestEntrance );
		Assert.Equal( 100, restored.Morale.Condition!.EnergyPercent );
	}

	[Fact]
	public void NoRestDispatchOnWorldOrLegacyCondition()
	{
		foreach ( bool legacy in new[] { false, true } )
		{
			var sim = Build( new() { EmployeeTuning = legacy ? Inc : null, ResearchRooms = [new( 10, 27 )] } );
			var worker = Hire( sim, 1, job: NativeStaffJob.Researcher );
			if ( legacy ) worker.Morale.Condition = null;
			sim.Tick( 1 );
			Assert.Equal( NativeStaffState.Going, worker.State );
			Assert.DoesNotContain( "RestEntrance", JsonSerializer.Serialize( sim.CaptureStaff( 1 ) ) );
		}
	}

	[Theory]
	[InlineData( 10, 30, 29 )]
	[InlineData( 10, 19, 20 )]
	[InlineData( 11, 25, 25 )]
	[InlineData( 9, 25, 25 )]
	public void EntersAndLeavesThroughEachOrientation( int x, int y, int outsideY )
	{
		var door = new NativeCell( (byte)x, (byte)y );
		var sim = Build( new() { RestRooms = [new( door, door, new( 10, (byte)outsideY ) )] } );
		var worker = Hire( sim, 1, 22, NativeStaffJob.Researcher );
		worker.Zone = (new( 10, 24 ), new( 10, 24 ));
		uint turn = 1;
		sim.Tick( turn );
		Assert.Equal( NativeStaffState.ToRest, worker.State );
		while ( turn < 500 && worker.State == NativeStaffState.ToRest ) sim.Tick( ++turn );
		Assert.Equal( NativeStaffState.Resting, worker.State );
		while ( turn < 1000 && worker.State == NativeStaffState.Resting ) sim.Tick( ++turn );
		Assert.Equal( NativeStaffState.Walking, worker.State );
		while ( turn < 1500 && worker.State == NativeStaffState.Walking ) sim.Tick( ++turn );
		Assert.Equal( (10, 24), (worker.Walker.Position.X >> 16, worker.Walker.Position.Y >> 16) );
	}

	[Fact]
	public void CapacityCountsOnlyOccupantsAndWaitingRetriesOnRelease()
	{
		var rates = Inc.Motivation!;
		var school = new School { EmployeeTuning = Inc with { Motivation = rates with { Rest = rates.Rest! with { Capacity = 1 } } } };
		var random = new ParkMapRandom( 18 );
		var sim = Build( school, random );
		var first = Hire( sim, 1, 29 );
		var second = Hire( sim, 1, 27, id: 2 );
		uint turn = 1;
		sim.Tick( turn );
		Assert.Equal( NativeStaffState.ToRest, first.State );
		Assert.Equal( NativeStaffState.ToRest, second.State );
		while ( turn < 200 && second.State == NativeStaffState.ToRest ) sim.Tick( ++turn );
		Assert.Equal( NativeStaffState.Resting, first.State );
		Assert.Equal( NativeStaffState.WaitingToRest, second.State );
		var checkpoint = sim.CaptureStaff( 2 )!;
		NativeVisitors.ValidateStaff( checkpoint );
		Assert.Equal( Room.Entrance, checkpoint.RestEntrance );
		var expected = new ParkMapRandom( random.State );
		sim.Tick( ++turn );
		expected.Next();
		expected.Next();
		expected.Next();
		Assert.Equal( expected.State, random.State );
		Assert.Equal( 1, second.Morale.Condition!.Energy );
		sim.Fire( first.Id );
		sim.Tick( ++turn );
		expected.Next();
		Assert.Equal( expected.State, random.State );
		Assert.Equal( NativeStaffState.ToRest, second.State );
		while ( turn < 300 && second.State == NativeStaffState.ToRest ) sim.Tick( ++turn );
		Assert.Equal( NativeStaffState.Resting, second.State );
		Assert.Equal( 1, second.Morale.Condition!.Energy );
	}

	[Fact]
	public void FailedApproachDebitsHappinessOnceWithoutADraw()
	{
		var school = new School();
		var rng = new ParkMapRandom( 18 );
		var sim = Build( school, rng );
		var worker = Hire( sim );
		uint turn = 1;
		sim.Tick( turn );
		Assert.Equal( NativeStaffState.ToRest, worker.State );
		school.RestRooms = [Room with { Outside = new( 11, 30 ) }];
		while ( turn < 1000 && worker.State == NativeStaffState.ToRest ) sim.Tick( ++turn );
		Assert.Equal( NativeStaffState.Idle, worker.State );
		Assert.Equal( 43f, worker.Morale.Condition!.Happiness );
		Assert.Equal( 18u, rng.State );
	}
}
