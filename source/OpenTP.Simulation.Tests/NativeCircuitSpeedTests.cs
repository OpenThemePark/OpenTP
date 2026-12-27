using OpenTP.Simulation.FlyingRides;
using OpenTP.Simulation.Rides;
using OpenTP.Simulation.Staff;
using OpenTP.Simulation.World;
using Xunit;

namespace OpenTP.Simulation.Tests;

/// <summary>trace_circuit_speed.py enters the original dialog arm 0057fee0
/// with a live vehicle. Neither circuit script uses the TURBO opcode.</summary>
public sealed class NativeCircuitSpeedTests
{
	[Theory]
	[InlineData( -4, 3, 3, 56893, 203040 )]
	[InlineData( -4, 8, 8, 56822, 203075 )]
	[InlineData( -5, 3, 3, 67723, 67584 )]
	[InlineData( -5, 8, 8, 67723, 67584 )]
	public void SpeedReachesTheMovingVehicleAfterTheMatchingScriptSlice( int type, uint serial, int due, int x, int y )
	{
		var (world, ride, vehicle) = RunningCircuit( type );

		// Isolate the native speed publisher. Context +8 selects the phase,
		// +ac locates the ride, +c0 is the user setting awaiting publication.
		const uint script = 0x200100, entity = 0x220100;
		uint handle = type == -4 ? 0xfffffc00u : 0xfffffb00u;
		var memory = new FlyingRideScriptTickMemory( new byte[0xc00000] );
		memory.Write32( 0xb8c5b8, 1 );
		memory.Write32( 0xb8c5c8, script );
		memory.Write32( script + 8, serial );
		memory.Write16( script + 0xac, 7 );
		memory.Write16( script + 0xc0, 75 );
		memory.Write32( 0xaa18b0 + 7 * 20, entity );
		memory.Write32( entity + 0x30, handle );
		var before = type == -4 ? (60, 24, 954, 27, 900) : (60, 7, 988, 11, 980);
		var after = type == -4 ? (75, 26, 953, 30, 900) : (75, 7, 992, 12, 980);
		var applied = new List<int>();
		for ( int t = 1; t <= 17; t++ )
		{
			world.Tick();
			var moving = (vehicle.X, vehicle.Y, vehicle.Duration);
			FlyingRideScriptTickCore.Tick( memory, (address, args) =>
			{
				Assert.Equal( 0x694370u, address );
				Assert.Equal( new uint[] { handle, 75 }, args );
				world.SetSpeed( ride, (int)args[1] );
				applied.Add( t );
			} );
			Assert.Equal( t < due ? before : after,
				(ride.SpeedPercent, ride.Acceleration, ride.Friction, ride.Turn, ride.Bounce) );
			Assert.Equal( moving, (vehicle.X, vehicle.Y, vehicle.Duration) );
		}
		Assert.Equal( new[] { due, due + 8 }, applied );
		Assert.Equal( (x, y), (vehicle.X, vehicle.Y) );
		Assert.Equal( [54], vehicle.Riders );
	}

	[Theory]
	[InlineData( -4 )]
	[InlineData( -5 )]
	public void RepeatedOpenDuringBreakdownPreservesTheRaceAndAllRiders( int type )
	{
		var (world, ride, _) = RunningCircuit( type );
		for ( int i = 0; i < 400; ++i ) world.Tick();
		var running = System.Text.Json.JsonSerializer.Serialize( world.Capture() );
		world.Open( ride ); // BUMP 7 before BUMP 8(1), without a fresh BUMP 3 after repair.
		Assert.Equal( running, System.Text.Json.JsonSerializer.Serialize( world.Capture() ) );
		ride.Condition = 2;
		for ( int i = 0; i < 80; ++i ) world.Tick();
		world.Open( ride );
		var resumed = new NativeBumperWorld( new ParkMapRandom( 1 ) );
		resumed.Restore( world.Capture() );
		var repaired = resumed[ride.Index]!;
		Assert.Equal( (2, 1, 2), (repaired.State, repaired.Aboard, repaired.Condition) );
		repaired.Condition = 0;
		for ( int i = 0; i < 8000 && repaired.Aboard > 0; ++i ) resumed.Tick();
		Assert.Equal( 0, repaired.Aboard );
		Assert.Equal( 54, resumed.TakeLeaver( repaired ) );
		Assert.Equal( 0, resumed.TakeLeaver( repaired ) );
	}

	private static (NativeBumperWorld, NativeBumperWorld.Ride, NativeBumperWorld.Vehicle) RunningCircuit( int type )
	{
		var world = new NativeBumperWorld( new ParkMapRandom( 22 ) );
		NativeBumperWorld.Ride? ride;
		if ( type == -4 )
		{
			var platform = NativeKartTrack.Locate( new( 16, 64 ), 0 )!;
			var scarab = NativeScarabTrack.TraceOrdered( platform, NativeScarabTrackTests.Rectangle( platform ) )!;
			ride = world.CreateTrack( scarab.Track, scarab.Buoys.Take( NativeScarabTrack.GridSize ).ToArray() );
		}
		else
		{
			var platform = NativeKartTrack.Locate( new( 20, 20 ), 0 )!;
			NativeCell[] route =
			[
				new( 20, 21 ), new( 22, 21 ), new( 24, 21 ), new( 26, 21 ),
				new( 26, 19 ), new( 26, 17 ), new( 24, 17 ), new( 22, 17 ),
				new( 20, 17 ), new( 18, 17 ), new( 18, 19 ), new( 18, 21 )
			];
			ride = world.CreateTrack( NativeKartTrack.TraceOrdered( platform, -5, route )! );
		}
		Assert.NotNull( ride );
		world.Open( ride );
		world.SetSpeed( ride, 60 );
		Assert.True( world.Board( ride, 54 ) );
		var vehicle = world.AddVehicle( ride )!;
		if ( type == -4 )
		{
			ride.Duration = -4;
			world.Start( ride );
		}

		return (world, ride, vehicle);
	}
}
