using Godot;
using System.Collections.Generic;
using System.Linq;

public partial class LevelLoader
{
	// ── Footprint mask ─────────────────────────────────────────────────────────
	//
	// Reads obstacle and special-ride SAM files to determine logical tile ownership.
	// Ownership is used for placement/debug metadata and lighting, not to cut holes in terrain.
	//
	// Obstacle shape markers:
	//   %  — obstacle does not own the tile
	//   .  — empty ground in AfterShape, including breaches through walls
	//   H  — operation tile; obstacle owns the tile
	//   X  — non-buildable obstacle-owned tile
	//   other authored chars (e.g. ',' '@') also mark obstacle-owned tiles
	//
	// Special-ride shape (IsSpecial=1): any non-space / non-dot = ride footprint
	//   → records occupancy; floor rendering is decided from the terrain map.

	private sealed class ObstacleFootprintData
	{
		public readonly HashSet<Vector2I> AllOwnedTiles = new();
		public readonly HashSet<Vector2I> OperationTiles = new();
		public readonly HashSet<Vector2I> EmptyTiles = new();
		public readonly Dictionary<string, HashSet<Vector2I>> ClearedGround = new( System.StringComparer.OrdinalIgnoreCase );
		public readonly Dictionary<string, HashSet<Vector2I>> PassageTiles =
			new( System.StringComparer.OrdinalIgnoreCase );
		public readonly Dictionary<string, HashSet<Vector2I>> DeckTilesByWadName =
			new( System.StringComparer.OrdinalIgnoreCase );
		public readonly Dictionary<string, HashSet<Vector2I>> OwnedTilesByWadName =
			new( System.StringComparer.OrdinalIgnoreCase );
		// What the obstacle still owns once its script has cleared it (AfterShape).
		public readonly Dictionary<string, HashSet<Vector2I>> ClearedTilesByWadName =
			new( System.StringComparer.OrdinalIgnoreCase );

		public HashSet<Vector2I> GetOwnedTiles( string wadName )
			=> OwnedTilesByWadName.TryGetValue( wadName, out var tiles )
				? tiles
				: new HashSet<Vector2I>();
	}

	/// <summary>
	/// Scans obstacle SAMs for the current level and returns the authored obstacle-owned
	/// tile coverage used both by floor masking and obstacle brightness.
	/// </summary>
	private ObstacleFootprintData BuildObstacleFootprints( int parkMinTx, int parkMinTy )
	{
		var footprints = new ObstacleFootprintData();
		var level = CurrentLevel;

		// ── Obstacles ────────────────────────────────────────────────────────
		var obsAbs = _fs.GetAbsolutePath( $"levels/{level}/obstacles" );
		if ( System.IO.Directory.Exists( obsAbs ) )
		{
			foreach ( var wadAbs in System.IO.Directory.GetFiles( obsAbs, "*.wad", OpenTP.GameFolders.AnyCase ) )
			{
				var name    = System.IO.Path.GetFileNameWithoutExtension( wadAbs );
				var samPath = $"levels/{level}/obstacles/{name}/{name}.sam";
				if ( !_fs.FileExists( samPath ) ) continue;

				var obj = SamLoader.LoadObject( samPath, "obstacle" );
				if ( obj == null || !obj.IsObstacle || obj.Obstacle == null ) continue;

				// ShapeOffsetX → ty (east-west / column axis)
				// ShapeOffsetY → tx (north-south / row axis)
				CollectObstacleShape( name, obj.Shape,
					parkMinTx, parkMinTy,
					obj.Obstacle.ShapeOffsetX, obj.Obstacle.ShapeOffsetY,
					footprints );

				// The deck an opened bridge leaves: the ',' cells of the cleared shape.
				var cleared = new ObstacleFootprintData();
				CollectObstacleShape( name, obj.Obstacle.AfterShape,
					parkMinTx, parkMinTy,
					obj.Obstacle.ShapeOffsetX, obj.Obstacle.ShapeOffsetY,
					cleared );
				footprints.ClearedTilesByWadName[name] = cleared.AllOwnedTiles;
				// 00419f49, 0041aeb6..0041aef8. A dot (0098df88, type 0)
				// clears owned ground. A percent (0098e000) leaves the map alone.
				cleared.EmptyTiles.IntersectWith( footprints.GetOwnedTiles( name ) );
				if ( cleared.EmptyTiles.Count > 0 ) footprints.ClearedGround[name] = cleared.EmptyTiles;
				if ( cleared.DeckTilesByWadName.TryGetValue( name, out var deck ) )
					footprints.DeckTilesByWadName[name] = deck;
				if ( cleared.PassageTiles.TryGetValue( name, out var passage ) )
					footprints.PassageTiles[name] = passage;
			}
		}
		GD.Print(
			$"[LevelLoader] Obstacle footprints: {footprints.AllOwnedTiles.Count} owned, " +
			$"{footprints.OperationTiles.Count} operation tiles across {footprints.OwnedTilesByWadName.Count} obstacle(s)" );
		return footprints;
	}

	// Nothing is built on an obstacle until its script has cleared it.
	private void BlockObstacleTiles( ObstacleFootprintData footprints )
	{
		foreach ( var (name, tiles) in footprints.OwnedTilesByWadName )
		{
			_terrainModule.SetObstacleTiles( name, tiles );
			if ( GetNodeOrNull<GodotRideVM>( $"obstacles/{name}/{name}_rse" ) is not { } vm ) continue;
			var after = footprints.ClearedTilesByWadName.GetValueOrDefault( name ) ?? [];
			// A works site going up clears nothing.
			vm.ObstaclePresentationActive += active => _terrainModule.SetObstacleTiles( name, active || vm.SettingUp ? tiles : after );
		}
	}

	private static HashSet<Vector2I> BuildFootprintMask( ObstacleFootprintData footprints )
		=> new( footprints.AllOwnedTiles );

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
	private static void CollectObstacleShape(
		string wadName,
		string shape,
		int parkMinTx, int parkMinTy,
		int offX, int offY,
		ObstacleFootprintData footprints )
	{
		if ( string.IsNullOrEmpty( shape ) ) return;

		// First pass: collect lines between the --- delimiters
		var lines  = new System.Collections.Generic.List<string>();
		bool inside = false;
		// ParseShapeBlock ends at the newline before the closing delimiter.
		// Its final split token is not an extra southern row.
		foreach ( var rawLine in shape.TrimEnd( '\r', '\n' ).Split( '\n' ) )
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
		if ( !footprints.OwnedTilesByWadName.TryGetValue( wadName, out var tilesForWad ) )
		{
			tilesForWad = new HashSet<Vector2I>();
			footprints.OwnedTilesByWadName[wadName] = tilesForWad;
		}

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
					case '.':
						footprints.EmptyTiles.Add( new Vector2I( tx, ty ) );
						break;
					case '%':
					case ' ':
						// Obstacle does not consume the terrain tile; keep the floor visible.
						break;
					case 'H':
					{
						var coord = new Vector2I( tx, ty );
						footprints.OperationTiles.Add( coord );
						footprints.AllOwnedTiles.Add( coord );
						tilesForWad.Add( coord );
						break;
					}
					default:
					{
						// 0098dfac and 0098dfe8 map '@' to a normal path and ',' to a deck.
						if ( tileType is ',' or '@' )
						{
							var passages = tileType == '@' ? footprints.PassageTiles : footprints.DeckTilesByWadName;
							if ( !passages.TryGetValue( wadName, out var deck ) )
								passages[wadName] = deck = new HashSet<Vector2I>();
							deck.Add( new Vector2I( tx, ty ) );
						}

						// X and every other authored obstacle marker mean the obstacle owns the tile.
						var coord = new Vector2I( tx, ty );
						footprints.AllOwnedTiles.Add( coord );
						tilesForWad.Add( coord );
						break;
					}
				}
			}
		}
	}

	internal void ClearObstacleGround( Vector2I cell ) => _terrainModule.ClearObstacleGround( cell );

	internal void OpenObstaclePaths( IEnumerable<Vector2I> cells ) => _terrainModule.OpenObstaclePaths( cells );

	private void AttachObstacleFootprintMetadata( ObstacleFootprintData footprints )
	{
		var obstaclesRoot = GetNodeOrNull<Node3D>( "obstacles" );
		if ( obstaclesRoot == null )
			return;

		foreach ( Node child in obstaclesRoot.GetChildren() )
		{
			if ( child is not Node3D obstacleNode )
				continue;

			string wadKey = obstacleNode.HasMeta( "dbg_obstacle_wad" )
				? obstacleNode.GetMeta( "dbg_obstacle_wad" ).AsString()
				: obstacleNode.Name;
			if ( string.IsNullOrWhiteSpace( wadKey ) )
				wadKey = obstacleNode.Name;

			if ( footprints.ClearedGround.TryGetValue( wadKey, out var empty ) )
				obstacleNode.SetMeta( "obstacle_ground", new Godot.Collections.Array<Vector2I>( empty ) );
			if ( footprints.PassageTiles.TryGetValue( wadKey, out var passage ) )
				obstacleNode.SetMeta( "obstacle_paths", new Godot.Collections.Array<Vector2I>( passage ) );
			if ( footprints.DeckTilesByWadName.TryGetValue( wadKey, out var deck ) )
				obstacleNode.SetMeta( "bridge_deck", new Godot.Collections.Array<Vector2I>( deck ) );

			if ( !footprints.OwnedTilesByWadName.TryGetValue( wadKey, out var tiles ) )
				continue;

			// World-space obstacle MD2s bake the placement into their vertices.
			// Anchor their RSE voices to the SAM footprint, not the scene origin.
			if ( tiles.Count > 0 && obstacleNode.GetNodeOrNull<ParkSoundEmitter>( "ParkSounds" ) is {} emitter )
			{
				var centers = tiles.Select( tile =>
				{
					var point = OpenTP.Simulation.World.ParkMapTransform.TileCenter(
						tile.X, tile.Y, _bbMinTx, _bbMinTy, TileGrid.TileWorldSize );
					return ToGlobal( new Vector3( point.X, 0, point.Z ) );
				} ).ToArray();
				var position = centers.Aggregate( Vector3.Zero, (sum, point) => sum + point ) / centers.Length;
				// Keep the normal hearing range beyond the outer tiles of large obstacles.
				emitter.FootprintRadius = centers.Max( point => position.DistanceTo( point ) );
				if ( TryGetTerrainHeightAtWorldXZ( position.X, position.Z, out float y ) )
					position.Y = y;
				emitter.GlobalPosition = position;
			}

			obstacleNode.SetMeta( "dbg_obstacle_footprint_key", wadKey );
			obstacleNode.SetMeta( "dbg_obstacle_owned_tile_count", tiles.Count );
			obstacleNode.SetMeta( "dbg_obstacle_operation_tile_count",
				tiles.Count( tile => footprints.OperationTiles.Contains( tile ) ) );
		}
	}
}
