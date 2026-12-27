using OpenTP.Simulation.Missions;
using OpenTP.Simulation.Research;
using OpenTP.Simulation.Visitors;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class ChallengeCleanlinessTests
{
	// Challenges[1] of the original Inc Challenges.sam, Arabian.
	private static readonly ChallengeRule Clean = new( 43, 30, 31, 0, 0, 5000, 3, 0, 8500, 3, true, 2 );

	private static TpiObjectInfo Shop( int id, int category = 1, int goal = 10 ) => new()
	{
		Id = id, ResearchCategory = category, WhichUiType = 1,
		Upgrades = [new() { CostOfResearch = goal }]
	};

	[Fact]
	public void OnlyCompletedShopBasesCountBeforeConstructionAndAfterReload()
	{
		var lab = new ResearchLab { WorkRate = 100 };
		var ice = Shop( 3415 );
		var hidden = Shop( 1 );
		hidden.WhichUiType = 4;
		var linked = Shop( 2 );
		linked.ResearchLinkedWith = 3415;
		var obstacle = Shop( 3700 );
		obstacle.IsObstacle = true;
		var free = Shop( 3200, goal: 0 );
		free.Upgrades = [new(), new() { CostOfResearch = 10 }];
		TpiObjectInfo[] definitions = [ice, ice, hidden, linked, obstacle, free, Shop( 3, 2 ), Shop( 4, 4 ), Shop( 5, 5 )];
		foreach ( int id in new[] { 1, 2, 3700, 3200, 3, 4, 5 } )
		{
			Assert.True( lab.Start( id, 10 ) );
			lab.Tick( 6, 20 );
		}
		Assert.Equal( 0, IncChallengeResearch.CompletedShops( lab, definitions ) );
		Assert.True( lab.Start( ice.Id, 10 ) );
		lab.Tick( 12, 19 );
		Assert.Equal( 0, IncChallengeResearch.CompletedShops( lab, definitions ) );
		lab.Tick( 18, 1 );
		Assert.Equal( 1, IncChallengeResearch.CompletedShops( lab, definitions ) );
		var copy = new ResearchLab();
		copy.Restore( lab.Capture() );
		Assert.Equal( 1, IncChallengeResearch.CompletedShops( copy, definitions ) );
	}

	[Theory]
	[InlineData( 1, 1, true, -1 )]
	[InlineData( 0, 2, true, -1 )]
	[InlineData( 1, 2, true, 4 )]
	[InlineData( 8500, 2, false, -1 )]
	[InlineData( 8501, 2, false, 8504 )]
	public void ActivationAndThreeDayDelay( int day, int mission, bool research, int due )
	{
		var run = new ChallengeRun( Clean );
		var board = new ChallengeBoard( [run], 20 );
		run.CheckTrigger( day, mission, research );
		Assert.Equal( due, run.Capture().OfferDay );
		if ( due < 0 ) return;
		Assert.Null( board.Offer( due - 1 ) );
		Assert.Same( run, board.Offer( due ) );
	}

	// Game.exe outcomes at 005c7930, replayed by tools/native_challenge_1.py.
	[Theory]
	[InlineData( new[] { 7 }, 0L, ChallengeState.Offered )]
	[InlineData( new[] { 2, 3, 7 }, 0L, ChallengeState.Offered )]
	[InlineData( new[] { 1 }, 0L, ChallengeState.Running )]
	[InlineData( new[] { 7, 1, 1, 2, 2, 3, 3 }, 0L, ChallengeState.Running )]
	[InlineData( new[] { 7 }, 1L, ChallengeState.Won )]
	[InlineData( new int[] { }, TimeSpan.TicksPerDay, ChallengeState.Won )]
	public void LastDayTakesPrecedenceOverDirtAfterReload( int[] thoughts, long shift, ChallengeState expected )
	{
		const long day = TimeSpan.TicksPerDay, second = TimeSpan.TicksPerSecond;
		var run = new ChallengeRun( Clean );
		var board = new ChallengeBoard( [run], 20 );
		run.CheckTrigger( 1, 2, true );
		Assert.Same( run, board.Offer( 4 ) );
		run.Accept( 4, 12345 );
		run.Value = 1;
		run.UpdateTimed( 34 * day + 12345 * second );
		Assert.Equal( ChallengeState.Preparing, run.State );
		const long start = 34 * day + 12346 * second;
		run.UpdateTimed( start );
		Assert.Equal( ChallengeState.Running, run.State );
		var copy = new ChallengeRun( Clean );
		copy.Restore( run.Capture(), run.DeadlineSecond );
		Assert.Equal( 12346, copy.DeadlineSecond );
		copy.Value = ChallengeThoughts.Commonest( thoughts ).Contains( NativeThought.Dirty ) ? 1 : 0;
		copy.UpdateTimed( start + 29 * day + shift );
		Assert.Equal( expected, copy.State );
		Assert.Equal( expected == ChallengeState.Offered ? 1 : 0, copy.Losses );
		if ( expected == ChallengeState.Offered )
		{
			copy.Accept( 63, 12346 );
			Assert.Equal( 0, copy.Value );
			Assert.Equal( 1, copy.Losses );
		}
	}
}
