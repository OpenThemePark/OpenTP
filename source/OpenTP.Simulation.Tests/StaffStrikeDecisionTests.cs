using OpenTP.Simulation.Missions;
using OpenTP.Simulation.Staff;
using Xunit;
using Reading = OpenTP.Simulation.Staff.StaffStrikeRules.Reading;

namespace OpenTP.Simulation.Tests;

// tools/native_challenge_18.py runs the original manager and board with these inputs.
public sealed class StaffStrikeDecisionTests
{
	private static readonly StaffStrikeRules Rules = new( 12, 3, 20, 30, 30 );

	[Fact]
	public void MonthlyListsFollowTheNativeEntityTypes()
	{
		SimulationStaffRole[] roles = [SimulationStaffRole.Handyman, SimulationStaffRole.Mechanic,
			SimulationStaffRole.Entertainer, SimulationStaffRole.Guard, SimulationStaffRole.Researcher,
			SimulationStaffRole.Gardener];
		for ( int i = 0; i < roles.Length; i++ )
			Assert.Equal( i, (int)StaffStrikeRules.Category( roles[i] ) );
	}

	[Fact]
	public void EachProfessionHasItsOwnIntegerAverages()
	{
		Assert.Equal( 0, Rules.Cause( [new( 0, 0, 0 ), new( 0, 0, 0 )] ) );
		Assert.Equal( 4, Rules.Cause( [new( 21, 100, 100 ), new( 21, 100, 100 ), new( 20, 100, 100 )] ) );
		Assert.Equal( 2, Rules.Cause( [new( 21, 30, 0 ), new( 21, 30, 0 ), new( 21, 30, 0 )] ) );
		Assert.Equal( 3, Rules.Cause( [new( 21, 31, 30 ), new( 21, 31, 30 ), new( 21, 31, 30 )] ) );
		Assert.Equal( 0, Rules.Cause( [new( 22, 100, 100 ), new( 21, 100, 100 ), new( 20, 100, 100 )] ) );
		Assert.Equal( 1, Rules.Cause( [], true ) );
	}

	[Fact]
	public void TheWarningAndActiveMonthsAreIndependent()
	{
		var state = new StaffStrikeMonthlyState();
		var row = state.Categories[0];
		var group = Enumerable.Repeat( new Reading( 20, 100, 100 ), 3 ).ToArray();
		var env = new Month( row, group );
		int turn = 0;
		foreach ( var (day, stage, active) in new[] { (359,0,0), (360,1,0), (390,2,1), (420,2,0), (450,3,1),
			(480,3,0), (510,4,1), (540,4,0), (570,2,1), (600,2,0), (630,0,0) } )
		{
			if ( day == 630 ) Array.Fill( group, new Reading( 100, 100, 100 ) );
			env.Elapsed = day * TimeSpan.TicksPerDay;
			turn++;
			for ( int repeat = 0; repeat < 2; ++repeat )
			{
				StaffStrikeMonthlyCore.ProcessMonthChanged( state, new( 1, 0, 0, 0, 0, 0 ), turn, env );
				Assert.Equal( (stage, active, turn), (row.StageAt00, row.StrikeActiveAt04, row.LastProcessedTurnAt08) );
				Assert.Equal( active != 0, state.AnyActive );
			}
		}
	}

	private sealed class Month( StaffStrikeCategoryState row, Reading[] group ) : IStaffStrikeMonthlyEnvironment
	{
		public long Elapsed;
		public void ConsiderOrAdvanceStrike006330b0( int i ) => Rules.Advance( row, group, Elapsed );
		public void BroadcastStrikeEnded( int categoryIndex, int messageSubtype, int value ) => Assert.Equal( 0, row.StrikeActiveAt04 );
	}

	[Theory]
	[InlineData( 0, 0, ChallengeState.Won )]
	[InlineData( 0, 1, ChallengeState.Offered )]
	[InlineData( 1, 1, ChallengeState.Offered )]
	[InlineData( 1, 0, ChallengeState.Running )]
	public void NoStrikeIsCheckedEvenAtTheDeadline( int wholeDaysLeft, int active, ChallengeState expected )
	{
		var run = new ChallengeRun( new( 41, 90, 31, 0, 0, 4000, 2, 0, 8020, 600, true, 2 ) );
		run.CheckTrigger( 20, 2, true );
		Assert.Equal( 620, run.Capture().OfferDay );
		var board = new ChallengeBoard( [run], 20 );
		Assert.Null( board.Offer( 619 ) );
		Assert.Equal( run, board.Offer( 620 ) );
		run.Accept( 620, 123 );
		run.Value = 1;
		run.UpdateTimed( 650 * TimeSpan.TicksPerDay + 124 * TimeSpan.TicksPerSecond );
		Assert.Equal( ChallengeState.Running, run.State );
		Assert.Equal( 740, run.EndDay );
		run.Value = active;
		run.UpdateTimed( (740 - wholeDaysLeft) * TimeSpan.TicksPerDay + 124 * TimeSpan.TicksPerSecond );
		Assert.Equal( expected, run.State );
	}
}
