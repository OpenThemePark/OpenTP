using Godot;
using System.Collections.Generic;

public partial class LevelLoader
{
	// ── Footprint mask ─────────────────────────────────────────────────────────
	//
	// Reads obstacle and special-ride SAM files to determine which tile positions
	// should suppress ground-quad rendering.
	//
	// Obstacle shape char meanings:
	//   X  — cannot build, do NOT render ground tile
	//   H  — obstacle operation tile (render ground + tag for objective window)
	//   %  — ignore / transparent (render ground tile normally)
	//   .  — buildable after obstacle cleared (render ground tile normally)
	//
	// Special-ride shape (IsSpecial=1): any non-space / non-dot = ride footprint
	//   → suppress ground tile (ride mesh sits there instead)

	private readonly struct FootprintMask
	{
		/// <summary>Absolute (tx,ty) positions where no ground quad should render.</summary>
		public readonly HashSet<(int tx, int ty)> NoBuild;

		/// <summary>Absolute (tx,ty) positions that are H (obstacle operation) tiles.</summary>
		public readonly HashSet<(int tx, int ty)> Operation;

		public FootprintMask( HashSet<(int tx, int ty)> noBuild, HashSet<(int tx, int ty)> op )
		{ NoBuild = noBuild; Operation = op; }
	}

	/// <summary>
	/// Scans obstacle and special-ride SAMs for the current level and returns
	/// two tile-position sets used to mask ground rendering in BuildTileFloor.
	/// </summary>
	private FootprintMask BuildFootprintMask()
	{
		var noBuild   = new HashSet<(int, int)>();
		var operation = new HashSet<(int, int)>();
		var level     = CurrentLevel;

		// ── Obstacles ────────────────────────────────────────────────────────
		var obsAbs = _fs.GetAbsolutePath( $"levels/{level}/obstacles" );
		if ( System.IO.Directory.Exists( obsAbs ) )
		{
			foreach ( var wadAbs in System.IO.Directory.GetFiles( obsAbs, "*.wad" ) )
			{
				var name    = System.IO.Path.GetFileNameWithoutExtension( wadAbs );
				var samPath = $"levels/{level}/obstacles/{name}/{name}.sam";
				if ( !_fs.FileExists( samPath ) ) continue;

				var obj = SamLoader.LoadObject( samPath, "obstacle" );
				if ( obj == null || !obj.IsObstacle || obj.Obstacle == null ) continue;

				// ShapeOffsetX → ty (east-west / column axis)
				// ShapeOffsetY → tx (north-south / row axis)
				ApplyObstacleShape( obj.Shape,
					obj.Obstacle.ShapeOffsetX, obj.Obstacle.ShapeOffsetY,
					noBuild, operation );
			}
		}

		// ── Special rides (IsSpecial = 1, fixed placement) ────────────────────
		var ridesAbs = _fs.GetAbsolutePath( $"levels/{level}/rides" );
		if ( System.IO.Directory.Exists( ridesAbs ) )
		{
			foreach ( var wadAbs in System.IO.Directory.GetFiles( ridesAbs, "*.wad" ) )
			{
				var name    = System.IO.Path.GetFileNameWithoutExtension( wadAbs );
				var samPath = $"levels/{level}/rides/{name}/{name}.sam";
				if ( !_fs.FileExists( samPath ) ) continue;

				var obj = SamLoader.LoadObject( samPath, "ride" );
				if ( obj == null || !obj.IsSpecial ) continue;

				// EngineMapOffsetX = west/left edge → ty
				// EngineMapOffsetY = south/bottom edge → tx minimum
				int offTy = obj.EngineMapOffsetX;
				int offTx = obj.EngineMapOffsetY;

				// Count total rows in shape to flip Y (same bottom-left origin as obstacles)
				int totalRows = CountShapeRows( obj.Shape );
				if ( totalRows == 0 ) continue;

				foreach ( var cell in PlacementValidator.ParseShape( obj.Shape ) )
				{
					int tx = offTx + (totalRows - 1 - cell.Dy);  // flip: row 0 = north
					int ty = offTy + cell.Dx;
					noBuild.Add( (tx, ty) );
				}
			}
		}

		GD.Print( $"[LevelLoader] Footprint mask: {noBuild.Count} blocked, {operation.Count} operation tiles" );
		return new FootprintMask( noBuild, operation );
	}

	/// <summary>
	/// Counts the number of text rows inside the --- delimiters of a shape block.
	/// Used to compute the Y-flip: row 0 (text top) = northernmost tile.
	/// </summary>
	private static int CountShapeRows( string shape )
	{
		if ( string.IsNullOrEmpty( shape ) ) return 0;
		bool inside = false;
		int count = 0;
		foreach ( var rawLine in shape.Split( '\n' ) )
		{
			var line = rawLine.TrimEnd( '\r' );
			if ( line == "---" )
			{
				if ( !inside ) { inside = true; continue; }
				break;
			}
			if ( inside ) count++;
		}
		return count;
	}

	/// <summary>
	/// Parses an obstacle shape block and stamps X/H tile positions into the output sets.
	///
	/// Coordinate conventions (game origin = bottom-left, Y increases northward):
	///   offX (ShapeOffsetX) = west/left edge  → ty axis
	///   offY (ShapeOffsetY) = south/bottom edge → tx axis (minimum tx in shape)
	///
	/// Text rows run top-to-bottom (row 0 = northernmost = offY + totalRows - 1).
	/// We collect all inner lines first to know totalRows, then stamp with flipped row index.
	/// </summary>
	private static void ApplyObstacleShape(
		string shape, int offX, int offY,
		HashSet<(int tx, int ty)> noBuild,
		HashSet<(int tx, int ty)> operation )
	{
		if ( string.IsNullOrEmpty( shape ) ) return;

		// First pass: collect lines between the --- delimiters
		var lines  = new System.Collections.Generic.List<string>();
		bool inside = false;
		foreach ( var rawLine in shape.Split( '\n' ) )
		{
			var line = rawLine.TrimEnd( '\r' );
			if ( line == "---" )
			{
				if ( !inside ) { inside = true; continue; }
				break;
			}
			if ( inside ) lines.Add( line );
		}

		// Second pass: stamp with Y-flipped row index
		// row 0 (text top) = northernmost → tx = offY + (totalRows - 1)
		// row N (text bottom) = southernmost → tx = offY + 0
		int totalRows = lines.Count;
		for ( int row = 0; row < totalRows; row++ )
		{
			int tx = offY + (totalRows - 1 - row);   // flip: south edge = offY
			var line = lines[row];
			for ( int col = 0; col < line.Length; col++ )
			{
				int ty = offX + col;
				switch ( line[col] )
				{
					case 'X': noBuild.Add( (tx, ty) );   break;
					case 'H': operation.Add( (tx, ty) ); break;
					// '%', '.', ' ' → render ground tile normally
				}
			}
		}
	}
}
