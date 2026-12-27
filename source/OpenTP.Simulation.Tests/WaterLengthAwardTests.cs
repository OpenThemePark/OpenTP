using OpenTP.Simulation.Missions;
using Xunit;
using Track = OpenTP.Simulation.Missions.WaterLengthAward.Track;

namespace OpenTP.Simulation.Tests;

/// <summary>Original x86 005b6fa0, 00694530 and 00606d79..7f on synthetic track lists.</summary>
public sealed class WaterLengthAwardTests
{
	// Mixed bends and straight pieces, including all five branches of 00694644.
	private static Track Water( ushort id, int count ) =>
		new( id, 3, 1, 0, 2, Enumerable.Range( 0, count ).Select( i => 8 + i % 7 ).ToArray() );

	[Theory]
	[InlineData( 49, 1, false )]
	[InlineData( 50, 1, true )]
	[InlineData( 51, 2, true )]
	public void CountsEverySectionOnceAndIncludesTheThreshold( int count, int field7C, bool earned )
	{
		var record = WaterLengthAward.Evaluate( [Water( 1, count ) with { Field7C = field7C }] );
		Assert.Equal( new WaterLengthAward( count, 1 ), record );
		Assert.Equal( earned, record.Meets() );
		Assert.Equal( 7, WaterLengthAward.Index );
	}

	[Fact]
	public void SeparateCircuitsDoNotAddUp()
	{
		var record = WaterLengthAward.Evaluate( [Water( 1, 30 ), Water( 2, 39 )] );
		Assert.Equal( new WaterLengthAward( 39, 2 ), record );
		Assert.False( record.Meets() );
		Assert.True( record.Meets( 39 ) );
	}

	[Fact]
	public void KeepsTheFirstHighestRecordInIterationOrder()
	{
		var record = WaterLengthAward.Evaluate( [Water( 1, 40 ), Water( 2, 53 ), Water( 3, 53 ), Water( 4, 49 )] );
		Assert.Equal( new WaterLengthAward( 53, 2 ), record );
	}

	[Fact]
	public void FiltersEntitiesBeforeTakingTheMaximum()
	{
		var record = WaterLengthAward.Evaluate( [
			Water( 1, 51 ) with { EntityType = 4 },
			Water( 2, 52 ) with { Field7C = 0 },
			Water( 3, 53 ) with { Category = 2 },
			Water( 4, 54 ) with { WhichTrackType = 3 }, // Log Mill 1180
			Water( 5, 55 ) with { WhichTrackType = 1 }, // karts
			Water( 6, 49 )
		] );
		Assert.Equal( new WaterLengthAward( 49, 6 ), record );
		Assert.False( record.Meets() );
	}

	[Fact]
	public void AStaleHandleOrEmptyChainStillIdentifiesAnEligibleRide()
	{
		Assert.Equal( new WaterLengthAward( 0, 0 ), WaterLengthAward.Evaluate( [] ) );
		Assert.Equal( new WaterLengthAward( 0, 1 ), WaterLengthAward.Evaluate( [Water( 1, 0 )] ) );
		Assert.Equal( new WaterLengthAward( 0, 1 ),
			WaterLengthAward.Evaluate( [Water( 1, 61 ) with { SectionTypes = null }] ) );
	}
}
