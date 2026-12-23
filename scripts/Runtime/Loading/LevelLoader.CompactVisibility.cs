using Godot;
using System.Collections.Generic;

public partial class LevelLoader
{
	// Hidden is node state: it survives clip changes until another track shows the node.
	private readonly Dictionary<MeshInstance3D, HashSet<int>> _hiddenMeshes = new();

	private void ApplyVisibility( CompactTerrainAnimationState anim, float tick )
	{
		foreach ( var (mesh, track) in anim.VisibilityTracks )
		{
			if ( track.Sample( tick ) is not {} shown ) continue;
			if ( !_hiddenMeshes.TryGetValue( anim.Instance, out var hidden ) )
				_hiddenMeshes[anim.Instance] = hidden = new();
			if ( shown ) hidden.Remove( mesh );
			else hidden.Add( mesh );
		}
	}

	private int[] VisibleIndices( MeshInstance3D instance, SurfaceAnimationBuffer surface )
	{
		if ( !_hiddenMeshes.TryGetValue( instance, out var hidden ) || hidden.Count == 0 )
			return surface.Indices;
		var indices = new List<int>( surface.Indices.Length );
		for ( int i = 0; i + 2 < surface.Indices.Length; i += 3 )
		{
			if ( hidden.Contains( surface.SourceMeshIndices[surface.Indices[i]] ) ) continue;
			indices.Add( surface.Indices[i] );
			indices.Add( surface.Indices[i + 1] );
			indices.Add( surface.Indices[i + 2] );
		}
		// Keep the surface, and its material slot, with one degenerate triangle.
		return indices.Count > 0 ? indices.ToArray() : new[] { 0, 0, 0 };
	}

	private static (int Mesh, OpenTP.ModelFile.CompactVisibilityTrack Track)[] BindVisibilityTracks(
		SpawnedModelInfo spawned, OpenTP.ModelFile.CompactAnimationData anim )
	{
		var bound = new List<(int, OpenTP.ModelFile.CompactVisibilityTrack)>();
		foreach ( var track in anim.VisibilityTracks )
			if ( track.NodeIndex < spawned.Hierarchy.Count && spawned.Hierarchy[track.NodeIndex].IsRenderable )
				bound.Add( (spawned.Hierarchy[track.NodeIndex].VisibleMeshIndex, track) );
		return bound.ToArray();
	}
}
