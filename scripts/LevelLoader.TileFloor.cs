using Godot;
using System.Collections.Generic;

public partial class LevelLoader
{
	// ── Bounding box ──────────────────────────────────────────────────────────

	private void ComputeBoundingBox( string terrainWadBase )
	{
		var mapPath = $"{terrainWadBase}/base.map";
		if ( !_fs.FileExists( mapPath ) ) return;

		TileGrid grid;
		try { grid = TileGrid.FromBytes( _fs.ReadAllBytes( mapPath ) ); }
		catch { return; }

		var rowCount = new int[TileGrid.Height];
		var colCount = new int[TileGrid.Width];
		for ( int ty = 0; ty < TileGrid.Height; ty++ )
		for ( int tx = 0; tx < TileGrid.Width;  tx++ )
		{
			if ( grid.GetRaw( tx, ty ) != 0x01 ) continue;
			rowCount[ty]++;
			colCount[tx]++;
		}

		int maxCount = 0;
		for ( int i = 0; i < TileGrid.Height; i++ ) if ( rowCount[i] > maxCount ) maxCount = rowCount[i];
		for ( int i = 0; i < TileGrid.Width;  i++ ) if ( colCount[i] > maxCount ) maxCount = colCount[i];
		if ( maxCount == 0 ) return;

		int threshold = System.Math.Max( 5, (int)( maxCount * 0.45f ) );
		int minTy = -1, maxTy = -1, minTx = -1, maxTx = -1;
		for ( int ty = 0;                   ty < TileGrid.Height; ty++ ) { if ( rowCount[ty] >= threshold ) { minTy = ty; break; } }
		for ( int ty = TileGrid.Height - 1; ty >= 0;              ty-- ) { if ( rowCount[ty] >= threshold ) { maxTy = ty; break; } }
		for ( int tx = 0;                   tx < TileGrid.Width;  tx++ ) { if ( colCount[tx] >= threshold ) { minTx = tx; break; } }
		for ( int tx = TileGrid.Width  - 1; tx >= 0;              tx-- ) { if ( colCount[tx] >= threshold ) { maxTx = tx; break; } }
		if ( minTy < 0 || maxTy < 0 || minTx < 0 || maxTx < 0 ) return;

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

	// ── Tile floor ────────────────────────────────────────────────────────────

	private void BuildTileFloor( string terrainWadBase, Dictionary<string, ImageTexture> texCache, Node3D parent )
	{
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

		// Bounding box from boundary tiles
		int bbMinTx = TileGrid.Width,  bbMaxTx = -1;
		int bbMinTy = TileGrid.Height, bbMaxTy = -1;
		for ( int ty = 0; ty < TileGrid.Height; ty++ )
		for ( int tx = 0; tx < TileGrid.Width;  tx++ )
		{
			if ( grid.GetRaw( tx, ty ) != 0x01 ) continue;
			if ( tx < bbMinTx ) bbMinTx = tx; if ( tx > bbMaxTx ) bbMaxTx = tx;
			if ( ty < bbMinTy ) bbMinTy = ty; if ( ty > bbMaxTy ) bbMaxTy = ty;
		}
		if ( bbMaxTx < 0 ) { GD.Print( "[LevelLoader] No boundary tiles — skipping floor" ); return; }

		var groundTex = LoadGroundTexture( terrainWadBase );

		// Footprint mask from obstacle + special-ride SAMs
		var mask = BuildFootprintMask();

		// ── Real tile groups (terrain texture) ───────────────────────────────
		var empty = MakeTileGroup( "empty", groundTex, true  );

		// ── Debug tile groups (plain colours, all hidden) ─────────────────────
		var dbgEmpty     = MakeTileGroup( "empty",      MakeSolidColour(  60, 160,  60 ), false );
		var dbgPath      = MakeTileGroup( "path",       MakeSolidColour( 160, 150, 130 ), false );
		var dbgEntrance  = MakeTileGroup( "entrance",   MakeSolidColour(  80, 200, 220 ), false );
		var dbgObsMap    = MakeTileGroup( "obstacle",   MakeSolidColour( 140, 100,  60 ), false );
		var dbgBoundary  = MakeTileGroup( "boundary",   MakeSolidColour( 200,  30,  30 ), false );
		var dbgNoRender  = MakeTileGroup( "no_render",  MakeSolidColour( 120,   0,   0 ), false );  // X tiles
		var dbgOperation = MakeTileGroup( "operation",  MakeSolidColour( 220, 140,   0 ), false );  // H tiles

		// ── Tile loop ─────────────────────────────────────────────────────────
		for ( int ty = bbMinTy; ty <= bbMaxTy; ty++ )
		for ( int tx = bbMinTx; tx <= bbMaxTx; tx++ )
		{
			var attr = grid.GetRaw( tx, ty );
			int rtx  = tx - bbMinTx, rty = ty - bbMinTy;
			float x0 = rty * TS, x1 = x0 + TS;
			float z0 = -(rtx * TS), z1 = z0 - TS;

			// Boundary: debug quad only; real tile rendered below with empty ground
			if ( attr == 0x01 )
				AddQuad( dbgBoundary, x0, x1, z0, z1, Y );

			// Debug: obstacle sub-tiles from base.map
			if ( (attr & 0x80) != 0 )
			{
				AddQuad( dbgObsMap, x0, x1, z0, z1, Y );
				continue;  // no real ground tile under obstacle meshes
			}

			// Path / entrance — no real tile; debug only
			if ( attr is 0x03 or 0x08 )
			{
				AddQuad( attr == 0x08 ? dbgEntrance : dbgPath, x0, x1, z0, z1, Y );
				continue;
			}

			// Empty ground (0x00) and boundary (0x01) — both render terrain texture
			if ( attr is 0x00 or 0x01 )
			{
				// Footprint mask only applies to truly empty tiles, not boundary
				bool noRender = attr == 0x00 && mask.NoBuild.Contains( (tx, ty) );
				bool isOpTile = attr == 0x00 && mask.Operation.Contains( (tx, ty) );

				// Debug quad for 0x00 (0x01 already queued above)
				if ( attr == 0x00 )
				{
					if      ( noRender ) AddQuad( dbgNoRender,  x0, x1, z0, z1, Y );
					else if ( isOpTile ) AddQuad( dbgOperation, x0, x1, z0, z1, Y );
					else                 AddQuad( dbgEmpty,     x0, x1, z0, z1, Y );
				}

				// Real: skip X tiles; H and normal empty tiles render terrain
				if ( noRender ) continue;

				AddQuad( empty, x0, x1, z0, z1, Y );

				// TODO: H tiles → attach clickable operation/objective node
				continue;
			}
		}

		// ── Emit real tiles ───────────────────────────────────────────────────
		var tilesNode = new Node3D { Name = "tiles" };
		parent.AddChild( tilesNode );

		int total = 0;
		total += EmitTileGroup( empty, groundTex, TerrainShader, tilesNode );

		GD.Print( $"[LevelLoader] Floor: {total} tiles" );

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

	private ImageTexture LoadGroundTexture( string terrainWadBase )
	{
		var path = $"{terrainWadBase}/pathtex/mount06.fsh";
		if ( _fs.FileExists( path ) )
		{
			var t = TpiLoader.LoadTexture( path );
			if ( t != null )
			{
				GD.Print( "[LevelLoader] Ground texture: pathtex/mount06.fsh" );
				return t;
			}
		}
		GD.Print( "[LevelLoader] pathtex/mount06.fsh not found — using solid colour fallback" );
		return MakeSolidColour( 50, 120, 30 );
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
		extraSetup?.Invoke( mat );

		var inst = new MeshInstance3D { Mesh = am, Name = g.Name, Visible = g.Visible };
		inst.SetSurfaceOverrideMaterial( 0, mat );
		parent.AddChild( inst );
		return g.V.Count / 4;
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
