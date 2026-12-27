using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>One continuous overlay per colour. Use the same four triangles
/// as FloorTileBatch.AddTile so a slope cannot hide half a square.</summary>
public static class CoasterGuideMesh
{
	public static (Vector3[] Vertices, int[] Indices) Build(
		IEnumerable<Vector2I> tiles, Func<Vector2I, Vector3> corner )
	{
		var corners = new Dictionary<Vector2I, int>();
		var vertices = new List<Vector3>();
		var indices = new List<int>();
		int Index( Vector2I grid )
		{
			if ( corners.TryGetValue( grid, out int index ) ) return index;
			index = vertices.Count;
			corners.Add( grid, index );
			vertices.Add( corner( grid ) );
			return index;
		}

		foreach ( var tile in tiles.Distinct() )
		{
			// Increasing the map column goes east. The row goes towards -Z.
			int a = Index( tile ), b = Index( tile + new Vector2I( 0, 1 ) );
			int c = Index( tile + new Vector2I( 1, 0 ) ), d = Index( tile + Vector2I.One );
			int mid = vertices.Count;
			vertices.Add( (vertices[a] + vertices[b] + vertices[c] + vertices[d]) * 0.25f );
			indices.AddRange( [a, b, mid, b, d, mid, d, c, mid, c, a, mid] );
		}
		return (vertices.ToArray(), indices.ToArray());
	}
}
