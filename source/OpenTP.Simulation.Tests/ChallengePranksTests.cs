using OpenTP.Simulation.Missions;
using Xunit;

namespace OpenTP.Simulation.Tests;

// See tools/native_challenge_pranks.py. A dispatched guard reports one
// outcome, not a series of offences for each turn spent chasing.
public sealed class ChallengePranksTests
{
	private static ChallengeRun Slot( int type ) => new( new ChallengeRule(
		type, type == 40 ? 20 : 30, 0, 0, 0, type == 40 ? 6000 : 5000, type == 38 ? 1 : 2,
		0, type switch { 40 => 9220, 39 => 4975, _ => 6050 }, 0, true,
		type switch { 40 => 13, 39 => 16, _ => 2 } ) );

	[Theory]
	[InlineData( 38, 0, 50, 49, false )]
	[InlineData( 38, 0, 50, 50, true )]
	[InlineData( 39, 0, 0, 100, false )]
	[InlineData( 39, 1, 100, 0, true )]
	[InlineData( 39, -1, 0, 0, true )]
	[InlineData( 40, 0, 0, 0, true )]
	[InlineData( 40, -1, 0, 100, false )]
	public void TriggerAndMissionGate( int type, int ever, int trigger, int inPark, bool expected )
	{
		bool condition = new ChallengePranks( 0, 0, ever ).Triggered( type, trigger, inPark );
		Assert.Equal( expected, condition );
		var run = Slot( type );
		var board = new ChallengeBoard( [run], 20 );
		int max = run.Rule.MaxDaysTilTrigger, mission = run.Rule.MissionNeededToActivate;
		run.CheckTrigger( 0, mission, true );
		Assert.Null( board.Offer( 0 ) );
		run.CheckTrigger( max, mission, condition );
		Assert.Equal( expected, board.Offer( max ) == run );
		if ( expected ) return;
		run.CheckTrigger( max + 1, mission - 1, true );
		Assert.Null( board.Offer( max + 1 ) );
		run.CheckTrigger( max + 1, mission, false );
		Assert.Same( run, board.Offer( max + 1 ) );
	}

	[Theory]
	[InlineData( 0, true )]
	[InlineData( 0, false )]
	[InlineData( 1, true )]
	[InlineData( 1, false )]
	[InlineData( 2, true )]
	[InlineData( 2, false )]
	public void GuardReportsEitherOutcomeOnce( int generation, bool caught )
	{
		var board = new ChallengeBoard( [Slot( 38 ), Slot( 39 ), Slot( 40 ), Slot( 48 ), Slot( 42 )], 20 );
		var totals = new ChallengePranks();
		foreach ( var run in board.Slots )
		{
			run.CheckTrigger( 100, 16, true );
			Assert.Same( run, new ChallengeBoard( [run], 20 ).Offer( 100 ) );
		}
		totals = totals.Resolve( board, generation, caught );
		Assert.All( board.Slots, s => Assert.Equal( 0, s.Value ) );
		Assert.True( totals.Triggered( 39, 0, 0 ) );
		foreach ( var run in board.Slots ) run.Accept( 100 );
		totals = totals.Resolve( board, generation, caught );
		foreach ( var run in board.Slots ) run.UpdateTimed( 100 * TimeSpan.TicksPerDay );
		totals = totals.Resolve( board, generation, caught );
		Assert.Equal( new[] { 2, generation == 0 ? 0 : 2, generation == 0 ? 2 : 0, 2, 0 },
			board.Slots.Select( s => s.Value ) );
		Assert.All( board.Slots, s => Assert.Equal( 0, s.Value2 ) );
		Assert.Equal( new ChallengePranks( 3, caught ? 0 : 3, 3 ), totals );
		Assert.Equal( new ChallengePranks( 0, 0, 3 ), totals.NextMonth() );
	}

	[Theory]
	[InlineData( 38, 0 )]
	[InlineData( 39, 2 )]
	[InlineData( 40, 0 )]
	public void LossRetryAndLastPartialDay( int type, int generation )
	{
		var run = Slot( type );
		var board = new ChallengeBoard( [run], 20 );
		run.CheckTrigger( 100, 16, true );
		Assert.Same( run, board.Offer( 100 ) );
		var totals = new ChallengePranks();
		for ( int i = 0; i < 2; i++ )
		{
			int today = 100 + i * run.Rule.TargetTime;
			run.Accept( today );
			run.UpdateTimed( today * TimeSpan.TicksPerDay );
			Assert.Equal( 0, run.Value );
			totals = totals.Resolve( board, generation, i == 1 );
			var copy = Slot( type );
			copy.Restore( run.Capture() );
			copy.UpdateTimed( (run.EndDay - 1L) * TimeSpan.TicksPerDay + i * TimeSpan.TicksPerSecond );
			Assert.Equal( i == 0 ? ChallengeState.Offered : ChallengeState.Won, copy.State );
			Assert.Equal( 1, copy.Losses );
			run = copy;
			board = new ChallengeBoard( [run], 20 );
		}
		_ = totals.Resolve( board, generation, true );
		Assert.Equal( 1, run.Value );
	}
}
