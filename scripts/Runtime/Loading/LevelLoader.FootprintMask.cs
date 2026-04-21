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
	//   %  — obstacle does not interfere with the terrain tile; render ground normally
	//   .  — same as %, typically seen in AfterShape blocks after the obstacle is opened/cleared
	//   H  — obstacle operation tile; obstacle owns the tile so the ground should not render
	//   X  — non-buildable obstacle-owned tile; do not render ground tile
	//   other authored chars (e.g. ',' '@') also mean the obstacle owns that tile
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
	private FootprintMask BuildFootprintMask( int parkMinTx, int parkMinTy )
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
					parkMinTx, parkMinTy,
					obj.Obstacle.ShapeOffsetX, obj.Obstacle.ShapeOffsetY,
					noBuild, operation );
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
	/// Parses an obstacle shape block and stamps obstacle-owned tile positions into the output sets.
	///
	/// Coordinate conventions (game origin = bottom-left, Y increases northward):
	///   offX (ShapeOffsetX) = west/left edge  → ty axis
	///   offY (ShapeOffsetY) = south/bottom edge → tx axis (minimum tx in shape)
	///
	/// Text rows run top-to-bottom (row 0 = northernmost = offY + totalRows - 1).
	/// We collect all inner lines first to know totalRows, then stamp with flipped row index.
	/// </summary>
	private static void ApplyObstacleShape(
		string shape,
		int parkMinTx, int parkMinTy,
		int offX, int offY,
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

		// Second pass: stamp with Y-flipped row index.
		//
		// ShapeOffsetX/Y are authored in playable-park coordinates, not the raw
		// 128x128 base.map storage space. The released maps reserve a sentinel
		// entrance tile at (0,0), while the resolved terrain play rect for the
		// shipped parks starts at minTx=4, minTy=0. Translate the shape through the
		// same play-rect origin used by the floor and heightfield so obstacle-owned
		// cells line up with the rendered park without any empirical bias.
		//
		// row 0 (text top) = northernmost → tx = parkMinTx + offY + (totalRows - 1)
		// row N (text bottom) = southernmost → tx = parkMinTx + offY + 0
		int totalRows = lines.Count;
		for ( int row = 0; row < totalRows; row++ )
		{
			int tx = parkMinTx + offY + (totalRows - 1 - row);
			var line = lines[row];
			for ( int col = 0; col < line.Length; col++ )
			{
				int ty = parkMinTy + offX + col;
				char tileType = line[col];
				switch ( tileType )
				{
					case '%':
					case '.':
					case ' ':
						// Obstacle does not consume the terrain tile; keep the floor visible.
						break;
					case 'H':
						operation.Add( (tx, ty) );
						noBuild.Add( (tx, ty) );
						break;
					default:
						// X and every other authored obstacle marker mean the obstacle owns the tile.
						noBuild.Add( (tx, ty) );
						break;
				}
			}
		}
	}
}
