using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class CoasterArrowTests
{
	// Inc apcoast.sam, ride 3180. The placement anchor is the bottom-left tile
	// at zero offset. Native cases in tools/native_coaster_arrows_x86.py.
	private static TpiObjectInfo Station( int type = 3 ) => new()
	{
		Shape = "---\n****\n<**>\n*2N*\n---",
		Bumper = new() { WhichTrackType = type }
	};

	[Theory]
	[InlineData( 0, 1, -1, 1, 4, 2 )]
	[InlineData( 1, -1, -1, 4, -1, 3 )]
	[InlineData( 2, -1, 1, -1, -4, 0 )]
	[InlineData( 3, 1, 1, -4, 1, 1 )]
	public void AdjacentTilesHaveOneHeadingWithoutChangingTheFootprint(
		int turn, int x1, int y1, int x2, int y2, int uv )
	{
		var station = Station().Turned( turn );
		var arrows = PlacementValidator.CoasterArrows( station, 40, 50 ).ToArray();
		Assert.Equal( 2, arrows.Length );
		Assert.Equal( (40 + x1, 50 + y1, uv), arrows[0] );
		Assert.Equal( (40 + x2, 50 + y2, uv), arrows[1] );
		var cells = PlacementValidator.GetPlacedShapeCells( station, 40, 50 );
		Assert.Equal( 12, cells.Count );
		Assert.Single( cells, c => c.IsEntrance && c.Type == '2' );
		Assert.Single( cells, c => c.IsExit && c.Type == 'N' );
		Assert.DoesNotContain( cells, c => arrows.Any( a => a.TileX == c.TileX && a.TileY == c.TileY ) );
	}

	[Fact]
	public void MarkersUseTheirOwnRowAndTheSamOffsets()
	{
		var station = Station();
		station.Shape = "---\n****\n<**>\n****\n*2N*\n---";
		station.MapOffsetX = -2;
		station.MapOffsetY = 3;
		var arrows = PlacementValidator.CoasterArrows( station, 40, 50 ).ToArray();
		Assert.Equal( (45, 47, 2), arrows[0] );
		Assert.Equal( (45, 52, 2), arrows[1] );
	}

	[Fact]
	public void NoArrowsInferredFromDoorsOrOtherTrackTypes()
	{
		var station = Station();
		station.Shape = "---\n****\n*2N*\n---";
		Assert.Empty( PlacementValidator.CoasterArrows( station, 40, 50 ) );
		Assert.Empty( PlacementValidator.CoasterArrows( Station( 1 ), 40, 50 ) );
		Assert.Empty( PlacementValidator.CoasterArrows( Station( 2 ), 40, 50 ) );
	}
}
