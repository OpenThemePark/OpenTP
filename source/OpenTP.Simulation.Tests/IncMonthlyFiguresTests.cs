using OpenTP.Simulation.Finance;
using OpenTP.Simulation.Missions;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class IncMonthlyFiguresTests
{
	[Theory]
	[InlineData( 1782, 783, 999 )]
	[InlineData( 1783, 783, 1000 )]
	[InlineData( 0, 0, 0 )]
	[InlineData( 13, 1100, -1087 )]
	[InlineData( int.MaxValue, 4, 2147483643 )]
	[InlineData( int.MaxValue, -1, int.MinValue )]
	public void OneClosedMonth( int income, int costs, int expected )
	{
		var history = new IncMonthlyFigures();
		history.Income( income );
		history.Spend( costs );
		history.Take( 550 );
		Assert.Null( history.Closed );
		history.Close();
		history.Income( 10000 );
		Assert.Equal( 550, history.Closed!.Value.Takings );
		Assert.Equal( expected, history.Closed.Value.Net );
		var restored = new IncMonthlyFigures();
		restored.Restore( history.Current, history.Closed, history.Partial );
		Assert.Equal( history.Closed, restored.Closed );
		restored.Close();
		Assert.Equal( 0, restored.Closed!.Value.Takings );
		Assert.Equal( 10000, restored.Closed.Value.Net );
	}

	[Fact]
	public void IncompleteLegacyMonthIsNeverACandidate()
	{
		var history = new IncMonthlyFigures();
		history.Restore( default, null, true );
		history.Take( 5000 );
		history.Close();
		Assert.Null( history.Closed );
		history.Close();
		Assert.Equal( 0, history.Closed!.Value.Takings );
	}

	[Theory]
	[InlineData( 999, 0, ChallengeState.Offered )]
	[InlineData( 1000, 0, ChallengeState.Running )]
	[InlineData( 999, 1, ChallengeState.Won )]
	public void LastDayTakesPrecedence( int net, int seconds, ChallengeState expected )
	{
		var rule = new ChallengeRule( 34, 62, 31, 1000, 0, 0, 2, 0, 7500, 5, true, 2 );
		var run = new ChallengeRun( rule );
		run.CheckTrigger( 100, 2, true );
		Assert.Same( run, new ChallengeBoard( [run], 20 ).Offer( 105 ) );
		run.Accept( 105, 0 );
		run.UpdateTimed( 135 * System.TimeSpan.TicksPerDay + System.TimeSpan.TicksPerSecond );
		Assert.Equal( ChallengeState.Running, run.State );
		run.Value = net;
		run.UpdateTimed( 196 * System.TimeSpan.TicksPerDay + (1 + seconds) * System.TimeSpan.TicksPerSecond );
		Assert.Equal( expected, run.State );
	}
}
