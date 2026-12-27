using System.Text.Json;
using OpenTP.Simulation.Advisor;
using OpenTP.Simulation.Timing;
using OpenTP.Simulation.Visitors;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class IncMechanicAdvisorTests : IIncMechanicAdvicePark
{
	private static readonly IncAdvisorSettings Settings = IncAdvisorSettings.Read( key => key switch
	{
		"GeneralAdvisor.MinScoreForConsideration" => "10",
		"GeneralAdvisor.UISelectionModeMessageFilter" => "1",
		"StaffHireMechanics1.ScorePerWornRide" => "5",
		"StaffHireMechanics1.PoorerStateThan" => "25",
		"StaffHireMechanics2.ScorePerBrokenRide" => "10",
		"StaffHireMechanics3.IdealNumberOfRidesPerMechanic" => "4",
		"StaffHireMechanics3.ScorePerExtraRide" => "10",
		"WaitingTimes.DaysForStaff" => "30",
		_ when key.StartsWith( "StaffHireMechanics", StringComparison.Ordinal ) => null,
		_ => "0"
	} );

	private AdvisorRideCondition[] _rides = [new( 80, true ), new( 5, true ), new( 24.99f, false ),
		new( 25, false ), new( 30, false ), new( 99, false )];
	private int _mechanics;
	public bool Closed { get; set; } = true;
	public bool HasRideOrSideshow => RideCount > 0;
	public int WaitingAtGate => 0;
	public int CountOnFootAbove( bool thirst, byte threshold ) => 0;
	public int RideCount => _rides.Length;
	public int EmployeeCount( NativeStaffJob job ) => job == NativeStaffJob.Mechanic ? _mechanics : 0;
	public IEnumerable<AdvisorRideCondition> RideConditions => _rides;
	public bool MechanicAdviceReady { get; set; } = true;
	public bool HasMechanicCandidate { get; set; } = true;
	public int? DaysSinceHire { get; set; } = 30;

	private IReadOnlyList<int> Scores( bool selection = true ) => Enumerable.Range( 5, 3 )
		.Select( id => Settings.Mechanics!.Value.Score( id, selection, this ) ).ToArray();

	// Game.exe witness and counterexamples in tools/native_advisor_mechanics_x86.py.
	[Fact]
	public void ActiveMechanicInPoolAndSelectionGuard()
	{
		Assert.Equal( [15, 20, 60], Scores() );
		Closed = false;
		Assert.Equal( [15, 20, 60], Scores() );
		Assert.Equal( [0, 20, 0], Scores( false ) );
		_mechanics = 1;
		Assert.Equal( [0, 0, 20], Scores() );
		_mechanics = 2;
		Assert.Equal( [0, 0, 0], Scores() );
		_mechanics = 0;
		HasMechanicCandidate = false;
		Assert.Equal( [0, 0, 0], Scores() );
		HasMechanicCandidate = true;
		MechanicAdviceReady = false;
		Assert.Equal( [0, 0, 0], Scores() );
	}

	[Fact]
	public void ClockFollowsChangesOfFourTurnGroupAcrossTravel()
	{
		var clock = new IncAdvisorClock();
		for ( uint turn = 1; turn < 28800; turn++ ) clock.Advance( turn );
		Assert.Equal( 7199u, clock.FirstHourTime );
		Assert.False( clock.Ready( 120 ) );
		clock.Advance( 28800 );
		Assert.True( clock.Ready( 120 ) );
		Assert.False( clock.Ready( null ) );
		clock.Enter( true, 0, 999 );
		clock.Advance( 1 );
		Assert.Equal( 7201u, clock.FirstHourTime );
		Assert.Equal( 999L, clock.LastStaffHireTicks );
		clock.Enter( true, 222, 0 );
		clock.Advance( 126 );
		clock.Advance( 127 );
		Assert.Equal( 7202u, clock.FirstHourTime );
		clock.Enter( false, uint.MaxValue, 0 );
		clock.Advance( 0 );
		Assert.Equal( 0u, clock.FirstHourTime );
	}

	[Fact]
	public void LastHireTimeUsesParkDaysAndAnyProfession()
	{
		var calendar = new ParkCalendarClock();
		calendar.Reset();
		calendar.Restore( 1000 );
		var clock = new IncAdvisorClock();
		clock.Hired( calendar.ElapsedTicks );
		calendar.Restore( 1691 );
		DaysSinceHire = clock.DaysSinceHire( calendar.ElapsedTicks );
		Assert.Equal( 29, DaysSinceHire );
		Assert.Equal( [15, 20, 0], Scores() );
		calendar.Restore( 1692 );
		DaysSinceHire = clock.DaysSinceHire( calendar.ElapsedTicks );
		Assert.Equal( 30, DaysSinceHire );
		Assert.Equal( [15, 20, 60], Scores() );
		clock.Hired( calendar.ElapsedTicks );
		DaysSinceHire = clock.DaysSinceHire( calendar.ElapsedTicks );
		Assert.Equal( [15, 20, 0], Scores() );
	}

	[Fact]
	public void OptionalClocksRoundTripWithoutInventingLegacyDates()
	{
		var legacy = JsonSerializer.Deserialize<ParkSnapshot>( """{"Turn":50000}""" )!;
		Assert.DoesNotContain( "FirstHourTime", JsonSerializer.Serialize( legacy ) );
		Assert.DoesNotContain( "LastStaffHireTicks", JsonSerializer.Serialize( legacy ) );
		var clock = new IncAdvisorClock();
		clock.Enter( false, legacy.FirstHourTime, legacy.LastStaffHireTicks );
		clock.Advance( legacy.Turn + 1 );
		Assert.False( clock.Ready( 120 ) );
		Assert.Null( clock.DaysSinceHire( 34000000000000 ) );
		var current = new ParkSnapshot { FirstHourTime = 7200, LastStaffHireTicks = 40000000000000 };
		var saved = JsonSerializer.Deserialize<ParkSnapshot>( JsonSerializer.Serialize( current ) )!;
		clock.Enter( false, saved.FirstHourTime, saved.LastStaffHireTicks );
		Assert.True( clock.Ready( 120 ) );
		Assert.Equal( current.LastStaffHireTicks, clock.LastStaffHireTicks );
	}

	[Theory]
	[InlineData( 43, 13 )]
	[InlineData( 44, 16 )]
	[InlineData( 45, 20 )]
	public void ThreeCyclicVoiceVariantsAfterStrictInitialThreshold( int turn, int speech )
	{
		_rides = turn switch
		{
			43 => [new( 24.99f, false ), new( 5, false ), new( 25, false )],
			44 => [new( 80, true ), new( 80, false )],
			_ => [new( 80, false )]
		};
		if ( turn != 45 ) DaysSinceHire = null;
		var advisor = new IncParkAdvisor( Settings, this );
		List<int> spoken = [];
		void Tick( int i ) => advisor.Advance( (uint)i, (uint)i * 248, true, false,
			s => { spoken.Add( s ); return 3000; } );
		for ( int i = 1; i <= turn; i++ ) Tick( i );
		Assert.Empty( spoken );
		_rides = [.. _rides, new( 20, turn == 44 )];
		for ( int i = turn + 1; i < turn + 290; i++ ) Tick( i );
		Assert.Empty( spoken );
		for ( int i = turn + 290; i <= turn + 1160; i++ ) Tick( i );
		Assert.Equal( [speech, speech + 1, speech + 2, speech], spoken );
	}

	[Fact]
	public void ReevaluateAfterOwnerOfVoiceLeaves()
	{
		var advisor = new IncParkAdvisor( Settings, this );
		for ( uint i = 1; i <= 45; i++ ) advisor.Advance( i, i * 248, true, true, _ => throw new InvalidOperationException() );
		HasMechanicCandidate = false;
		for ( uint i = 46; i <= 400; i++ ) advisor.Advance( i, i * 248, true, false, _ => throw new InvalidOperationException() );
		Assert.Null( advisor.Capture( 400 * 248 ) );
	}
}
