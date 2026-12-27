using OpenTP.Simulation.Missions;
using OpenTP.Simulation.World;
using OpenTP.Simulation.Visitors;

public sealed partial class ParkVisitors
{
	/// <summary>Survey the current park only (005b5680, 005b80d0, 005b8e70).
	/// NativeParkMap carries paths and connected queues. Reconstruct placed
	/// footprints from Info.Shape without changing the walkers' map. The
	/// native object chain, including stacked track parts, is unavailable.</summary>
	internal ParkAwardMeasures SurveyAwards()
	{
		var security = new ParkSecurity();
		var tiles = SurveyTiles( security, out int featureArea );
		return ParkAwardRules.Measure( tiles, featureArea ) with { Security = security.Measure( tiles ) };
	}

	// Management advice shares the cell projection but does not need the security fields.
	private ParkAwardTile[] SurveyTiles( ParkSecurity? security, out int featureArea )
	{
		const int size = NativeTileEdges.MapSize;
		var tiles = new ParkAwardTile[size * size];
		for ( int y = 0; y < size; y++ )
		for ( int x = 0; x < size; x++ )
			tiles[y * size + x] = new( (byte)_map.TileAt( x, y ).Type );

		foreach ( var cell in _visitors.Litter.Keys )
			if ( cell.X < size && cell.Y < size )
			{
				int at = cell.Y * size + cell.X;
				tiles[at] = tiles[at] with { Littered = true };
			}

		// Native (x,y) is grid (y + ColumnShift,x). Include unfinished queues.
		void Stamp( int column, int row, char symbol )
		{
			int x = row, y = column - ColumnShift;
			if ( (uint)x >= size || (uint)y >= size ) return;
			int at = y * size + x;
			tiles[at] = tiles[at].WithShape( symbol );
		}

		foreach ( var queue in _level.QueueLayouts() )
			foreach ( var cell in queue.Cells )
				Stamp( cell.X, cell.Y, 'Q' );

		if ( security != null )
		{
			foreach ( var employee in Employees )
			{
				if ( employee.Job != NativeStaffJob.Guard ) continue;
				var at = employee.Walker.Position;
				security.AddGuard( new NativeCell( (byte)(at.X >> 16), (byte)(at.Y >> 16) ), employee.Experience, employee.Zone );
			}
		}

		featureArea = 0;
		foreach ( var (_, info, anchor, _) in _level.Placed() )
		{
			if ( info.Usage.ProvidesSecurity ) security?.AddCamera( Native( anchor ) );
			// GetPlacedShapeCells falls back to one '*' for a missing shape.
			// No such fallback is established for the native survey.
			if ( PlacementValidator.ParseShape( info.Shape ).Count == 0 ) continue;
			var cells = PlacementValidator.GetPlacedShapeCells( info, anchor.X, anchor.Y );
			foreach ( var cell in cells )
				Stamp( cell.TileX, cell.TileY, cell.Type );
			if ( info.WhichUiType == 3 )
			{
				var (width, height) = PlacementValidator.GetShapeSize( info.Shape );
				featureArea += ParkAwardRules.FeatureArea( info.WhichUiType, width, height );
			}
		}

		return tiles;
	}
}
