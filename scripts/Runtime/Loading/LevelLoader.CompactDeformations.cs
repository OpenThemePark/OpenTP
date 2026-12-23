using Godot;
using System.Collections.Generic;
using System.Linq;
using N = System.Numerics;

public partial class LevelLoader
{
	// Link packed source vertices to all their render corners, once per clip.
	private sealed class CompactDeformations
	{
		private readonly record struct Corner( int Vertex, int Sample );
		private sealed record Deformation( int Mesh, OpenTP.ModelFile.CompactVertexAnimationTrack Track,
			int Block, Corner[] Corners );

		private readonly Dictionary<int, List<Deformation>> _bySurface = new();
		private readonly Dictionary<int, List<(OpenTP.ModelFile.CompactUvTrack Track, Corner[] Corners)>> _uvBySurface = new();

		// A root can store park-space vertices and animate just a small lift
		// (Arabian cliff, c1). Its packed origin already includes placement.
		public bool HasPlacedRoot { get; private set; }

		public IEnumerable<int> Meshes => _bySurface.Values.SelectMany( list => list ).Select( d => d.Mesh ).Distinct();

		public static CompactDeformations? Bind( SpawnedModelInfo model, OpenTP.ModelFile.CompactAnimationData clip )
		{
			if ( clip.VertexAnimationTracks.Length == 0 && clip.UvTracks.Length == 0 ) return null;
			var result = new CompactDeformations();
			var byMesh = model.SequentialBindings.ToLookup( b => b.MeshIndex );
			foreach ( var track in clip.VertexAnimationTracks )
			{
				int node = track.SourceTargetMeshIndex & 0xffff;
				if ( node >= model.Hierarchy.Count ) continue;
				int index = model.Hierarchy[node].VisibleMeshIndex;
				if ( index < 0 || index >= model.SourceMeshes.Length ) continue;
				var mesh = model.SourceMeshes[index];

				// MD2 expands shared vertices at UV seams. Keep every occurrence,
				// including those sent to another material by MeshSpawning.
				var bindings = byMesh[index].ToArray();
				if ( bindings.Length != mesh.VertexOrder.Length ) continue;
				if ( mesh.ParentIndex < 0 && clip.PositionTracks.Any( p => p.NodeIndex == node ) )
				{
					var origin = track.CoordinateOffset;
					var placed = model.SourceMeshTransforms[index].Translation;
					// Match the static anchoring threshold in ModelTransformComposer.
					if ( origin.LengthSquared() > 128f * 128f && N.Vector3.DistanceSquared( origin, placed ) < 128f * 128f )
						result.HasPlacedRoot = true;
				}
				for ( int block = -1; block < track.DeformingBlocks.Length; block++ )
				{
					var indices = block < 0 ? track.BaseIndices : track.DeformingBlocks[block].VertexIndices;
					if ( indices.Length == 0 ) continue;
					var samples = new Dictionary<ushort, int>();
					for ( int j = 0; j < indices.Length; j++ ) samples[indices[j]] = j;
					var groups = new Dictionary<int, List<Corner>>();
					for ( int i = 0; i < bindings.Length; i++ )
					{
						if ( !samples.TryGetValue( mesh.VertexOrder[i], out int sample ) ) continue;
						var binding = bindings[i];
						if ( binding.SurfaceIndex < 0 ) continue;
						if ( !groups.TryGetValue( binding.SurfaceIndex, out var corners ) )
							groups[binding.SurfaceIndex] = corners = new();
						corners.Add( new Corner( binding.VertexIndex, sample ) );
					}
					foreach ( var (surface, corners) in groups )
					{
						if ( !result._bySurface.TryGetValue( surface, out var deformations ) )
							result._bySurface[surface] = deformations = new();
						deformations.Add( new Deformation( index, track, block, corners.ToArray() ) );
					}
				}
			}
			foreach ( var track in clip.UvTracks )
			{
				if ( track.NodeIndex >= model.Hierarchy.Count ) continue;
				// UV keys follow the render vertices, the order the bindings were built in.
				var groups = byMesh[model.Hierarchy[track.NodeIndex].VisibleMeshIndex]
					.Take( track.Ticks.Length )
					.Select( (binding, sample) => (binding, sample) )
					.Where( entry => entry.binding.SurfaceIndex >= 0 )
					.GroupBy( entry => entry.binding.SurfaceIndex, entry => new Corner( entry.binding.VertexIndex, entry.sample ) );
				foreach ( var group in groups )
				{
					if ( !result._uvBySurface.TryGetValue( group.Key, out var tracks ) )
						result._uvBySurface[group.Key] = tracks = new();
					tracks.Add( (track, group.ToArray()) );
				}
			}
			return result._bySurface.Count == 0 && result._uvBySurface.Count == 0 ? null : result;
		}

		public bool Affects( int surface ) => _bySurface.ContainsKey( surface ) || _uvBySurface.ContainsKey( surface );

		public Vector2[] ApplyUvs( int surface, float tick, Vector2[] source )
		{
			if ( !_uvBySurface.TryGetValue( surface, out var tracks ) ) return source;
			var uvs = (Vector2[])source.Clone();
			foreach ( var (track, corners) in tracks )
				foreach ( var corner in corners )
				{
					var uv = track.Sample( corner.Sample, tick );
					// Same V origin as the static mesh.
					uvs[corner.Vertex] = new Vector2( uv.X, 1f - uv.Y );
				}
			return uvs;
		}

		public void Apply( int surface, float tick, N.Matrix4x4[] transforms, Vector3[] vertices )
		{
			if ( !_bySurface.TryGetValue( surface, out var deformations ) ) return;
			foreach ( var d in deformations )
			{
				var positions = d.Track.BasePositions;
				if ( d.Block >= 0 )
				{
					var times = d.Track.DeformingBlocks[d.Block].FrameTimes;
					positions = d.Track.SampleDeformingBlockAtTime( d.Block, Mathf.Clamp( tick, times[0], times[^1] ) );
				}
				foreach ( var corner in d.Corners )
					vertices[corner.Vertex] = TransformModelPoint( positions[corner.Sample], transforms[d.Mesh] );
			}
		}
	}
}
