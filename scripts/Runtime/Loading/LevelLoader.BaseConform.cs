using Godot;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

// Game.exe keeps the heightmap: an object's ground plate stays level inside, its rim
// vertices go to the terrain (004CE600, vertex list collected by 004CF450), and the
// plate replaces the floor tiles under it (004C3710 marks them as cut out).
public partial class LevelLoader
{
	private const float BaseGroundHeight = 0.15f;
	private const float BaseGridTolerance = 0.1f;
	// A transparent ground decal needs the floor behind it. Keep the two
	// depth values distinct even when all four corners snap to the same tile.
	private const float GroundDecalClearance = 0.02f;

	// Per surface, in mesh space. Kept because every animated pose rewrites the vertices.
	private readonly ConditionalWeakTable<MeshInstance3D, Vector3[][]> _groundOffsets = new();

	private void ConformBaseToTerrain( Node3D root, IReadOnlyList<PlacementValidator.PlacedShapeCell> footprint, Vector2I[] opened )
	{
		const float size = TileGrid.TileWorldSize;
		var cells = new HashSet<Vector2I>();
		foreach ( var cell in footprint )
		{
			var origin = OpenTP.Simulation.World.ParkMapTransform.TileOrigin( cell.TileX, cell.TileY, _bbMinTx, _bbMinTy, size );
			// A tile spans x0..x0+size and z0-size..z0.
			cells.Add( new Vector2I( Mathf.RoundToInt( origin.X / size ), Mathf.RoundToInt( origin.Z / size ) - 1 ) );
		}

		// On a tile corner or edge that has the footprint on one side only.
		bool OnRim( float x, float z )
		{
			int i = Mathf.RoundToInt( x / size ), j = Mathf.RoundToInt( z / size );
			bool lineX = Mathf.Abs( x - i * size ) <= BaseGridTolerance;
			bool lineZ = Mathf.Abs( z - j * size ) <= BaseGridTolerance;
			if ( !lineX && !lineZ ) return false;
			int inside = 0, total = 0;
			foreach ( int column in lineX ? new[] { i - 1, i } : new[] { Mathf.FloorToInt( x / size ) } )
				foreach ( int row in lineZ ? new[] { j - 1, j } : new[] { Mathf.FloorToInt( z / size ) } )
				{
					total++;
					if ( cells.Contains( new Vector2I( column, row ) ) ) inside++;
				}
			return inside > 0 && inside < total;
		}

		var toLoader = GlobalTransform.AffineInverse();
		float baseY = (toLoader * root.GlobalPosition).Y;
		var plate = new List<(Vector3 A, Vector3 B, Vector3 C)>();
		var coverage = new GroundProjection();
		foreach ( var node in root.FindChildren( "*", "MeshInstance3D", true, false ) )
		{
			if ( node is not MeshInstance3D { Mesh: ArrayMesh mesh } instance ) continue;
			var place = toLoader * instance.GlobalTransform;
			var intoMesh = place.Basis.Inverse();
			var offsets = new Vector3[mesh.GetSurfaceCount()][];
			bool moved = false;
			for ( int s = 0; s < offsets.Length; s++ )
			{
				var vertices = mesh.SurfaceGetArrays( s )[(int)Mesh.ArrayType.Vertex].AsVector3Array();
				offsets[s] = new Vector3[vertices.Length];
				var shaped = new Vector3[vertices.Length];
				var flat = new bool[vertices.Length];
				for ( int i = 0; i < vertices.Length; i++ )
				{
					var point = shaped[i] = place * vertices[i];
					flat[i] = Mathf.Abs( point.Y - baseY ) <= BaseGroundHeight;
					if ( !flat[i] || !OnRim( point.X, point.Z ) ) continue;
					var world = GlobalTransform * point;
					if ( !TryGetTerrainHeightAtWorldXZ( world.X, world.Z, out float ground ) ) continue;
					// The rim meets the floor around it exactly; the plate rises to its own height inside.
					float floor = (toLoader * new Vector3( world.X, ground, world.Z )).Y + FloorTerrainClearanceY;
					// Some plates stop a few hundredths short of their grid line (hvbumps: 0.027).
					var move = new Vector3( OntoGridLine( point.X ) - point.X, SeamHeight( point.X, point.Z, floor ) - point.Y, OntoGridLine( point.Z ) - point.Z );
					if ( move.Length() < 0.001f ) continue;
					offsets[s][i] = intoMesh * move;
					shaped[i] += move;
					moved = true;
				}

				if ( !instance.Visible ) continue;
				var indices = mesh.SurfaceGetArrays( s )[(int)Mesh.ArrayType.Index].AsInt32Array();
				for ( int i = 0; i + 2 < indices.Length; i += 3 )
				{
					int a = indices[i], b = indices[i + 1], c = indices[i + 2];
					if ( !flat[a] || !flat[b] || !flat[c] ) continue;
					coverage.Cover( place * vertices[a], place * vertices[b], place * vertices[c], _bbMinTx, _bbMinTy );
					plate.Add( (shaped[a], shaped[b], shaped[c]) );
				}

				// Keep the unbiased plate for terrain seams and sloped underlays.
				// Apply the separation only to the rendered, fully flat surface,
				// including subsequent poses rebuilt from the original mesh.
				if ( vertices.Length > 0 && flat.All( value => value ) &&
					instance.GetActiveMaterial( s ) is ShaderMaterial material &&
					material.GetShaderParameter( "Color" ).As<Texture2D>() is { } texture &&
					SurfaceMaterials.AlphaOf( texture ).Mode != OpenTP.TextureAlphaMode.Opaque )
				{
					// Godot sorts transparent surfaces on the same instance together.
					// Draw the decal before foliage or water, even when both use blending.
					material.RenderPriority = -1;
					var lift = intoMesh * (Vector3.Up * GroundDecalClearance);
					for ( int i = 0; i < vertices.Length; i++ ) offsets[s][i] += lift;
					moved = true;
				}
			}
			if ( !moved ) continue;

			// Animated instances already own their mesh; the others share the template's.
			if ( !_compactTerrainAnimations.Any( a => a.Instance == instance ) &&
				!_unknownConstructAnimations.Any( a => a.Instance == instance ) )
				instance.Mesh = mesh = (ArrayMesh)mesh.Duplicate();
			_groundOffsets.AddOrUpdate( instance, offsets );
			RewriteGrounded( instance, mesh, offsets );
		}

		// The status panels stand along the plate's rim.
		root.SetMeta( "plate_points", plate.SelectMany( t => new[] { t.A, t.B, t.C } ).Select( p => GlobalTransform * p ).ToArray() );

		ShapeFloorUnder( root, footprint.Select( cell => new Vector2I( cell.TileX, cell.TileY ) ).Except( opened ).ToArray(),
			plate, coverage, baseY - PlacedObjectLiftY, OnRim );
	}

	// Ground plates authored into the map are not always at the drawn floor: the science bridge's
	// east bank lies 0.12 under it, which leaves a slit open to the sky. Their vertices on grid
	// lines that are within ground tolerance of the floor are put on it.
	private void SealLevelPlate( Node3D root )
	{
		const float size = TileGrid.TileWorldSize;
		var toLoader = GlobalTransform.AffineInverse();
		foreach ( var node in root.FindChildren( "*", "MeshInstance3D", true, false ) )
		{
			if ( node is not MeshInstance3D { Mesh: ArrayMesh mesh } instance ) continue;
			var place = toLoader * instance.GlobalTransform;
			var intoMesh = place.Basis.Inverse();
			var offsets = new Vector3[mesh.GetSurfaceCount()][];
			bool moved = false;
			for ( int s = 0; s < offsets.Length; s++ )
			{
				var vertices = mesh.SurfaceGetArrays( s )[(int)Mesh.ArrayType.Vertex].AsVector3Array();
				offsets[s] = new Vector3[vertices.Length];
				for ( int i = 0; i < vertices.Length; i++ )
				{
					var point = place * vertices[i];
					if ( Mathf.Abs( point.X - Mathf.Round( point.X / size ) * size ) > BaseGridTolerance &&
						Mathf.Abs( point.Z - Mathf.Round( point.Z / size ) * size ) > BaseGridTolerance ) continue;
					var world = GlobalTransform * point;
					if ( !TryGetTerrainHeightAtWorldXZ( world.X, world.Z, out float ground ) ) continue;
					float floor = (toLoader * new Vector3( world.X, ground, world.Z )).Y + FloorTerrainClearanceY;
					float delta = SeamHeight( point.X, point.Z, floor ) - point.Y;
					if ( Mathf.Abs( delta ) < 0.001f || Mathf.Abs( delta ) > BaseGroundHeight ) continue;
					offsets[s][i] = intoMesh * new Vector3( 0, delta, 0 );
					moved = true;
				}
			}
			if ( !moved ) continue;

			// Animated instances already own their mesh; the others share the template's.
			if ( !_compactTerrainAnimations.Any( a => a.Instance == instance ) &&
				!_unknownConstructAnimations.Any( a => a.Instance == instance ) )
				instance.Mesh = mesh = (ArrayMesh)mesh.Duplicate();
			_groundOffsets.AddOrUpdate( instance, offsets );
			RewriteGrounded( instance, mesh, offsets );
		}
	}

	// Floor tiles, base.MD2 and object plates are separate meshes with heights of their own.
	// A step of a few hundredths between two of them shows the sky, so drawn vertices on a
	// corner of base.MD2 take its height.
	private readonly Dictionary<Vector2I, List<float>> _baseCorners = new();

	private void CollectBaseCorners( Node3D terrain )
	{
		_baseCorners.Clear();
		var toLoader = GlobalTransform.AffineInverse();
		foreach ( var node in terrain.FindChildren( "*", "MeshInstance3D", true, false ) )
		{
			if ( node is not MeshInstance3D { Mesh: ArrayMesh mesh } instance || instance.Name != "base_MD2" ) continue;
			var place = toLoader * instance.GlobalTransform;
			foreach ( var vertex in mesh.GetFaces() )
			{
				var point = place * vertex;
				if ( !OnCorner( point.X, point.Z, out var corner ) ) continue;
				if ( !_baseCorners.TryGetValue( corner, out var heights ) ) _baseCorners[corner] = heights = [];
				heights.Add( point.Y );
			}
		}
	}

	private static bool OnCorner( float x, float z, out Vector2I corner )
	{
		const float size = TileGrid.TileWorldSize;
		corner = new Vector2I( Mathf.RoundToInt( x / size ), Mathf.RoundToInt( z / size ) );
		return Mathf.Abs( x - corner.X * size ) <= BaseGridTolerance && Mathf.Abs( z - corner.Y * size ) <= BaseGridTolerance;
	}

	private float SeamHeight( float x, float z, float y )
	{
		if ( !OnCorner( x, z, out var corner ) || !_baseCorners.TryGetValue( corner, out var heights ) ) return y;
		float nearest = heights.MinBy( height => Mathf.Abs( height - y ) );
		return Mathf.Abs( nearest - y ) <= BaseGroundHeight ? nearest : y;
	}

	private static float OntoGridLine( float value )
	{
		float line = Mathf.Round( value / TileGrid.TileWorldSize ) * TileGrid.TileWorldSize;
		return Mathf.Abs( value - line ) <= BaseGridTolerance ? line : value;
	}

	// The floor under a ground plate takes the plate's shape, so the two never cross.
	// Tiles the plate covers are redrawn from its own triangles with their ground texture.
	private void ShapeFloorUnder( Node3D root, Vector2I[] cells, List<(Vector3 A, Vector3 B, Vector3 C)> plate,
		GroundProjection coverage, float level, System.Func<float, float, bool> onRim )
	{
		cells = cells.Where( _floorQuads.ContainsKey ).ToArray();
		var covered = cells.Where( cell => coverage[cell] == ulong.MaxValue ).ToHashSet();
		if ( covered.Count == 0 ) return;
		// Level ground already has the plate's shape.
		if ( cells.All( cell => FloorVertices( cell ).All( v => Mathf.Abs( v.Y - level ) < 0.05f ) ) ) return;

		var saved = new List<(FloorQuad Quad, Vector3[] Corners)>();
		foreach ( var group in cells.GroupBy( cell => _floorQuads[cell].Instance ) )
			EditFloor( group.Key, vertices =>
			{
				foreach ( var cell in group )
				{
					int first = _floorQuads[cell].FirstVertex;
					saved.Add( (_floorQuads[cell], vertices[first..(first + 5)]) );
					for ( int i = first; i < first + 5; i++ )
						if ( covered.Contains( cell ) ) vertices[i] = vertices[first];
						else if ( !onRim( vertices[i].X, vertices[i].Z ) ) vertices[i].Y = level + FloorTerrainClearanceY;
				}
			} );

		var underlays = cells.Select( cell => (Cell: cell, Triangles: plate.Where( t => CellAt( (t.A + t.B + t.C) / 3 ) == cell ).ToArray()) )
			.Where( tile => tile.Triangles.Length > 0 )
			.GroupBy( tile => _floorQuads[tile.Cell].Instance )
			.Select( group => AddFloorUnderlay( group.Key, group.ToArray(), onRim ) )
			.ToArray();

		// A cancelled placement frees the object: put its ground back.
		root.TreeExiting += () =>
		{
			foreach ( var underlay in underlays )
				if ( GodotObject.IsInstanceValid( underlay ) ) underlay.QueueFree();
			foreach ( var group in saved.GroupBy( tile => tile.Quad.Instance ) )
				EditFloor( group.Key, vertices =>
				{
					foreach ( var (quad, corners) in group ) corners.CopyTo( vertices, quad.FirstVertex );
				} );
		};
	}

	private IEnumerable<Vector3> FloorVertices( Vector2I cell )
	{
		var quad = _floorQuads[cell];
		if ( !GodotObject.IsInstanceValid( quad.Instance ) || quad.Instance.Mesh is not ArrayMesh mesh ) return [];
		return mesh.SurfaceGetArrays( 0 )[(int)Mesh.ArrayType.Vertex].AsVector3Array().Skip( quad.FirstVertex ).Take( 5 );
	}

	// Floor cells are indexed column-from-Z, row-from-X.
	private Vector2I CellAt( Vector3 point ) => new(
		_bbMinTx + Mathf.FloorToInt( -point.Z / TileGrid.TileWorldSize ),
		_bbMinTy + Mathf.FloorToInt( point.X / TileGrid.TileWorldSize ) );

	private MeshInstance3D AddFloorUnderlay( MeshInstance3D floor, (Vector2I Cell, (Vector3 A, Vector3 B, Vector3 C)[] Triangles)[] tiles,
		System.Func<float, float, bool> onRim )
	{
		var vertices = new List<Vector3>();
		var uvs = new List<Vector2>();
		foreach ( var (cell, triangles) in tiles )
		{
			var origin = OpenTP.Simulation.World.ParkMapTransform.TileOrigin( cell.X, cell.Y, _bbMinTx, _bbMinTy, TileGrid.TileWorldSize );
			foreach ( var (a, b, c) in triangles )
			{
				// Same winding as the floor tiles.
				bool flip = (b.X - a.X) * (c.Z - a.Z) - (b.Z - a.Z) * (c.X - a.X) > 0;
				foreach ( var point in flip ? new[] { a, c, b } : new[] { a, b, c } )
				{
					// The rim is already at floor height.
					vertices.Add( onRim( point.X, point.Z ) ? point : point - new Vector3( 0, PlacedObjectLiftY - FloorTerrainClearanceY, 0 ) );
					uvs.Add( new Vector2( point.X - origin.X, origin.Z - point.Z ) / TileGrid.TileWorldSize );
				}
			}
		}

		var points = vertices.ToArray();
		var order = Enumerable.Range( 0, points.Length ).ToArray();
		var arrays = new Godot.Collections.Array();
		arrays.Resize( (int)Mesh.ArrayType.Max );
		arrays[(int)Mesh.ArrayType.Vertex] = points;
		arrays[(int)Mesh.ArrayType.TexUV] = uvs.ToArray();
		arrays[(int)Mesh.ArrayType.Normal] = RecalculateQuadNormals( points, order );
		arrays[(int)Mesh.ArrayType.Color] = BuildWhiteVertexColors( points.Length );
		arrays[(int)Mesh.ArrayType.Index] = order;
		var mesh = new ArrayMesh();
		mesh.AddSurfaceFromArrays( Mesh.PrimitiveType.Triangles, arrays );

		var underlay = new MeshInstance3D { Name = "underlay", Mesh = mesh, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
		underlay.SetSurfaceOverrideMaterial( 0, floor.GetSurfaceOverrideMaterial( 0 ) );
		floor.AddChild( underlay );
		return underlay;
	}

	private void RewriteGrounded( MeshInstance3D instance, ArrayMesh mesh, Vector3[][] offsets )
	{
		var surfaces = Enumerable.Range( 0, mesh.GetSurfaceCount() ).Select( s => (
			Type: mesh.SurfaceGetPrimitiveType( s ),
			Arrays: mesh.SurfaceGetArrays( s ),
			Shapes: mesh.SurfaceGetBlendShapeArrays( s ),
			Material: mesh.SurfaceGetMaterial( s ),
			Override: instance.GetSurfaceOverrideMaterial( s ) ) ).ToArray();
		ForgetMeshUpload( mesh );
		mesh.ClearSurfaces();
		for ( int s = 0; s < surfaces.Length; s++ )
		{
			var surface = surfaces[s];
			foreach ( var arrays in surface.Shapes.Prepend( surface.Arrays ) )
			{
				var vertices = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
				for ( int i = 0; i < vertices.Length; i++ ) vertices[i] += offsets[s][i];
				arrays[(int)Mesh.ArrayType.Vertex] = vertices;
			}
			mesh.AddSurfaceFromArrays( surface.Type, surface.Arrays, surface.Shapes );
			mesh.SurfaceSetMaterial( s, surface.Material );
			instance.SetSurfaceOverrideMaterial( s, surface.Override );
		}
	}

	/// <summary>Puts the rim of a freshly posed surface back on the terrain.</summary>
	private void KeepGrounded( MeshInstance3D instance, int surface, Vector3[] vertices )
	{
		if ( !_groundOffsets.TryGetValue( instance, out var offsets ) || surface >= offsets.Length ||
			offsets[surface].Length != vertices.Length ) return;
		for ( int i = 0; i < vertices.Length; i++ ) vertices[i] += offsets[surface][i];
	}
}
