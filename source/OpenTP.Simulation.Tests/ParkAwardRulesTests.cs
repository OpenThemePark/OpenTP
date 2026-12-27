using System;
using OpenTP.Simulation.Missions;
using Xunit;

namespace OpenTP.Simulation.Tests;

public class ParkAwardRulesTests
{
	[Fact]
	public void HygieneUsesPathsQueuesAndAllLitterIncludingRemovedPaths()
	{
		// 005b80d0 counts the union: 1,3,9 plus the litter on type 0.
		var survey = ParkAwardRules.Measure(
			[new( 1 ), new( 3 ), new( 9, true ), new( 0, true ), new( 10 ), new( 4 ), new( 21 )], 0 );
		Assert.Equal( 4, survey.HygieneCells );
		Assert.Equal( 2, survey.LitteredCells );
		Assert.Equal( 50, survey.Hygiene );
		Assert.Equal( 4, survey.CoveredCells );
	}

	[Theory]
	[InlineData( 999, 100, 0, 100, false )]
	[InlineData( 1000, 100, 10, 90, true )]
	[InlineData( 1000, 101, 11, 90, true )]
	[InlineData( 1000, 100, 11, 89, false )]
	[InlineData( 1000, 0, 0, 100, true )]
	public void HygieneTruncatesDirtBeforeSubtractingAndRequiresCoveredArea(
		int covered, int paths, int littered, int expected, bool eligible )
	{
		var survey = new ParkAwardMeasures( covered, 0, paths, littered );
		Assert.Equal( expected, survey.Hygiene );
		Assert.Equal( eligible, survey.EarnsHygiene );
	}

	[Fact]
	public void CoverageFollowsOnlyOneObjectLinkAndCountsEachCellOnce()
	{
		// 0067f890 follows 12/17, then 006856d0 accepts 11/13/16/18/25.
		var survey = ParkAwardRules.Measure(
			[new( 0, ObjectType: 11 ), new( 0, ObjectType: 13 ), new( 0, ObjectType: 16 ),
			 new( 0, ObjectType: 12, LinkedObjectType: 18 ), new( 0, ObjectType: 17, LinkedObjectType: 25 ),
			 new( 9, ObjectType: 11 ), new( 0, ObjectType: 17 ), new( 0, ObjectType: 0, LinkedObjectType: 11 ),
			 new( 0, ObjectType: 12, LinkedObjectType: 17 ), new( 11 )], 0 );
		Assert.Equal( 6, survey.CoveredCells );
	}

	[Fact]
	public void DecorationHasItsOwnInclusiveThresholdAndNoMinimumParkSize()
	{
		var tiles = new ParkAwardTile[20];
		Array.Fill( tiles, new ParkAwardTile( 4 ) );
		var survey = ParkAwardRules.Measure( tiles, 3 );
		Assert.Equal( 15, survey.Decoration );
		Assert.True( survey.EarnsDecoration );
		Assert.False( survey.EarnsHygiene );
		Assert.False( ParkAwardRules.Measure( tiles, 2 ).EarnsDecoration );
		Assert.False( ParkAwardRules.Measure( [], 0 ).EarnsDecoration );
	}

	[Fact]
	public void ArabianRoadSignContributesItsFullRectangleAndOnlyTwoCoveredCells()
	{
		// arabian/features/smrdsgn.wad: Info.Shape '*@*'. Decoration is not
		// clamped. A path through the feature also contributes to hygiene.
		ParkAwardTile empty = default;
		var survey = ParkAwardRules.Measure(
			[empty.WithShape( '*' ), empty.WithShape( '@' ), empty.WithShape( '*' )],
			ParkAwardRules.FeatureArea( 3, 3, 1 ) );
		Assert.Equal( 3, survey.FeatureArea );
		Assert.Equal( 2, survey.CoveredCells );
		Assert.Equal( 1, survey.HygieneCells );
		Assert.Equal( 150, survey.Decoration );
		Assert.Equal( 0, ParkAwardRules.FeatureArea( 4, 3, 1 ) );
		Assert.Equal( 0, ParkAwardRules.FeatureArea( 0, 3, 1 ) );
	}

	[Fact]
	public void ShapeDoorsAndTrackCellsUseTheirDistinctTableValues()
	{
		// 0098df88: queue entrance, exit, composite cells, track and queue.
		ParkAwardTile empty = default;
		var survey = ParkAwardRules.Measure(
			[empty.WithShape( '2' ), empty.WithShape( 'N' ), empty.WithShape( '+' ), empty.WithShape( '#' ),
			 empty.WithShape( '<' ), empty.WithShape( '>' ), empty.WithShape( 'Q' )], 0 );
		Assert.Equal( 4, survey.CoveredCells );
		Assert.Equal( 2, survey.HygieneCells );
	}
}

public class ParkSecurityTests
{
	// Mirrored from tools/native_security_award_x86_oracle.py.
	private static ParkAwardTile[] Square( int size )
	{
		var tiles = new ParkAwardTile[128 * 128];
		for ( int i = 0; i < tiles.Length; i++ )
			if ( i % 128 >= size || i / 128 >= size )
				tiles[i] = new( (byte)((i % 3) switch { 0 => 2, 1 => 7, _ => 30 }) );
		return tiles;
	}

	[Theory]
	[InlineData( 0, 117, 7 )]
	[InlineData( 50000, 165, 10 )]
	[InlineData( 100000, 181, 11 )]
	public void WholeMapIsNoPatrolButGuardStillHasDetectionRange( int experience, int cells, int percent )
	{
		var security = new ParkSecurity();
		security.AddGuard( new( 20, 20 ), experience, (new( 0, 0 ), new( 127, 127 )) );
		var result = security.Measure( Square( 40 ) );
		Assert.Equal( new SecurityCoverage( 1600, 0, cells ), result );
		Assert.Equal( percent, result.EffectPercent );
		Assert.False( result.EarnsSecurity );
	}

	[Fact]
	public void ExperienceTruncatesAtBothFixedPointSteps()
	{
		Assert.Equal( 5, ParkSecurity.DetectionRange( 20000 ) );
		Assert.Equal( 6, ParkSecurity.DetectionRange( 20002 ) );
	}

	[Fact]
	public void TwentyFourDespiteOverAQuarterWhenRoundedTogether()
	{
		var security = new ParkSecurity();
		security.AddGuard( new( 10, 10 ), 0, (new( 0, 0 ), new( 18, 14 )) );
		var result = security.Measure( Square( 40 ) );
		Assert.Equal( new SecurityCoverage( 1600, 285, 117 ), result );
		Assert.Equal( 17, result.PatrolPercent );
		Assert.False( result.EarnsSecurity );
	}

	[Fact]
	public void PatrolsAndEffectsCountOnceEachIncludingOverlap()
	{
		var security = new ParkSecurity();
		for ( int i = 0; i < 2; i++ )
			security.AddGuard( new( 10, 10 ), 0, (new( 0, 0 ), new( 15, 17 )) );
		var result = security.Measure( Square( 40 ) );
		Assert.Equal( new SecurityCoverage( 1600, 288, 117 ), result );
		Assert.True( result.EarnsSecurity );
		security.AddCamera( new( 10, 10 ) );
		Assert.Equal( new SecurityCoverage( 1600, 288, 289 ), security.Measure( Square( 40 ) ) );
	}

	[Fact]
	public void ClippedCameraAndDuplicateSource()
	{
		var security = new ParkSecurity();
		security.AddCamera( new( 0, 0 ) );
		Assert.Equal( new SecurityCoverage( 1600, 0, 81 ), security.Measure( Square( 40 ) ) );
		security = new ParkSecurity();
		security.AddCamera( new( 10, 10 ) );
		security.AddCamera( new( 10, 10 ) );
		Assert.True( security.Measure( Square( 34 ) ).EarnsSecurity );
		Assert.False( security.Measure( Square( 35 ) ).EarnsSecurity );
		Assert.False( security.Measure( Square( 0 ) ).EarnsSecurity );
	}
}
