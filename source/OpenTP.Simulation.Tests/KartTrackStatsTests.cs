using OpenTP.Simulation.Rides;
using Xunit;

namespace OpenTP.Simulation.Tests;

/// <summary>Inc x86 00694530 and 005e41d0(0) on synthetic +0xbc chains, with the values of Arabian 3150.</summary>
public sealed class KartTrackStatsTests
{
	// gokarts.sam sets excitement to 75. rides/Rides.sam supplies speed 60 and duration 3.
	private static int Scarab( KartTrackStats track, int duration = 3, int speed = 60 )
		=> track.Excitement( 75, speed, 60, duration, 3 );

	[Fact]
	public void EmptyOrStaleTrackGetsNoBonus()
	{
		Assert.Equal( 45, Scarab( KartTrackStats.Measure( [] ) ) );
		Assert.Equal( 45, Scarab( KartTrackStats.Measure( null ) ) );
	}

	[Fact]
	public void OnlyBendsEndStraightRunsAndHighFlagsDoNotCount()
	{
		var straight = KartTrackStats.Measure( [9, 10, 11, 12, 13] );
		Assert.Equal( new KartTrackStats( 0, 0, 1 ), straight );
		Assert.Equal( 48, Scarab( straight ) );

		var wrapped = KartTrackStats.Measure( [9, 10, 5, 11, 12, 13] );
		Assert.Equal( new KartTrackStats( 1, 5, 1 ), wrapped );
		Assert.Equal( 55, Scarab( wrapped ) );
		Assert.Equal( wrapped, KartTrackStats.Measure( [0x10009, 0x1000a, 0x10005, 0x1000b, 0x1000c, 0x1000d] ) );
	}

	[Theory]
	[InlineData( 1, 57 )]
	[InlineData( 3, 71 )]
	[InlineData( 5, 85 )]
	public void CountsEachNodeOnceAndKeepsTheLongestRun( int repeats, int expected )
	{
		var track = KartTrackStats.Measure( Enumerable.Range( 0, 7 * repeats ).Select( i => 8 + i % 7 ).ToArray() );
		Assert.Equal( new KartTrackStats( 2 * repeats, 5, repeats ), track );
		Assert.Equal( expected, Scarab( track ) );
	}

	[Theory]
	[InlineData( 14, 0, 3, 73 )]
	[InlineData( 15, 0, 3, 75 )]
	[InlineData( 13, 4, 3, 75 )]
	[InlineData( 4, 6, 4, 73 )]
	[InlineData( 4, 7, 4, 75 )]
	[InlineData( 20, 0, 3, 85 )]
	[InlineData( 21, 0, 3, 85 )]
	public void Challenge27ThresholdAndBonusCap( int bends, int straights, int duration, int expected )
	{
		var track = KartTrackStats.Measure( [.. Enumerable.Repeat( 8, bends ), .. Enumerable.Repeat( 9, straights )] );
		Assert.Equal( expected, Scarab( track, duration ) );
	}

	[Fact]
	public void LevelIsTruncatedBeforeAddingTheBonusAndCappedBeforeScaling()
	{
		var track = KartTrackStats.Measure( Enumerable.Repeat( 8, 15 ).ToArray() );
		Assert.Equal( 0, track.BaseExcitement( 0 ) );
		Assert.Equal( 30, track.BaseExcitement( 1 ) );
		Assert.Equal( 74, track.BaseExcitement( 74 ) );
		Assert.Equal( 75, track.BaseExcitement( 76 ) );
		Assert.Equal( 100, track.BaseExcitement( 150 ) );
		Assert.Equal( 42, Scarab( track, 1, 15 ) );
		Assert.Equal( 85, Scarab( track, 4, 55 ) );
		Assert.Equal( 117, Scarab( track, 4, 95 ) );
	}
}
