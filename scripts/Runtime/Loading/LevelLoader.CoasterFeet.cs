using Godot;
using System.Collections.Generic;

public partial class LevelLoader
{
	// Inc 004cf450..004cf701 selects the grid-aligned plate. The lowest
	// level restores it and follows the terrain at its four corners
	// (00471b5d..00471b7f -> 004ce470). The rotating tower is a child
	// in the MD2 and the floor does not inherit the tower's yaw.
	private void CoasterBasePlate( PylonSkin part, MeshInstance3D support, Vector2I tile,
		Dictionary<string, ImageTexture> textures )
	{
		if ( _terrainHeightField == null ||
			!TryGetTerrainTileHeights( _terrainHeightField, _bbMinTx, _bbMinTy, tile.X, tile.Y, out var h ) )
			return;
		var plate = part.Model.Meshes[0];
		if ( plate.Materials is not [var material] || material.Name is not { Length: > 0 } name ||
			!textures.ContainsKey( name ) || plate.TexCoords.Length != plate.Vertices.Length ) return;
		var uv = new Vector2[5];
		int corners = 0;
		const float size = TileGrid.TileWorldSize;
		for ( int i = 0; i < plate.Vertices.Length; i++ )
		{
			var point = plate.Vertices[i].Position;
			int x = Mathf.RoundToInt( point.X / size ), z = Mathf.RoundToInt( point.Z / size );
			if ( (uint)x > 1 || (uint)z > 1 || Mathf.Abs( point.Y ) > .01f ||
				Mathf.Abs( point.X - x * size ) > BaseGridTolerance || Mathf.Abs( point.Z - z * size ) > BaseGridTolerance ) return;
			int j = x + 2 * z;
			corners |= 1 << j;
			uv[j] = new( plate.TexCoords[i].X, 1 - plate.TexCoords[i].Y );
		}
		if ( corners != 15 ) return;
		// Subdivide on the floor's centre to avoid intersections on a
		// non-planar cell. A draft can disappear without editing the park.
		var origin = OpenTP.Simulation.World.ParkMapTransform.TileOrigin( tile.X, tile.Y, _bbMinTx, _bbMinTy, size );
		Vector3 Corner( float x, float z, float y ) => new( x,
			SeamHeight( x, z, y + FloorTerrainClearanceY ) + GroundDecalClearance, z );
		Vector3[] v = [
			Corner( origin.X, origin.Z, h.Y00 ), Corner( origin.X + size, origin.Z, h.Y10 ),
			Corner( origin.X, origin.Z - size, h.Y01 ), Corner( origin.X + size, origin.Z - size, h.Y11 ), default
		];
		v[4] = (v[0] + v[1] + v[2] + v[3]) * .25f;
		uv[4] = (uv[0] + uv[1] + uv[2] + uv[3]) * .25f;
		int[] indices = [0,1,4, 1,3,4, 3,2,4, 2,0,4];
		var mesh = new ArrayMesh();
		mesh.AddSurfaceFromArrays( Mesh.PrimitiveType.Triangles,
			BuildSurfaceArrays( v, uv, CalculateSurfaceNormals( v, indices ), indices ) );
		var ground = new MeshInstance3D { Name = "PylonGround", Mesh = mesh };
		ground.SetSurfaceOverrideMaterial( 0, CreateSurfaceMaterial( name, part.File, textures, false ) );
		ground.Transform = support.GlobalTransform.AffineInverse() * GlobalTransform;
		support.AddChild( ground );
	}
}
