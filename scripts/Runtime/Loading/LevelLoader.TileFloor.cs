using System;
using Godot;
using System.Collections.Generic;
using System.Linq;

public partial class LevelLoader
{
	private const float FloorTerrainClearanceY = -0.01f;
	private const float FloorTileBrightness = 1.0f;
	private const float LockedHoardingTileBrightness = 0.33f;

	private readonly Dictionary<Vector2I, ParkTerrainRuntime.TerrainFloorTileInfo> _floorTilesByMapCoord = new();

	private static readonly Dictionary<string, string> DefaultTileTextureByLevel =
		new( System.StringComparer.OrdinalIgnoreCase )
		{
			["jungle"] = "terrain.wad/textures/jgr_bas1.wct",
			["hallow"] = "terrain.wad/textures/hrk_bas1.wct",
			["fantasy"] = "terrain.wad/textures/jgr_bas1.wct",
			["space"] = "terrain.wad/textures/sfl_bas1.wct",
			["science"] = "sharetex.wad/base1.fsh",
			["water"] = "terrain.wad/proc_text/bas1.fsh",
			["arabian"] = "Sharetex.wad/an_g04.fsh",
		};

	private static readonly Dictionary<string, string[]> GroundTileVariantNamesByLevel =
		new( System.StringComparer.OrdinalIgnoreCase )
		{
			["jungle"] = new[] { "jgr_bas1", "jgr_bas2", "jgr_bas3", "jgr_bas4", "jgr_bas5", "jgr_bas6" },
			["fantasy"] = new[] { "jgr_bas1", "jgr_bas2", "jgr_bas3", "jgr_bas4", "jgr_bas5", "jgr_bas6" },
			["hallow"] = new[] { "hrk_bas1", "hrk_bas2", "hrk_bas3", "hrk_bas4", "hrk_bas5", "hrk_bas6" },
			["space"] = new[] { "sfl_bas1", "sfl_bas2", "sfl_bas3", "sfl_bas4", "sfl_bas5", "sfl_bas6" },
			["science"] = new[] { "base1" },
			["water"] = new[] { "base1", "base2" },
			["arabian"] = new[] { "an_g04" },
		};

	// ── Bounding box ──────────────────────────────────────────────────────────

	private void ComputeBoundingBox( string terrainWadBase )
	{
		var mapPath = $"{terrainWadBase}/base.map";
		if ( !_fs.FileExists( mapPath ) ) return;

		TileGrid grid;
		try { grid = TileGrid.FromBytes( _fs.ReadAllBytes( mapPath ) ); }
		catch { return; }

		if ( !TryResolveTerrainPlayRect( terrainWadBase, grid, out int minTx, out int maxTx, out int minTy, out int maxTy, out _ ) )
			return;

		_bbMinTx = minTx; _bbMaxTx = maxTx;
		_bbMinTy = minTy; _bbMaxTy = maxTy;

		const float TS = TileGrid.TileWorldSize;
		long sumTx = 0, sumTy = 0, count = 0;
		for ( int ty = 0; ty < TileGrid.Height; ty++ )
		for ( int tx = 0; tx < TileGrid.Width;  tx++ )
		{
			if ( grid.GetRaw( tx, ty ) != 0x08 || ( tx == 0 && ty == 0 ) ) continue;
			sumTx += tx; sumTy += ty; count++;
		}
		if ( count > 0 )
			_entranceWorld = new Vector2(
				( (float)sumTy / count - _bbMinTy ) * TS,
				-( (float)sumTx / count - _bbMinTx ) * TS );
	}

	private static bool TryGetActiveMapRect( TileGrid grid, out int minTx, out int maxTx, out int minTy, out int maxTy )
	{
		if ( TryGetBoundaryHeuristicRect( grid, out minTx, out maxTx, out minTy, out maxTy ) )
			return true;

		minTx = TileGrid.Width;
		maxTx = -1;
		minTy = TileGrid.Height;
		maxTy = -1;

		for ( int ty = 0; ty < TileGrid.Height; ty++ )
		for ( int tx = 0; tx < TileGrid.Width; tx++ )
		{
			if ( grid.GetRaw( tx, ty ) == 0x00 )
				continue;

			if ( tx < minTx ) minTx = tx;
			if ( tx > maxTx ) maxTx = tx;
			if ( ty < minTy ) minTy = ty;
			if ( ty > maxTy ) maxTy = ty;
		}

		if ( maxTx >= minTx && maxTy >= minTy )
			return true;

		return false;
	}

	private static bool TryGetBoundaryHeuristicRect( TileGrid grid, out int minTx, out int maxTx, out int minTy, out int maxTy )
	{
		minTx = -1;
		maxTx = -1;
		minTy = -1;
		maxTy = -1;

		var rowCount = new int[TileGrid.Height];
		var colCount = new int[TileGrid.Width];
		for ( int ty = 0; ty < TileGrid.Height; ty++ )
		for ( int tx = 0; tx < TileGrid.Width; tx++ )
		{
			if ( grid.GetRaw( tx, ty ) != 0x01 )
				continue;

			rowCount[ty]++;
			colCount[tx]++;
		}

		int maxCount = 0;
		for ( int i = 0; i < TileGrid.Height; i++ ) if ( rowCount[i] > maxCount ) maxCount = rowCount[i];
		for ( int i = 0; i < TileGrid.Width; i++ ) if ( colCount[i] > maxCount ) maxCount = colCount[i];
		if ( maxCount == 0 )
			return false;

		int threshold = Math.Max( 5, (int)( maxCount * 0.45f ) );
		for ( int ty = 0; ty < TileGrid.Height; ty++ ) { if ( rowCount[ty] >= threshold ) { minTy = ty; break; } }
		for ( int ty = TileGrid.Height - 1; ty >= 0; ty-- ) { if ( rowCount[ty] >= threshold ) { maxTy = ty; break; } }
		for ( int tx = 0; tx < TileGrid.Width; tx++ ) { if ( colCount[tx] >= threshold ) { minTx = tx; break; } }
		for ( int tx = TileGrid.Width - 1; tx >= 0; tx-- ) { if ( colCount[tx] >= threshold ) { maxTx = tx; break; } }
		return minTy >= 0 && maxTy >= 0 && minTx >= 0 && maxTx >= 0;
	}

	// ── Tile floor ────────────────────────────────────────────────────────────

	private void BuildTileFloor( string terrainWadBase, Dictionary<string, ImageTexture> texCache, Node3D parent )
	{
		_floorTilesByMapCoord.Clear();
		_floorQuads.Clear();
		_terrainModule.ClearLoadedTerrain( CurrentLevel );

		var mapPath = $"{terrainWadBase}/base.map";
		if ( !_fs.FileExists( mapPath ) )
		{
			GD.Print( $"[LevelLoader] No base.map — skipping floor" );
			return;
		}

		TileGrid grid;
		try { grid = TileGrid.FromBytes( _fs.ReadAllBytes( mapPath ) ); }
		catch ( System.Exception ex ) { GD.PrintErr( $"[LevelLoader] base.map error: {ex.Message}" ); return; }

		const float Y  = 0.02f;
		const float TS = TileGrid.TileWorldSize;

		if ( !TryResolveTerrainPlayRect( terrainWadBase, grid, out int bbMinTx, out int bbMaxTx, out int bbMinTy, out int bbMaxTy, out var heightField ) ||
			 heightField == null )
		{
			GD.PrintErr( "[LevelLoader] No heightfield-aligned terrain rect — skipping floor" );
			return;
		}

		int floorTileWidth = heightField.Width;
		int floorTileHeight = heightField.Depth;
		_terrainModule.BeginLoad( CurrentLevel, grid, bbMinTx, bbMaxTx, bbMinTy, bbMaxTy );

		var groundMaterials = LoadGroundTileMaterials( terrainWadBase, texCache, floorTileWidth, floorTileHeight );

		// Obstacle SAMs drive occupancy metadata and lighting; floor visibility follows terrain attributes.
		var obstacleFootprints = BuildObstacleFootprints( bbMinTx, bbMinTy );
		var mask = BuildFootprintMask( obstacleFootprints );
		AttachObstacleFootprintMetadata( obstacleFootprints );

		var wideWaterOpenings = BuildWideWaterOpeningEdgeMask( grid, bbMinTx, bbMaxTx, bbMinTy, bbMaxTy );
		var exteriorEmptyTiles = BuildExteriorEmptyTileMask( grid, bbMinTx, bbMaxTx, bbMinTy, bbMaxTy, wideWaterOpenings );
		var visualLocks = BuildLockedTileMask(
			CurrentLevel,
			grid,
			bbMinTx,
			bbMaxTx,
			bbMinTy,
			bbMaxTy,
			EnumerateFloorCandidateCoords( bbMinTx, bbMaxTx, bbMinTy, bbMaxTy ) );
		var floorLockedHoardingTiles = new HashSet<Vector2I>( visualLocks );
		var pathLockedHoardingTiles = BuildLockedTileMask(
			CurrentLevel,
			grid,
			bbMinTx,
			bbMaxTx,
			bbMinTy,
			bbMaxTy,
			EnumerateBaseAttrCandidateCoords( grid, bbMinTx, bbMaxTx, bbMinTy, bbMaxTy, 0x03 ) );
		var obstacleLockedTiles = BuildLockedTileMask(
			CurrentLevel,
			grid,
			bbMinTx,
			bbMaxTx,
			bbMinTy,
			bbMaxTy,
			obstacleFootprints.AllOwnedTiles );
		floorLockedHoardingTiles.RemoveWhere( coord =>
		{
			byte baseAttr = (byte)( grid.GetRaw( coord.X, coord.Y ) & 0x7f );
			return baseAttr is not (0x00 or 0x01 or 0x08) ||
				   ( baseAttr == 0x01 && wideWaterOpenings.Contains( coord ) ) ||
				   ( baseAttr == 0x00 && exteriorEmptyTiles.Contains( coord ) );
		} );
		// Object placement also accepts raw path cells (0x03).
		floorLockedHoardingTiles.UnionWith( pathLockedHoardingTiles );
		_terrainModule.SetLockedHoardingTiles( floorLockedHoardingTiles );
		ApplyParkLockBrightnessMask( floorLockedHoardingTiles, pathLockedHoardingTiles, obstacleLockedTiles );

		// ── Debug tile groups (plain colours, all hidden) ─────────────────────
		var dbgEmpty     = MakeTileGroup( "empty",      MakeSolidColour(  60, 160,  60 ), false );
		var dbgPath      = MakeTileGroup( "path",       MakeSolidColour( 160, 150, 130 ), false );
		var dbgEntrance  = MakeTileGroup( "entrance",   MakeSolidColour(  80, 200, 220 ), false );
		var dbgObsMap    = MakeTileGroup( "obstacle",   MakeSolidColour( 140, 100,  60 ), false );
		var dbgBoundary  = MakeTileGroup( "boundary",   MakeSolidColour( 200,  30,  30 ), false );
		var dbgObstacleOwned = MakeTileGroup( "obstacle_owned", MakeSolidColour( 120, 0, 0 ), false );
		var dbgOperation = MakeTileGroup( "operation",  MakeSolidColour( 220, 140,   0 ), false );  // H tiles

		var tilesNode = new Node3D { Name = "tiles" };
		parent.AddChild( tilesNode );

		var drawableFloor = EnumerateFloorCandidateCoords( bbMinTx, bbMaxTx, bbMinTy, bbMaxTy )
			.Where( cell => (heightField.GetCellFlags( cell.Y - bbMinTy, cell.X - bbMinTx ) & 1u) == 0 ).ToHashSet();
		var regions = PrepareMissionPreview( visualLocks, floorLockedHoardingTiles, drawableFloor );
		var floorBatches = new Dictionary<FloorTileBatchKey, FloorTileBatch>();
		var terrainCoverage = new GroundProjection( GetNode<Node3D>( "terrain" ), bbMinTx, bbMinTy );
		var covers = new Dictionary<Vector2I, Dictionary<FloorTileBatchKey, FloorTileBatch>>();
		var obstacleFloors = new List<(Node3D Root, Dictionary<FloorTileBatchKey, FloorTileBatch> Batches)>();
		foreach ( var (name, cells) in obstacleFootprints.OwnedTilesByWadName )
		{
			var obstacle = GetNodeOrNull<Node3D>( $"obstacles/{name}" );
			if ( obstacle == null ) continue;
			var projection = new GroundProjection( obstacle, bbMinTx, bbMinTy );
			var covered = cells.Where( c => c.X >= bbMinTx && c.X <= bbMaxTx && c.Y >= bbMinTy && c.Y <= bbMaxTy &&
				(projection[c] | terrainCoverage[c]) == ulong.MaxValue &&
				(heightField.GetCellFlags( c.Y - bbMinTy, c.X - bbMinTx ) & 1u) == 0 ).ToArray();
			if ( covered.Length == 0 ) continue;
			var vm = obstacle.GetNodeOrNull<GodotRideVM>( $"{name}_rse" );
			if ( vm == null ) continue;
			var cover = new Node3D { Name = $"ground_{name}", Visible = !obstacle.IsVisibleInTree() };
			tilesNode.AddChild( cover );
			var group = new Dictionary<FloorTileBatchKey, FloorTileBatch>();
			foreach ( var cell in covered ) covers[cell] = group;
			obstacleFloors.Add( (cover, group) );
			bool active = true;
			void UpdateCover()
			{
				if ( GodotObject.IsInstanceValid( cover ) ) cover.Visible = !active || !obstacle.IsVisibleInTree();
			}
			obstacle.VisibilityChanged += UpdateCover;
			vm.ObstaclePresentationActive += value =>
			{
				active = value;
				UpdateCover();
				// Restore tiles when a removable obstacle has finished clearing.
				// Leave the controller and all simulation state intact.
				if ( obstacle.GetMeta( "dbg_delete_after_use", false ).AsBool() )
					foreach ( var child in obstacle.GetChildren() )
						if ( child is MeshInstance3D mesh ) mesh.Visible = active;
			};
			GD.Print( $"[LevelLoader] Ground coverage: {name} ({covered.Length}/{cells.Count} cells)" );
		}
		int realTileCount = 0;

		// ── Tile loop ─────────────────────────────────────────────────────────
		for ( int ty = bbMinTy; ty <= bbMaxTy; ty++ )
		for ( int tx = bbMinTx; tx <= bbMaxTx; tx++ )
		{
			var attr = grid.GetRaw( tx, ty );
			bool hasObstacle = ( attr & 0x80 ) != 0;
			byte baseAttr = (byte)( attr & 0x7f );
			int rtx  = tx - bbMinTx, rty = ty - bbMinTy;
			var tileOrigin = OpenTP.Simulation.World.ParkMapTransform.TileOrigin( tx, ty, bbMinTx, bbMinTy, TS );
			float x0 = tileOrigin.X, x1 = x0 + TS;
			float z0 = tileOrigin.Z, z1 = z0 - TS;
			bool nearBoundary = IsNearBoundaryTile( grid, tx, ty, bbMinTx, bbMaxTx, bbMinTy, bbMaxTy );
			bool isOuterBoundaryTile = baseAttr == 0x01 && IsOuterBoundaryTile( tx, ty, bbMinTx, bbMaxTx, bbMinTy, bbMaxTy );
			bool isBoundaryRiverTile = isOuterBoundaryTile && wideWaterOpenings.Contains( new Vector2I( tx, ty ) );
			bool isExteriorEmptyTile = baseAttr == 0x00 && exteriorEmptyTiles.Contains( new Vector2I( tx, ty ) );
			bool isEntranceBoundaryTile = baseAttr == 0x01 && OpenTP.Simulation.World.ParkMapTransform.IsBoundaryRunAdjacentToEntrance(
				tx, ty, ( x, y ) => (byte)( grid.GetRaw( x, y ) & 0x7f ) );
			var coord = new Vector2I( tx, ty );
			bool lockedByHoarding = floorLockedHoardingTiles.Contains( coord );
			bool blockedByObstacleShape = mask.Contains( new Vector2I( tx, ty ) );
			bool isOpTile = obstacleFootprints.OperationTiles.Contains( new Vector2I( tx, ty ) );
			if ( !TryGetTerrainTileHeights( heightField, bbMinTx, bbMinTy, tx, ty, out var tileHeights ) )
			{
				GD.PrintErr( $"[LevelLoader] Missing terrain height sample for tile ({tx}, {ty})" );
				continue;
			}

			float tileY = tileHeights.CenterY;

			// Boundary: debug quad only.
			if ( baseAttr == 0x01 )
				AddQuad( dbgBoundary, x0, x1, z0, z1, tileY );

			// Debug: obstacle sub-tiles from base.map
			if ( hasObstacle )
				AddQuad( dbgObsMap, x0, x1, z0, z1, tileY );

			if ( baseAttr is 0x03 or 0x08 )
			{
				AddQuad( baseAttr == 0x08 ? dbgEntrance : dbgPath, x0, x1, z0, z1, tileY );
			}
			else if ( baseAttr is 0x00 or 0x01 )
			{
				// Obstacle SAM footprints describe occupancy; they are not terrain-hole masks.
				bool obstacleOwnedTile = baseAttr == 0x00 && blockedByObstacleShape;
				bool debugOpTile = baseAttr == 0x00 && isOpTile;

				// Debug quad for 0x00 (0x01 already queued above).
				if ( baseAttr == 0x00 )
				{
					if      ( obstacleOwnedTile ) AddQuad( dbgObstacleOwned, x0, x1, z0, z1, tileY );
					else if ( debugOpTile ) AddQuad( dbgOperation, x0, x1, z0, z1, tileY );
					else                 AddQuad( dbgEmpty,     x0, x1, z0, z1, tileY );
				}
			}

			// base.map describes map use. The rendered terrain cells come from
			// base.MD2 (terrain +0x2c), where bit 0 marks a cutout in the grid.
			// Keep the existing runtime tile registration independent of drawing.
			var floorMaterial = groundMaterials?.GetMaterial( rty, rtx );
			bool register = OpenTP.Simulation.World.ParkMapTransform.ShouldRenderFloorTile(
				baseAttr, isExteriorEmptyTile, isOuterBoundaryTile, isBoundaryRiverTile,
				isEntranceBoundaryTile, floorMaterial.HasValue );
			bool draw = drawableFloor.Contains( coord );
			if ( floorMaterial.HasValue && (register || draw) )
			{
				var batches = covers.GetValueOrDefault( coord, floorBatches );
				QueueFloorTile( batches, floorMaterial.Value.Material, floorMaterial.Value.Index,
					tx, ty, rtx, rty, tileHeights, nearBoundary, lockedByHoarding, draw, register, visualLocks.Contains( coord ), regions.GetValueOrDefault( coord ) );
				if ( draw ) realTileCount++;
			}

			// TODO: H tiles -> attach clickable operation/objective node
		}

		if ( groundMaterials != null )
		{
			int batchCount = 0;
			foreach ( var (cover, batches) in obstacleFloors )
				foreach ( var batch in batches.Values )
					batchCount += batch.Emit( cover ) > 0 ? 1 : 0;
			foreach ( var batch in floorBatches.Values )
				batchCount += batch.Emit( tilesNode, _floorQuads ) > 0 ? 1 : 0;

			GD.Print( $"[LevelLoader] Floor: {realTileCount} textured tile(s) in {batchCount} batch mesh instance(s)" );
		}
		else
		{
			GD.PrintErr( $"[LevelLoader] Floor: skipping textured tiles for '{CurrentLevel}' because no default tile texture was resolved" );
		}

		_terrainModule.InitializePathTiles( parent );
		if ( floorLockedHoardingTiles.Count > 0 || pathLockedHoardingTiles.Count > 0 || obstacleLockedTiles.Count > 0 )
			ApplyTerrainBrightnessMask();
		RefreshMissionPreview();

		// ── Emit debug node (hidden by default) ───────────────────────────────
		var debugNode = new Node3D { Name = "debug", Visible = false };
		parent.AddChild( debugNode );

		foreach ( var grp in new[] { dbgEmpty, dbgPath, dbgEntrance,
									  dbgObsMap, dbgBoundary, dbgObstacleOwned, dbgOperation } )
		{
			if ( grp.V.Count > 0 )
				EmitTileGroup( grp, grp.Tex!, debugNode );
		}

		// Coord labels go into debug as well
		BuildCoordLabels( bbMinTx, bbMaxTx, bbMinTy, bbMaxTy, Y + 0.05f, debugNode );
	}

	// ── Ground texture ────────────────────────────────────────────────────────

	private GroundTileMaterialSet? LoadGroundTileMaterials(
		string terrainWadBase,
		Dictionary<string, ImageTexture> texCache,
		int floorTileWidth,
		int floorTileHeight )
	{
		var textures = LoadGroundVariantTextures( texCache );
		if ( textures.Count == 0 )
			return null;

		var materials = new ShaderMaterial[textures.Count];
		for ( int i = 0; i < textures.Count; i++ )
			materials[i] = CreateFloorTileMaterial( textures[i].Texture );

		bool hasVariantMap = HasRecoveredLndVariantMap( terrainWadBase, floorTileWidth, floorTileHeight, materials.Length );
		GD.Print(
			$"[LevelLoader] Ground textures: {materials.Length} variant(s) [{string.Join( ", ", textures.ConvertAll( t => t.Name ) )}]" +
			( hasVariantMap ? " using base.lnd selector" : " using fallback variant" ) );
		return new GroundTileMaterialSet( materials, CurrentLevel );
	}

	private List<(string Name, ImageTexture Texture)> LoadGroundVariantTextures( Dictionary<string, ImageTexture> texCache )
	{
		var textures = new List<(string Name, ImageTexture Texture)>();
		var seen = new HashSet<string>( System.StringComparer.OrdinalIgnoreCase );

		if ( !string.IsNullOrWhiteSpace( CurrentLevel ) &&
			 GroundTileVariantNamesByLevel.TryGetValue( CurrentLevel, out var variantNames ) )
		{
			foreach ( var name in variantNames )
			{
				if ( !seen.Add( name ) )
					continue;

				if ( texCache.TryGetValue( name, out var texture ) && texture != null )
				{
					textures.Add( (name, texture) );
					continue;
				}

				texture = TryLoadGroundTextureByName( name );
				if ( texture != null )
					textures.Add( (name, texture) );
			}
		}

		if ( textures.Count == 0 )
		{
			var fallback = LoadGroundTexture();
			if ( fallback != null )
				textures.Add( ("fallback", fallback) );
		}

		return textures;
	}

	private ImageTexture? TryLoadGroundTextureByName( string name )
	{
		if ( string.IsNullOrWhiteSpace( CurrentLevel ) )
			return null;

		var candidates = new[]
		{
			$"levels/{CurrentLevel}/terrain.wad/textures/{name}.wct",
			$"levels/{CurrentLevel}/terrain.wad/textures/{name}.fsh",
			$"levels/{CurrentLevel}/terrain.wad/proc_tex/{name}.fsh",
			$"levels/{CurrentLevel}/sharetex.wad/{name}.wct",
			$"levels/{CurrentLevel}/sharetex.wad/{name}.fsh",
			$"levels/{CurrentLevel}/Sharetex.wad/{name}.wct",
			$"levels/{CurrentLevel}/Sharetex.wad/{name}.fsh",
		};

		foreach ( var candidate in candidates )
		{
			if ( !TpiLoader.TextureExists( candidate ) )
				continue;

			var texture = TpiLoader.LoadTexture( candidate );
			if ( texture != null )
				return texture;
		}

		return null;
	}

	private bool HasRecoveredLndVariantMap(
		string terrainWadBase,
		int floorTileWidth,
		int floorTileHeight,
		int variantCount )
	{
		if ( variantCount <= 1 || floorTileWidth <= 0 || floorTileHeight <= 0 )
			return false;

		var lndPath = $"{terrainWadBase}/base.lnd";
		if ( !_fs.FileExists( lndPath ) )
		{
			GD.Print( $"[LevelLoader] base.lnd not found at {lndPath}; ground variants use fallback texture" );
			return false;
		}

		GD.Print(
			"[LevelLoader] base.lnd variant selector disabled: exact bas1/bas2/... decoding is not recovered yet; " +
			"using fallback ground variant" );
		return false;
	}

	private ImageTexture? LoadGroundTexture()
	{
		if ( string.IsNullOrWhiteSpace( CurrentLevel ) )
		{
			GD.PrintErr( "[LevelLoader] Ground texture lookup failed: CurrentLevel is empty" );
			return null;
		}

		if ( !DefaultTileTextureByLevel.TryGetValue( CurrentLevel, out var relativePath ) )
		{
			GD.PrintErr( $"[LevelLoader] Ground texture lookup failed: no default tile mapping for level '{CurrentLevel}'" );
			return null;
		}

		var fullPath = $"levels/{CurrentLevel}/{relativePath}";
		if ( !TpiLoader.TextureExists( fullPath ) )
		{
			GD.PrintErr( $"[LevelLoader] Ground texture lookup failed: mapped texture '{fullPath}' does not exist" );
			return null;
		}

		var texture = TpiLoader.LoadTexture( fullPath );
		if ( texture == null )
		{
			GD.PrintErr( $"[LevelLoader] Ground texture lookup failed: could not load '{fullPath}'" );
			return null;
		}

		GD.Print( $"[LevelLoader] Ground texture: {fullPath}" );
		return texture;
	}

	private sealed class GroundTileMaterialSet
	{
		private readonly ShaderMaterial[] _materials;
		private readonly uint _levelSeed;

		public GroundTileMaterialSet( ShaderMaterial[] materials, string levelName )
		{
			_materials = materials;
			_levelSeed = HashLevelName( levelName );
		}

		public (int Index, ShaderMaterial Material)? GetMaterial( int tileX, int tileY )
		{
			if ( _materials.Length == 0 )
				return null;

			if ( _materials.Length == 1 )
				return ( 0, _materials[0] );

			uint hash = HashTileCoordinate( tileX, tileY );
			if ( hash % 100 < 90 )
				return ( 0, _materials[0] );

			int alternateCount = _materials.Length - 1;
			int index = 1 + (int)( ( hash / 100 ) % (uint)alternateCount );
			return ( index, _materials[index] );
		}

		private uint HashTileCoordinate( int tileX, int tileY )
		{
			unchecked
			{
				uint hash = _levelSeed;
				hash = ( hash ^ (uint)tileX ) * 16777619u;
				hash = ( hash ^ (uint)tileY ) * 16777619u;
				hash ^= hash >> 16;
				hash *= 2246822519u;
				hash ^= hash >> 13;
				hash *= 3266489917u;
				hash ^= hash >> 16;
				return hash;
			}
		}

		private static uint HashLevelName( string levelName )
		{
			unchecked
			{
				uint hash = 2166136261u;
				foreach ( char c in levelName ?? string.Empty )
					hash = ( hash ^ char.ToLowerInvariant( c ) ) * 16777619u;
				return hash == 0 ? 2166136261u : hash;
			}
		}
	}

	// ── Tile group helpers ────────────────────────────────────────────────────

	private sealed class TileGroup
	{
		public string Name;
		public ImageTexture? Tex;
		public bool Visible;
		public List<Vector3> V   = new();
		public List<Vector2> UV  = new();
		public List<int>     Idx = new();
		public TileGroup( string n, ImageTexture? t, bool vis ) { Name = n; Tex = t; Visible = vis; }
	}

	private readonly record struct FloorTileBatchKey( int MaterialIndex, int BrightnessKey, int Mission );

	private sealed class FloorTileBatch
	{
		private readonly int _materialIndex;
		private readonly int _brightnessKey;
		private readonly ShaderMaterial _sourceMaterial;
		private readonly float _brightness;
		private readonly PreviewRegion? _region;
		private readonly List<Vector3> _vertices = new();
		private readonly List<Vector2> _uvs = new();
		private readonly List<int> _indices = new();
		private readonly List<Vector2I> _cells = new();

		public FloorTileBatch( int materialIndex, int brightnessKey, ShaderMaterial sourceMaterial, float brightness, PreviewRegion? region )
		{
			_materialIndex = materialIndex;
			_brightnessKey = brightnessKey;
			_sourceMaterial = sourceMaterial;
			_brightness = brightness;
			_region = region;
		}

		public void AddTile( Vector2I cell, float x0, float x1, float z0, float z1, float y00, float y10, float y01, float y11 )
		{
			_cells.Add( cell );
			float yc = ( y00 + y10 + y01 + y11 ) * 0.25f;
			int b = _vertices.Count;
			_vertices.Add( new Vector3( x0, y00, z0 ) );
			_vertices.Add( new Vector3( x1, y10, z0 ) );
			_vertices.Add( new Vector3( x0, y01, z1 ) );
			_vertices.Add( new Vector3( x1, y11, z1 ) );
			_vertices.Add( new Vector3( ( x0 + x1 ) * 0.5f, yc, ( z0 + z1 ) * 0.5f ) );
			_uvs.Add( new Vector2( 0f, 0f ) );
			_uvs.Add( new Vector2( 1f, 0f ) );
			_uvs.Add( new Vector2( 0f, 1f ) );
			_uvs.Add( new Vector2( 1f, 1f ) );
			_uvs.Add( new Vector2( 0.5f, 0.5f ) );
			_indices.AddRange( new[] { b, b + 1, b + 4, b + 1, b + 3, b + 4, b + 3, b + 2, b + 4, b + 2, b, b + 4 } );
		}

		public int Emit( Node3D parent, Dictionary<Vector2I, FloorQuad>? quads = null )
		{
			if ( _vertices.Count == 0 )
				return 0;

			var vertices = _vertices.ToArray();
			var indices = _indices.ToArray();
			var arrays = new Godot.Collections.Array();
			arrays.Resize( (int)Mesh.ArrayType.Max );
			arrays[(int)Mesh.ArrayType.Vertex] = vertices;
			arrays[(int)Mesh.ArrayType.TexUV] = _uvs.ToArray();
			arrays[(int)Mesh.ArrayType.Normal] = RecalculateQuadNormals( vertices, indices );
			arrays[(int)Mesh.ArrayType.Color] = BuildWhiteVertexColors( vertices.Length );
			arrays[(int)Mesh.ArrayType.Index] = indices;

			var mesh = new ArrayMesh();
			mesh.AddSurfaceFromArrays( Mesh.PrimitiveType.Triangles, arrays );

			var material = (ShaderMaterial)_sourceMaterial.Duplicate();
			material.ResourceLocalToScene = true;
			material.SetShaderParameter( "TileBrightness", _brightness );
			_region?.Materials.Add( material );

			var inst = new MeshInstance3D
			{
				Name = $"floor_{_materialIndex}_{_brightnessKey}" + ( _region == null ? "" : $"_m{_region.Number}" ),
				Mesh = mesh,
				CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
			};
			inst.SetSurfaceOverrideMaterial( 0, material );
			parent.AddChild( inst );
			if ( quads != null )
				for ( int i = 0; i < _cells.Count; i++ )
					quads[_cells[i]] = new FloorQuad( inst, i * 5 );
			return _vertices.Count / 5;
		}
	}

	private static TileGroup MakeTileGroup( string name, ImageTexture? tex, bool visible )
		=> new( name, tex, visible );

	private static void AddQuad( TileGroup g, float x0, float x1, float z0, float z1, float y,
		float u0 = 0f, float u1 = 1f, float v0 = 0f, float v1 = 1f )
	{
		int b = g.V.Count;
		g.V.Add( new Vector3( x0, y, z0 ) ); g.V.Add( new Vector3( x1, y, z0 ) );
		g.V.Add( new Vector3( x0, y, z1 ) ); g.V.Add( new Vector3( x1, y, z1 ) );
		g.UV.Add( new Vector2( u0, v0 ) ); g.UV.Add( new Vector2( u1, v0 ) );
		g.UV.Add( new Vector2( u0, v1 ) ); g.UV.Add( new Vector2( u1, v1 ) );
		g.Idx.AddRange( new[] { b, b+1, b+3, b, b+3, b+2 } );
	}

	private static int EmitTileGroup( TileGroup g, ImageTexture tex, Node3D parent,
		System.Action<ShaderMaterial>? extraSetup = null )
	{
		if ( g.V.Count == 0 ) return 0;

		var normals = new Vector3[g.V.Count];
		System.Array.Fill( normals, Vector3.Up );

		var arrays = new Godot.Collections.Array();
		arrays.Resize( (int)Mesh.ArrayType.Max );
		arrays[(int)Mesh.ArrayType.Vertex] = g.V.ToArray();
		arrays[(int)Mesh.ArrayType.TexUV]  = g.UV.ToArray();
		arrays[(int)Mesh.ArrayType.Normal] = normals;
		arrays[(int)Mesh.ArrayType.Index]  = g.Idx.ToArray();

		var am = new ArrayMesh();
		am.AddSurfaceFromArrays( Mesh.PrimitiveType.Triangles, arrays );

		var mat = SurfaceMaterials.Create( tex );
		mat.SetShaderParameter( "TileBrightness", 1.0f );
		extraSetup?.Invoke( mat );

		var inst = new MeshInstance3D { Mesh = am, Name = g.Name, Visible = g.Visible };
		inst.SetSurfaceOverrideMaterial( 0, mat );
		parent.AddChild( inst );
		return g.V.Count / 4;
	}

	private ShaderMaterial CreateFloorTileMaterial( ImageTexture texture )
	{
		var material = SurfaceMaterials.Create( texture );
		material.SetShaderParameter( "HoverBrightness", 1.0f );
		material.SetShaderParameter( "TileBrightness", FloorTileBrightness );
		return material;
	}

	// The SAM footprint includes empty margins. Rasterize the actual XZ
	// projection at load time so partial coverage never hides a whole tile.
	private sealed class GroundProjection
	{
		private const int Samples = 8;
		private readonly Dictionary<Vector2I, ulong> _masks = new();
		public ulong this[Vector2I cell] => _masks.GetValueOrDefault( cell );

		public GroundProjection() { }

		/// <summary>Adds one triangle given in loader space.</summary>
		public void Cover( Vector3 a, Vector3 b, Vector3 c, int minTx, int minTy )
		{
			static Vector2 Flat( Vector3 p ) => new Vector2( p.X, -p.Z ) * (Samples / (float)TileGrid.TileWorldSize);
			Vector2 first = Flat( a ), second = Flat( b ), third = Flat( c );
			if ( (second - first).Cross( third - first ) < 0 ) (second, third) = (third, second);
			Stamp( first, second, third, minTx, minTy, null, default );
		}

		// With below set, only triangles reaching under that height are projected.
		// With opaqueOnly set, see-through texels cover nothing.
		public GroundProjection( Node3D root, int minTx, int minTy, float below = float.MaxValue, bool opaqueOnly = false )
		{
			foreach ( var child in root.GetChildren() )
			{
				if ( child is not MeshInstance3D { Mesh: { } mesh } model || !model.Visible ) continue;
				var transform = root.Transform * model.Transform;
				for ( int i = 0; i < mesh.GetSurfaceCount(); i++ )
				{
					using var arrays = mesh.SurfaceGetArrays( i );
					var vertices = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
					var indices = arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
					var points = new Vector2[vertices.Length];
					for ( int j = 0; j < points.Length; j++ )
					{
						var p = transform * vertices[j];
						points[j] = new Vector2( p.X, -p.Z ) * (Samples / (float)TileGrid.TileWorldSize);
					}
					using var holes = opaqueOnly ? HolesOf( model.GetSurfaceOverrideMaterial( i ) ) : null;
					var uvs = holes == null ? null : arrays[(int)Mesh.ArrayType.TexUV].AsVector2Array();
					for ( int j = 0; j+2 < indices.Length; j+=3 )
					{
						if ( below != float.MaxValue &&
							Mathf.Min( (transform * vertices[indices[j]]).Y, Mathf.Min( (transform * vertices[indices[j+1]]).Y, (transform * vertices[indices[j+2]]).Y ) ) >= below )
							continue;
						int a = indices[j], b = indices[j+1], c = indices[j+2];
						// Stamp wants one winding; keep the UVs with their corners.
						if ( (points[b]-points[a]).Cross( points[c]-points[a] ) < 0 ) (b, c) = (c, b);
						Stamp( points[a], points[b], points[c], minTx, minTy,
							holes, holes == null ? default : (uvs![a], uvs[b], uvs[c]) );
					}
				}
			}
		}

		// The texture of a surface that has see-through parts, else null.
		private static Image? HolesOf( Material? material )
		{
			if ( (material as ShaderMaterial)?.GetShaderParameter( "Color" ).As<Texture2D>() is not { } texture ||
				SurfaceMaterials.AlphaOf( texture ).Mode == OpenTP.TextureAlphaMode.Opaque )
				return null;
			var image = texture.GetImage();
			if ( image != null && image.IsCompressed() ) image.Decompress();
			return image;
		}

		private void Stamp( Vector2 a, Vector2 b, Vector2 c, int minTx, int minTy, Image? holes, (Vector2 A, Vector2 B, Vector2 C) uv )
		{
			var lo = a.Min( b ).Min( c );
			var hi = a.Max( b ).Max( c );
			float area = (b-a).Cross( c-a );
			if ( Mathf.IsZeroApprox( area ) ) return;
			for ( int y = Math.Max( 0, Mathf.FloorToInt( lo.Y ) ); y < Math.Min( hi.Y, Samples*TileGrid.Height ); y++ )
			for ( int x = Math.Max( 0, Mathf.FloorToInt( lo.X ) ); x < Math.Min( hi.X, Samples*TileGrid.Width ); x++ )
			{
				var p = new Vector2( x+0.5f, y+0.5f );
				float wc = (b-a).Cross( p-a ), wa = (c-b).Cross( p-b ), wb = (a-c).Cross( p-c );
				if ( wc < 0 || wa < 0 || wb < 0 ) continue;
				if ( holes != null )
				{
					var at = (uv.A * wa + uv.B * wb + uv.C * wc) / area;
					int w = holes.GetWidth(), h = holes.GetHeight();
					if ( holes.GetPixel( Mathf.PosMod( Mathf.FloorToInt( at.X * w - 0.001f ), w ),
						Mathf.PosMod( Mathf.FloorToInt( at.Y * h - 0.001f ), h ) ).A < 0.5f ) continue;
				}
				var cell = new Vector2I( minTx+y/Samples, minTy+x/Samples );
				_masks[cell] = this[cell] | (1UL << ((y%Samples)*Samples+x%Samples));
			}
		}
	}

	private void QueueFloorTile(
		Dictionary<FloorTileBatchKey, FloorTileBatch> floorBatches,
		ShaderMaterial material,
		int materialIndex,
		int tx,
		int ty,
		int relativeTx,
		int relativeTy,
		TerrainTileHeights tileHeights,
		bool nearBoundary,
		bool lockedByHoarding,
		bool draw,
		bool register,
		bool dimFloor, PreviewRegion? region )
	{
		const float ts = TileGrid.TileWorldSize;
		var tileOrigin = OpenTP.Simulation.World.ParkMapTransform.TileOrigin( tx, ty, _bbMinTx, _bbMinTy, ts );
		float x0 = tileOrigin.X;
		float x1 = x0 + ts;
		float z0 = tileOrigin.Z;
		float z1 = z0 - ts;

		float y00 = tileHeights.Y00 + FloorTerrainClearanceY;
		float y10 = tileHeights.Y10 + FloorTerrainClearanceY;
		float y01 = tileHeights.Y01 + FloorTerrainClearanceY;
		float y11 = tileHeights.Y11 + FloorTerrainClearanceY;
		float visualY = tileHeights.CenterY + FloorTerrainClearanceY;

		if ( draw )
		{
			float brightness = dimFloor ? LockedHoardingTileBrightness : FloorTileBrightness;
			int brightnessKey = Mathf.RoundToInt( brightness * 1000f );
			var key = new FloorTileBatchKey( materialIndex, brightnessKey, region?.Number ?? -1 );
			if ( !floorBatches.TryGetValue( key, out var batch ) )
			{
				batch = new FloorTileBatch( materialIndex, brightnessKey, material, brightness, region );
				floorBatches[key] = batch;
			}

			batch.AddTile( new Vector2I( tx, ty ), x0, x1, z0, z1, y00, y10, y01, y11 );
		}
		if ( !register ) return;
		if ( lockedByHoarding )
			_terrainBrightnessByMapCoord[new Vector2I( tx, ty )] = NormalizeFloorBrightnessFactor( LockedHoardingTileBrightness );

		var tileInfo = new ParkTerrainRuntime.TerrainFloorTileInfo(
			relativeTx,
			relativeTy,
			visualY,
			y00,
			y10,
			y01,
			y11,
			(long)tileHeights.CellFlags,
			nearBoundary,
			lockedByHoarding );
		_floorTilesByMapCoord[new Vector2I( tx, ty )] = tileInfo;
		_terrainModule.RegisterFloorTile( tx, ty, tileInfo );
	}

	private IEnumerable<Vector2I> EnumerateFloorCandidateCoords(
		int bbMinTx,
		int bbMaxTx,
		int bbMinTy,
		int bbMaxTy )
	{
		for ( int ty = bbMinTy; ty <= bbMaxTy; ty++ )
		for ( int tx = bbMinTx; tx <= bbMaxTx; tx++ )
			yield return new Vector2I( tx, ty );
	}

	private IEnumerable<Vector2I> EnumerateBaseAttrCandidateCoords(
		TileGrid grid,
		int bbMinTx,
		int bbMaxTx,
		int bbMinTy,
		int bbMaxTy,
		byte baseAttr )
	{
		for ( int ty = bbMinTy; ty <= bbMaxTy; ty++ )
		for ( int tx = bbMinTx; tx <= bbMaxTx; tx++ )
		{
			if ( ( grid.GetRaw( tx, ty ) & 0x7f ) == baseAttr )
				yield return new Vector2I( tx, ty );
		}
	}

	private static bool UsesHoardingsMapBuildMask( string levelName )
		=> levelName.Equals( "science", StringComparison.OrdinalIgnoreCase )
		|| levelName.Equals( "water", StringComparison.OrdinalIgnoreCase )
		|| levelName.Equals( "arabian", StringComparison.OrdinalIgnoreCase );

	private static Vector2I GetHoardingsMapSampleOffset( string levelName )
	{
		if ( UsesHoardingsMapBuildMask( levelName ) )
			return new Vector2I( -3, 0 );

		return Vector2I.Zero;
	}

	private HashSet<Vector2I> BuildLockedTileMask(
		string levelName,
		TileGrid grid,
		int bbMinTx,
		int bbMaxTx,
		int bbMinTy,
		int bbMaxTy,
		IEnumerable<Vector2I> candidates )
	{
		var locked = new HashSet<Vector2I>();
		if ( string.IsNullOrWhiteSpace( levelName ) )
			return locked;

		var candidateSet = candidates as IReadOnlyCollection<Vector2I> ?? candidates.Distinct().ToArray();
		if ( candidateSet.Count == 0 )
			return locked;

		if ( !UsesHoardingsMapBuildMask( levelName ) )
		{
			return locked;
		}

		var hoardingMapPath = $"levels/{levelName}/hoardings.map";
		if ( !_fs.FileExists( hoardingMapPath ) )
			return locked;

		try
		{
			var data = _fs.ReadAllBytes( hoardingMapPath );
			if ( data.Length < TileGrid.Width * TileGrid.Height )
				return locked;
			var sampleOffset = GetHoardingsMapSampleOffset( levelName );

			foreach ( var coord in candidateSet )
			{
				if ( !grid.InBounds( coord.X, coord.Y ) )
					continue;

				int sampleX = coord.X + sampleOffset.X;
				int sampleY = coord.Y + sampleOffset.Y;
				if ( sampleX < 0 || sampleX >= TileGrid.Width || sampleY < 0 || sampleY >= TileGrid.Height )
					continue;

				int index = sampleY * TileGrid.Width + sampleX;
				if ( index < 0 || index >= data.Length )
					continue;

				if ( data[index] == 0 )
					continue;

				locked.Add( coord );
			}

			GD.Print( $"[LevelLoader] Locked hoarding tiles: {locked.Count} from hoardings.map (sample offset {sampleOffset.X},{sampleOffset.Y})" );
		}
		catch ( Exception ex )
		{
			GD.PrintErr( $"[LevelLoader] hoardings.map read failed for '{levelName}': {ex.Message}" );
		}

		return locked;
	}

	private void ApplyParkLockBrightnessMask(
		IEnumerable<Vector2I> floorLockedTiles,
		IEnumerable<Vector2I> pathLockedTiles,
		IEnumerable<Vector2I> obstacleLockedTiles )
	{
		foreach ( var coord in _parkLockManagedBrightnessTiles )
			_terrainBrightnessByMapCoord.Remove( coord );
		_parkLockManagedBrightnessTiles.Clear();

		foreach ( var coord in floorLockedTiles.Concat( pathLockedTiles ).Concat( obstacleLockedTiles ) )
		{
			if ( _parkLockManagedBrightnessTiles.Add( coord ) )
				_terrainBrightnessByMapCoord[coord] = NormalizeFloorBrightnessFactor( LockedHoardingTileBrightness );
		}
	}

	public bool SetFloorTileBrightness( int tx, int ty, float brightness )
	{
		float clamped = Mathf.Max( 0f, brightness );
		bool terrainChanged = SetTerrainTileBrightnessFactor( tx, ty, NormalizeFloorBrightnessFactor( clamped ) );
		bool floorChanged = SetFloorTileBrightnessOnly( tx, ty, clamped );
		return floorChanged || terrainChanged;
	}

	private bool SetFloorTileBrightnessOnly( int tx, int ty, float brightness )
	{
		return _floorTilesByMapCoord.ContainsKey( new Vector2I( tx, ty ) );
	}

	public void SetAllFloorTileBrightness( float brightness )
	{
		float clamped = Mathf.Max( 0f, brightness );
		SetAllTerrainBrightnessFactor( NormalizeFloorBrightnessFactor( clamped ) );
	}

	public bool SetParkTileLightFactor( int tx, int ty, float lightFactor )
	{
		float clamped = Mathf.Max( 0f, lightFactor );
		bool terrainChanged = SetTerrainTileBrightnessFactor( tx, ty, clamped );
		bool floorChanged = SetFloorTileBrightnessOnly( tx, ty, FloorTileBrightness * clamped );
		return floorChanged || terrainChanged;
	}

	public void SetAllParkTileLightFactor( float lightFactor )
	{
		float clamped = Mathf.Max( 0f, lightFactor );
		SetAllTerrainBrightnessFactor( clamped );
	}

	private static float NormalizeFloorBrightnessFactor( float brightness )
		=> FloorTileBrightness > 0f ? brightness / FloorTileBrightness : brightness;

	private bool SetTerrainTileBrightnessFactor( int tx, int ty, float lightFactor )
	{
		if ( _terrainModels.Count == 0 )
			return false;

		_terrainBrightnessByMapCoord[new Vector2I( tx, ty )] = Mathf.Max( 0f, lightFactor );
		ApplyTerrainBrightnessMask();
		return true;
	}

	private void SetAllTerrainBrightnessFactor( float lightFactor )
	{
		_terrainGlobalBrightnessFactor = Mathf.Max( 0f, lightFactor );
		ApplyTerrainBrightnessMask();
	}

	private void ApplyTerrainBrightnessMask( bool preservePose = false )
	{
		foreach ( var model in _terrainModels )
		{
			if ( !GodotObject.IsInstanceValid( model.Instance ) )
				continue;

			// Several clips can contribute to one pose. Replaying only the first
			// track here would undo completed obstacle transformations.
			if ( preservePose && model.Instance.Mesh is ArrayMesh live &&
				_compactTerrainAnimations.Any( a => ReferenceEquals( a.Instance, model.Instance ) ) )
			{
				var surfaces = Enumerable.Range( 0, live.GetSurfaceCount() )
					.Select( i => (Arrays: live.SurfaceGetArrays( i ), Name: live.SurfaceGetName( i ),
						Material: model.Instance.GetSurfaceOverrideMaterial( i )) ).ToArray();
				ForgetMeshUpload( live );
				live.ClearSurfaces();
				foreach ( var (arrays, name, material) in surfaces )
				{
					int index = live.GetSurfaceCount();
					arrays[(int)Mesh.ArrayType.Color] = BuildTerrainVertexBrightnessColors(
						model.Instance, arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array() );
					live.AddSurfaceFromArrays( Mesh.PrimitiveType.Triangles, arrays );
					live.SurfaceSetName( index, name );
					model.Instance.SetSurfaceOverrideMaterial( index, material );
				}
				continue;
			}

			if ( TryRefreshAnimatedTerrainBrightness( model ) )
				continue;

			var oldMesh = model.Instance.Mesh as ArrayMesh;
			var rebuilt = new ArrayMesh();

			for ( int surfaceIndex = 0; surfaceIndex < model.Surfaces.Length; surfaceIndex++ )
			{
				var surface = model.Surfaces[surfaceIndex];
				var colors = BuildTerrainVertexBrightnessColors( model.Instance, surface.BaseVertices );
				rebuilt.AddSurfaceFromArrays(
					Mesh.PrimitiveType.Triangles,
					BuildSurfaceArrays( surface.BaseVertices, surface.Uvs, surface.BaseNormals, surface.Indices, colors ) );

				if ( oldMesh != null && surfaceIndex < oldMesh.GetSurfaceCount() )
					rebuilt.SurfaceSetName( surfaceIndex, oldMesh.SurfaceGetName( surfaceIndex ) );
			}

			model.Instance.Mesh = rebuilt;
			for ( int surfaceIndex = 0; surfaceIndex < model.Surfaces.Length; surfaceIndex++ )
				model.Instance.SetSurfaceOverrideMaterial( surfaceIndex, model.Surfaces[surfaceIndex].Material );
		}
	}

	private bool TryRefreshAnimatedTerrainBrightness( SpawnedModelInfo model )
	{
		foreach ( var anim in _compactTerrainAnimations )
		{
			if ( !ReferenceEquals( anim.Instance, model.Instance ) )
				continue;

			if ( anim.TransformPlayback != null )
			{
				bool hasRequestedTransformPose = anim.IsPlaying ||
					anim.HasCompleted ||
					anim.CurrentTimeTicks > 0.0001 ||
					anim.LastSeekFraction >= 0f;
				if ( !hasRequestedTransformPose )
				{
					RebuildStaticCompactMeshWithBrightness( anim );
					return true;
				}

				RebuildTransformAnimatedMesh( anim, (float)anim.CurrentTimeTicks );
				return true;
			}

			if ( anim.FrameWeights.Length == 0 )
				return true;

			int frameIndex = System.Math.Clamp( anim.CurrentFrame, 0, anim.FrameWeights.Length - 1 );
			RebuildAnimatedTerrainMesh( anim, anim.FrameWeights[frameIndex] );
			return true;
		}

		return false;
	}

	private void RebuildStaticCompactMeshWithBrightness( CompactTerrainAnimationState anim )
	{
		var surfaceNames = new string[anim.Mesh.GetSurfaceCount()];
		for ( int surfaceIndex = 0; surfaceIndex < surfaceNames.Length; surfaceIndex++ )
			surfaceNames[surfaceIndex] = anim.Mesh.SurfaceGetName( surfaceIndex );

		ForgetMeshUpload( anim.Mesh );
		anim.Mesh.ClearSurfaces();
		for ( int surfaceIndex = 0; surfaceIndex < anim.Surfaces.Length; surfaceIndex++ )
		{
			var surface = anim.Surfaces[surfaceIndex];
			var colors = BuildTerrainVertexBrightnessColors( anim.Instance, surface.BaseVertices );
			anim.Mesh.AddSurfaceFromArrays(
				Mesh.PrimitiveType.Triangles,
				BuildSurfaceArrays( surface.BaseVertices, surface.Uvs, surface.BaseNormals, surface.Indices, colors ) );
			if ( surfaceIndex < surfaceNames.Length )
				anim.Mesh.SurfaceSetName( surfaceIndex, surfaceNames[surfaceIndex] );
			anim.Instance.SetSurfaceOverrideMaterial( surfaceIndex, surface.Material );
		}

		anim.Instance.Mesh = anim.Mesh;
	}

	private Color[] BuildTerrainVertexBrightnessColors( MeshInstance3D mesh, Vector3[] vertices )
	{
		var colors = new Color[vertices.Length];
		for ( int i = 0; i < vertices.Length; i++ )
		{
			float brightness = ResolveTerrainVertexBrightnessFactor( mesh, vertices[i] );
			colors[i] = new Color( brightness, brightness, brightness, 1.0f );
		}

		return colors;
	}

	private float ResolveTerrainVertexBrightnessFactor( MeshInstance3D mesh, Vector3 vertex )
	{
		if ( TryTerrainVertexToMapTile( mesh, vertex, out var mapCoord ) &&
			 _terrainBrightnessByMapCoord.TryGetValue( mapCoord, out float tileBrightness ) )
		{
			return tileBrightness;
		}

		return _terrainGlobalBrightnessFactor;
	}

	private bool TryTerrainVertexToMapTile( MeshInstance3D mesh, Vector3 vertex, out Vector2I mapCoord )
	{
		const float tileSize = TileGrid.TileWorldSize;
		if ( !mesh.IsInsideTree() )
		{
			mapCoord = new Vector2I();
			return false;
		}

		var worldVertex = mesh.GlobalTransform * vertex;
		var relativeTile = OpenTP.Simulation.World.ParkMapTransform.WorldToRelativeTile(
			worldVertex.X, worldVertex.Z, tileSize );
		int relativeTx = Mathf.FloorToInt( relativeTile.MapX );
		int relativeTy = Mathf.FloorToInt( relativeTile.MapY );
		int tx = _bbMinTx + relativeTx;
		int ty = _bbMinTy + relativeTy;
		mapCoord = new Vector2I( tx, ty );
		return (uint)tx < TileGrid.Width && (uint)ty < TileGrid.Height;
	}

	private static Vector3[] RecalculateQuadNormals( IReadOnlyList<Vector3> vertices, IReadOnlyList<int> indices )
	{
		var normals = new Vector3[vertices.Count];
		for ( int i = 0; i + 2 < indices.Count; i += 3 )
		{
			int ia = indices[i];
			int ib = indices[i + 1];
			int ic = indices[i + 2];
			var normal = ( vertices[ib] - vertices[ia] ).Cross( vertices[ic] - vertices[ia] ).Normalized();
			normals[ia] += normal;
			normals[ib] += normal;
			normals[ic] += normal;
		}

		for ( int i = 0; i < normals.Length; i++ )
		{
			if ( normals[i].LengthSquared() <= 0.000001f )
				normals[i] = Vector3.Up;
			else
				normals[i] = normals[i].Normalized();
		}

		return normals;
	}

	private static bool IsOuterBoundaryTile( int tx, int ty, int bbMinTx, int bbMaxTx, int bbMinTy, int bbMaxTy )
		=> tx == bbMinTx || tx == bbMaxTx || ty == bbMinTy || ty == bbMaxTy;

	private static HashSet<Vector2I> BuildWideWaterOpeningEdgeMask( TileGrid grid, int bbMinTx, int bbMaxTx, int bbMinTy, int bbMaxTy )
	{
		var result = new HashSet<Vector2I>();

		void AddRunIfWide( List<Vector2I> run )
		{
			if ( run.Count < 3 )
				return;

			foreach ( var coord in run )
				result.Add( coord );
		}

		void ScanVerticalEdge( int tx )
		{
			var run = new List<Vector2I>();
			for ( int ty = bbMinTy; ty <= bbMaxTy; ty++ )
			{
				if ( IsWaterOpeningEdgeTile( grid, tx, ty ) )
				{
					run.Add( new Vector2I( tx, ty ) );
					continue;
				}

				AddRunIfWide( run );
				run.Clear();
			}

			AddRunIfWide( run );
		}

		ScanVerticalEdge( bbMinTx );
		ScanVerticalEdge( bbMaxTx );
		return result;
	}

	private static bool IsWaterOpeningEdgeTile( TileGrid grid, int tx, int ty )
	{
		byte baseAttr = (byte)( grid.GetRaw( tx, ty ) & 0x7f );
		return baseAttr == 0x00 || ( baseAttr == 0x01 && IsBoundaryWaterTile( grid, tx, ty ) );
	}

	private static HashSet<Vector2I> BuildExteriorEmptyTileMask(
		TileGrid grid,
		int bbMinTx,
		int bbMaxTx,
		int bbMinTy,
		int bbMaxTy,
		HashSet<Vector2I> wideWaterOpenings )
	{
		var exterior = new HashSet<Vector2I>();
		var queue = new Queue<Vector2I>();

		void EnqueueIfEmpty( int tx, int ty )
		{
			if ( tx < bbMinTx || tx > bbMaxTx || ty < bbMinTy || ty > bbMaxTy )
				return;
			if ( grid.GetRaw( tx, ty ) != 0x00 )
				return;

			var coord = new Vector2I( tx, ty );
			if ( exterior.Add( coord ) )
				queue.Enqueue( coord );
		}

		foreach ( var coord in wideWaterOpenings )
			EnqueueIfEmpty( coord.X, coord.Y );

		var neighborOffsets = new[]
		{
			new Vector2I( 1, 0 ),
			new Vector2I( -1, 0 ),
			new Vector2I( 0, 1 ),
			new Vector2I( 0, -1 ),
		};

		while ( queue.Count > 0 )
		{
			var coord = queue.Dequeue();
			foreach ( var offset in neighborOffsets )
				EnqueueIfEmpty( coord.X + offset.X, coord.Y + offset.Y );
		}

		return exterior;
	}

	private static bool IsBoundaryWaterTile( TileGrid grid, int tx, int ty )
	{
		for ( int dy = -1; dy <= 1; dy++ )
		for ( int dx = -1; dx <= 1; dx++ )
		{
			if ( dx == 0 && dy == 0 )
				continue;

			if ( grid.IsWater( tx + dx, ty + dy ) )
				return true;
		}

		return false;
	}

	private static bool IsNearBoundaryTile( TileGrid grid, int tx, int ty, int bbMinTx, int bbMaxTx, int bbMinTy, int bbMaxTy )
	{
		for ( int dy = -1; dy <= 1; dy++ )
		for ( int dx = -1; dx <= 1; dx++ )
		{
			int nx = tx + dx;
			int ny = ty + dy;
			if ( ( grid.GetRaw( nx, ny ) & 0x7f ) == 0x01 &&
				 IsOuterBoundaryTile( nx, ny, bbMinTx, bbMaxTx, bbMinTy, bbMaxTy ) )
				return true;
		}

		return false;
	}

	private float ResolveBoundaryTileElevationY( string levelName )
	{
		var hoardingBase = $"levels/{levelName}/hoarding.wad";
		var qickloadPath = $"{hoardingBase}/qickload.txt";
		if ( !_fs.FileExists( qickloadPath ) )
		{
			GD.Print( $"[LevelLoader] Floor elevation step: no hoarding qickload at {qickloadPath}; boundary-near tiles use Y=0" );
			return 0f;
		}

		float lowestY = float.MaxValue;
		int vertexCount = 0;

		try
		{
			var entries = _fs.ReadAllText( qickloadPath )
				.Split( new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries );

			foreach ( var entry in entries )
			{
				if ( !entry.EndsWith( ".md2", StringComparison.OrdinalIgnoreCase ) )
					continue;

				var modelPath = $"{hoardingBase}/{entry.Replace( '\\', '/' )}";
				if ( !_fs.FileExists( modelPath ) )
					continue;

				var model = new OpenTP.ModelFile( new System.IO.MemoryStream( _fs.ReadAllBytes( modelPath ) ) );
				var localTransforms = OpenTP.ModelTransformComposer.NormalizeLocalTransforms( model.Meshes );
				var parentIndices = new int[model.Meshes.Count];
				for ( int i = 0; i < model.Meshes.Count; i++ )
					parentIndices[i] = model.Meshes[i].ParentIndex;

				var inheritParentBasis = OpenTP.ModelTransformComposer.ComputeParentBasisInheritance( model.Meshes );
				var worldTransforms = OpenTP.ModelTransformComposer.ComposeMeshTransforms(
					localTransforms,
					parentIndices,
					inheritParentBasis,
					meshes: model.Meshes );

				for ( int meshIndex = 0; meshIndex < model.Meshes.Count && meshIndex < worldTransforms.Length; meshIndex++ )
				{
					foreach ( var vertex in model.Meshes[meshIndex].Vertices )
					{
						var position = System.Numerics.Vector3.Transform(
							new System.Numerics.Vector3( vertex.Position.X, vertex.Position.Y, vertex.Position.Z ),
							worldTransforms[meshIndex] );
						if ( position.Y < lowestY )
							lowestY = position.Y;
						vertexCount++;
					}
				}
			}
		}
		catch ( Exception ex )
		{
			GD.PrintErr( $"[LevelLoader] Floor elevation step: hoarding Y lookup failed for '{levelName}': {ex.Message}" );
			return 0f;
		}

		if ( vertexCount <= 0 || lowestY == float.MaxValue )
		{
			GD.Print( $"[LevelLoader] Floor elevation step: no hoarding vertices for '{levelName}'; boundary-near tiles use Y=0" );
			return 0f;
		}

		GD.Print( $"[LevelLoader] Floor elevation step: boundary-near tiles use hoarding Y={lowestY:F3}; other tiles use Y=0" );
		return lowestY;
	}

	private TerrainHeightSampler? BuildTerrainHeightSampler( int floorTileWidth, int floorTileHeight )
	{
		var terrainNode = GetNodeOrNull<Node3D>( "terrain" );
		if ( terrainNode == null )
		{
			GD.PrintErr( "[LevelLoader] Floor terrain sampling skipped: terrain node not found" );
			return null;
		}

		var sampler = new TerrainHeightSampler();
		int meshCount = 0;
		int triangleCount = 0;

		foreach ( var meshInstance in EnumerateDescendants<MeshInstance3D>( terrainNode ) )
		{
			if ( meshInstance.Mesh is not ArrayMesh arrayMesh )
				continue;

			meshCount++;
			for ( int surfaceIndex = 0; surfaceIndex < arrayMesh.GetSurfaceCount(); surfaceIndex++ )
			{
				var tool = new MeshDataTool();
				if ( tool.CreateFromSurface( arrayMesh, surfaceIndex ) != Error.Ok )
					continue;

				for ( int faceIndex = 0; faceIndex < tool.GetFaceCount(); faceIndex++ )
				{
					var a = meshInstance.GlobalTransform * tool.GetVertex( tool.GetFaceVertex( faceIndex, 0 ) );
					var b = meshInstance.GlobalTransform * tool.GetVertex( tool.GetFaceVertex( faceIndex, 1 ) );
					var c = meshInstance.GlobalTransform * tool.GetVertex( tool.GetFaceVertex( faceIndex, 2 ) );
					if ( sampler.AddTriangle( a, b, c ) )
						triangleCount++;
				}
			}
		}

		if ( triangleCount <= 0 )
		{
			GD.PrintErr( "[LevelLoader] Floor terrain sampling skipped: no terrain triangles were collected" );
			return null;
		}

		sampler.BuildHeightField( floorTileWidth, floorTileHeight );
		GD.Print(
			$"[LevelLoader] Floor terrain sampler: {triangleCount} triangle(s) from {meshCount} terrain mesh instance(s); " +
			$"heightfield {sampler.SampleWidth}x{sampler.SampleGridHeight}, {sampler.VertexSampleCount} exact vertex sample(s), " +
			$"{sampler.SteepCellCount} steep cell(s)" );
		return sampler;
	}

	private sealed class TerrainHeightSampler
	{
		private const byte CellFlagMissingSample = 0x01;
		private const byte CellFlagSteep = 0x02;
		private const float VertexSnapTolerance = 1.0f;
		private const float TriangleFlatnessTie = 0.05f;
		private const float HeightTie = 0.1f;

		private readonly List<(Vector3 A, Vector3 B, Vector3 C, float Flatness)> _triangles = new();
		private readonly Dictionary<Vector2I, List<int>> _triangleIndicesByCell = new();
		private readonly Dictionary<Vector2I, (float Height, float Flatness)> _vertexHeightBySample = new();
		private float[]? _heightSamples;
		private byte[]? _cellFlags;

		public int SampleWidth { get; private set; }
		public int SampleGridHeight { get; private set; }
		public int SteepCellCount { get; private set; }
		public int VertexSampleCount => _vertexHeightBySample.Count;

		public bool AddTriangle( Vector3 a, Vector3 b, Vector3 c )
		{
			var normal = ( b - a ).Cross( c - a );
			float normalLength = normal.Length();
			if ( normalLength < 0.0001f )
				return false;

			normal /= normalLength;
			float flatness = Mathf.Abs( normal.Y );
			if ( flatness < 0.2f )
				return false;

			float twiceArea = Mathf.Abs( ( b.X - a.X ) * ( c.Z - a.Z ) - ( b.Z - a.Z ) * ( c.X - a.X ) );
			if ( twiceArea < 0.0001f )
				return false;

			int index = _triangles.Count;
			_triangles.Add( (a, b, c, flatness) );
			AddVertexSample( a, flatness );
			AddVertexSample( b, flatness );
			AddVertexSample( c, flatness );

			int minCellX = Mathf.FloorToInt( Mathf.Min( a.X, Mathf.Min( b.X, c.X ) ) / TileGrid.TileWorldSize );
			int maxCellX = Mathf.FloorToInt( Mathf.Max( a.X, Mathf.Max( b.X, c.X ) ) / TileGrid.TileWorldSize );
			int minCellZ = Mathf.FloorToInt( Mathf.Min( a.Z, Mathf.Min( b.Z, c.Z ) ) / TileGrid.TileWorldSize );
			int maxCellZ = Mathf.FloorToInt( Mathf.Max( a.Z, Mathf.Max( b.Z, c.Z ) ) / TileGrid.TileWorldSize );

			for ( int cellX = minCellX; cellX <= maxCellX; cellX++ )
			for ( int cellZ = minCellZ; cellZ <= maxCellZ; cellZ++ )
			{
				var key = new Vector2I( cellX, cellZ );
				if ( !_triangleIndicesByCell.TryGetValue( key, out var indices ) )
				{
					indices = new List<int>();
					_triangleIndicesByCell[key] = indices;
				}

				indices.Add( index );
			}

			return true;
		}

		private void AddVertexSample( Vector3 vertex, float flatness )
		{
			float sampleXFloat = vertex.X / TileGrid.TileWorldSize;
			float sampleZFloat = -vertex.Z / TileGrid.TileWorldSize;
			int sampleX = Mathf.RoundToInt( sampleXFloat );
			int sampleZ = Mathf.RoundToInt( sampleZFloat );
			float snappedX = sampleX * TileGrid.TileWorldSize;
			float snappedZ = -( sampleZ * TileGrid.TileWorldSize );

			if ( Mathf.Abs( vertex.X - snappedX ) > VertexSnapTolerance ||
				 Mathf.Abs( vertex.Z - snappedZ ) > VertexSnapTolerance )
				return;

			var key = new Vector2I( sampleX, sampleZ );
			if ( !_vertexHeightBySample.TryGetValue( key, out var existing ) ||
				 IsBetterHeightCandidate( vertex.Y, flatness, float.NaN, true, existing.Height, existing.Flatness ) )
			{
				_vertexHeightBySample[key] = (vertex.Y, flatness);
			}
		}

		public void BuildHeightField( int tileWidth, int tileHeight )
		{
			SampleWidth = Math.Max( 0, tileWidth ) + 1;
			SampleGridHeight = Math.Max( 0, tileHeight ) + 1;
			if ( SampleWidth <= 0 || SampleGridHeight <= 0 )
				return;

			_heightSamples = new float[SampleWidth * SampleGridHeight];
			Array.Fill( _heightSamples, float.NaN );

			for ( int sampleZ = 0; sampleZ < SampleGridHeight; sampleZ++ )
			for ( int sampleX = 0; sampleX < SampleWidth; sampleX++ )
			{
				int sampleIndex = GetSampleIndex( sampleX, sampleZ );
				var key = new Vector2I( sampleX, sampleZ );
				if ( _vertexHeightBySample.TryGetValue( key, out var vertexHeight ) )
				{
					_heightSamples[sampleIndex] = vertexHeight.Height;
					continue;
				}

				float x = sampleX * TileGrid.TileWorldSize;
				float z = -( sampleZ * TileGrid.TileWorldSize );
				_heightSamples[sampleIndex] = SampleHeightFromTriangles( x, z, float.NaN, maxRadius: 3 );
			}

			RepairMissingHeightSamples();
			BuildCellFlags();
		}

		public float SampleHeight( float x, float z, float fallback )
		{
			if ( TrySampleHeightFromField( x, z, out float height ) )
				return height;

			// Fallback for points outside the sampled heightfield or on sparse mesh edges.
			fallback = SampleHeightFromTriangles( x, z, fallback, maxRadius: 3 );
			return fallback;
		}

		public byte GetCellFlags( int cellX, int cellZ )
		{
			if ( _cellFlags == null || cellX < 0 || cellZ < 0 || SampleWidth <= 1 || SampleGridHeight <= 1 )
				return 0;

			int cellWidth = SampleWidth - 1;
			int cellHeight = SampleGridHeight - 1;
			if ( cellX >= cellWidth || cellZ >= cellHeight )
				return 0;

			return _cellFlags[cellZ * cellWidth + cellX];
		}

		private bool TrySampleHeightFromField( float x, float z, out float height )
		{
			height = 0f;
			if ( _heightSamples == null || SampleWidth <= 0 || SampleGridHeight <= 0 )
				return false;

			float fx = x / TileGrid.TileWorldSize;
			float fz = -z / TileGrid.TileWorldSize;
			if ( fx < 0f || fz < 0f || fx > SampleWidth - 1 || fz > SampleGridHeight - 1 )
				return false;

			int x0 = Mathf.Clamp( Mathf.FloorToInt( fx ), 0, SampleWidth - 1 );
			int z0 = Mathf.Clamp( Mathf.FloorToInt( fz ), 0, SampleGridHeight - 1 );
			int x1 = Mathf.Min( x0 + 1, SampleWidth - 1 );
			int z1 = Mathf.Min( z0 + 1, SampleGridHeight - 1 );
			float tx = Mathf.Clamp( fx - x0, 0f, 1f );
			float tz = Mathf.Clamp( fz - z0, 0f, 1f );

			return TryBlendHeightSamples( x0, z0, x1, z1, tx, tz, out height );
		}

		private bool TryBlendHeightSamples( int x0, int z0, int x1, int z1, float tx, float tz, out float height )
		{
			height = 0f;

			float weightedHeight = 0f;
			float totalWeight = 0f;
			AddWeightedSample( x0, z0, (1f - tx) * (1f - tz), ref weightedHeight, ref totalWeight );
			AddWeightedSample( x1, z0, tx * (1f - tz), ref weightedHeight, ref totalWeight );
			AddWeightedSample( x0, z1, (1f - tx) * tz, ref weightedHeight, ref totalWeight );
			AddWeightedSample( x1, z1, tx * tz, ref weightedHeight, ref totalWeight );
			if ( totalWeight <= 0.0001f )
				return false;

			height = weightedHeight / totalWeight;
			return true;
		}

		private void AddWeightedSample( int sampleX, int sampleZ, float weight, ref float weightedHeight, ref float totalWeight )
		{
			if ( weight <= 0f || _heightSamples == null )
				return;

			float sample = _heightSamples[GetSampleIndex( sampleX, sampleZ )];
			if ( float.IsNaN( sample ) )
				return;

			weightedHeight += sample * weight;
			totalWeight += weight;
		}

		private void RepairMissingHeightSamples()
		{
			if ( _heightSamples == null )
				return;

			for ( int pass = 0; pass < 4; pass++ )
			{
				bool filledAny = false;
				var previous = (float[])_heightSamples.Clone();
				for ( int sampleZ = 0; sampleZ < SampleGridHeight; sampleZ++ )
				for ( int sampleX = 0; sampleX < SampleWidth; sampleX++ )
				{
					int index = GetSampleIndex( sampleX, sampleZ );
					if ( !float.IsNaN( previous[index] ) )
						continue;

					float total = 0f;
					int count = 0;
					for ( int dz = -1; dz <= 1; dz++ )
					for ( int dx = -1; dx <= 1; dx++ )
					{
						if ( dx == 0 && dz == 0 )
							continue;

						int nx = sampleX + dx;
						int nz = sampleZ + dz;
						if ( nx < 0 || nz < 0 || nx >= SampleWidth || nz >= SampleGridHeight )
							continue;

						float neighbour = previous[GetSampleIndex( nx, nz )];
						if ( float.IsNaN( neighbour ) )
							continue;

						total += neighbour;
						count++;
					}

					if ( count <= 0 )
						continue;

					_heightSamples[index] = total / count;
					filledAny = true;
				}

				if ( !filledAny )
					break;
			}
		}

		private void BuildCellFlags()
		{
			SteepCellCount = 0;
			if ( _heightSamples == null || SampleWidth <= 1 || SampleGridHeight <= 1 )
			{
				_cellFlags = null;
				return;
			}

			int cellWidth = SampleWidth - 1;
			int cellHeight = SampleGridHeight - 1;
			_cellFlags = new byte[cellWidth * cellHeight];

			for ( int cellZ = 0; cellZ < cellHeight; cellZ++ )
			for ( int cellX = 0; cellX < cellWidth; cellX++ )
			{
				float y00 = _heightSamples[GetSampleIndex( cellX, cellZ )];
				float y10 = _heightSamples[GetSampleIndex( cellX + 1, cellZ )];
				float y01 = _heightSamples[GetSampleIndex( cellX, cellZ + 1 )];
				float y11 = _heightSamples[GetSampleIndex( cellX + 1, cellZ + 1 )];

				byte flags = 0;
				if ( float.IsNaN( y00 ) || float.IsNaN( y10 ) || float.IsNaN( y01 ) || float.IsNaN( y11 ) )
				{
					flags |= CellFlagMissingSample;
				}
				else
				{
					float maxDelta = Mathf.Max(
						Mathf.Max( Mathf.Abs( y10 - y00 ), Mathf.Abs( y01 - y00 ) ),
						Mathf.Max( Mathf.Abs( y11 - y10 ), Mathf.Abs( y11 - y01 ) ) );

					if ( maxDelta >= TileGrid.TileWorldSize * 0.35f )
					{
						flags |= CellFlagSteep;
						SteepCellCount++;
					}
				}

				_cellFlags[cellZ * cellWidth + cellX] = flags;
			}
		}

		private int GetSampleIndex( int sampleX, int sampleZ )
			=> sampleZ * SampleWidth + sampleX;

		private float SampleHeightFromTriangles( float x, float z, float fallback, int maxRadius )
		{
			float bestY = float.MinValue;
			float bestFlatness = 0f;
			bool found = false;

			int baseCellX = Mathf.FloorToInt( x / TileGrid.TileWorldSize );
			int baseCellZ = Mathf.FloorToInt( z / TileGrid.TileWorldSize );
			for ( int radius = 0; radius <= maxRadius && !found; radius++ )
			{
				for ( int cellX = baseCellX - radius; cellX <= baseCellX + radius; cellX++ )
				for ( int cellZ = baseCellZ - radius; cellZ <= baseCellZ + radius; cellZ++ )
				{
					if ( !_triangleIndicesByCell.TryGetValue( new Vector2I( cellX, cellZ ), out var triangleIndices ) )
						continue;

					foreach ( int triangleIndex in triangleIndices )
					{
						var triangle = _triangles[triangleIndex];
						if ( !TrySampleTriangleHeight( triangle.A, triangle.B, triangle.C, x, z, out float y ) )
							continue;

						if ( IsBetterHeightCandidate( y, triangle.Flatness, fallback, found, bestY, bestFlatness ) )
						{
							bestY = y;
							bestFlatness = triangle.Flatness;
							found = true;
						}
					}
				}
			}

			return found ? bestY : fallback;
		}

		private static bool IsBetterHeightCandidate(
			float candidateY,
			float candidateFlatness,
			float fallback,
			bool found,
			float bestY,
			float bestFlatness )
		{
			if ( !found )
				return true;

			if ( candidateFlatness > bestFlatness + TriangleFlatnessTie )
				return true;
			if ( candidateFlatness < bestFlatness - TriangleFlatnessTie )
				return false;

			if ( !float.IsNaN( fallback ) )
			{
				float candidateDelta = Mathf.Abs( candidateY - fallback );
				float bestDelta = Mathf.Abs( bestY - fallback );
				if ( candidateDelta < bestDelta - HeightTie )
					return true;
				if ( candidateDelta > bestDelta + HeightTie )
					return false;
			}

			// When two surfaces overlap equally well, prefer the lower one: the fallback
			// floor is meant to reconstruct the terrain skin, not climb onto mesh caps.
			return candidateY < bestY - HeightTie;
		}

		private static bool TrySampleTriangleHeight( Vector3 a, Vector3 b, Vector3 c, float x, float z, out float y )
		{
			const float epsilon = 0.001f;
			float det = ( ( b.Z - c.Z ) * ( a.X - c.X ) ) + ( ( c.X - b.X ) * ( a.Z - c.Z ) );
			if ( Mathf.Abs( det ) < epsilon )
			{
				y = 0f;
				return false;
			}

			float l1 = ( ( b.Z - c.Z ) * ( x - c.X ) + ( c.X - b.X ) * ( z - c.Z ) ) / det;
			float l2 = ( ( c.Z - a.Z ) * ( x - c.X ) + ( a.X - c.X ) * ( z - c.Z ) ) / det;
			float l3 = 1f - l1 - l2;
			if ( l1 < -epsilon || l2 < -epsilon || l3 < -epsilon )
			{
				y = 0f;
				return false;
			}

			y = a.Y * l1 + b.Y * l2 + c.Y * l3;
			return true;
		}
	}

	// ── Debug coord labels ────────────────────────────────────────────────────

	private static void BuildCoordLabels( int bbMinTx, int bbMaxTx, int bbMinTy, int bbMaxTy,
		float y, Node3D parent )
	{
		const float TS = TileGrid.TileWorldSize;
		var node = new Node3D { Name = "coords" };
		parent.AddChild( node );
		for ( int rty = 0; rty <= bbMaxTy - bbMinTy + 1; rty += 4 )
		for ( int rtx = 0; rtx <= bbMaxTx - bbMinTx + 1; rtx += 4 )
		{
			node.AddChild( new Label3D
			{
				Text        = $"({rtx},{rty})",
				Position    = new Vector3( rty * TS, y, -(rtx * TS) ),
				FontSize    = 8,
				PixelSize   = 0.06f,
				Billboard   = BaseMaterial3D.BillboardModeEnum.Enabled,
				NoDepthTest = true,
				Modulate    = new Color( 1, 1, 0, 0.9f ),
			} );
		}
	}
}
