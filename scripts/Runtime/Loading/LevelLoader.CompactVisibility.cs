using Godot;
using System.Collections.Generic;

public partial class LevelLoader
{
	// Hidden is node state: it survives clip changes until another track shows the node. A
	// hidden node hides its whole subtree (the balloon shop's balloon hangs from a pipe that
	// is off until the construction clip shows it), so a mesh records who hides it.
	private readonly Dictionary<MeshInstance3D, Dictionary<int, HashSet<int>>> _hiddenMeshes = new();

	private void ApplyVisibility( CompactTerrainAnimationState anim, float tick )
	{
		foreach ( var (mesh, node, track) in anim.VisibilityTracks )
		{
			if ( track.Sample( tick ) is not {} shown ) continue;
			if ( !_hiddenMeshes.TryGetValue( anim.Instance, out var hidden ) )
				_hiddenMeshes[anim.Instance] = hidden = new();
			if ( !hidden.TryGetValue( mesh, out var by ) )
				hidden[mesh] = by = new();
			if ( shown ) by.Remove( node );
			else by.Add( node );
			if ( by.Count == 0 ) hidden.Remove( mesh );
		}
	}

	// OpenTPI's own rules, where the data's tracks leave a piece showing: Box18 of the Water
	// tunnel is the one wreck piece its clips only lower, and the balloon shop's balloon has no
	// track, so it came with the foot of its pipe (tick 32) and waited in the air for the pipe's
	// nozzle, which reaches it at tick 82. The name guards the node number.
	private static readonly (string Clip, int Node, string Name, short[] Keys)[] ExtraTracks =
	{
		("tunnelm2.MD2", 8, "Box18", [-919]),
		("tunnelm3.MD2", 8, "Box18", [0]),
		("balloonc.MD2", 9, "balloon", [0, 82]),
	};

	private int[] VisibleIndices( MeshInstance3D instance, SurfaceAnimationBuffer surface )
	{
		if ( !_hiddenMeshes.TryGetValue( instance, out var hidden ) || hidden.Count == 0 )
			return surface.Indices;
		var indices = new List<int>( surface.Indices.Length );
		for ( int i = 0; i + 2 < surface.Indices.Length; i += 3 )
		{
			if ( hidden.ContainsKey( surface.SourceMeshIndices[surface.Indices[i]] ) ) continue;
			indices.Add( surface.Indices[i] );
			indices.Add( surface.Indices[i + 1] );
			indices.Add( surface.Indices[i + 2] );
		}
		// Keep the surface, and its material slot, with one degenerate triangle.
		return indices.Count > 0 ? indices.ToArray() : new[] { 0, 0, 0 };
	}

	private static (int Mesh, int Node, OpenTP.ModelFile.CompactVisibilityTrack Track)[] BindVisibilityTracks(
		SpawnedModelInfo spawned, OpenTP.ModelFile.CompactAnimationData anim, string fileName )
	{
		var bound = new List<(int, int, OpenTP.ModelFile.CompactVisibilityTrack)>();
		var tracks = new Dictionary<int, OpenTP.ModelFile.CompactVisibilityTrack>();
		foreach ( var track in anim.VisibilityTracks )
			tracks[track.NodeIndex] = track;
		foreach ( var (clip, node, name, keys) in ExtraTracks )
			if ( clip.Equals( fileName, System.StringComparison.OrdinalIgnoreCase ) && node < spawned.Hierarchy.Count &&
				 spawned.Hierarchy[node].Name.Equals( name, System.StringComparison.OrdinalIgnoreCase ) )
				tracks[node] = new OpenTP.ModelFile.CompactVisibilityTrack( node, keys );
		for ( int i = 0; i < spawned.Hierarchy.Count; i++ )
		{
			if ( !spawned.Hierarchy[i].IsRenderable ) continue;
			// The node's own track and every ancestor's; the depth guard ends a broken chain.
			for ( int node = i, depth = 0; node >= 0 && node < spawned.Hierarchy.Count && depth < spawned.Hierarchy.Count;
				  node = spawned.Hierarchy[node].ParentIndex, depth++ )
				if ( tracks.TryGetValue( node, out var track ) )
					bound.Add( (spawned.Hierarchy[i].VisibleMeshIndex, node, track) );
		}
		return bound.ToArray();
	}
}
