using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class RideDoorTests
{
	// tools/native_ride_doors.py executes both shape readers and dispatches
	// types 9 and 10 on the Inc and World binaries with all four turn masks.
	[Theory]
	[InlineData( 'N', '2', -1, 0, 0, 1, 1, 0, 0, -1 )]
	[InlineData( 'E', '4', 0, 1, 1, 0, 0, -1, -1, 0 )]
	[InlineData( 'S', '8', 1, 0, 0, -1, -1, 0, 0, 1 )]
	[InlineData( 'W', '6', 0, -1, -1, 0, 0, 1, 1, 0 )]
	public void EntryAndExitFaceTheSameOutsideTile( char exit, char entry, params int[] steps )
	{
		var a = new PlacementValidator.PlacedShapeCell( 0, 0, 0, 0, exit );
		var b = new PlacementValidator.PlacedShapeCell( 0, 0, 0, 0, entry );
		Assert.True( a.IsExit && !a.IsEntrance && b.IsEntrance && !b.IsExit );
		for ( int turn = 0; turn < 4; turn++ )
		{
			var expected = (steps[turn * 2], steps[turn * 2 + 1]);
			Assert.Equal( expected, a.DoorStep( turn ) );
			Assert.Equal( expected, b.DoorStep( turn ) );
		}
	}

	// 2119 phantom and 3112 tv_ride have the same Shape. Teleporting is
	// independent of map connectivity. E is neither the top nor the bottom row.
	[Theory]
	[InlineData( 0, 2, 3, -1, 1 )]
	[InlineData( 1, 3, -2, 1, 1 )]
	[InlineData( 2, -2, -3, 1, -1 )]
	[InlineData( 3, -3, 2, -1, -1 )]
	public void LateralExitAndEntryRotateTogether( int turn, int x, int y, int ex, int ey )
	{
		foreach ( int id in new[] { 2119, 3112 } )
		{
			var info = new TpiObjectInfo { Id = id, Shape = "---\n***\n***\n**E\n***\n*2*\n---" };
			info.Usage.RequiresTeleport = id == 2119;
			var cells = PlacementValidator.GetPlacedShapeCells( info.Turned( turn ), 40, 50 );
			Assert.Equal( 15, cells.Count );
			var exit = Assert.Single( cells, c => c.IsExit );
			var entry = Assert.Single( cells, c => c.IsEntrance );
			Assert.Equal( (2, 2), (exit.SourceColumn, exit.SourceRow) );
			Assert.Equal( (40 + x, 50 + y), Outside( exit, turn ) );
			Assert.Equal( (40 + ex, 50 + ey), Outside( entry, turn ) );
			Assert.DoesNotContain( cells, c => (c.TileX, c.TileY) == Outside( exit, turn ) );
			Assert.DoesNotContain( cells, c => (c.TileX, c.TileY) == Outside( entry, turn ) );
		}
	}

	[Theory]
	[InlineData( "**S*\n****\n****\n*2**", 4, 2 )]
	[InlineData( "****\n****\n****\n*2N*", -1, 2 )]
	public void ExistingEndDoorsKeepTheirApproach( string shape, int row, int column )
	{
		var ride = new TpiObjectInfo { Shape = "---\n" + shape + "\n---" };
		for ( int turn = 0; turn < 4; turn++ )
		{
			var cells = PlacementValidator.GetPlacedShapeCells( ride.Turned( turn ), 40, 50 );
			var exit = Assert.Single( cells, c => c.IsExit );
			Assert.Equal( (40 + row, 50 + column), Outside( exit, turn ) );
			(row, column) = (column, -row);
		}
	}

	[Theory]
	[InlineData( '*' )]
	[InlineData( '>' )]
	[InlineData( '<' )]
	[InlineData( '@' )]
	[InlineData( 'Q' )]
	public void OtherShapeMarkersStayDisconnected( char glyph )
	{
		var cell = new PlacementValidator.PlacedShapeCell( 0, 0, 0, 0, glyph );
		Assert.False( cell.IsExit || cell.IsEntrance );
		Assert.Equal( (0, 0), cell.DoorStep( 1 ) );
	}

	private static (int, int) Outside( PlacementValidator.PlacedShapeCell cell, int turn )
	{
		var step = cell.DoorStep( turn );
		return (cell.TileX + step.X, cell.TileY + step.Y);
	}
}
