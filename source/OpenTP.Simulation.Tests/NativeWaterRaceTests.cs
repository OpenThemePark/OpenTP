using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using OpenTP.Simulation.Rides;
using OpenTP.Simulation.Staff;
using OpenTP.Simulation.World;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class NativeWaterRaceTests
{
	private static NativeKartTrack Circuit( int angle, int side )
	{
		var station = NativeKartTrack.Locate( new( 20, 20 ), angle )!;
		(int dx, int dy) = angle switch { 0 => (1, 0), 90 => (0, -1), 180 => (-1, 0), _ => (0, 1) };
		(int X, int Y)[] layout =
			[(0,0), (1,0), (2,0), (3,0), (3,1), (3,2), (2,2), (1,2), (0,2), (-1,2), (-1,1), (-1,0)];
		var path = layout.Select( p => new NativeCell(
			(byte)(station.First.X + 2 * (p.X * dx - p.Y * side * dy)),
			(byte)(station.First.Y + 2 * (p.X * dy + p.Y * side * dx)) ) ).ToArray();
		return NativeKartTrack.TraceOrdered( station, -5, path )!;
	}

	// tools/trace_wateride.py. Hash every vehicle after every tick, including
	// the random stream, the selected wall, all passenger links and BUMP 2.
	[Theory]
	[InlineData( 0, -1, 50, 1, 1, 837, "056b8cbd87d47801d42c8d185da9e4c4bd08ad7ae304b9514db43f89a6e37858" )]
	[InlineData( 0, 1, 50, 1, 1, 830, "79099b2137bcd71c274e1c50284e8b1629a27bef14f756c1e12b7ac2707fa88a" )]
	[InlineData( 90, 1, 60, 1, 1, 591, "faf363ae9b2e26f71c2c460007e79899bf523e24e53e726b427f407b01c5442e" )]
	[InlineData( 180, -1, 75, 1, 1, 539, "4bb38f744d8a1d41795a3f4fc0d38dc55b67cf84ed484dad006962add6af228f" )]
	[InlineData( 270, 1, 60, 1, 1, 573, "2e08abf96960daf8561805020f0e67a6d178e506ba1fd9c153b4be19ce0beb3c" )]
	[InlineData( 0, -1, 50, 4, 50, 986, "0db1c82047cd300404f0dec89bdee89f28b7c90deb1394fef21b7b0d0131cf3a" )]
	public void WaterRingsReproduceNativeMotionAndDisembarkation( int angle, int side, int speed,
		int count, int gap, int lastTick, string expected )
	{
		var world = new NativeBumperWorld( new ParkMapRandom( 22 ) );
		var ride = world.CreateTrack( Circuit( angle, side ) );
		Assert.NotNull( ride );
		world.Open( ride );
		world.SetSpeed( ride, speed );
		Assert.Equal( 2, ride.State );
		var exits = new List<int>();
		using var trace = IncrementalHash.CreateHash( HashAlgorithmName.SHA256 );
		using var rows = Environment.GetEnvironmentVariable( "OPENTPI_WATER_TRACE" ) is string folder
			? File.OpenText( Path.Combine( folder, $"{angle}_{side}_{speed}_{count}_{gap}.csv" ) ) : null;
		for ( int tick = 0; tick <= lastTick; tick++ )
		{
			if ( tick != 0 ) world.Tick();
			if ( tick % gap == 0 && tick / gap < count )
			{
				for ( int j = 0; j < 3; j++ ) Assert.True( world.Board( ride, 67 + 3 * (tick / gap) + j ) );
				Assert.NotNull( world.AddVehicle( ride ) );
			}
			var snapshot = world.Capture();
			if ( tick == 16 || tick == lastTick / 2 || tick == lastTick - 1 )
			{
				string json = JsonSerializer.Serialize( snapshot );
				world = new NativeBumperWorld( new ParkMapRandom( 0 ) );
				world.Restore( JsonSerializer.Deserialize<NativeBumperWorld.Snapshot>( json )! );
				ride = world[ride.Index]!;
				Assert.Equal( json, JsonSerializer.Serialize( world.Capture() ) );
			}
			var row = new List<long> { tick, snapshot.Random, ride.State, ride.Vehicles, ride.Aboard };
			foreach ( var v in snapshot.Vehicles )
			{
				row.AddRange( [v.Slot, v.Flags & ~0x200000u, v.X, v.Y, v.Vx, v.Vy, v.SavedVx, v.SavedVy,
					v.Speed, v.Steering, v.Heading, v.Travel, v.Spin, v.Jitter, v.TargetX, v.TargetY, v.OffsetX,
					v.OffsetY, v.Target, v.Duration, v.Counter, v.Age, world.Slots[v.Slot]!.AreaIndex, v.Hits, v.HitTimer] );
				foreach ( int id in v.Riders ) row.Add( id );
			}
			int person = world.TakeLeaver( ride );
			if ( person != 0 ) exits.Add( person );
			row.Add( person );
			string line = string.Join( ",", row.Select( n => n.ToString( CultureInfo.InvariantCulture ) ) );
			if ( rows != null )
			{
				string? native = rows.ReadLine();
				Assert.True( line == native, $"Native [{native}]\nPort   [{line}]" );
			}
			trace.AppendData( Encoding.ASCII.GetBytes( line + "\n" ) );
		}
		Assert.Equal( Enumerable.Range( 67, 3 * count ), exits );
		Assert.Equal( (2, 0, 0, 0), (ride.State, ride.Vehicles, ride.Aboard, world.TakeLeaver( ride )) );
		Assert.Equal( expected, Convert.ToHexString( trace.GetHashAndReset() ).ToLowerInvariant() );
	}
}
