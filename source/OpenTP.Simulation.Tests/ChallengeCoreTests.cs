using OpenTP.Simulation.Missions;
using Xunit;

namespace OpenTP.Simulation.Tests;

public class ChallengeCoreTests
{
	// Challenge 2 (hot dogs, a count) and challenge 3 (visitors kept in the park) of Challenges.sam.
	private static readonly ChallengeRule Sales = new( 2, 60, 0, 30, 0, 5000, 1, 0, 9000, 10, false, 2 );
	private static readonly ChallengeRule Keep = new( 37, 30, 30, 40, 0, 5000, 2, 0, 9100, 0, true, 2 );

	private static ChallengeRun Running( ChallengeRule rule )
	{
		var run = new ChallengeRun( rule );
		run.CheckTrigger( 1, 2, true );
		new ChallengeBoard( [run], 20 ).Offer( 1 + rule.DaysDelay );
		run.Accept( 100 );
		run.Update( 100 + rule.GracePeriodLimit );
		Assert.Equal( ChallengeState.Running, run.State );
		return run;
	}

	[Fact]
	public void AnOfferWaitsForTheMissionTheTriggerAndTheDelay()
	{
		var run = new ChallengeRun( Sales );
		var board = new ChallengeBoard( [run], 20 );
		run.CheckTrigger( 5, 1, true );
		run.CheckTrigger( 6, 2, false );
		Assert.Null( board.Offer( 100 ) );
		run.CheckTrigger( 100, 2, true );
		Assert.Null( board.Offer( 109 ) );
		Assert.Same( run, board.Offer( 110 ) );

		var late = new ChallengeRun( Sales );
		late.CheckTrigger( 9001, 2, false );
		Assert.Same( late, new ChallengeBoard( [late], 20 ).Offer( 9011 ) );
	}

	[Fact]
	public void TheBoardOffersOneAtATimeAndWaitsBetweenOffers()
	{
		var first = new ChallengeRun( Keep );
		var second = new ChallengeRun( Keep );
		first.CheckTrigger( 1, 2, true );
		second.CheckTrigger( 1, 2, true );
		var board = new ChallengeBoard( [first, second], 20 );
		Assert.Same( first, board.Offer( 1 ) );
		Assert.Null( board.Offer( 20 ) );
		Assert.Same( second, board.Offer( 21 ) );
	}

	[Fact]
	public void ACountIsWonAsSoonAsReachedAndOfferedAgainWhenLost()
	{
		var won = Running( Sales );
		won.Value = 30;
		won.Update( 101 );
		Assert.Equal( ChallengeState.Won, won.State );

		var lost = Running( Sales );
		lost.Value = 29;
		lost.Update( 160 );
		Assert.Equal( ChallengeState.Offered, lost.State );
		Assert.Equal( 1, lost.Losses );
	}

	[Fact]
	public void AKeptConditionFailsAtOnceAndWinsOnlyAtTheEnd()
	{
		var kept = Running( Keep );
		kept.Value = 40;
		kept.Update( 131 );
		Assert.Equal( ChallengeState.Running, kept.State );
		kept.Update( 160 );
		Assert.Equal( ChallengeState.Won, kept.State );

		var broken = Running( Keep );
		broken.Value = 39;
		broken.Update( 131 );
		Assert.Equal( ChallengeState.Offered, broken.State );
	}

	[Fact]
	public void TicketsCannotBeOverspent()
	{
		var tickets = new GoldenTicketAccount();
		tickets.Earn( 2 );
		Assert.False( tickets.TrySpend( 3 ) );
		Assert.True( tickets.TrySpend( 2 ) );
		Assert.Equal( 0, tickets.Balance );
	}
}
