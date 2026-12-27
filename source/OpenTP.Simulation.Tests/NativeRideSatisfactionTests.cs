using System.IO;
using System.Text.Json;
using OpenTP.Simulation.Visitors;
using Xunit;
using Day = OpenTP.Simulation.Visitors.NativeRideSatisfaction.Day;

namespace OpenTP.Simulation.Tests;

/// <summary>Game.exe 005e5da0, 0061356e..006136c1, 005df19f..005df4c5 and 005e6d80.</summary>
public class NativeRideSatisfactionTests
{
	// Original x86, PeepInfo thresholds 24/14/5/1. Each raw change is the day's only customer.
	[Theory]
	[InlineData( -5, 0 )]
	[InlineData( 0, 0 )]
	[InlineData( 1, 25 )]
	[InlineData( 4, 25 )]
	[InlineData( 5, 50 )]
	[InlineData( 14, 50 )]
	[InlineData( 15, 75 )]
	[InlineData( 24, 75 )]
	[InlineData( 25, 100 )]
	[InlineData( 100, 100 )]
	public void StrictThresholdsExcludeToday( int change, int score )
	{
		var history = new NativeRideSatisfaction();
		history.Record( change );
		Assert.Equal( 1, history.Capture().Today.Customers );
		Assert.Equal( 0, history.Score );
		history.CloseDay();
		Assert.Equal( score, history.Score );
		Assert.Equal( default( Day ), history.Capture().Today );
	}

	[Fact]
	public void FiveBandsCountEachCustomerOnce()
	{
		var history = new NativeRideSatisfaction();
		foreach ( int change in new[] { 25, 15, 5, 4, 0 } ) history.Record( change );
		history.CloseDay();
		Assert.Equal( new Day( 5, 1, 1, 1, 1 ), Assert.Single( history.Capture().Completed ) );
		Assert.Equal( 50, history.Score );
	}

	// 005e6d80. 33% + twice 33% gives 99. A mean of customer scores would give 75 or 25.
	[Theory]
	[InlineData( 25, 15, 74 )]
	[InlineData( 0, 1, 26 )]
	public void TruncatesPercentagesThenDividesTowardZero( int first, int second, int score )
	{
		var history = new NativeRideSatisfaction();
		history.Record( first );
		history.Record( second );
		history.Record( 5 );
		history.CloseDay();
		Assert.Equal( score, history.Score );
	}

	[Theory]
	[InlineData( 25, 58 )]
	[InlineData( 0, 42 )]
	public void UsesCustomerTotalsAcrossDays( int first, int score )
	{
		var history = new NativeRideSatisfaction();
		history.Record( first );
		history.CloseDay();
		for ( int i = 0; i < 5; i++ ) history.Record( 5 );
		history.CloseDay();
		Assert.Equal( score, history.Score );
	}

	[Fact]
	public void EmptyDaysExpireTheOldestResultOnlyAfterThirtyCompletedDays()
	{
		var history = new NativeRideSatisfaction();
		history.Record( 25 );
		history.CloseDay();
		for ( int i = 0; i < 29; i++ ) history.CloseDay();
		Assert.Equal( 100, history.Score );
		history.CloseDay();
		Assert.Equal( 0, history.Score );
		Assert.True( history.IsEmpty );
	}

	[Fact]
	public void RoundTripPreservesAgeAndUnfinishedDayWithoutAliasing()
	{
		var history = new NativeRideSatisfaction();
		history.Record( 25 );
		history.CloseDay();
		history.Record( 15 );
		history.CloseDay();
		for ( int i = 0; i < 28; i++ ) history.CloseDay();
		history.Record( 0 );
		var saved = JsonSerializer.Deserialize<NativeRideSatisfaction.Snapshot>( JsonSerializer.Serialize( history.Capture() ) )!;
		var restored = new NativeRideSatisfaction();
		restored.Restore( saved );
		saved.Completed[0] = default;
		Assert.Equal( 87, restored.Score );
		Assert.Equal( new Day( 1, 0, 0, 0, 1 ), restored.Capture().Today );
		restored.CloseDay();
		Assert.Equal( 38, restored.Score );
		restored.CloseDay();
		Assert.Equal( 0, restored.Score );
		Assert.False( restored.IsEmpty );
		Assert.Equal( 87, history.Score );
	}

	[Fact]
	public void MissingHistoryDoesNotInventCustomersForOldSaves()
	{
		var history = new NativeRideSatisfaction();
		history.Record( 25 );
		history.CloseDay();
		history.Record( 15 );
		history.Restore( null );
		Assert.Equal( 0, history.Score );
		Assert.True( history.IsEmpty );
		history.CloseDay();
		Assert.True( history.IsEmpty );
	}

	[Fact]
	public void RejectsInconsistentHistoriesBeforeReplacingLiveCounters()
	{
		var history = new NativeRideSatisfaction();
		history.Record( 25 );
		history.CloseDay();
		Assert.Throws<InvalidDataException>( () => history.Restore( new( default, null! ) ) );
		Assert.Throws<InvalidDataException>( () => history.Restore( new( default, new Day[31] ) ) );
		Assert.Throws<InvalidDataException>( () => history.Restore( new( new Day( 1, -1, 0, 0, 0 ), [] ) ) );
		Assert.Throws<InvalidDataException>( () => history.Restore( new( default, [new Day( 1, 1, 0, 1, 0 )] ) ) );
		Assert.Throws<InvalidDataException>( () => history.Restore( new( default, [new Day( 1, int.MaxValue, 1, 0, 0 )] ) ) );
		Assert.Equal( 100, history.Score );
	}
}
