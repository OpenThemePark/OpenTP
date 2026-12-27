using OpenTP.Simulation.Advisor;
using OpenTP.Simulation.Visitors;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class IncStaffingAdvisorTests : IIncStaffingPark
{
	private static readonly IncAdvisorSettings Settings = IncAdvisorSettings.Read( key => key switch
	{
		"GeneralAdvisor.MinScoreForConsideration" => "10",
		"GeneralAdvisor.UISelectionModeMessageFilter" => "1",
		"MessageGroups[0].MinTimeSameMessage2" => "300",
		"LotsHandyman.FudgeFactor" or "LotsEntertainers.FudgeFactor" => "1",
		"LotsMechanics.FudgeFactor" or "LotsSecurity.FudgeFactor" or "LotsResearchers.FudgeFactor" => "0",
		"LotsHandyman.Score" or "LotsEntertainers.Score" or "LotsMechanics.Score" or
			"LotsSecurity.Score" or "LotsResearchers.Score" => "25",
		_ when key.StartsWith( "Lots", StringComparison.Ordinal ) => null,
		_ => "0"
	} );

	private readonly List<int> _spoken = [];
	private readonly Dictionary<NativeStaffJob, int> _counts = [];
	public bool Closed { get; set; } = true;
	public bool HasRideOrSideshow => RideCount > 0;
	public int WaitingAtGate => 0;
	public int CountOnFootAbove( bool thirst, byte threshold ) => 0;
	public int RideCount { get; set; } = 2;
	public int EmployeeCount( NativeStaffJob job ) => _counts.GetValueOrDefault( job );

	private void Scan( IncParkAdvisor advisor, uint start, uint end, bool busy = false )
	{
		for ( uint turn = start; turn <= end; turn++ )
			advisor.Advance( turn, turn * 248, true, busy, speech => { _spoken.Add( speech ); return 3000; } );
	}

	// tools/native_advisor_staffing_x86.py. At two rides the first positive
	// counts are 4,4,3,3,3. Group zero, two rotating cues per response.
	[Theory]
	[InlineData( 104, NativeStaffJob.Handyman, 4, 124, 302 )]
	[InlineData( 105, NativeStaffJob.Entertainer, 4, 125, 304 )]
	[InlineData( 106, NativeStaffJob.Mechanic, 3, 126, 306 )]
	[InlineData( 107, NativeStaffJob.Guard, 3, 127, 308 )]
	[InlineData( 108, NativeStaffJob.Researcher, 3, 128, 310 )]
	public void StrictRoleLimitAndCycledSpeech( int id, NativeStaffJob job, int threshold, int scan, int cue )
	{
		var rule = Settings.Staffing![id];
		Assert.Equal( job, rule.Job );
		_counts[NativeStaffJob.Gardener] = 50;
		_counts[job] = threshold - 1;
		Assert.Equal( 0, rule.Evaluate( this ) );
		_counts[job]++;
		Assert.Equal( 25, rule.Evaluate( this ) );
		var advisor = new IncParkAdvisor( Settings, this );
		Scan( advisor, 1, (uint)scan - 1 );
		Assert.Empty( _spoken );
		Scan( advisor, (uint)scan, (uint)scan + 1449 );
		Assert.Equal( [cue], _spoken );
		Scan( advisor, (uint)scan + 1450, (uint)scan + 1450 );
		Assert.Equal( [cue, cue + 1], _spoken );
	}

	[Fact]
	public void ANewRideCancelsQueuedAdviceBeforeTheVoiceIsFree()
	{
		Closed = false;
		_counts[NativeStaffJob.Mechanic] = 3;
		var advisor = new IncParkAdvisor( Settings, this );
		Scan( advisor, 1, 200, busy: true );
		RideCount++;
		Scan( advisor, 201, 600 );
		Assert.Empty( _spoken );
	}

	[Fact]
	public void SelectionFilterSuppressesAllFiveCallbacks()
	{
		foreach ( var job in Enum.GetValues<NativeStaffJob>() ) _counts[job] = 10;
		Scan( new IncParkAdvisor( Settings with { SelectionMessages = false }, this ), 1, 580 );
		Assert.Empty( _spoken );
	}

	[Fact]
	public void AGuardBeforeTheFirstRideWarnsEvenWithTheGateClosed()
	{
		RideCount = 0;
		_counts[NativeStaffJob.Guard] = 1;
		var advisor = new IncParkAdvisor( Settings, this );
		Scan( advisor, 1, 127 );
		Assert.Equal( [308], _spoken );
		var state = advisor.Capture( 127 * 248 )!;
		Assert.Equal( 107, Assert.Single( state.Presented ).ResponseId );
		var resumed = new IncParkAdvisor( Settings, this );
		resumed.Restore( state, 0 );
		Scan( resumed, 128, 1577 );
		Assert.Equal( [308, 309], _spoken );
	}
}
