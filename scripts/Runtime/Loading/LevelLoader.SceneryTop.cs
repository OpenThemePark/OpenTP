using Godot;
using System.Collections.Generic;

/// <summary>
/// How high the scenery stands over each tile (cliffs, river banks, rocks, fence),
/// so that the cursor's selection lies on top of it, tile by tile. The steps and
/// gaps this leaves are those of the original game.
/// </summary>
public partial class LevelLoader
{
	// Scenery lower than this above the ground does not hide the selection.
	private const float SceneryClearance = 1.5f;
	private const float ScenerySample = TileGrid.TileWorldSize / 4;

	private Dictionary<Vector2I, float>? _sceneryTops;

	public bool TryGetSceneryTop( Vector2I tile, out float top )
		=> (_sceneryTops ??= MeasureScenery()).TryGetValue( tile, out top );

	/// <summary>The ground at the middle of a tile, floor or not (river, cliff).</summary>
	public bool TryGetTileGround( Vector2I tile, out Vector3 centre )
	{
		centre = new Vector3( (tile.Y - _bbMinTy + 0.5f) * TileGrid.TileWorldSize, 0,
			-(tile.X - _bbMinTx + 0.5f) * TileGrid.TileWorldSize );
		if ( !TryGetTerrainHeightAtWorldXZ( centre.X, centre.Z, out float ground ) )
			return false;
		centre.Y = ground;
		return true;
	}

	private Dictionary<Vector2I, float> MeasureScenery()
	{
		var tops = new Dictionary<Vector2I, float>();
		foreach ( var path in new[] { "terrain/base_MD2", "obstacles", "features", "hoardings" } )
		{
			if ( GetNodeOrNull( path ) is not { } group )
				continue;
			foreach ( var node in group.FindChildren( "*", nameof( MeshInstance3D ), true, false ) )
				if ( node is MeshInstance3D { Mesh: not null } mesh && mesh.IsVisibleInTree() )
					MeasureMesh( mesh, tops );
		}
		return tops;
	}

	private void MeasureMesh( MeshInstance3D mesh, Dictionary<Vector2I, float> tops )
	{
		var transform = mesh.GlobalTransform;
		var faces = mesh.Mesh.GetFaces();
		for ( int i = 0; i + 2 < faces.Length; i += 3 )
		{
			Vector3 a = transform * faces[i], b = transform * faces[i + 1], c = transform * faces[i + 2];
			// Corners catch upright faces; samples catch the flat of large ones. A
			// corner on a tile's edge is drawn inwards, not to raise the neighbour.
			var middle = (a + b + c) / 3;
			AddSceneryPoint( a.Lerp( middle, 0.02f ), tops );
			AddSceneryPoint( b.Lerp( middle, 0.02f ), tops );
			AddSceneryPoint( c.Lerp( middle, 0.02f ), tops );
			float area = (b.X - a.X) * (c.Z - a.Z) - (c.X - a.X) * (b.Z - a.Z);
			if ( Mathf.Abs( area ) < 1f )
				continue;
			float minX = Mathf.Min( a.X, Mathf.Min( b.X, c.X ) ), maxX = Mathf.Max( a.X, Mathf.Max( b.X, c.X ) );
			float minZ = Mathf.Min( a.Z, Mathf.Min( b.Z, c.Z ) ), maxZ = Mathf.Max( a.Z, Mathf.Max( b.Z, c.Z ) );
			for ( float x = Mathf.Ceil( minX / ScenerySample ) * ScenerySample; x <= maxX; x += ScenerySample )
				for ( float z = Mathf.Ceil( minZ / ScenerySample ) * ScenerySample; z <= maxZ; z += ScenerySample )
				{
					float u = ((x - a.X) * (c.Z - a.Z) - (c.X - a.X) * (z - a.Z)) / area;
					float v = ((b.X - a.X) * (z - a.Z) - (x - a.X) * (b.Z - a.Z)) / area;
					if ( u >= 0 && v >= 0 && u + v <= 1 )
						AddSceneryPoint( new Vector3( x, a.Y + u * (b.Y - a.Y) + v * (c.Y - a.Y), z ), tops );
				}
		}
	}

	private void AddSceneryPoint( Vector3 point, Dictionary<Vector2I, float> tops )
	{
		if ( !TryGetTerrainHeightAtWorldXZ( point.X, point.Z, out float ground ) || point.Y <= ground + SceneryClearance )
			return;
		float x = point.X / TileGrid.TileWorldSize, z = -point.Z / TileGrid.TileWorldSize;
		var tile = new Vector2I( _bbMinTx + Mathf.FloorToInt( z ), _bbMinTy + Mathf.FloorToInt( x ) );
		if ( !tops.TryGetValue( tile, out float top ) || point.Y > top )
			tops[tile] = point.Y;
	}
}
