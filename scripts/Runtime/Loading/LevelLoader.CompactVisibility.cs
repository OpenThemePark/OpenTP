using System.Linq;
using Godot;
using System.Collections.Generic;

public partial class LevelLoader
{
	// Game.exe keeps one hidden bit (0x10) per node, not inherited by its children: the clip
	// that starts sets it on its own list and visibility tracks toggle it (004DDAE0).
	private readonly Dictionary<MeshInstance3D, HashSet<int>> _hiddenMeshes = new();
	private readonly Dictionary<MeshInstance3D, List<(CompactTerrainAnimationState Clip, float Tick)>> _startedClips = new();

	// The clips now driving a mesh, one per channel. Those gone show what they hid and
	// animated (004DE800); those new, or started over, hide their list (004DEFA0).
	private void StartClips( MeshInstance3D instance, IReadOnlyList<(CompactTerrainAnimationState Clip, float Tick)> now )
	{
		if ( !_startedClips.TryGetValue( instance, out var before ) )
			_startedClips[instance] = before = new();
		if ( !_hiddenMeshes.TryGetValue( instance, out var hidden ) )
			_hiddenMeshes[instance] = hidden = new();

		foreach ( var (clip, _) in before )
			if ( now.All( part => part.Clip != clip ) )
			{
				hidden.ExceptWith( clip.ClipHidden );
				hidden.ExceptWith( clip.ClipTargets );
			}

		foreach ( var (clip, tick) in now )
			if ( !before.Any( part => part.Clip == clip && part.Tick <= tick + 0.5f ) )
				hidden.UnionWith( clip.ClipHidden );

		before.Clear();
		before.AddRange( now );
	}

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

	// OpenTPI's own rule: Box18 of the Water tunnel is the one wreck piece the clips only
	// lower, and it stayed poking out of the snow. The name guards the node number.
	private static readonly (string Clip, int Node, string Name, short[] Keys)[] ExtraTracks =
	{
		("tunnelm2.MD2", 8, "Box18", [-919]),
		("tunnelm3.MD2", 8, "Box18", [0]),
	};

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
		SpawnedModelInfo spawned, OpenTP.ModelFile.CompactAnimationData anim, string fileName )
	{
		var tracks = new Dictionary<int, OpenTP.ModelFile.CompactVisibilityTrack>();
		foreach ( var track in anim.VisibilityTracks )
			tracks[track.NodeIndex] = track;
		foreach ( var (clip, node, name, keys) in ExtraTracks )
			if ( clip.Equals( fileName, System.StringComparison.OrdinalIgnoreCase ) && node < spawned.Hierarchy.Count &&
				 spawned.Hierarchy[node].Name.Equals( name, System.StringComparison.OrdinalIgnoreCase ) )
				tracks[node] = new OpenTP.ModelFile.CompactVisibilityTrack( node, keys );
		return tracks.Where( pair => pair.Key < spawned.Hierarchy.Count && spawned.Hierarchy[pair.Key].IsRenderable )
			.Select( pair => (spawned.Hierarchy[pair.Key].VisibleMeshIndex, pair.Value) ).ToArray();
	}

	private static int[] BindNodes( SpawnedModelInfo spawned, IEnumerable<int> nodes )
		=> nodes.Where( node => node < spawned.Hierarchy.Count && spawned.Hierarchy[node].IsRenderable )
			.Select( node => spawned.Hierarchy[node].VisibleMeshIndex ).ToArray();
}
