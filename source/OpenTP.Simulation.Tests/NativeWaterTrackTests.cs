using System.Text.Json;
using OpenTP.Simulation.Rides;
using OpenTP.Simulation.World;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class NativeWaterTrackTests
{
	[Fact]
	public void TheOriginalWalkAndGeometryMatchBothTurnDirectionsAtEveryStationRotation()
	{
		using var file = JsonDocument.Parse( File.ReadAllBytes(
			Path.Combine( AppContext.BaseDirectory, "Fixtures", "native-water-track.json" ) ) );
		var data = file.RootElement;
		Assert.Equal( "6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7", data.GetProperty( "sha256" ).GetString() );
		static NativeCell Tile( JsonElement row ) => new( row[0].GetByte(), row[1].GetByte() );
		static void Check( JsonElement row, params int[] values ) =>
			Assert.Equal( row.EnumerateArray().Select( field => field.GetInt32() ).ToArray(), values );
		var anchor = Tile( data.GetProperty( "anchor" ) );
		int closed = 0, broken = 0;
		foreach ( var route in data.GetProperty( "routes" ).EnumerateArray() )
		{
			var platform = NativeKartTrack.Locate( anchor, route.GetProperty( "angle" ).GetInt32() );
			Assert.NotNull( platform );
			Check( route.GetProperty( "arrows" ), platform.Forward.X, platform.Forward.Y,
				platform.Return.X, platform.Return.Y, platform.Direction, platform.Reverse );
			var tiles = route.GetProperty( "tiles" ).EnumerateArray().Select( row =>
				new NativeKartTrack.Cell( Tile( row ), row[2].GetByte() ) ).Reverse().ToArray();
			var result = NativeKartTrack.Trace( platform, -5, tiles );
			if ( route.GetProperty( "complete" ).GetInt32() == 0 )
			{
				Assert.Null( result );
				++broken;
				continue;
			}
			++closed;
			Assert.NotNull( result );
			Check( route.GetProperty( "spawn" ), platform.Spawn.X, platform.Spawn.Y, result.Point90.X, result.Point90.Y );
			var segments = route.GetProperty( "sections" );
			Assert.Equal( segments.GetArrayLength(), result.Sections.Count );
			for ( int i = 0; i < result.Sections.Count; i++ )
			{
				var expected = segments[i];
				var actual = result.Sections[i];
				Assert.Equal( (Tile( expected ), expected[2].GetInt32(), expected[3].GetInt32()),
					(actual.Tile, actual.Type, actual.Direction) );
				Assert.Equal( expected[4].GetArrayLength(), actual.Colliders.Count );
				for ( int j = 0; j < actual.Colliders.Count; j++ )
				{
					var c = actual.Colliders[j];
					Check( expected[4][j], c.Flags, c.Position.X, c.Position.Y, c.RadiusX, c.RadiusY );
				}
			}
			var buoys = route.GetProperty( "buoys" );
			Check( buoys[0], platform.Start.Flags, platform.Start.Position.X, platform.Start.Position.Y );
			Assert.Equal( buoys.GetArrayLength() - 1, result.Buoys.Count );
			for ( int i = 0; i < result.Buoys.Count; i++ )
			{
				var b = result.Buoys[i];
				Check( buoys[i + 1], b.Flags, b.Position.X, b.Position.Y );
			}
			Assert.Equal( result.Buoys[0], result.FirstTarget );
			var ordered = result.Sections.Select( s => s.Tile ).ToArray();
			var resumed = NativeKartTrack.TraceOrdered( platform, -5, ordered );
			Assert.NotNull( resumed );
			Assert.Equal( result.Buoys.ToArray(), resumed.Buoys.ToArray() );
			Assert.Equal( ordered, resumed.Sections.Select( s => s.Tile ).ToArray() );
			Assert.Null( NativeKartTrack.TraceOrdered( platform, -5, ordered[..^1] ) );
			Assert.Null( NativeKartTrack.TraceOrdered( platform, -5, ordered.Reverse().ToArray() ) );
			Assert.Null( NativeKartTrack.TraceOrdered( platform, -6, ordered ) );
			Assert.Null( NativeKartTrack.Trace( platform, -5, tiles.Append( tiles[0] ) ) );
			Assert.Null( NativeKartTrack.Trace( platform, -5, tiles.Select( t =>
				t.Tile == platform.Forward ? t with { Connections = 0x55 } : t ) ) );
		}
		Assert.Equal( (8, 8), (closed, broken) );
	}

	[Fact]
	public void AnInvalidEditorAnchorCannotWrapOntoTheOppositeMapEdge()
	{
		Assert.Null( NativeKartTrack.Locate( new( 1, 17 ), 0 ) );
		Assert.Null( NativeKartTrack.Locate( new( 20, 2 ), 90 ) );
		Assert.Null( NativeKartTrack.Locate( new( 127, 17 ), 180 ) );
		Assert.Null( NativeKartTrack.Locate( new( 45, 126 ), 270 ) );
		Assert.Null( NativeKartTrack.Locate( new( 20, 20 ), 45 ) );
	}
}
