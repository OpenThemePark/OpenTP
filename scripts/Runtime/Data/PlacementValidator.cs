using System.Collections.Generic;

/// <summary>
/// Validates and applies object placement against a TileGrid.
///
/// Shape grid format (from SAM files, between "---" delimiters):
///   *  = solid footprint tile  — must be Empty (0x00) to place
///   2  = entrance tile         — must be Empty; ideally path-adjacent
///   N, E, S, W = exit direction markers
///   &lt;  = coaster track marker on the left
///   &gt;  = coaster track marker on the right
///   .  = explicitly empty (same as space)
///      = space — skip this column
///
/// Any character that is not ' ' or '.' counts as an occupied tile.
/// </summary>
public static class PlacementValidator
{
	public readonly struct PlacedShapeCell
	{
		public readonly int  TileX;
		public readonly int  TileY;
		public readonly int  SourceColumn;
		public readonly int  SourceRow;
		public readonly char Type;

		public PlacedShapeCell( int tileX, int tileY, int sourceColumn, int sourceRow, char type )
		{
			TileX = tileX;
			TileY = tileY;
			SourceColumn = sourceColumn;
			SourceRow = sourceRow;
			Type = type;
		}

		public bool IsEntrance => Type is '2' or '4' or '6' or '8';
		public bool IsExit => Type is 'N' or 'E' or 'S' or 'W';

		// Inc 0041af73..0041afe8 and World 00402938..004029ad reverse SAM rows.
		// Inc 0066861c/00668744, World 00529239/00529323 choose the outside
		// neighbour. At turn 0 N exits on row - 1, S on row + 1. Entrance
		// direction points into the building, so 2 and N share the same step.
		public (int X, int Y) DoorStep( int turns )
		{
			var (row, column) = Type switch
			{
				'N' or '2' => (-1, 0),
				'E' or '4' => (0, 1),
				'S' or '8' => (1, 0),
				'W' or '6' => (0, -1),
				_ => (0, 0),
			};
			for ( int i = 0; i < (turns & 3); i++ )
				(row, column) = (column, -row);
			return (row, column);
		}
	}

	// ── Placement check ────────────────────────────────────────────────────────

	/// <summary>
	/// Returns true if the object's footprint fits at (tileX, tileY) on the grid.
	/// Uses MapOffsetX/Y from the object info to align the shape origin to the cursor.
	/// </summary>
	public static bool CanPlace( TileGrid grid, TpiObjectInfo obj, int tileX, int tileY )
	{
		foreach ( var cell in GetPlacedShapeCells( obj, tileX, tileY ) )
		{
			if ( !grid.IsBuildable( cell.TileX, cell.TileY ) )
				return false;
		}
		return true;
	}

	/// <summary>
	/// Stamp the object's footprint onto the grid with the given tile value.
	/// Call only after CanPlace returns true.
	/// Typically pass an object-specific value (e.g. 0x02 = object present).
	/// </summary>
	public static void Stamp( TileGrid grid, TpiObjectInfo obj, int tileX, int tileY,
		byte footprintValue = 0x02 )
	{
		foreach ( var cell in GetPlacedShapeCells( obj, tileX, tileY ) )
			grid.SetRaw( cell.TileX, cell.TileY, footprintValue );
	}

	/// <summary>
	/// Erase an object's footprint (restore tiles to Empty = 0x00).
	/// </summary>
	public static void Erase( TileGrid grid, TpiObjectInfo obj, int tileX, int tileY )
		=> Stamp( grid, obj, tileX, tileY, 0x00 );

	// ── Shape parser ───────────────────────────────────────────────────────────

	public readonly struct ShapeCell
	{
		public readonly int  Dx;    // column offset from shape origin
		public readonly int  Dy;    // row offset from shape origin
		public readonly char Type;  // '*','2','S','<','>','N', etc.

		public ShapeCell( int dx, int dy, char type ) { Dx = dx; Dy = dy; Type = type; }

		public bool IsEntrance => Type is '2' or '4' or '6' or '8';
		public bool IsStaff    => Type == 'S';
	}

	/// <summary>
	/// Parse a SAM Shape string into a list of occupied cells.
	/// The string is the raw multi-line block between the "---" delimiters,
	/// with newlines preserved (as stored in TpiObjectInfo.Shape).
	/// </summary>
	public static IReadOnlyList<ShapeCell> ParseShape( string shape )
	{
		var cells = new List<ShapeCell>();
		if ( string.IsNullOrEmpty( shape ) ) return cells;

		var lines = shape.Split( '\n' );
		bool inside = false;
		int row = 0;

		foreach ( var rawLine in lines )
		{
			var line = rawLine.TrimEnd( '\r' );

			if ( line == "---" )
			{
				if ( !inside ) { inside = true; continue; }
				break; // closing delimiter
			}
			if ( !inside ) continue;

			for ( int col = 0; col < line.Length; col++ )
			{
				char c = line[col];
				if ( c != ' ' && c != '.' )
					cells.Add( new ShapeCell( col, row, c ) );
			}
			row++;
		}
		return cells;
	}

	/// <summary>
	/// Returns the bounding box (width, height) of the shape in tiles.
	/// </summary>
	public static (int width, int height) GetShapeSize( string shape )
	{
		int maxCol = 0, maxRow = 0;
		foreach ( var cell in ParseShape( shape ) )
		{
			if ( cell.Dx > maxCol ) maxCol = cell.Dx;
			if ( cell.Dy > maxRow ) maxRow = cell.Dy;
		}
		return ( maxCol + 1, maxRow + 1 );
	}

	/// <summary>
	/// Find the entrance tile offset within a shape, or (-1,-1) if none.
	/// </summary>
	public static (int dx, int dy) GetEntranceOffset( string shape )
	{
		foreach ( var cell in ParseShape( shape ) )
			if ( cell.IsEntrance ) return ( cell.Dx, cell.Dy );
		return ( -1, -1 );
	}

	// ── Path validation ────────────────────────────────────────────────────────

	/// <summary>
	/// Returns true if the entrance tile of an object placed at (tileX, tileY)
	/// has at least one adjacent path tile. Roads must connect to the entrance.
	/// </summary>
	public static bool HasAdjacentPath( TileGrid grid, TpiObjectInfo obj,
		int tileX, int tileY )
	{
		foreach ( var cell in GetPlacedShapeCells( obj, tileX, tileY ) )
		{
			if ( !cell.IsEntrance )
				continue;

			return grid.IsPath( cell.TileX - 1, cell.TileY ) ||
			       grid.IsPath( cell.TileX + 1, cell.TileY ) ||
			       grid.IsPath( cell.TileX, cell.TileY - 1 ) ||
			       grid.IsPath( cell.TileX, cell.TileY + 1 );
		}

		return true;
	}

	/// <summary>
	/// Converts a raw SAM shape into absolute terrain-map cells for a placement anchor.
	///
	/// The runtime uses the same convention as the terrain footprint mask loader:
	/// text rows run north-to-south, while MapOffsetY anchors the south edge on the
	/// map X axis and MapOffsetX anchors the west edge on the map Y axis.
	/// </summary>
	public static IReadOnlyList<PlacedShapeCell> GetPlacedShapeCells( TpiObjectInfo obj, int tileX, int tileY )
	{
		var cells = ParseShape( obj.Shape );
		if ( cells.Count == 0 )
			return new List<PlacedShapeCell> { new( tileX, tileY, 0, 0, '*' ) };

		var (_, height) = GetShapeSize( obj.Shape );
		height = height <= 0 ? 1 : height;

		var result = new List<PlacedShapeCell>( cells.Count );
		var seen = new HashSet<(int x, int y)>();
		foreach ( var cell in cells )
		{
			int column = obj.MapOffsetX + cell.Dx;
			int row = obj.MapOffsetY + (height - 1 - cell.Dy);
			var (x, y) = Place( obj, column, row );
			int worldX = tileX + x;
			int worldY = tileY + y;
			if ( seen.Add( (worldX, worldY) ) )
				result.Add( new PlacedShapeCell( worldX, worldY, cell.Dx, cell.Dy, cell.Type ) );
		}

		return result;
	}

	/// <summary>Visual only. Inc 00668545 dispatches type 23, corresponding to
	/// the two station ends in Info.Shape and the .cos footprint. 00668a3a..97
	/// draws m_direct on the adjacent tile. Both heads point along the track.</summary>
	public static IEnumerable<(int TileX, int TileY, int QuarterTurns)> CoasterArrows(
		TpiObjectInfo obj, int tileX, int tileY )
	{
		if ( obj.Bumper?.WhichTrackType != 3 ) yield break;
		var (_, height) = GetShapeSize( obj.Shape );
		foreach ( var cell in ParseShape( obj.Shape ) )
		{
			if ( cell.Type is not ('<' or '>') ) continue;
			int column = obj.MapOffsetX + cell.Dx + (cell.Type == '<' ? -1 : 1);
			int row = obj.MapOffsetY + height - 1 - cell.Dy;
			var (x, y) = Place( obj, column, row );
			// 005d81b0(rotation,0x10), 00689965. The original texture points left.
			yield return (tileX + x, tileY + y, (obj.PlacementTurns + 2) % 4);
		}
	}

	/// <summary>
	/// Where the cell of the shape's first column and bottom row lands, from the cursor
	/// tile, even when the shape leaves it open. An original save positions objects by it.
	/// </summary>
	public static (int X, int Y) ShapeOrigin( TpiObjectInfo obj )
		=> Place( obj, obj.MapOffsetX, obj.MapOffsetY );

	private static (int X, int Y) Place( TpiObjectInfo obj, int column, int row )
	{
		// One turn is a quarter turn about the cursor tile, the way the model yaws.
		for ( int turn = 0; turn < obj.PlacementTurns; turn++ )
			(column, row) = (-row, column);
		return (row, column);
	}
}
