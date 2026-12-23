using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using OpenTP.Simulation.Rides;
using OpenTP.Simulation.Staff;
using Xunit;

namespace OpenTP.Simulation.Tests;

/// <summary>Parity with Game.exe on the corpus of tools/native_bumper_x86_oracle.py.</summary>
public class NativeBumperWorldTests
{
	[Fact]
	public void ArenaVehiclesMoveAsTheOriginalTickForTick()
	{
		// OPENTP_BUMPER_CORPUS points at another corpus, for fuzzing.
		var other = Environment.GetEnvironmentVariable( "OPENTP_BUMPER_CORPUS" );
		using var corpus = JsonDocument.Parse( File.ReadAllText( !string.IsNullOrEmpty( other ) ? other :
			Path.Combine( AppContext.BaseDirectory, "Fixtures", "native-bumper.json" ) ) );
		var number = 0;
		foreach ( var scenario in corpus.RootElement.GetProperty( "scenarios" ).EnumerateArray() )
			Replay( scenario, number++ );
	}

	private static void Replay( JsonElement scenario, int number )
	{
		var random = new ParkMapRandom( scenario.GetProperty( "seed" ).GetUInt32() );
		var world = new NativeBumperWorld( random );
		var rides = new List<NativeBumperWorld.Ride>();
		var steps = scenario.GetProperty( "steps" ).EnumerateArray().ToArray();
		var done = 0;
		foreach ( var state in scenario.GetProperty( "states" ).EnumerateArray() )
		{
			for ( ; done < state[0].GetInt32(); done++ )
				Step( world, rides, steps[done] );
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
	}

	private static string Lines( JsonElement rows )
		=> string.Join( "", rows.EnumerateArray().Select( row =>
			"\n" + string.Join( ",", row.EnumerateArray().Select( value => value.GetInt64() ) ) ) );

	private static void Step( NativeBumperWorld world, List<NativeBumperWorld.Ride> rides, JsonElement step )
	{
		var name = step[0].GetString();
		if ( name == "tick" )
		{
			world.Tick();
			return;
		}

		if ( name == "create" )
		{
			rides.Add( world.Create( step[1].GetInt32(), step[2].GetInt32(), step[3].GetInt32() )! );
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
			"leaver" => () => world.TakeLeaver( ride ),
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
