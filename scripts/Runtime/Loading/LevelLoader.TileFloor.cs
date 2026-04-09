using System;
using Godot;
using System.Collections.Generic;

public partial class LevelLoader
{
	private readonly Dictionary<Vector2I, MeshInstance3D> _floorTilesByMapCoord = new();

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

	// ── Bounding box ──────────────────────────────────────────────────────────

	private void ComputeBoundingBox( string terrainWadBase )
	{
		var mapPath = $"{terrainWadBase}/base.map";
		if ( !_fs.FileExists( mapPath ) ) return;

		TileGrid grid;
		try { grid = TileGrid.FromBytes( _fs.ReadAllBytes( mapPath ) ); }
		catch { return; }

		if ( !TryGetActiveMapRect( grid, out int minTx, out int maxTx, out int minTy, out int maxTy ) )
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

		return TryGetBoundaryHeuristicRect( grid, out minTx, out maxTx, out minTy, out maxTy );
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

		if ( !TryGetActiveMapRect( grid, out int bbMinTx, out int bbMaxTx, out int bbMinTy, out int bbMaxTy ) )
		{
			GD.Print( "[LevelLoader] No active map rect — skipping floor" );
			return;
		}

		int floorTileWidth = bbMaxTy - bbMinTy + 1;
		int floorTileHeight = bbMaxTx - bbMinTx + 1;

		var groundTex = LoadGroundTexture();
		var terrainHeightSampler = BuildTerrainHeightSampler( floorTileWidth, floorTileHeight );
		var sharedFloorMaterial = groundTex != null ? CreateFloorTileMaterial( groundTex ) : null;

		// Footprint mask from obstacle + special-ride SAMs
		var mask = BuildFootprintMask();

		// ── Debug tile groups (plain colours, all hidden) ─────────────────────
		var dbgEmpty     = MakeTileGroup( "empty",      MakeSolidColour(  60, 160,  60 ), false );
		var dbgPath      = MakeTileGroup( "path",       MakeSolidColour( 160, 150, 130 ), false );
		var dbgEntrance  = MakeTileGroup( "entrance",   MakeSolidColour(  80, 200, 220 ), false );
		var dbgObsMap    = MakeTileGroup( "obstacle",   MakeSolidColour( 140, 100,  60 ), false );
		var dbgBoundary  = MakeTileGroup( "boundary",   MakeSolidColour( 200,  30,  30 ), false );
		var dbgNoRender  = MakeTileGroup( "no_render",  MakeSolidColour( 120,   0,   0 ), false );  // X tiles
		var dbgOperation = MakeTileGroup( "operation",  MakeSolidColour( 220, 140,   0 ), false );  // H tiles

		var tilesNode = new Node3D { Name = "tiles" };
		parent.AddChild( tilesNode );

		int realTileCount = 0;

		// ── Tile loop ─────────────────────────────────────────────────────────
		for ( int ty = bbMinTy; ty <= bbMaxTy; ty++ )
		for ( int tx = bbMinTx; tx <= bbMaxTx; tx++ )
		{
			var attr = grid.GetRaw( tx, ty );
			bool hasObstacle = ( attr & 0x80 ) != 0;
			byte baseAttr = (byte)( attr & 0x7f );
			int rtx  = tx - bbMinTx, rty = ty - bbMinTy;
			float x0 = rty * TS, x1 = x0 + TS;
			float z0 = -(rtx * TS), z1 = z0 - TS;

			// Boundary: debug quad only.
			if ( baseAttr == 0x01 )
				AddQuad( dbgBoundary, x0, x1, z0, z1, Y );

			// Debug: obstacle sub-tiles from base.map
			if ( hasObstacle )
				AddQuad( dbgObsMap, x0, x1, z0, z1, Y );

			if ( baseAttr is 0x03 or 0x08 )
			{
				AddQuad( baseAttr == 0x08 ? dbgEntrance : dbgPath, x0, x1, z0, z1, Y );
			}
			else if ( baseAttr is 0x00 or 0x01 )
			{
				// Footprint mask only applies to truly empty tiles, not boundary.
				bool noRender = baseAttr == 0x00 && mask.NoBuild.Contains( (tx, ty) );
				bool isOpTile = baseAttr == 0x00 && mask.Operation.Contains( (tx, ty) );

				// Debug quad for 0x00 (0x01 already queued above).
				if ( baseAttr == 0x00 )
				{
					if      ( noRender ) AddQuad( dbgNoRender,  x0, x1, z0, z1, Y );
					else if ( isOpTile ) AddQuad( dbgOperation, x0, x1, z0, z1, Y );
					else                 AddQuad( dbgEmpty,     x0, x1, z0, z1, Y );
				}
			}

			// Current renderer still needs a fallback ground proxy for the full active map rect.
			// Original executable evidence says this is not the final terrain-surface model,
			// but rendering a base floor everywhere is better than exposing void in cells whose
			// real terrain/procedural surface pipeline we have not reimplemented yet.
			if ( sharedFloorMaterial != null && TryCreateFloorTile( tilesNode, sharedFloorMaterial, terrainHeightSampler, tx, ty, rtx, rty ) )
				realTileCount++;

			// TODO: H tiles -> attach clickable operation/objective node
		}

		if ( groundTex != null )
		{
			GD.Print( $"[LevelLoader] Floor: {realTileCount} textured tile instance(s)" );
		}
		else
		{
			GD.PrintErr( $"[LevelLoader] Floor: skipping textured tiles for '{CurrentLevel}' because no default tile texture was resolved" );
		}

		// ── Emit debug node (hidden by default) ───────────────────────────────
		var debugNode = new Node3D { Name = "debug", Visible = false };
		parent.AddChild( debugNode );

		foreach ( var grp in new[] { dbgEmpty, dbgPath, dbgEntrance,
									  dbgObsMap, dbgBoundary, dbgNoRender, dbgOperation } )
		{
			if ( grp.V.Count > 0 )
				EmitTileGroup( grp, grp.Tex!, TerrainShader, debugNode );
		}

		// Coord labels go into debug as well
		BuildCoordLabels( bbMinTx, bbMaxTx, bbMinTy, bbMaxTy, Y + 0.05f, debugNode );
	}

	// ── Ground texture ────────────────────────────────────────────────────────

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
		if ( !_fs.FileExists( fullPath ) )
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

	private static int EmitTileGroup( TileGroup g, ImageTexture tex, Shader shader, Node3D parent,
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

		var mat = new ShaderMaterial { Shader = shader };
		mat.SetShaderParameter( "Color", tex );
		mat.SetShaderParameter( "TileBrightness", 3.0f );
		extraSetup?.Invoke( mat );

		var inst = new MeshInstance3D { Mesh = am, Name = g.Name, Visible = g.Visible };
		inst.SetSurfaceOverrideMaterial( 0, mat );
		parent.AddChild( inst );
		return g.V.Count / 4;
	}

	private ShaderMaterial CreateFloorTileMaterial( ImageTexture texture )
	{
		var material = new ShaderMaterial { Shader = TerrainShader };
		material.SetShaderParameter( "Color", texture );
		material.SetShaderParameter( "HoverBrightness", 1.0f );
		material.SetShaderParameter( "TileBrightness", 3.0f );
		return material;
	}

	private bool TryCreateFloorTile(
		Node3D parent,
		ShaderMaterial material,
		TerrainHeightSampler? terrainHeightSampler,
		int tx,
		int ty,
		int relativeTx,
		int relativeTy )
	{
		const float ts = TileGrid.TileWorldSize;
		const float lift = 0.05f;
		float x0 = relativeTy * ts;
		float x1 = x0 + ts;
		float z0 = -( relativeTx * ts );
		float z1 = z0 - ts;
		float centerX = ( x0 + x1 ) * 0.5f;
		float centerZ = ( z0 + z1 ) * 0.5f;

		float centerY = terrainHeightSampler?.SampleHeight( centerX, centerZ, 0f ) ?? 0f;
		float y00 = ( terrainHeightSampler?.SampleHeight( x0, z0, centerY ) ?? centerY ) + lift;
		float y10 = ( terrainHeightSampler?.SampleHeight( x1, z0, centerY ) ?? centerY ) + lift;
		float y01 = ( terrainHeightSampler?.SampleHeight( x0, z1, centerY ) ?? centerY ) + lift;
		float y11 = ( terrainHeightSampler?.SampleHeight( x1, z1, centerY ) ?? centerY ) + lift;

		var mesh = BuildFloorTileMesh( x0, x1, z0, z1, y00, y10, y01, y11 );
		if ( mesh == null )
			return false;

		var tile = new MeshInstance3D
		{
			Name = $"tile_{tx}_{ty}",
			Mesh = mesh,
		};
		tile.SetSurfaceOverrideMaterial( 0, material );
		tile.SetMeta( "dbg_floor_tile_x", tx );
		tile.SetMeta( "dbg_floor_tile_y", ty );
		tile.SetMeta( "dbg_floor_center_y", centerY );
		tile.SetMeta( "dbg_floor_heightfield_flags", terrainHeightSampler?.GetCellFlags( relativeTy, relativeTx ) ?? 0 );
		tile.SetMeta( "dbg_floor_height_source", terrainHeightSampler != null ? "runtime_heightfield" : "flat_fallback" );
		parent.AddChild( tile );
		_floorTilesByMapCoord[new Vector2I( tx, ty )] = tile;
		return true;
	}

	private static ArrayMesh BuildFloorTileMesh( float x0, float x1, float z0, float z1, float y00, float y10, float y01, float y11 )
	{
		var vertices = new[]
		{
			new Vector3( x0, y00, z0 ),
			new Vector3( x1, y10, z0 ),
			new Vector3( x0, y01, z1 ),
			new Vector3( x1, y11, z1 ),
		};
		var uvs = new[]
		{
			new Vector2( 0f, 0f ),
			new Vector2( 1f, 0f ),
			new Vector2( 0f, 1f ),
			new Vector2( 1f, 1f ),
		};
		var normals = new[] { Vector3.Up, Vector3.Up, Vector3.Up, Vector3.Up };
		var indices = new[] { 0, 1, 3, 0, 3, 2 };

		var arrays = new Godot.Collections.Array();
		arrays.Resize( (int)Mesh.ArrayType.Max );
		arrays[(int)Mesh.ArrayType.Vertex] = vertices;
		arrays[(int)Mesh.ArrayType.TexUV] = uvs;
		arrays[(int)Mesh.ArrayType.Normal] = RecalculateQuadNormals( vertices, indices );
		arrays[(int)Mesh.ArrayType.Index] = indices;

		var mesh = new ArrayMesh();
		mesh.AddSurfaceFromArrays( Mesh.PrimitiveType.Triangles, arrays );
		return mesh;
	}

	public bool SetFloorTileBrightness( int tx, int ty, float brightness )
	{
		if ( !_floorTilesByMapCoord.TryGetValue( new Vector2I( tx, ty ), out var tile ) || !GodotObject.IsInstanceValid( tile ) )
			return false;

		var material = EnsureUniqueFloorTileMaterial( tile );
		material.SetShaderParameter( "TileBrightness", Mathf.Max( 0f, brightness ) );
		return true;
	}

	public void SetAllFloorTileBrightness( float brightness )
	{
		float clamped = Mathf.Max( 0f, brightness );
		foreach ( var tile in _floorTilesByMapCoord.Values )
		{
			if ( GodotObject.IsInstanceValid( tile ) )
				EnsureUniqueFloorTileMaterial( tile ).SetShaderParameter( "TileBrightness", clamped );
		}
	}

	private static ShaderMaterial EnsureUniqueFloorTileMaterial( MeshInstance3D tile )
	{
		if ( tile.GetSurfaceOverrideMaterial( 0 ) is ShaderMaterial existing && existing.ResourceLocalToScene )
			return existing;

		var source = tile.GetSurfaceOverrideMaterial( 0 ) as ShaderMaterial;
		var unique = source?.Duplicate() as ShaderMaterial ?? new ShaderMaterial { Shader = TerrainShader };
		unique.ResourceLocalToScene = true;
		tile.SetSurfaceOverrideMaterial( 0, unique );
		return unique;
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
			$"heightfield {sampler.SampleWidth}x{sampler.SampleGridHeight}, {sampler.SteepCellCount} steep cell(s)" );
		return sampler;
	}

	private sealed class TerrainHeightSampler
	{
		private const byte CellFlagMissingSample = 0x01;
		private const byte CellFlagSteep = 0x02;
		private const float VertexSnapTolerance = 1.0f;

		private readonly List<(Vector3 A, Vector3 B, Vector3 C)> _triangles = new();
		private readonly Dictionary<Vector2I, List<int>> _triangleIndicesByCell = new();
		private readonly Dictionary<Vector2I, float> _vertexHeightBySample = new();
		private float[]? _heightSamples;
		private byte[]? _cellFlags;

		public int SampleWidth { get; private set; }
		public int SampleGridHeight { get; private set; }
		public int SteepCellCount { get; private set; }

		public bool AddTriangle( Vector3 a, Vector3 b, Vector3 c )
		{
			var normal = ( b - a ).Cross( c - a );
			float normalLength = normal.Length();
			if ( normalLength < 0.0001f )
				return false;

			normal /= normalLength;
			if ( Mathf.Abs( normal.Y ) < 0.2f )
				return false;

			float twiceArea = Mathf.Abs( ( b.X - a.X ) * ( c.Z - a.Z ) - ( b.Z - a.Z ) * ( c.X - a.X ) );
			if ( twiceArea < 0.0001f )
				return false;

			int index = _triangles.Count;
			_triangles.Add( (a, b, c) );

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

		public void AddVertexSample( Vector3 vertex )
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
			if ( !_vertexHeightBySample.TryGetValue( key, out float existingHeight ) || vertex.Y > existingHeight )
				_vertexHeightBySample[key] = vertex.Y;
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
				if ( _vertexHeightBySample.TryGetValue( key, out float vertexHeight ) )
				{
					_heightSamples[sampleIndex] = vertexHeight;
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

						if ( !found || y > bestY )
						{
							bestY = y;
							found = true;
						}
					}
				}
			}

			return found ? bestY : fallback;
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
