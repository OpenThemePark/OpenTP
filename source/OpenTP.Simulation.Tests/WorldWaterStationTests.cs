using System.Text.Json;
using OpenTP.Simulation.Finance;
using OpenTP.Simulation.Rides;
using OpenTP.Simulation.Staff;
using OpenTP.Simulation.World;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class WorldWaterStationTests
{
	// Jungle Wateride.sam and the exact circuits in native_world_water.py.
	// 00545310 includes the two station pieces. 00538fec charges neither.
	[Theory]
	[InlineData( 74, 50, 29000, 0 )]
	[InlineData( 72, 52, 30000, 4 )]
	public void JungleWaterRidePricesExternalRootsAndCountsBothStationSections(
		byte west, int length, int total, int flag )
	{
		var station = NativeKartTrack.Locate( new( 81, 28 ), 90 )!;
		var draft = new KartTrackDraft( station, -5 );
		NativeCell[] strokes = [new( 82, 23 ), new( 80, 23 ), new( 80, 21 ),
			new( 88, 21 ), new( 88, 5 ), new( west, 5 ),
			new( west, 3 ), new( 90, 3 ), new( 90, 29 ), new( 82, 29 )];
		foreach ( var goal in strokes ) Assert.True( draft.Extend( goal, _ => true ) );
		Assert.NotNull( draft.Circuit );
		Assert.Equal( length, draft.Circuit.Sections.Count );
		var stats = KartTrackStats.Measure( draft.Circuit.Sections.Select( s => s.Type ).ToArray() );
		Assert.Equal( new KartTrackStats( 10, 12, 0 ), stats );
		Assert.Equal( 77, stats.BaseExcitement( 75 ) );
		var costs = new ConstructionCosts( 0, 0, 0, 400, 500 );
		int price = ConstructionCostCore.ObjectCharge( false, false, 5000 ) +
			(draft.Path.Count - 2) * ConstructionCostCore.TrackCellCharge( costs, 0, 0x10 );
		Assert.Equal( total, price );
		Assert.False( ConstructionCostCore.CanAfford( total - 1, price ) );
		Assert.True( ConstructionCostCore.CanAfford( total, price ) );
		var targets = new WorldGlobalTargets( 105, 90, 50, 2000 );
		Assert.Equal( flag, targets.TrackFlags( 0, 2, sections: draft.Circuit.Sections.Count ) );
		Assert.Equal( 0, targets.TrackFlags( 1, 2, sections: draft.Circuit.Sections.Count ) );
		draft.Undo();
		Assert.Null( draft.Circuit );
		Assert.True( draft.Extend( station.Return, _ => true ) );
		Assert.NotNull( draft.Circuit );

		var world = new NativeBumperWorld( new ParkMapRandom( 22 ) );
		var ride = world.CreateTrack( draft.Circuit );
		Assert.NotNull( ride );
		world.Open( ride );
		world.SetSpeed( ride, 60 );
		Assert.True( world.Board( ride, 17 ) );
		Assert.NotNull( world.AddVehicle( ride ) );
		for ( int i = 0; i < 16; ++i ) world.Tick();
		var copy = new NativeBumperWorld( new ParkMapRandom( 1 ) );
		copy.Restore( JsonSerializer.Deserialize<NativeBumperWorld.Snapshot>(
			JsonSerializer.Serialize( world.Capture() ) )! );
		var restored = copy[ride.Index]!;
		Assert.Equal( -5, restored.Type );
		Assert.Equal( station, restored.Track!.Platform );
		Assert.Equal( draft.Path, restored.Track.Sections.Select( s => s.Tile ) );
		Assert.Equal( 1, restored.Aboard );
	}
}
