using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using OpenTP.Simulation.Rides;
using OpenTP.Simulation.FlyingRides;
using OpenTP.Simulation.Staff;
using Xunit;

namespace OpenTP.Simulation.Tests;

/// <summary>Parity with Game.exe on the corpus of tools/native_bumper_x86_oracle.py.</summary>
public class NativeBumperWorldTests
{
	[Theory]
	[InlineData( 0, 8 )]
	[InlineData( 3, 3 )]
	[InlineData( 5, 5 )]
	public void ScorpionsRetunesLiveVehiclesWithoutRestartingTheArena( uint scriptId, int firstTick )
	{
		// 00669aa0 and 00694be0 place Arabian 3140. Captured controller
		// fields +1c..+2c after 006a6e44 calls 00694370 during a ride.
		var world = new NativeBumperWorld( new ParkMapRandom( 1 ) );
		var ride = world.Create( -15, 84 * 0xc00, 68 * 0xc00 )!;
		Assert.Equal( (261120, 210944), (ride.X, ride.Y) );
		world.Open( ride );
		world.SetSpeed( ride, 60 );
		var vehicle = world.AddVehicle( ride )!;
		world.Start( ride );
		Assert.Equal( (60, 13, 976, 9, 1060), (ride.SpeedPercent, ride.Acceleration, ride.Friction, ride.Turn, ride.Bounce) );
		// 006a5087 before 006a508c. A Scorpions context has no TURBO.
		// The phase uses +8 (RSE serial), independent of entity and arena.
		var memory = new FlyingRideScriptTickMemory( new byte[0xc00000] );
		const uint script = 0x200100, entity = 0x220100;
		memory.Write32( 0xb8c5b8, 1 );
		memory.Write32( 0xb8c5c8, script );
		memory.Write32( script + 8, scriptId );
		memory.Write16( script + 0xac, 7 );
		memory.Write16( script + 0xc0, 75 );
		memory.Write32( 0xaa18b0 + 7 * 20, entity );
		memory.Write32( entity + 0x30, 0xfffff101 );
		var applied = new List<int>();
		for ( int t = 1; t <= 17; t++ )
		{
			world.Tick();
			var moving = (vehicle.X, vehicle.Y, vehicle.Duration);
			FlyingRideScriptTickCore.Tick( memory, (address, args) =>
			{
				Assert.Equal( 0x694370u, address );
				Assert.Equal( new uint[] { 0xfffff101, 75 }, args );
				world.SetSpeed( ride, (int)args[1] );
				applied.Add( t );
			} );
			Assert.Equal( t < firstTick ? 60 : 75, ride.SpeedPercent );
			Assert.Equal( moving, (vehicle.X, vehicle.Y, vehicle.Duration) );
		}
		Assert.Equal( new[] { firstTick, firstTick + 8 }, applied );
		Assert.Equal( (75, 14, 985, 10, 1075), (ride.SpeedPercent, ride.Acceleration, ride.Friction, ride.Turn, ride.Bounce) );
		Assert.Equal( (2, 1), (ride.State, ride.Vehicles) );
		var saved = Restart( world )[ride.Index]!;
		Assert.Equal( (2, 75, 14, 985, 10, 1075), (saved.State, saved.SpeedPercent, saved.Acceleration, saved.Friction, saved.Turn, saved.Bounce) );
	}

	[Fact]
	public void FantasyBugsRetainTheirOwnAreaAndBuoysAcrossSaves()
	{
		// tools/native_world_bbugs.py, tp.exe 005458f9..00545efe.
		var world = new NativeBumperWorld( new ParkMapRandom( 1 ) );
		var ride = world.CreateFantasyBugs( 20 * 3072, 25 * 3072 )!;
		Assert.Equal( (62976, 78336, 150, 896), (ride.X, ride.Y, ride.Duration, ride.VehicleRadius) );
		var other = world.Create( -6, 40 * 3072, 25 * 3072 )!;
		Assert.Null( world.Create( -11, 0, 0 ) );
		var snapshot = world.Capture();
		Assert.Equal( 4352, snapshot.Areas.Single( a => a.Ride == ride.Index ).Radius );
		Assert.Equal( 5632, snapshot.Areas.Single( a => a.Ride == other.Index ).Radius );
		var route = snapshot.Rides.Single( r => r.Index == ride.Index ).Path;
		Assert.Equal( new[] { (0, 2816), (1991, 1991), (2815, 0), (1990, -1990),
			(0, -2813), (-1988, -1988), (-2811, 0), (-1987, 1987) },
			route.Select( p => (p.X - ride.X, p.Y - ride.Y) ).ToArray() );
		world.Open( ride );
		world.SetSpeed( ride, 60 );
		Assert.NotNull( world.AddVehicle( ride ) );
		world.Start( ride );
		for ( int i = 0; i < 20; i++ ) world.Tick();
		var copy = Restart( world );
		for ( int i = 0; i < 150; i++ )
		{
			world.Tick();
			copy.Tick();
		}
		Assert.Equal( JsonSerializer.Serialize( world.Capture() ), JsonSerializer.Serialize( copy.Capture() ) );
	}

	[Fact]
	public void ArenaVehiclesMoveAsTheOriginalTickForTick()
	{
		// OPENTP_BUMPER_CORPUS points at another corpus, for fuzzing.
		var other = Environment.GetEnvironmentVariable( "OPENTP_BUMPER_CORPUS" );
		ReplayCorpus( !string.IsNullOrEmpty( other ) ? other :
			Path.Combine( AppContext.BaseDirectory, "Fixtures", "native-bumper.json" ) );
	}

	[Fact]
	public void VictorianLakeCrossesCirclesAndReturnsEachRiderOnce()
		=> ReplayCorpus( Path.Combine( AppContext.BaseDirectory, "Fixtures", "native-bumper-11.json" ) );

	[Fact]
	public void SpecialArenaRequiresItsOwnCompleteGeometry()
	{
		var world = new NativeBumperWorld( new ParkMapRandom( 22 ) );
		Assert.Null( world.Create( -11, 0, 0 ) );
		Assert.Null( world.CreateSpecial( -11, 0, 0, [], [(1, 2)] ) );
		Assert.Null( world.CreateSpecial( -11, 0, 0, [(1, 2, 3)], [] ) );
		Assert.Null( world.CreateSpecial( -11, 0, 0, [(1, 2, 3), (2, 3, 0)], [(1, 2)] ) );
		Assert.Equal( (0, 0), (world.AreaCount, world.BuoyCount) );
		Assert.Null( world[0] );
	}

	private static NativeBumperWorld Restart( NativeBumperWorld original )
	{
		string json = JsonSerializer.Serialize( original.Capture() );
		var copy = new NativeBumperWorld( new ParkMapRandom( 0 ) );
		copy.Restore( JsonSerializer.Deserialize<NativeBumperWorld.Snapshot>( json )! );
		Assert.Equal( json, JsonSerializer.Serialize( copy.Capture() ) );
		return copy;
	}

	[Fact]
	public void LakeResumesAtBoardingDuringMotionAndWhileUnloading()
	{
		using var corpus = JsonDocument.Parse( File.ReadAllText(
			Path.Combine( AppContext.BaseDirectory, "Fixtures", "native-bumper-11.json" ) ) );
		var geometry = corpus.RootElement.GetProperty( "geometry" );
		foreach ( var scenario in corpus.RootElement.GetProperty( "scenarios" ).EnumerateArray() )
		{
			var live = new NativeBumperWorld( new ParkMapRandom( scenario.GetProperty( "seed" ).GetUInt32() ) );
			var rides = new List<NativeBumperWorld.Ride>();
			var originalExits = new List<int>();
			var resumedExits = new List<int>();
			NativeBumperWorld? resumed = null;
			int ticks = 0;
			foreach ( var step in scenario.GetProperty( "steps" ).EnumerateArray() )
			{
				Step( live, rides, step, geometry, originalExits );
				if ( resumed != null )
				{
					Step( resumed, [resumed[0]!], step, geometry, resumedExits );
					Assert.Equal( JsonSerializer.Serialize( live.Capture() ), JsonSerializer.Serialize( resumed.Capture() ) );
				}
				string? action = step[0].GetString();
				if ( action == "tick" ) ticks++;
				if ( action == "board" || action == "tick" && ticks is 1 or 100 or 150 )
					resumed = Restart( live );
			}
			Assert.Equal( scenario.GetProperty( "leavers" ).EnumerateArray().Select( id => id.GetInt32() ).ToArray(),
				resumedExits.ToArray() );
		}
	}

	[Fact]
	public void SparsePoolsPreserveNeighbouringAreasAndSubsequentRandomDraws()
	{
		var live = new NativeBumperWorld( new ParkMapRandom( 174 ) );
		var first = live.Create( -6, 10000, 20000 )!;
		var other = live.Create( -6, 10000, 20000 )!;
		live.Open( first );
		live.AddVehicle( first );
		live.Open( other );
		live.SetSpeed( other, 78 );
		live.AddVehicle( other );
		live.Board( other, 19 );
		live.Seat( other );
		live.Start( other );
		live.Remove( first );
		// The remaining vehicle still references the removed circle until it crosses the rim.
		Assert.Equal( 0, live.Slots[1]!.AreaIndex );
		var copy = Restart( live );
		Assert.Null( copy[0] );
		Assert.Same( copy[1], copy.Slots[1]!.Ride );
		foreach ( var world in new[] { live, copy } )
		{
			var replacement = world.Create( -1, 200000, 240000 )!;
			Assert.Equal( 0, replacement.Index );
			world.Open( replacement );
			world.AddVehicle( replacement );
			world.Board( replacement, 20 );
			world.Seat( replacement );
			world.Start( replacement );
		}
		for ( int i = 1; i <= 1000; i++ )
		{
			live.Tick();
			copy.Tick();
			if ( i is 1 or 100 or 1000 )
				Assert.Equal( JsonSerializer.Serialize( live.Capture() ), JsonSerializer.Serialize( copy.Capture() ) );
		}
		Assert.Equal( 19, copy.TakeLeaver( copy[1]! ) );
		Assert.Equal( 0, copy.TakeLeaver( copy[1]! ) );
	}

	[Fact]
	public void InvalidVehicleReferencesCannotPartiallyRestoreTheWorld()
	{
		var live = new NativeBumperWorld( new ParkMapRandom( 11 ) );
		var ride = live.Create( -1, 16384, 16384 )!;
		live.Open( ride );
		live.AddVehicle( ride );
		live.Board( ride, 55 );
		live.Seat( ride );
		var s = live.Capture();
		var v = Assert.Single( s.Vehicles );
		var r = Assert.Single( s.Rides );
		var empty = new NativeBumperWorld( new ParkMapRandom( 19 ) );
		foreach ( var corrupt in new[]
		{
			s with { Vehicles = [v, v] }, s with { Vehicles = [v with { Ride = 64 }] },
			s with { Vehicles = [v with { Area = 1 }] }, s with { Rides = [r with { Aboard = 0 }] },
			s with { Rides = [r with { Leaving = [55] }] }, s with { Areas = [] },
		} )
		{
			Assert.Throws<InvalidDataException>( () => empty.Restore( corrupt ) );
			Assert.Empty( empty.Capture().Rides );
			Assert.Equal( 19u, empty.Capture().Random );
		}
		empty.Restore( s );
		Assert.Throws<InvalidOperationException>( () => empty.Restore( s ) );
		v.Riders[0] = 77;
		Assert.Equal( 55, Assert.Single( empty.Slots[0]!.Riders ) );
		Assert.Equal( 55, Assert.Single( live.Slots[0]!.Riders ) );
	}

	private static void ReplayCorpus( string path )
	{
		using var corpus = JsonDocument.Parse( File.ReadAllText( path ) );
		corpus.RootElement.TryGetProperty( "geometry", out var geometry );
		var scenarios = corpus.RootElement.GetProperty( "scenarios" );
		Assert.NotEqual( 0, scenarios.GetArrayLength() );
		var number = 0;
		foreach ( var scenario in scenarios.EnumerateArray() )
			Replay( scenario, number++, geometry );
	}

	private static void Replay( JsonElement scenario, int number, JsonElement geometry )
	{
		var random = new ParkMapRandom( scenario.GetProperty( "seed" ).GetUInt32() );
		var world = new NativeBumperWorld( random );
		var rides = new List<NativeBumperWorld.Ride>();
		var steps = scenario.GetProperty( "steps" ).EnumerateArray().ToArray();
		var leavers = new List<int>();
		var areas = new Queue<JsonElement>();
		if ( scenario.TryGetProperty( "areaChanges", out var changes ) )
			foreach ( var row in changes.EnumerateArray() )
				areas.Enqueue( row );
		int[]? currentAreas = null;
		var done = 0;
		foreach ( var state in scenario.GetProperty( "states" ).EnumerateArray() )
		{
			for ( ; done < state[0].GetInt32(); done++ )
				Step( world, rides, steps[done], geometry, leavers );
			if ( areas.TryPeek( out var next ) && next[0].GetInt32() == done )
				currentAreas = areas.Dequeue()[1].EnumerateArray().Select( id => id.GetInt32() ).ToArray();
			if ( currentAreas != null )
				Assert.Equal( currentAreas, world.Slots.OfType<NativeBumperWorld.Vehicle>().Select( v => v.AreaIndex ).ToArray() );
			var expected = state[1];
			var where = $"scenario {number}, step {done}";
			Assert.Equal( (where, expected.GetProperty( "seed" ).GetUInt32()), (where, random.State) );
			Assert.Equal(
				where + Lines( expected.GetProperty( "rides" ) ),
				where + string.Join( "", rides.Select( ride =>
					$"\n{ride.Index},{ride.State},{ride.Condition},{ride.Vehicles},{ride.Aboard}" ) ) );
			Assert.Equal(
				where + Lines( expected.GetProperty( "vehicles" ) ),
				where + string.Join( "", world.Slots.Where( v => v != null ).Select( v =>
					"\n" + string.Join( ",", new long[]
					{
						v!.Slot, v.Flags & ~0x200000u, v.X, v.Y, v.Vx, v.Vy, v.Speed, v.Steering, v.Heading,
						v.Duration, v.Riders.Count,
					}.Concat( v.Riders.Select( r => (long)r ) ) ) ) ) );
		}
		Assert.Empty( areas );
		if ( scenario.TryGetProperty( "leavers", out var exits ) )
			Assert.Equal( exits.EnumerateArray().Select( id => id.GetInt32() ).ToArray(), leavers.ToArray() );
		if ( scenario.TryGetProperty( "countsAfterRemoval", out var freed ) )
		{
			foreach ( var ride in rides ) world.Remove( ride );
			Assert.Equal( freed.EnumerateArray().Select( v => v.GetInt32() ).ToArray(), new[]
			{
				rides.Count( r => world[r.Index] != null ), world.Slots.Count( v => v != null ), world.AreaCount, world.BuoyCount,
			} );
		}
	}

	private static string Lines( JsonElement rows )
		=> string.Join( "", rows.EnumerateArray().Select( row =>
			"\n" + string.Join( ",", row.EnumerateArray().Select( value => value.GetInt64() ) ) ) );

	private static void Step( NativeBumperWorld world, List<NativeBumperWorld.Ride> rides, JsonElement step,
		JsonElement geometry, List<int> leavers )
	{
		var name = step[0].GetString();
		if ( name == "tick" )
		{
			world.Tick();
			return;
		}

		if ( name == "create" )
		{
			int type = step[1].GetInt32();
			if ( type == -11 )
			{
				// 00694df8: use the absolute start and circles read back from Game.exe.
				// The two native witnesses used different anchors for this same lake.
				var start = geometry.GetProperty( "start" );
				var circles = geometry.GetProperty( "circles" ).EnumerateArray()
					.Select( c => (c[1].GetInt32(), c[2].GetInt32(), c[3].GetInt32()) ).ToArray();
				var buoys = geometry.GetProperty( "buoysInPathOrder" ).EnumerateArray()
					.Select( b => (b[1].GetInt32(), b[2].GetInt32()) ).ToArray();
				var lake = world.CreateSpecial( type, start[0].GetInt32(), start[1].GetInt32(), circles, buoys );
				Assert.NotNull( lake );
				Assert.Equal( geometry.GetProperty( "arrivalRadius" ).GetInt32(), lake.ArrivalRadius );
				Assert.Equal( geometry.GetProperty( "vehicleRadius" ).GetInt32(), lake.VehicleRadius );
				Assert.Equal( geometry.GetProperty( "duration" ).GetInt32(), lake.Duration );
				Assert.Equal( geometry.GetProperty( "capacity" ).GetInt32(), lake.Capacity );
				rides.Add( lake );
			}
			else
				rides.Add( world.Create( type, step[2].GetInt32(), step[3].GetInt32() )! );
			return;
		}

		var ride = rides[step[1].GetInt32()];
		var argument = step.GetArrayLength() > 2 ? step[2].GetInt32() : 0;
		Action call = name switch
		{
			"open" => () => world.Open( ride ),
			"close" => () => world.Close( ride ),
			"start" => () => world.Start( ride ),
			"killall" => () => world.KillAll( ride ),
			"add" => () => world.AddVehicle( ride ),
			"seat" => () => world.Seat( ride ),
			"board" => () => world.Board( ride, argument ),
			"leaver" => () => leavers.Add( world.TakeLeaver( ride ) ),
			"removevehicle" => () => world.RemoveVehicle( ride ),
			"break" => () => ride.Condition = 2,
			"fix" => () => ride.Condition = 0,
			"wear" => () => ride.Condition = 1,
			"speed" => () => world.SetSpeed( ride, argument ),
			"duration" => () => ride.Duration = argument,
			_ => throw new InvalidDataException( name ),
		};
		call();
	}
}
