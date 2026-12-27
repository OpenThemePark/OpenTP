using OpenTP.Simulation.Rides;
using OpenTP.Simulation.Staff;
using OpenTP.Simulation.World;
using Xunit;
using Point = OpenTP.Simulation.Rides.NativeKartTrack.Point;

namespace OpenTP.Simulation.Tests;

/// <summary>tools/native_scarab_x86_oracle.py drives 0066a9e0, 0069c030,
/// 00694530, 005e41d0 and a race on this synthetic route.</summary>
public sealed class NativeScarabTrackTests
{
	internal static NativeCell[] Rectangle( NativeKartTrack.Station station )
	{
		var path = new List<NativeCell>();
		void Add( int x, int y )
		{
			var (dx, dy) = station.Rotation switch
			{
				0 => (x, y), 90 => (y, -x), 180 => (-x, -y), _ => (-y, x)
			};
			path.Add( new( (byte)(station.First.X + dx), (byte)(station.First.Y + dy) ) );
		}
		for ( int i = 0; i <= 10; i += 2 ) Add( i, 0 );
		for ( int i = 2; i < 12; i += 2 ) Add( 10, i );
		for ( int i = 10; i >= -6; i -= 2 ) Add( i, 12 );
		for ( int i = 10; i >= 0; i -= 2 ) Add( -6, i );
		Add( -4, 0 );
		Add( -2, 0 );
		return path.ToArray();
	}

	[Fact]
	public void TheClosedTrackCountsBothStationSectionsButSkipsTheirBuoys()
	{
		var station = NativeKartTrack.Locate( new( 16, 64 ), 0 )!;
		Assert.Equal( new NativeCell( 20, 65 ), station.Forward );
		Assert.Equal( new NativeCell( 14, 65 ), station.Return );
		var path = Rectangle( station );
		var ride = NativeScarabTrack.TraceOrdered( station, path );
		Assert.NotNull( ride );
		var sections = ride.Track.Sections;
		Assert.Equal( 28, sections.Count );
		Assert.Equal( path, sections.Select( s => s.Tile ) );
		Assert.Equal( new[] { 0x10009, 0x10009, 9, 9, 9, 7, 10, 10, 10, 10, 10, 6, 9, 9, 9, 9, 9, 9, 9,
			5, 10, 10, 10, 10, 10, 8, 9, 9 }, sections.Select( s => s.Type ) );
		Assert.Equal( 32, sections.Sum( s => s.Colliders.Count ) );
		Assert.Equal( new NativeKartTrack.Collider( 0x3f, new( 52224, 202752 ), 3104, 1148 ),
			Assert.Single( sections[0].Colliders ) );
		Assert.Equal( new NativeKartTrack.Collider( 0x3f, new( 82944, 208896 ), 1148, 3104 ),
			Assert.Single( sections[6].Colliders ) );
		Assert.Equal( new NativeKartTrack.Collider( 0x55, new( 79872, 205824 ), 1924, 1924 ), sections[5].Colliders[0] );
		Assert.Equal( new NativeKartTrack.Collider( 0x15, new( 79872, 205824 ), 4220, 4220 ), sections[5].Colliders[1] );
		Assert.Equal( 35, ride.Buoys.Count );
		Assert.Equal( new Point( 55296, 202752 ), station.Spawn );
		Assert.Equal( station.Spawn, ride.Track.Point90 );
		Assert.Equal( new NativeKartTrack.Buoy( 5, new( 52224, 202752 ) ), ride.Buoys[8] );
		Assert.Equal( new NativeKartTrack.Buoy( 1, new( 64512, 202752 ) ), ride.FirstTarget );
		Assert.Equal( ride.Buoys[9], ride.FirstTarget );
		Assert.Equal( new Point( 82044, 203652 ), ride.Buoys[12].Position );
		Assert.Equal( new Point( 82044, 238716 ), ride.Buoys[18].Position );
		Assert.Equal( new Point( 34692, 238716 ), ride.Buoys[26].Position );
		Assert.Equal( new Point( 34692, 203652 ), ride.Buoys[32].Position );
		Assert.Equal( new KartTrackStats( 4, 7, 0 ), ride.Statistics );
		Assert.Equal( 60, ride.Statistics.Excitement( 75, 60, 60, 3, 3 ) );
		Assert.Equal( 75, ride.Statistics.Excitement( 75, 60, 60, 4, 3 ) );
		Assert.Equal( 75, ride.Statistics.Excitement( 75, 75, 60, 3, 3 ) );
	}

	[Theory]
	[InlineData( 0, 6144, 1024, -1024, -1024, -3072, 0 )]
	[InlineData( 90, 1024, -6144, -1024, 1024, 0, 3072 )]
	[InlineData( 180, -6144, -1024, 1024, 1024, 3072, 0 )]
	[InlineData( 270, 1024, 6144, -1024, -1024, 0, -3072 )]
	public void EightGridPositionsBeforeTheStartMark( int angle, int fx, int fy, int lx, int ly, int sx, int sy )
	{
		var station = NativeKartTrack.Locate( new( 60, 60 ), angle )!;
		var ride = NativeScarabTrack.TraceOrdered( station, Rectangle( station ) );
		Assert.NotNull( ride );
		Point At( int x, int y ) => new( station.Spawn.X + x, station.Spawn.Y + y );
		Assert.All( ride.Buoys.Take( 8 ), b => Assert.Equal( 3, b.Flags ) );
		Assert.Equal( At( fx, fy ), ride.Buoys[0].Position );
		Assert.Equal( At( lx, ly ), ride.Buoys[7].Position );
		Assert.Equal( At( sx, sy ), ride.Buoys[8].Position );
		Assert.Equal( 8, ride.Buoys.Take( 8 ).Distinct().Count() );
	}

	[Fact]
	public void BrokenOrRepeatedSectionsCannotBeUsedAsACompleteRoute()
	{
		var station = NativeKartTrack.Locate( new( 16, 64 ), 0 )!;
		var path = Rectangle( station );
		Assert.Null( NativeScarabTrack.TraceOrdered( station, path[..^1] ) );
		Assert.Null( NativeScarabTrack.TraceOrdered( station, path.Where( (_, i ) => i != 5 ).ToArray() ) );
		Assert.Null( NativeScarabTrack.TraceOrdered( station, [.. path, path[0]] ) );
		Assert.Null( NativeScarabTrack.TraceOrdered( station, [station.First, station.Second] ) );
	}

	[Theory]
	[InlineData( 0 )]
	[InlineData( 40 )]
	public void TheFourKartsSetOffInPoolOrderWithOneDrawEach( int ticksBetweenAdditions )
	{
		// 0069a3f0 calls 0069a710 and then adds flag 0x4000000. In the slow
		// case the native motion has already brought each of them to the grid.
		var random = new ParkMapRandom( 22 );
		int[] offsets = [0, 2, 0, 4], waits = [-7, -7, -7, -9];
		for ( int i = 0; i < 4; ++i )
		{
			uint lead = i == 0 ? 0x400000u : 0;
			var newKart = new NativeScarabGoal( lead | 0x104001u, -1, 0, -3, 0 );
			var waiting = newKart.WaitAt( i );
			Assert.Equal( new NativeScarabGoal( lead | 0x14049u, i, 0, -3, 0 ), waiting );
			var vehicle = ticksBetweenAdditions == 0
				? waiting with { Flags = waiting.Flags | 0x4000000 }
				: new NativeScarabGoal( lead | 0x4084049u, 9, 0, -3, waits[i] );
			var started = vehicle.Start( -4, 9, 35, 24, random );
			Assert.Equal( new NativeScarabGoal( lead | 0x4014009u, ticksBetweenAdditions == 0 ? i : 9,
				offsets[i], -4, 0 ), started );
		}
		Assert.Equal( 4139843071u, random.State );
	}

	[Theory]
	[InlineData( -1, 9 )]
	[InlineData( 0, 0 )]
	[InlineData( 34, 34 )]
	[InlineData( 35, 9 )]
	public void OnlyOutOfRangeTargetsResetToTheFirstSection( int target, int expected )
	{
		var random = new ParkMapRandom( 22 );
		var goal = new NativeScarabGoal( 1, target, 4, -2, 9 ).Retarget( 9, 35, 8, random );
		Assert.Equal( new NativeScarabGoal( 0x10009, expected, 0, -2, 0 ), goal );
		Assert.Equal( 3286889709u, random.State );
	}
}
