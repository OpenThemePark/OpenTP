using Godot;
using System.Collections.Generic;
using System.Linq;

// Every ride ships its own ground plate. Those that dig below it (the Diving Bell
// Drop well) need the park's floor tiles gone, or the tiles cover the pit.
public partial class LevelLoader
{
	private readonly record struct FloorQuad( MeshInstance3D Instance, int FirstVertex );
	private readonly Dictionary<Vector2I, FloorQuad> _floorQuads = new();

	// Model units; a tile is 10. Deeper than any ground plate's own thickness.
	private const float PitDepth = 2f;

	private Vector2I[] OpenFloorUnder( Node3D root, IReadOnlyList<PlacementValidator.PlacedShapeCell> footprint, Node3D? lifetime = null )
	{
		float below = root.Position.Y - PitDepth;
		bool digs = root.GetChildren().OfType<MeshInstance3D>()
			.Any( model => model.Mesh != null && model.Visible && (root.Transform * model.Transform * model.Mesh.GetAabb()).Position.Y < below );
		if ( !digs ) return [];

		// Only the tiles the pit runs under, and only where the object draws over
		// them completely: never show the sky.
		var projection = new GroundProjection( root, _bbMinTx, _bbMinTy, opaqueOnly: true );
		var pit = new GroundProjection( root, _bbMinTx, _bbMinTy, below );
		var covered = footprint.Select( cell => new Vector2I( cell.TileX, cell.TileY ) )
			.Where( cell => pit[cell] != 0 && projection[cell] == ulong.MaxValue && _floorQuads.ContainsKey( cell ) )
			.ToArray();
		if ( covered.Length == 0 ) return [];

		var closed = new List<(FloorQuad Quad, Vector3[] Corners)>();
		foreach ( var group in covered.GroupBy( cell => _floorQuads[cell].Instance ) )
			EditFloor( group.Key, vertices =>
			{
				foreach ( var cell in group )
				{
					var quad = _floorQuads[cell];
					closed.Add( (quad, vertices[quad.FirstVertex..(quad.FirstVertex + 5)]) );
					for ( int i = 1; i < 5; i++ ) vertices[quad.FirstVertex + i] = vertices[quad.FirstVertex];
				}
			} );
		// A cancelled placement frees the object: put its ground back.
		(lifetime ?? root).TreeExiting += () =>
		{
			foreach ( var group in closed.GroupBy( tile => tile.Quad.Instance ) )
				EditFloor( group.Key, vertices =>
				{
					foreach ( var (quad, corners) in group ) corners.CopyTo( vertices, quad.FirstVertex );
				} );
		};
		GD.Print( $"[LevelLoader] Floor opened under {root.Name}: {covered.Length}/{footprint.Count} tiles" );
		return covered;
	}

	private static void EditFloor( MeshInstance3D instance, System.Action<Vector3[]> edit )
	{
		if ( !GodotObject.IsInstanceValid( instance ) || instance.Mesh is not ArrayMesh mesh ) return;
		using var arrays = mesh.SurfaceGetArrays( 0 );
		var vertices = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
		edit( vertices );
		arrays[(int)Mesh.ArrayType.Vertex] = vertices;
		var material = instance.GetSurfaceOverrideMaterial( 0 );
		mesh.ClearSurfaces();
		mesh.AddSurfaceFromArrays( Mesh.PrimitiveType.Triangles, arrays );
		instance.SetSurfaceOverrideMaterial( 0, material );
	}
}
