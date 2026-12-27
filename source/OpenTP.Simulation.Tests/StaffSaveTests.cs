using System.Text.Json;
using OpenTP.Simulation.Staff;
using OpenTP.Simulation.Visitors;
using OpenTP.Simulation.World;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class StaffSaveTests
{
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
		public IReadOnlyList<NativeCell> TrainingRooms => [new( 10, 29 )];
		public IReadOnlyList<NativeCell> ResearchRooms => [];
		public List<NativeStaff> Graduates { get; } = [];
		public void Trained( NativeStaff staff ) => Graduates.Add( staff );
		public void CollectAdmission() => throw new InvalidOperationException();
		public void CollectSale( int price, int costOfGoods ) => throw new InvalidOperationException();
		public void PayPrize( int amount ) => throw new InvalidOperationException();
		public void Repaired( NativeRide ride ) => throw new InvalidOperationException();
	}

	private static NativeVisitors Build( School school )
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
		return new NativeVisitors( map, settings, layout, [4, 2, 2], school, new ParkMapRandom( 1 ) );
	}

	[Theory]
	[InlineData( NativeStaffState.ToTraining, 0 )]
	[InlineData( NativeStaffState.Training, 1500 )]
	[InlineData( NativeStaffState.Training, NativeVisitors.TrainingLength - NativeVisitors.SkillIncrement )]
	public void GardenerResumesOnTheSameTurnAndGraduatesOnlyOnce( NativeStaffState state, int progress )
	{
		var original = new School();
		var live = Build( original );
		var employee = live.Hire( 1, NativeStaffJob.Gardener, new( 10, 20 ) );
		(employee.Ability, employee.Experience, employee.Wage, employee.TrainingBonus) = (11, 40000, 83, 20);
		Assert.True( live.Train( 1, 10 ) );
		uint turn = 0;
		do { live.Tick( ++turn ); }
		while ( turn < 1000 && (turn < 4 || employee.State != state || employee.TrainingProgress != progress) );
		Assert.Equal( (state, progress), (employee.State, employee.TrainingProgress) );

		string json = JsonSerializer.Serialize( live.CaptureStaff( 1 ) );
		var school = new School();
		var copy = Build( school );
		copy.Restore( live.Capture() );
		Assert.Null( copy.CaptureStaff( 37 ) );
		var restored = copy.Hire( 37, NativeStaffJob.Gardener, new( 10, 21 ) );
		restored.Ability = 11;
		copy.RestoreStaff( 37, JsonSerializer.Deserialize<NativeVisitors.StaffSnapshot>( json )! );
		Assert.Empty( school.Graduates );
		Assert.Equal( 11, restored.Ability );
		Assert.Equal( json, JsonSerializer.Serialize( copy.CaptureStaff( 37 ) ) );

		// 0062aa50 grants the ability and experience exactly on the final increment.
		for ( int i = 0; i < 500 && original.Graduates.Count == 0; i++ )
		{
			live.Tick( ++turn );
			copy.Tick( turn );
			Assert.Equal( original.Graduates.Count, school.Graduates.Count );
			Assert.Equal( JsonSerializer.Serialize( live.CaptureStaff( 1 ) ), JsonSerializer.Serialize( copy.CaptureStaff( 37 ) ) );
		}
		Assert.Same( restored, Assert.Single( school.Graduates ) );
		Assert.Equal( (37, 10, 54000, 0, 0), (restored.Id, restored.Ability, restored.Experience, restored.Learning, restored.TrainingProgress) );
		for ( int i = 0; i < 320; i++ ) copy.Tick( ++turn );
		Assert.Single( school.Graduates );
	}

	[Fact]
	public void APatrolCostsOneIncrementOnlyWhileStillOnTheWay()
	{
		var live = Build( new School() );
		var employee = live.Hire( 1, NativeStaffJob.Entertainer, new( 10, 20 ) );
		var condition = StaffCondition.Hire( StaffCandidateTuning.OriginalStandard )!;
		employee.Morale.Condition = condition;
		employee.Experience = 50000;
		int steps = 0;
		float h = 100, e = 100;
		for ( uint turn = 1; turn <= 200; turn++ )
		{
			var before = employee.State;
			live.Tick( turn );
			if ( before == NativeStaffState.Walking && employee.State == NativeStaffState.Walking )
			{
				++steps;
				h = (float)(h - .5 * .05f);
				e = (float)(e - .5 * .1f);
			}
			Assert.Equal( (h, e), (condition.Happiness, condition.Energy) );
			Assert.Equal( 100, employee.Morale.Value );
		}
		Assert.InRange( steps, 1, 199 );
	}

	[Fact]
	public void MechanicKeepsThePayrollValueUntilTheFinalTrainingStep()
	{
		var school = new School();
		var visitors = Build( school );
		var person = visitors.Hire( 1, NativeStaffJob.Mechanic, new( 10, 20 ) );
		var payroll = new StaffMotivation();
		person.Morale = payroll;
		person.Experience = 50000;
		payroll.ApplyMechanicSalary( StaffCandidateTuning.OriginalStandard, 1, person.Experience, 139 );
		Assert.Equal( 80f, person.Motivation );
		Assert.True( visitors.Train( 1, 1 ) );
		visitors.Tick( 1 );
		visitors.CancelTraining( 1 );
		Assert.Equal( 80f, person.Motivation );
		Assert.True( visitors.Train( 1, 1 ) );
		uint turn = 1;
		while ( person.TrainingProgress != NativeVisitors.TrainingLength - NativeVisitors.SkillIncrement && turn < 1000 )
			visitors.Tick( ++turn );
		Assert.Equal( NativeVisitors.TrainingLength - NativeVisitors.SkillIncrement, person.TrainingProgress );
		Assert.Equal( 80f, person.Motivation );
		visitors.Tick( ++turn );
		Assert.Same( person, Assert.Single( school.Graduates ) );
		Assert.Equal( 100f, payroll.Value );
	}

	[Fact]
	public void InvalidTrainingCannotReplaceTheEmployeesExistingRoute()
	{
		var visitors = Build( new School() );
		var person = visitors.Hire( 3, NativeStaffJob.Gardener, new( 10, 20 ) );
		person.Experience = 40000;
		Assert.True( visitors.Train( 3, 10 ) );
		visitors.Tick( 1 );
		var s = visitors.CaptureStaff( 3 )!;
		Assert.Throws<InvalidDataException>( () => visitors.RestoreStaff( 3, s with { Learning = 1 } ) );
		Assert.Throws<InvalidDataException>( () => visitors.RestoreStaff( 3, s with { TrainingProgress = NativeVisitors.TrainingLength } ) );
		Assert.Throws<InvalidDataException>( () => visitors.RestoreStaff( 3, s with { Walker = s.Walker with { Points = [] } } ) );
		Assert.Equal( JsonSerializer.Serialize( s ), JsonSerializer.Serialize( visitors.CaptureStaff( 3 ) ) );
	}
}
