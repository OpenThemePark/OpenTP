using System.Text.Json;
using OpenTP.Simulation.Rides;
using OpenTP.Simulation.Staff;
using OpenTP.Simulation.World;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class NativeTrackSaveTests
{
	[Fact]
	public void ArenaOnlySavesKeepTheirPreviousFieldsAndRoundTrip()
	{
		var live = new NativeBumperWorld( new ParkMapRandom( 1 ) );
		var ride = live.Create( -1, 20000, 20000 )!;
		live.Open( ride );
		live.AddVehicle( ride );
		live.Start( ride );
		for ( int i = 0; i < 50; i++ ) live.Tick();
		var json = JsonSerializer.Serialize( live.Capture() );
		foreach ( string field in new[] { "Track", "Age", "Hits", "HitTimer" } )
			Assert.DoesNotContain( $"\"{field}\":", json );
		var copy = new NativeBumperWorld( new ParkMapRandom( 2 ) );
		copy.Restore( JsonSerializer.Deserialize<NativeBumperWorld.Snapshot>( json )! );
		Assert.Equal( json, JsonSerializer.Serialize( copy.Capture() ) );
	}

	[Theory]
	[InlineData( -4 )]
	[InlineData( -5 )]
	public void CorruptSavedTracksCannotPartiallyRepopulatePools( int type )
	{
		var live = new NativeBumperWorld( new ParkMapRandom( 22 ) );
		Assert.Null( live.Create( type, 20000, 20000 ) );
		var station = NativeKartTrack.Locate( new( 20, 20 ), 0 )!;
		NativeCell[] path = [new(20,21), new(22,21), new(24,21), new(26,21), new(26,19), new(26,17),
			new(24,17), new(22,17), new(20,17), new(18,17), new(18,19), new(18,21)];
		var track = NativeKartTrack.TraceOrdered( station, type, path )!;
		var grid = NativeScarabTrack.TraceOrdered( station, path )!.Buoys.Take( NativeScarabTrack.GridSize ).ToArray();
		var limited = new NativeBumperWorld( new ParkMapRandom( 23 ) );
		Assert.True( limited.HasTrackSpace( track ) );
		var start = type == -4 ? grid : null;
		while ( limited.HasTrackSpace( track ) ) Assert.NotNull( limited.CreateTrack( track, start ) );
		var full = JsonSerializer.Serialize( limited.Capture() );
		Assert.Null( limited.CreateTrack( track, start ) );
		Assert.Equal( full, JsonSerializer.Serialize( limited.Capture() ) );
		Assert.Null( live.CreateTrack( track, grid[..^1] ) );
		Assert.Null( live.CreateTrack( track, grid.Reverse().ToArray() ) );
		Assert.Equal( (0, 0), (live.AreaCount, live.BuoyCount) );
		var ride = live.CreateTrack( track, type == -4 ? grid : null )!;
		live.Open( ride );
		Assert.True( live.Board( ride, 31 ) );
		Assert.NotNull( live.AddVehicle( ride ) );
		live.Tick();
		var snapshot = live.Capture();
		var r = Assert.Single( snapshot.Rides );
		var v = Assert.Single( snapshot.Vehicles );
		var save = r.Track!;
		var empty = new NativeBumperWorld( new ParkMapRandom( 77 ) );
		foreach ( var invalid in new[]
		{
			snapshot with { Rides = [r with { Track = null }] },
			snapshot with { Rides = [r with { Track = save with { Path = path[..^1] } }] },
			snapshot with { Rides = [r with { Track = save with { Station = station with { Direction = 1 } } }] },
			snapshot with { Rides = [r with { X = r.X + 1 }] },
			snapshot with { Rides = [r with { Path = r.Path.Reverse().ToArray() }] },
			snapshot with { Vehicles = [v with { Target = 1000 }] },
			snapshot with { Vehicles = [v with { Area = -1 }] },
			snapshot with { Areas = [snapshot.Areas[0] with { Radius = 2 }, .. snapshot.Areas[1..]] },
		} )
		{
			Assert.Throws<InvalidDataException>( () => empty.Restore( invalid ) );
			Assert.Equal( (0, 0, 77u), (empty.AreaCount, empty.BuoyCount, empty.Capture().Random) );
		}
		empty.Restore( snapshot );
		Assert.Equal( JsonSerializer.Serialize( snapshot ), JsonSerializer.Serialize( empty.Capture() ) );
		Assert.NotNull( empty[0]!.Track );
		save.Path[0] = default;
		Assert.Equal( station.First, empty[0]!.Track!.Sections[0].Tile );
	}
}
