using OpenTP.Simulation.Missions;
using OpenTP.Simulation.Staff;
using Xunit;

namespace OpenTP.Simulation.Tests;

public class StaffChallengeTests
{
	[Theory]
	[InlineData( SimulationStaffRole.Mechanic )]
	[InlineData( SimulationStaffRole.Handyman )]
	[InlineData( SimulationStaffRole.Entertainer )]
	[InlineData( SimulationStaffRole.Researcher )]
	[InlineData( SimulationStaffRole.Guard )]
	[InlineData( SimulationStaffRole.Gardener )]
	public void OneUnhappyEmployeeIsEnough( SimulationStaffRole role )
	{
		var scan = new StaffChallenge();
		Assert.Equal( 100, scan.Minimum );
		scan.Include( SimulationStaffRole.Entertainer, 2, 30 );
		scan.Include( SimulationStaffRole.Guard, 90000, 95 );
		Assert.Equal( 2, scan.EntertainerExperience );
		scan.Include( SimulationStaffRole.Entertainer, 3, 70 );
		scan.Include( role, 0, 29 );
		scan.Include( (SimulationStaffRole)99, 0, 1 );
		Assert.Equal( 29, scan.Minimum );
		Assert.Equal( 3, scan.EntertainerExperience );
	}

	[Theory]
	[InlineData( 29, 86400, ChallengeState.Offered )]
	[InlineData( 30, 86400, ChallengeState.Running )]
	[InlineData( 29, 86399, ChallengeState.Won )]
	[InlineData( 30, 0, ChallengeState.Won )]
	public void LastDayUsesTheOriginalDivision( int score, int remaining, ChallengeState state )
	{
		var run = new ChallengeRun( new ChallengeRule( 25, 30, 10, 30, 0, 5000, 2, 0, 9150, 5, true, 2 ) );
		run.CheckTrigger( 100, 2, true );
		var board = new ChallengeBoard( [run], 20 );
		Assert.Null( board.Offer( 104 ) );
		Assert.Same( run, board.Offer( 105 ) );
		run.Accept( 105, 17 );
		run.UpdateTimed( 115 * TimeSpan.TicksPerDay + 17 * TimeSpan.TicksPerSecond );
		Assert.Equal( ChallengeState.Running, run.State );
		var resumed = new ChallengeRun( run.Rule );
		resumed.Restore( run.Capture(), run.DeadlineSecond );
		resumed.Value = score;
		resumed.UpdateTimed( 145 * TimeSpan.TicksPerDay + (17 - remaining) * TimeSpan.TicksPerSecond );
		Assert.Equal( state, resumed.State );
		Assert.Equal( state == ChallengeState.Offered ? 1 : 0, resumed.Losses );
	}
}
