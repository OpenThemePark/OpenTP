using OpenTP.Simulation.Missions;
using Xunit;

namespace OpenTP.Simulation.Tests;

public class ChallengeCoreTests
{
	[Theory]
	[InlineData( 0, 0, false )]
	[InlineData( 6, 1, false )]
	[InlineData( 5, 1, true )]
	[InlineData( 9, 2, true )]
	public void WaterPhotosCountAdmissionsAcrossPreparationAndRestoreOnlyForTheAcceptedRun( int guests, int photos, bool won )
	{
		var rule = new ChallengeRule( 57, 30, 30, 20, 0, 500, 1, 0, 0, 0, true, 0 );
		var run = new ChallengeRun( rule );
		run.CheckTrigger( 1, 17, true );
		new ChallengeBoard( [run], 20 ).Offer( 1 );
		Assert.False( run.RecordPhotoBoarding( false ) );
		run.Accept( 1 );
		if ( guests > 0 ) Assert.True( run.RecordPhotoBoarding( false ) );
		if ( photos > 0 ) Assert.True( run.RecordPhotoBoarding( true ) );
		var restored = new ChallengeRun( rule );
		restored.Restore( run.Capture() );
		restored.Update( 31 );
		for ( int i = 1; i < guests; i++ ) restored.RecordPhotoBoarding( false );
		for ( int i = 1; i < photos; i++ ) restored.RecordPhotoBoarding( true );
		restored.Update( 60 );
		Assert.Equal( (ChallengeState.Running, guests, photos), (restored.State, restored.Value, restored.Value2) );
		restored.Update( 61 );
		Assert.Equal( won ? ChallengeState.Won : ChallengeState.Offered, restored.State );
		Assert.False( restored.RecordPhotoBoarding( true ) );
		if ( !won )
		{
			restored.Accept( 65 );
			Assert.Equal( (0, 0), (restored.Value, restored.Value2) );
		}
	}

	// Challenge 2 (hot dogs, a count) and challenge 3 (visitors kept in the park) of Challenges.sam.
	private static readonly ChallengeRule Sales = new( 2, 60, 0, 30, 0, 5000, 1, 0, 9000, 10, false, 2 );
	private static readonly ChallengeRule Keep = new( 37, 30, 30, 40, 0, 5000, 2, 0, 9100, 0, true, 2 );

	[Theory]
	[InlineData( 100 )]
	[InlineData( 110 )]
	[InlineData( 120 )]
	[InlineData( 144 )]
	public void SafetyReviewKeepsItsDeadlinesAndDoesNotReplayItsReward( int resumeDay )
	{
		var rule = new ChallengeRule( 46, 30, 15, 10, 0, 0, 2, 0, 0, 5, true, 2 );
		var run = new ChallengeRun( rule );
		var board = new ChallengeBoard( [run], 20 );
		run.CheckTrigger( 95, 2, true );
		Assert.Same( run, board.Offer( 100 ) );
		run.Accept( 100 );
		run.Value = 10;
		for ( int i = 100; i <= resumeDay; i++ ) run.Update( i );
		var copy = new ChallengeRun( rule );
		copy.Restore( run.Capture() );
		var loaded = new ChallengeBoard( [copy], 20 );
		loaded.RestoreNextOfferDay( board.NextOfferDay );
		for ( int day = resumeDay + 1; day <= 146; day++ )
		{
			run.Update( day );
			copy.Update( day );
			Assert.Equal( run.Capture(), copy.Capture() );
			Assert.Equal( day >= 145, copy.State == ChallengeState.Won );
			Assert.Null( loaded.Offer( day ) );
		}
		Assert.Throws<InvalidOperationException>( () => copy.Accept( 146 ) );
	}

	[Fact]
	public void FailedInspectionKeepsTheLossAndTheOfferOnReload()
	{
		var rule = new ChallengeRule( 46, 30, 15, 10, 0, 0, 2, 0, 0, 5, true, 2 );
		var run = Running( rule );
		run.Value = 9;
		run.Update( 116 );
		var copy = new ChallengeRun( rule );
		copy.Restore( run.Capture() );
		Assert.Equal( (ChallengeState.Offered, 1), (copy.State, copy.Losses) );
		copy.Accept( 117 );
		Assert.Equal( 132, copy.EndDay );
		Assert.Throws<ArgumentException>( () => copy.Restore( copy.Capture() with { Losses = -1 } ) );
		Assert.Equal( 1, copy.Losses );
	}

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
