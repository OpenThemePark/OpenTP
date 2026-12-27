using OpenTP.Simulation.Advisor;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class IncParkAdvisorTests : IIncAdvisorPark
{
	private static readonly IncAdvisorSettings Settings = new( 10, true, new( 120, 300, 600, 1800, 0, 0 ),
		20, 20, 20, 99, 80, 1, 80, 1 );
	public bool Closed { get; set; } = true;
	public bool HasRideOrSideshow { get; set; } = true;
	public int WaitingAtGate { get; set; }
	private int _thirsty, _hungry;
	private readonly List<int> _spoken = [];
	public int CountOnFootAbove( bool thirst, byte threshold )
	{
		Assert.Equal( 80, threshold );
		return thirst ? _thirsty : _hungry;
	}

	private int? Play( int speech )
	{
		_spoken.Add( speech );
		return 4000;
	}

	[Fact]
	public void WaitingAtTheGateIsAutomaticAndAnOfferNeverEntersThisChannel()
	{
		var advisor = new IncParkAdvisor( Settings, this );
		WaitingAtGate = 1;
		advisor.Advance( 10, 0, true, false, Play ); // 375
		Assert.Empty( _spoken );
		advisor.Advance( 11, 248, true, false, Play ); // 1 (cue 2)
		Assert.Equal( [1], _spoken );
		WaitingAtGate = 0;
		for ( uint i = 12; i < 5000; i++ )
			advisor.Advance( i, i * 248, true, false, Play );
		Assert.Single( _spoken );
	}

	[Fact]
	public void NoRideInAnOpenRestoredParkGivesAdviceButDoesNotReannounceOpening()
	{
		Closed = HasRideOrSideshow = false;
		var advisor = new IncParkAdvisor( Settings, this );
		for ( uint i = 1; i <= 3; i++ ) advisor.Advance( i, i * 248, true, false, Play );
		Assert.Equal( [4], _spoken );
	}

	[Fact]
	public void GateVariantsUseTruncatedTimestampsAndIndependentHistory()
	{
		var advisor = new IncParkAdvisor( Settings, this );
		void Command( bool closed, uint turn )
		{
			Closed = closed;
			advisor.Advance( turn, turn * 248, true, false, Play );
		}
		Command( false, 23 ); // stamp 5
		Command( true, 80 );
		Command( false, 1219 ); // 304 - 5 < 300
		Assert.Equal( [342, 344], _spoken );
		Command( true, 1220 ); // 305 - 20 < 300
		Command( false, 1221 ); // 305 - 5 == 300
		Command( true, 1280 );
		Command( false, 3620 ); // threshold 600, back to first variant
		Assert.Equal( [342, 344, 343, 345, 342], _spoken );
	}

	[Fact]
	public void MutingDropsEventsAndForegroundVoiceDefersPlayback()
	{
		var advisor = new IncParkAdvisor( Settings, this );
		Closed = false;
		advisor.Advance( 10, 1000, false, false, Play );
		advisor.Advance( 11, 1248, true, false, Play );
		Closed = true;
		advisor.Advance( 12, 1496, true, true, Play );
		Assert.Empty( _spoken );
		advisor.Advance( 13, 1744, true, false, Play );
		Assert.Equal( [344], _spoken );
		Closed = false;
		advisor.Advance( 14, 6743, true, false, Play );
		Assert.Single( _spoken );
		advisor.Advance( 15, 6744, true, false, Play );
		Assert.Equal( [344, 342], _spoken );
	}

	[Theory]
	[InlineData( 10, 0, 0 )] // equality fails the initial threshold
	[InlineData( 11, 9, 0 )] // discarded when no longer needed
	[InlineData( 11, 10, 7 )] // equality passes the playback recheck
	public void ThirstIsCheckedBeforeInsertionAndAgainWhenFree( int initial, int now, int expected )
	{
		var advisor = new IncParkAdvisor( Settings, this );
		_thirsty = initial;
		for ( uint i = 1; i <= 40; i++ ) advisor.Advance( i, i * 248, true, true, Play );
		_thirsty = now;
		advisor.Advance( 41, 10168, true, false, Play );
		Assert.Equal( expected, _spoken.SingleOrDefault() );
	}

	[Fact]
	public void HungryVisitorsCanOutrankThirstAndAFailedPlaybackDoesNotAdvanceTheCycle()
	{
		var advisor = new IncParkAdvisor( Settings, this );
		_thirsty = 13;
		_hungry = 14;
		for ( uint i = 1; i < 41; i++ ) advisor.Advance( i, i * 248, true, true, Play );
		advisor.Advance( 41, 10168, true, false, id => { Assert.Equal( 10, id ); return null; } );
		advisor.Advance( 42, 10416, true, false, Play );
		Assert.Equal( [7], _spoken );
		for ( uint i = 43; i <= 331; i++ ) advisor.Advance( i, i * 248, true, false, Play );
		Assert.Equal( [7, 10], _spoken );
	}
}
