using OpenTP.Simulation.Missions;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class CoasterChallengeTests
{
	[Fact]
	public void LoopHeadCountsOnceAndTheFirstMaximumSuppliesBothFigures()
	{
		Assert.Equal( 3, ChallengeCoaster.CountLoops( [0, 0x80, 0xC0, 0x40, 0x1C1, 0x40, 0xFF, 0x40] ) );
		ChallengeCoaster first = new( 3180, 3, true, 3, 1 );
		var second = first with { UpgradeLevel = 2 };
		ChallengeCoaster[] ignored = [second with { Ready = false }, second with { TrackType = 1 },
			second with { ObjectId = 4105, Loops = 5 }];
		Assert.Equal( (0, 0), ChallengeCoaster.Measure( 3180, ignored ) );
		Assert.Equal( (5, 1), ChallengeCoaster.Measure( 0, ignored ) );
		Assert.Equal( (3, 0), ChallengeCoaster.Measure( 3180, [.. ignored, first, second] ) );
		Assert.Equal( (3, 1), ChallengeCoaster.Measure( 3180, [second, first] ) );
		Assert.Equal( (4, 0), ChallengeCoaster.Measure( 3180, [second, first with { Loops = 4 }] ) );
	}

	[Theory]
	[InlineData( 2, 2, false )]
	[InlineData( 3, 1, false )]
	[InlineData( 3, 2, true )]
	public void Arabian29RequiresThreeLoopsAndTwoUpgradesOnTheSameRide( int loops, byte level, bool wins )
	{
		var run = new ChallengeRun( new ChallengeRule( 51, 60, 0, 3, 0, 0, 2, 0, 0, 0, false, 0 ) );
		run.CheckTrigger( 1, 17, true );
		Assert.Same( run, new ChallengeBoard( [run], 20 ).Offer( 1 ) );
		run.Accept( 1 );
		run.Update( 1 );
		(run.Value, run.Value2) = ChallengeCoaster.Measure( 3180, [new( 3180, 3, true, loops, level )] );
		run.Update( 2 );
		Assert.Equal( wins ? ChallengeState.Won : ChallengeState.Running, run.State );
		run.Update( 61 );
		Assert.Equal( wins ? ChallengeState.Won : ChallengeState.Offered, run.State );
	}
}
