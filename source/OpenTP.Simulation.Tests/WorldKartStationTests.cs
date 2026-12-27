using System.Text.Json;
using OpenTP.Simulation.Finance;
using OpenTP.Simulation.Rides;
using OpenTP.Simulation.Staff;
using OpenTP.Simulation.World;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class WorldKartStationTests
{
	// Same route as the World x86 closure probe and UI test_world_kart.
	[Fact]
	public void JungleEPricesTheTwentyTwoExternalSectionsAndGradesTheCompleteLoop()
	{
		var station = NativeKartTrack.Locate( new( 81, 18 ), 90 )!;
		var draft = new KartTrackDraft( station, -4 );
		NativeCell[] strokes = [new( 82, 7 ), new( 90, 7 ), new( 90, 23 ), new( 82, 23 ), new( 82, 19 )];
		foreach ( var goal in strokes ) Assert.True( draft.Extend( goal, _ => true ) );
		Assert.NotNull( draft.Circuit );
		Assert.Equal( 24, draft.Circuit.Sections.Count );
		var stats = KartTrackStats.Measure( draft.Circuit.Sections.Select( s => s.Type ).ToArray() );
		Assert.Equal( new KartTrackStats( 4, 7, 0 ), stats );
		Assert.Equal( 63, stats.BaseExcitement( 80 ) );
		// In speed-major order, the native World evaluator gives these 1000
		// ratings on this track (tools/native_world_kart_score.py, save U).
		var goals = new WorldGlobalTargets( 105, 90, 50, 2000 );
		var ratings = new byte[1000];
		for ( int speed = 1; speed <= 100; speed++ )
			for ( int laps = 1; laps <= 10; laps++ )
			{
				int score = stats.Excitement( 80, speed, 60, laps, 3 );
				ratings[(speed - 1) * 10 + laps - 1] = checked((byte)score);
				Assert.Equal( score > 90 ? 2 : 0, goals.TrackFlags( 0, 1, excitement: score, sections: 24 ) );
			}
		Assert.Equal( "D9F9EB619C4BA119A3538CA87D557C5F29F07716860CE44D4BCADC5257191210",
			Convert.ToHexString( System.Security.Cryptography.SHA256.HashData( ratings ) ) );
		var costs = new ConstructionCosts( 0, 0, 0, 400, 500 );
		int price = ConstructionCostCore.ObjectCharge( false, false, 6500 ) +
			(draft.Path.Count - 2) * ConstructionCostCore.TrackCellCharge( costs, 0, 0xb );
		Assert.Equal( 15300, price );
		Assert.False( ConstructionCostCore.CanAfford( 15299, price ) );
		Assert.True( ConstructionCostCore.CanAfford( price, price ) );
		draft.Undo();
		Assert.Null( draft.Circuit );
		Assert.False( draft.Extend( station.Return, _ => false ) );
	}

	// tp.exe 005251bb..00525256, tools/native_world_station.py. The
	// four orientations on the same origin also exercise the SAM doors.
	[Theory]
	[InlineData( 0, 44, 41, 38, 41, 4 )]
	[InlineData( 90, 41, 35, 41, 41, 1 )]
	[InlineData( 180, 35, 38, 41, 38, 64 )]
	[InlineData( 270, 38, 44, 38, 38, 16 )]
	public void JungleKartClosesAtItsOwnDoorsAndReturnsTheDriverAfterReload(
		int degrees, byte fx, byte fy, byte rx, byte ry, int direction )
	{
		var info = new TpiObjectInfo { Id = 1150, Shape = "---\n****\n****\n*2N*\n---" }.Turned( -degrees / 90 );
		var footprint = PlacementValidator.GetPlacedShapeCells( info, 40, 40 );
		var station = NativeKartTrack.Locate( new( 40, 40 ), degrees )!;
		Assert.Equal( new NativeCell( fx, fy ), station.Forward );
		Assert.Equal( new NativeCell( rx, ry ), station.Return );
		Assert.Equal( direction, station.Direction );
		Assert.Equal( 12, footprint.Count );
		var tiles = footprint.Select( t => (t.TileY, t.TileX) ).ToHashSet();
		bool Contains( NativeCell cell, int dx, int dy ) => tiles.Contains( (cell.X + dx, cell.Y + dy) );
		bool Available( NativeCell cell ) => !Enumerable.Range( 0, 4 ).Any( i => Contains( cell, i & 1, i >> 1 ) );
		foreach ( var cell in new[] { station.First, station.Second } )
			Assert.All( Enumerable.Range( 0, 4 ), i => Assert.True( Contains( cell, i & 1, i >> 1 ) ) );
		Assert.True( Available( station.Forward ) && Available( station.Return ) );
		if ( degrees != 0 )
		{
			var low = new NativeCell( (byte)tiles.Min( c => c.TileY ), (byte)tiles.Min( c => c.TileX ) );
			Assert.NotEqual( station.Forward, NativeKartTrack.Locate( low, degrees )!.Forward );
		}

		var draft = new KartTrackDraft( station, -4 );
		var path = NativeScarabTrackTests.Rectangle( station );
		Assert.False( draft.Extend( station.Return, Available ) );
		foreach ( var cell in path.Skip( 2 ) ) Assert.True( draft.Extend( cell, Available ) );
		Assert.Equal( -4, draft.Type );
		Assert.NotNull( draft.Circuit );
		Assert.Equal( path, draft.Circuit.Sections.Select( s => s.Tile ) );
		Assert.Null( NativeKartTrack.TraceOrdered( NativeKartTrack.Locate( new( 41, 40 ), degrees )!, draft.Type, path ) );
		var circuit = new NativeScarabTrack( draft.Circuit );
		var world = new NativeBumperWorld( new ParkMapRandom( 22 ) );
		var ride = world.CreateTrack( circuit.Track, circuit.Buoys.Take( NativeScarabTrack.GridSize ).ToArray() );
		Assert.NotNull( ride );
		world.Open( ride );
		world.SetSpeed( ride, 60 );
		Assert.True( world.Board( ride, 17 ) );
		Assert.NotNull( world.AddVehicle( ride ) );
		ride.Duration = -3;
		world.Start( ride );
		int returned = 0;
		for ( int i = 0; i < 5000; i++ )
		{
			if ( i == 150 )
			{
				var checkpoint = JsonSerializer.SerializeToUtf8Bytes( world.Capture() );
				world = new NativeBumperWorld( new ParkMapRandom( 2 ) );
				world.Restore( JsonSerializer.Deserialize<NativeBumperWorld.Snapshot>( checkpoint )! );
				ride = world[ride.Index]!;
				Assert.Equal( station, ride.Track!.Platform );
				Assert.Equal( path, ride.Track.Sections.Select( s => s.Tile ) );
			}
			world.Tick();
			int person = world.TakeLeaver( ride );
			if ( person != 0 )
			{
				Assert.Equal( 17, person );
				returned++;
			}
		}
		Assert.Equal( 1, returned );
	}
}
