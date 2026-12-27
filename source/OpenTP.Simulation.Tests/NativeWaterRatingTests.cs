using OpenTP.Simulation.Rides;
using OpenTP.Simulation.World;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class NativeWaterRatingTests
{
	// Game.exe 00694530 and 005e41d0(0). Science wateride.sam gives
	// level 60 and track type 2. Rides.sam supplies speed 60, duration 3.
	[Theory]
	[InlineData( 60, 3, 47 )]
	[InlineData( 50, 3, 39 )]
	[InlineData( 75, 3, 58 )]
	[InlineData( 60, 4, 58 )]
	[InlineData( 75, 4, 73 )]
	[InlineData( 40, 1, 26 )]
	public void TheRiverUsesTheSameTrackStatisticsAsTheKarts( int speed, int duration, int expected )
	{
		var station = NativeKartTrack.Locate( new NativeCell( 35, 59 ), 0 )!;
		var draft = new KartTrackDraft( station, -5 );
		foreach ( var goal in new NativeCell[] { new( 41, 60 ), new( 41, 64 ), new( 33, 64 ), new( 33, 60 ) } )
			Assert.True( draft.Extend( goal, _ => true ) );
		Assert.NotNull( draft.Circuit );
		Assert.Equal( 12, draft.Circuit.Sections.Count );
		var stats = KartTrackStats.Measure( draft.Circuit.Sections.Select( s => s.Type ).ToArray() );
		Assert.Equal( new KartTrackStats( 4, 3, 0 ), stats );
		Assert.Equal( expected, stats.Excitement( 60, speed, 60, duration, 3 ) );
	}
}
