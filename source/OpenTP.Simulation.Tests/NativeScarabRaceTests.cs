using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using OpenTP.Simulation.Rides;
using OpenTP.Simulation.Staff;
using Xunit;

namespace OpenTP.Simulation.Tests;

/// <summary>Original instructions via trace_scarab.py. One row after each
/// addition, each time step and the start command. No game assets needed.</summary>
public sealed class NativeScarabRaceTests
{
	[Theory]
	[InlineData( 1, 0, 2130, "d3e835019dacc76bdfdd5ba25aedc0ef68f0c81347f3dfcf6377fa33b8a6f35c" )]
	[InlineData( 4, 40, 2871, "2c9e2d69ea522d2e80b6b12c9f06affc13002e208268dd2084eae0e3a2702c1d" )]
	[InlineData( 1, 0, 2130, "d3e835019dacc76bdfdd5ba25aedc0ef68f0c81347f3dfcf6377fa33b8a6f35c", true )]
	[InlineData( 4, 40, 2871, "2c9e2d69ea522d2e80b6b12c9f06affc13002e208268dd2084eae0e3a2702c1d", true )]
	public void RaceMatchesNativeVehicleStatesAndReturnsEachPassengerOnce( int count, int gap, int lastTick, string sha, bool resume = false )
	{
		var station = NativeKartTrack.Locate( new( 16, 64 ), 0 )!;
		var circuit = NativeScarabTrack.TraceOrdered( station, NativeScarabTrackTests.Rectangle( station ) )!;
		var random = new ParkMapRandom( 22 );
		var world = new NativeBumperWorld( random );
		var ride = world.CreateTrack( circuit.Track, circuit.Buoys.Take( NativeScarabTrack.GridSize ).ToArray() );
		Assert.NotNull( ride );
		world.Open( ride );
		world.SetSpeed( ride, 60 );
		var exits = new List<(int Tick, int Person)>();
		using var trace = IncrementalHash.CreateHash( HashAlgorithmName.SHA256 );
		// Optional local oracle for locating a divergence before the final fingerprint check.
		using var expected = Environment.GetEnvironmentVariable( "OPENTPI_SCARAB_TRACE" ) is string folder
			? new StreamReader( new GZipStream( File.OpenRead( Path.Combine( folder, $"trace{count}.csv.gz" ) ),
				CompressionMode.Decompress ) ) : null;
		void Check( int tick )
		{
			var snapshot = world.Capture();
			var row = new List<long> { tick, snapshot.Random, ride.State, ride.Vehicles, ride.Aboard };
			foreach ( var v in snapshot.Vehicles )
			{
				row.AddRange( [v.Slot, v.Flags & ~0x200000u, v.X, v.Y, v.Vx, v.Vy, v.SavedVx, v.SavedVy,
					v.Speed, v.Steering, v.Heading, v.Travel, v.Spin, v.Jitter, v.TargetX, v.TargetY, v.OffsetX,
					v.OffsetY, v.Target, v.Duration, v.Counter, world.Slots[v.Slot]!.AreaIndex,
					v.Riders.FirstOrDefault()] );
			}
			int person = world.TakeLeaver( ride );
			if ( person != 0 ) exits.Add( (tick, person) );
			row.Add( person );
			string line = string.Join( ",", row.Select( n => n.ToString( CultureInfo.InvariantCulture ) ) );
			if ( expected != null )
			{
				string? native = expected.ReadLine();
				Assert.True( line == native, $"Native [{native}]\nPort   [{line}]" );
			}
			trace.AppendData( Encoding.ASCII.GetBytes( line + "\n" ) );
		}
		for ( int i = 0; i < count; ++i )
		{
			Assert.True( world.Board( ride, 54 + i ) );
			Assert.NotNull( world.AddVehicle( ride ) );
			Check( -1000 - i );
			for ( int t = 0; t < gap; ++t )
			{
				world.Tick();
				Check( -1 - (i * gap + t) );
			}
		}

		ride.Duration = -4; // BUMP 14, value = VAR_DURATION
		world.Start( ride );
		Check( 0 );
		for ( int tick = 1; tick <= lastTick; ++tick )
		{
			if ( resume && (tick == 1 || tick == lastTick / 2 || tick == lastTick - 1) )
			{
				var checkpoint = JsonSerializer.SerializeToUtf8Bytes( world.Capture() );
				var snapshot = JsonSerializer.Deserialize<NativeBumperWorld.Snapshot>( checkpoint )!;
				random = new ParkMapRandom( 999 );
				world = new NativeBumperWorld( random );
				world.Restore( snapshot );
				ride = world[ride.Index]!;
				Assert.NotNull( ride.Track );
				Assert.Equal( station, ride.Track.Platform );
				Assert.Equal( circuit.Track.Sections.Select( s => s.Tile ), ride.Track.Sections.Select( s => s.Tile ) );
			}
			world.Tick();
			Check( tick );
		}
		Assert.Equal( 1, ride.State );
		Assert.Equal( 0, ride.Vehicles );
		Assert.Equal( 0, ride.Aboard );
		Assert.Equal( 0, world.TakeLeaver( ride ) );
		if ( count == 1 )
			Assert.Equal( [(2130, 54)], exits );
		else
			Assert.Equal( [(2340, 55), (2367, 57), (2374, 54), (2871, 56)], exits );
		Assert.Equal( sha, Convert.ToHexString( trace.GetHashAndReset() ).ToLowerInvariant() );
	}
}
