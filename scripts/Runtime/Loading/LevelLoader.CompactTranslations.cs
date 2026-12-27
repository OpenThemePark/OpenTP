using System.Collections.Generic;
using System.Linq;
using N = System.Numerics;
using Model = OpenTP.ModelFile;

public partial class LevelLoader
{
	// A vertex-only continuation deforms local coordinates at the position
	// reached by the preceding movement. Keep this state local to the instance.
	internal void PrepareMovement( Godot.Node current, Godot.Node? previous )
	{
		var next = _compactTerrainAnimations.FirstOrDefault( a => a.MetadataNode == current );
		if ( next == null ) return;
		next.InheritedPositions = null;
		if ( previous == null || (next.Deformations == null && next.UnkeyedMeshes.Length == 0) ) return;
		var prior = _compactTerrainAnimations.FirstOrDefault( a => a.MetadataNode == previous && a.Instance == next.Instance );
		if ( prior == null ) return;
		var local = BuildPlaybackLocalTransforms( prior );
		prior.Translations.Apply( local, (float)prior.CurrentTimeTicks );
		// A continuation may list a node without updating its transform.
		// Nodes absent from this section still return to the bind pose.
		var continued = next.UnkeyedMeshes.Union( next.Deformations?.Meshes ?? Enumerable.Empty<int>() );
		foreach ( int mesh in continued )
		{
			if ( next.Translations.HasPosition( mesh ) || (!prior.Translations.HasPosition( mesh ) &&
				prior.InheritedPositions?.ContainsKey( mesh ) != true) ) continue;
			next.InheritedPositions ??= new();
			next.InheritedPositions[mesh] = local[mesh].Translation;
		}
	}

	private sealed class CompactTranslations
	{
		private readonly List<(int Mesh, Model.CompactPositionTrack Track, bool Absolute, N.Matrix4x4 Basis, N.Matrix4x4 Frame)> _bindings = new();

		private readonly record struct Joint( int Mesh, N.Matrix4x4 InverseFrame,
			Model.CompactPositionTrack Position, Model.CompactTransformTrack Transform );
		private readonly List<Joint> _joints = new();

		public IReadOnlyList<Model.HierarchyNodeInfo> Nodes { get; }

		public CompactTranslations( IReadOnlyList<Model.HierarchyNodeInfo> nodes, Model.CompactAnimationData clip, bool absolutePose )
		{
			Nodes = nodes;
			foreach ( var track in clip.PositionTracks )
			{
				if ( track.NodeIndex >= nodes.Count ) continue;
				var node = nodes[track.NodeIndex];
				if ( node.IsRenderable )
					_bindings.Add( (node.VisibleMeshIndex, track, absolutePose || (node.ParentIndex >= 0 && nodes[node.ParentIndex].IsRenderable), node.PositionBasis, node.HelperFrame) );
				else
					foreach ( var child in nodes )
					{
						if ( !child.IsRenderable || child.ParentIndex != node.Index ) continue;
						// A deforming mesh can have a complete animated joint between
						// itself and its visible parent (Arabian snake). The vertex keys
						// are local to the child. Replace its folded frame exactly once.
						if ( node.ParentIndex >= 0 && nodes[node.ParentIndex].IsRenderable &&
							clip.VertexAnimationTracks.Any( v => (v.SourceTargetMeshIndex & 0xffff) == child.Index ) &&
							!clip.PositionTracks.Any( p => p.NodeIndex == child.Index ) &&
							clip.TransformPlayback is {} playback &&
							!playback.Tracks.Any( t => (t.SourceTargetMeshIndex & 0xffff) == child.Index ) &&
							playback.Tracks.FirstOrDefault( t => (t.SourceTargetMeshIndex & 0xffff) == node.Index ) is { ScaleKeyframes.Length: > 0, RotationKeyframes.Length: > 0 } joint &&
							N.Matrix4x4.Invert( child.HelperFrame, out var inverse ) )
							_joints.Add( new( child.VisibleMeshIndex, inverse, track, joint ) );
						else
							_bindings.Add( (child.VisibleMeshIndex, track, false, N.Matrix4x4.Identity, N.Matrix4x4.Identity) );
					}
			}
		}

		public bool HasPosition( int mesh ) => _bindings.Any( b => b.Mesh == mesh ) || _joints.Any( j => j.Mesh == mesh );

		public void Apply( N.Matrix4x4[] local, float tick, TabletopLoop? tabletop = null )
		{
			N.Vector3 Sample( Model.CompactPositionTrack track ) =>
				track.Sample( tabletop != null && track.NodeIndex == tabletop.Lift ? tabletop.End : tick );

			foreach ( var joint in _joints )
			{
				var frame = N.Matrix4x4.CreateScale( joint.Transform.SampleScale( tick ) ) *
					N.Matrix4x4.CreateFromQuaternion( SampleRotationTrack( joint.Transform, tick )!.Value );
				frame.Translation = Sample( joint.Position );
				local[joint.Mesh] = local[joint.Mesh] * joint.InverseFrame * frame;
			}

			// Static local matrices already include the helper's initial displacement.
			// Obstacle and feature clips also store absolute positions under an invisible root. The first
			// key can be far from the bind pose, even for an almost static curve.
			// Keys under an invisible node are relative to it (jacobd holders under node 33).
			foreach ( var (mesh, track, absolute, _, frame) in _bindings )
				if ( absolute ) local[mesh].Translation = N.Vector3.Transform( Sample( track ), frame );
			foreach ( var (mesh, track, absolute, basis, _) in _bindings )
				if ( !absolute )
					local[mesh].Translation += N.Vector3.TransformNormal( Sample( track ) - track.Points[0], basis );
		}
	}
}
