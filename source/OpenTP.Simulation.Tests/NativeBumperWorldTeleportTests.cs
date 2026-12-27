using System.Text.Json;
using OpenTP.Simulation.Rides;
using OpenTP.Simulation.Staff;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class NativeBumperWorldTeleportTests
{
	[Theory]
	[InlineData( 0 )]
	[InlineData( 90 )]
	[InlineData( 180 )]
	[InlineData( 270 )]
	public void SpaceRacersHideOnlyInsideTheGateAndResumeInMotion( int rotation )
	{
		int Run( int[] portals )
		{
			var station = NativeKartTrack.Locate( new( 40, 40 ), rotation )!;
			var circuit = NativeScarabTrack.TraceOrdered( station, NativeScarabTrackTests.Rectangle( station ) )!;
			var world = new NativeBumperWorld( new ParkMapRandom( 22 ) );
			var ride = world.CreateTrack( circuit.Track, circuit.Buoys.Take( NativeScarabTrack.GridSize ).ToArray() )!;
			NativeBumperWorld.ConfigureTeleports( ride, portals );
			world.Open( ride );
			world.SetSpeed( ride, 60 );
			Assert.True( world.Board( ride, 54 ) );
			var car = world.AddVehicle( ride )!;
			ride.Duration = -4;
			world.Start( ride );
			int entries = 0, exits = 0;
			for ( int tick = 1; tick <= 3100; ++tick )
			{
				bool hidden = car.HiddenByTeleport;
				world.Tick();
				if ( !hidden && car.HiddenByTeleport && ++entries == 1 )
				{
					var bytes = JsonSerializer.SerializeToUtf8Bytes( world.Capture() );
					world = new NativeBumperWorld( new ParkMapRandom( 999 ) );
					world.Restore( JsonSerializer.Deserialize<NativeBumperWorld.Snapshot>( bytes )! );
					ride = world[ride.Index]!;
					NativeBumperWorld.ConfigureTeleports( ride, portals );
					var saved = world.Slots[car.Slot]!;
					Assert.True( saved.HiddenByTeleport );
					Assert.Equal( (car.X, car.Y, car.Flags), (saved.X, saved.Y, saved.Flags) );
					car = saved;
				}
				if ( hidden && !car.HiddenByTeleport ) exits++;
				if ( car.HiddenByTeleport ) Assert.Equal( 54, Assert.Single( car.Riders ) );
				int person = world.TakeLeaver( ride );
				if ( person == 0 ) continue;
				Assert.Equal( 54, person );
				Assert.Equal( 0, world.TakeLeaver( ride ) );
				Assert.Equal( portals.Length > 0, entries > 0 );
				Assert.Equal( entries, exits );
				return tick;
			}
			throw new InvalidOperationException( "No passenger returned." );
		}
		Assert.Equal( Run( [] ), Run( [2, 6] ) );
	}
}
