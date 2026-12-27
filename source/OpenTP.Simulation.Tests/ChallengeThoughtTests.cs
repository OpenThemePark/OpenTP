using OpenTP.Simulation.Missions;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class ChallengeThoughtTests
{
	// Original slots from tools/native_challenge_10.py. The result is not
	// sorted, and first-seen visitor order does not decide the ties.
	[Theory]
	[InlineData( new int[] { }, 31, 31, 31 )]
	[InlineData( new[] { 0, 0, 0, 1 }, 31, 1, 31 )]
	[InlineData( new[] { 4, 3, 2, 1 }, 3, 1, 2 )]
	[InlineData( new[] { 1, 2, 3, 4, 4 }, 4, 1, 2 )]
	[InlineData( new[] { 1, 2, 2, 3, 3, 4, 4 }, 3, 4, 2 )]
	[InlineData( new[] { 30 }, 30, 31, 31 )]
	public void SurveyMatchesOriginalSlots( int[] thoughts, int a, int b, int c ) =>
		Assert.Equal( new[] { a, b, c }, ChallengeThoughts.Commonest( thoughts ) );

	private static ChallengeRun Offered()
	{
		var run = new ChallengeRun( new ChallengeRule( 42, 30, 30, 0, 0, 4000, 2, 0, 8000, 10, true, 2 ) );
		var board = new ChallengeBoard( [run], 20 );
		run.CheckTrigger( 3, 1, true );
		Assert.Null( board.Offer( 13 ) );
		run.CheckTrigger( 14, 2, true );
		Assert.Null( board.Offer( 23 ) );
		Assert.Same( run, board.Offer( 24 ) );
		return run;
	}

	[Theory]
	[InlineData( 0L, 1, ChallengeState.Offered )]
	[InlineData( 0L, 0, ChallengeState.Running )]
	[InlineData( 1L, 1, ChallengeState.Won )]
	[InlineData( 1L, 0, ChallengeState.Won )]
	public void FinalDayPrecedesHungerTestAfterRestore( long extraTicks, int hunger, ChallengeState expected )
	{
		var run = Offered();
		const int seconds = 12345;
		const long start = 24 * TimeSpan.TicksPerDay + seconds * TimeSpan.TicksPerSecond;
		run.Accept( 24, seconds );
		run.Value = 1;
		run.UpdateTimed( start + 29 * TimeSpan.TicksPerDay );
		Assert.Equal( ChallengeState.Preparing, run.State );
		const long running = start + 29 * TimeSpan.TicksPerDay + TimeSpan.TicksPerSecond;
		run.UpdateTimed( running );
		Assert.Equal( ChallengeState.Running, run.State );
		var copy = new ChallengeRun( run.Rule );
		copy.Restore( run.Capture(), run.DeadlineSecond );
		copy.Value = hunger;
		copy.UpdateTimed( running + 29 * TimeSpan.TicksPerDay + extraTicks );
		Assert.Equal( expected, copy.State );
		Assert.Equal( expected == ChallengeState.Offered ? 1 : 0, copy.Losses );
	}
}
