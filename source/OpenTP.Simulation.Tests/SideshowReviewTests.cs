using System;
using OpenTP.Simulation.Missions;
using OpenTP.Simulation.Visitors;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class SideshowReviewTests
{
	[Fact]
	public void LostGamesCountWithoutAHappinessClassification()
	{
		var ratings = new NativeRideSatisfaction();
		ratings.RecordUnrated();
		ratings.Record( 25 );
		Assert.False( ratings.HasCompletedCustomers );
		Assert.Equal( 0, ratings.Score );
		ratings.CloseDay();
		var copy = new NativeRideSatisfaction();
		copy.Restore( ratings.Capture() );
		Assert.True( copy.HasCompletedCustomers );
		Assert.Equal( new NativeRideSatisfaction.Day( 2, 1, 0, 0, 0 ), Assert.Single( copy.Capture().Completed ) );
		for ( int i = 1; i < 30; i++ ) copy.CloseDay();
		Assert.Equal( 75, copy.Score );
		copy.CloseDay();
		Assert.False( copy.HasCompletedCustomers );
		Assert.Equal( 0, copy.Score );
	}

	[Theory]
	[InlineData( 39, 0, ChallengeState.Offered )]
	[InlineData( 40, 0, ChallengeState.Running )]
	[InlineData( 39, 1, ChallengeState.Won )]
	public void ExactDeadlinePrecedesTheEarlyFailureCheck( int value, int offset, ChallengeState expected )
	{
		var rule = new ChallengeRule( 35, 60, 31, 40, 0, 3000, 3, 0, 9050, 0, true, 2 );
		var run = new ChallengeRun( rule );
		run.CheckTrigger( 100, 2, true );
		Assert.Same( run, new ChallengeBoard( [run], 20 ).Offer( 100 ) );
		run.Accept( 100, 1 );
		run.UpdateTimed( 130 * TimeSpan.TicksPerDay + TimeSpan.TicksPerSecond );
		Assert.Equal( ChallengeState.Preparing, run.State );
		run.UpdateTimed( 130 * TimeSpan.TicksPerDay + 2 * TimeSpan.TicksPerSecond );
		Assert.Equal( ChallengeState.Running, run.State );
		var copy = new ChallengeRun( rule );
		copy.Restore( run.Capture(), run.DeadlineSecond );
		copy.Value = value;
		copy.UpdateTimed( 189 * TimeSpan.TicksPerDay + (2 + offset) * TimeSpan.TicksPerSecond );
		Assert.Equal( expected, copy.State );
		Assert.Equal( expected == ChallengeState.Offered ? 1 : 0, copy.Losses );
	}
}
