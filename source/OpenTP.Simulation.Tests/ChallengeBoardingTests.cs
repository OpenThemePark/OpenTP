using OpenTP.Simulation.Missions;
using System.Text.Json;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class ChallengeBoardingTests
{
	// Inc Science 22. 0061a867 and 005c3f9f were replayed against
	// Game.exe with an intervening admission to 1160, see native_science_challenge_22.py.
	private static readonly ChallengeRule Flight = new( 17, 30, 0, 25, 0, 500, 1, 0, 0, 0, false, 0 );

	[Theory]
	[InlineData( 24, 30, ChallengeState.Offered )]
	[InlineData( 25, 29, ChallengeState.Won )]
	[InlineData( 25, 30, ChallengeState.Won )]
	[InlineData( 26, 29, ChallengeState.Won )]
	public void HighFlyerCountsEachAdmissionOnceAcrossRestore( int total, int elapsed, ChallengeState expected )
	{
		var run = new ChallengeRun( Flight );
		Assert.False( run.RecordBoarding( false ) );
		run.CheckTrigger( 100, 17, true );
		Assert.Same( run, new ChallengeBoard( [run], 20 ).Offer( 100 ) );
		Assert.False( run.RecordBoarding( false ) );
		run.Accept( 100 );
		Assert.True( run.RecordBoarding( false ) );
		run.Update( 100 );
		for ( int i = 1; i < 24; i++ ) Assert.True( run.RecordBoarding( false ) );
		run.Update( 128 );
		Assert.Equal( (ChallengeState.Running, 24), (run.State, run.Value) );
		var saved = JsonSerializer.Serialize( run.Capture() );
		var copy = new ChallengeRun( Flight );
		copy.Restore( JsonSerializer.Deserialize<ChallengeRun.Snapshot>( saved ) );
		Assert.False( copy.RecordBoarding( true ) );
		for ( int i = 24; i < total; i++ ) Assert.True( copy.RecordBoarding( false ) );
		copy.Update( 100 + elapsed );
		Assert.Equal( (expected, total, 0), (copy.State, copy.Value, copy.Value2) );
		Assert.False( copy.RecordBoarding( false ) );
		if ( expected == ChallengeState.Offered )
		{
			copy.Accept( 131 );
			Assert.Equal( 0, copy.Value );
		}
	}

	[Fact]
	public void BoothStillCountsBothEventsAndOtherChallengesIgnoreThem()
	{
		foreach ( int type in new[] { 57, 48, 52, 58 } )
		{
			var run = new ChallengeRun( Flight with { Type = type } );
			run.CheckTrigger( 100, 17, true );
			new ChallengeBoard( [run], 20 ).Offer( 100 );
			run.Accept( 100 );
			Assert.Equal( type == 57, run.RecordBoarding( false ) );
			Assert.Equal( type == 57, run.RecordBoarding( true ) );
			Assert.Equal( type == 57 ? (1, 1) : (0, 0), (run.Value, run.Value2) );
		}
	}
}
