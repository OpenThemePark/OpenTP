using Godot;
using System.Collections.Generic;

public partial class LevelLoader
{
	private sealed class SurfaceAnimationBuffer
	{
		public required Vector3[] BaseVertices { get; init; }
		public required System.Numerics.Vector3[] BaseLocalVertices { get; init; }
		public required int[] SourceMeshIndices { get; init; }
		public required Vector2[] Uvs { get; init; }
		public required int[] Indices { get; init; }
		public required Vector3[] BaseNormals { get; init; }
		public required ShaderMaterial Material { get; init; }
	}

	private readonly record struct CompactVertexBinding(
		int SurfaceIndex,
		int VertexIndex,
		int MeshIndex,
		System.Numerics.Vector3 LocalPosition,
		System.Numerics.Matrix4x4 TransformMatrix );

	private sealed class SpawnedModelInfo
	{
		public required MeshInstance3D Instance { get; init; }
		public required ArrayMesh Mesh { get; init; }
		public required SurfaceAnimationBuffer[] Surfaces { get; init; }
		public required CompactVertexBinding[] SequentialBindings { get; init; }
		public required OpenTPW.ModelFile.Mesh[] SourceMeshes { get; init; }
		public required string[] SourceMeshNames { get; init; }
		public required System.Numerics.Matrix4x4[] LocalMeshTransforms { get; init; }
		public required System.Numerics.Matrix4x4[] PlaybackLocalMeshTransforms { get; init; }
		public required bool[] InheritParentBasis { get; init; }
		public required int[] MeshParentIndices { get; init; }
		public required System.Numerics.Matrix4x4[] SourceMeshTransforms { get; init; }
	}

	private readonly record struct CompactVertexTarget( int VertexIndex, Vector3 BasePosition, Vector3 TargetPosition );

	private readonly record struct CompactBindingSummaryEntry( int Index, string Name, int VertexCount );

	private sealed class CompactBindingSummary
	{
		public required CompactBindingSummaryEntry[] SurfaceEntries { get; init; }
		public required CompactBindingSummaryEntry[] SourceMeshEntries { get; init; }
		public int UnmappedCompactIndices { get; init; }
	}

	private sealed class AnimatedSurfaceState
	{
		public required int SurfaceIndex { get; init; }
		public required CompactVertexTarget[] Targets { get; init; }
		public required Vector3[] WorkingVertices { get; init; }
	}

	private sealed class CompactTerrainAnimationState
	{
		public required string AnimationFileName { get; init; }
		public required MeshInstance3D Instance { get; init; }
		public required ArrayMesh Mesh { get; init; }
		public required SurfaceAnimationBuffer[] Surfaces { get; init; }
		public required AnimatedSurfaceState[] AnimatedSurfaces { get; init; }
		public required float[] FrameWeights { get; init; }
		public OpenTPW.ModelFile.CompactTransformPlaybackData? TransformPlayback { get; init; }
		public required OpenTPW.ModelFile.Mesh[] SourceMeshes { get; init; }
		public required System.Numerics.Matrix4x4[] LocalMeshTransforms { get; init; }
		public required System.Numerics.Matrix4x4[] PlaybackLocalMeshTransforms { get; init; }
		public required bool[] InheritParentBasis { get; init; }
		public required int[] MeshParentIndices { get; init; }
		public required System.Numerics.Matrix4x4[] SourceMeshTransforms { get; init; }
		public required int FrameDurationMs { get; init; }
		public required float TransformDurationTicks { get; init; }
		public required Node MetadataNode { get; init; }
		public MultiMeshInstance3D? DebugMarkers { get; init; }
		public double ElapsedMs { get; set; }
		public double RebuildElapsedMs { get; set; }
		public int CurrentFrame { get; set; }
		public bool UseBlendShape { get; init; }
		public bool IsRseControlled { get; set; }
		public bool IsPlaying { get; set; }
		public bool HasCompleted { get; set; }
		public bool ShouldLoop { get; set; }
		public float LastSeekFraction { get; set; } = -1f;
		public double SeekRebuildElapsedMs { get; set; }
	}

	private readonly List<CompactTerrainAnimationState> _compactTerrainAnimations = new();
	private readonly List<SpawnedModelInfo> _terrainModels = new();
	private readonly Dictionary<Vector2I, float> _terrainBrightnessByMapCoord = new();
	private float _terrainGlobalBrightnessFactor = 1.0f;

	private static OpenTPW.ModelFile.CompactTransformPlaybackData? SanitizeTransformPlayback(
		string fileName,
		OpenTPW.ModelFile.CompactTransformPlaybackData playback,
		int meshCount,
		int[] meshParentIndices )
	{
		var validTracks = new List<OpenTPW.ModelFile.CompactTransformTrack>( playback.Tracks.Length );
		int droppedTracks = 0;
		int remappedTracks = 0;

		foreach ( var track in playback.Tracks )
		{
			int meshIndex = ResolveTransformTrackTargetMeshIndex( track, meshCount, meshParentIndices );
			if ( meshIndex < 0 || meshIndex >= meshCount )
			{
				droppedTracks++;
				continue;
			}

			if ( meshIndex != track.TargetMeshIndex )
				remappedTracks++;

			validTracks.Add( new OpenTPW.ModelFile.CompactTransformTrack
			{
				TrackIndex = track.TrackIndex,
				SourceTargetMeshIndex = track.SourceTargetMeshIndex,
				TargetMeshIndex = meshIndex,
				FallbackTargetMeshIndex = -1,
				StartTimeMs = track.StartTimeMs,
				EndTimeMs = track.EndTimeMs,
				RotationKeyframes = track.RotationKeyframes,
			} );
		}

		if ( droppedTracks > 0 )
			GD.Print( $"[LevelLoader] {fileName}: dropped {droppedTracks} transform track(s) with no matching base mesh" );
		if ( remappedTracks > 0 )
			GD.Print( $"[LevelLoader] {fileName}: remapped {remappedTracks} transform track(s) onto verified fallback meshes" );

		if ( validTracks.Count == 0 )
			return null;

		return new OpenTPW.ModelFile.CompactTransformPlaybackData
		{
			Tracks = validTracks.ToArray(),
		};
	}

	private static int ResolveTransformTrackTargetMeshIndex(
		OpenTPW.ModelFile.CompactTransformTrack track,
		int meshCount,
		int[] meshParentIndices )
	{
		// Primary: trackIndex (direct sequential mesh index in the base model).
		if ( track.TargetMeshIndex >= 0 && track.TargetMeshIndex < meshCount )
			return track.TargetMeshIndex;

		// Fallback: the raw value from +0x14 in the track header, preserved for older/simpler
		// companion files where it happens to be a valid in-range mesh index.
		int fallbackMeshIndex = track.FallbackTargetMeshIndex;
		if ( fallbackMeshIndex >= 0 && fallbackMeshIndex < meshCount )
			return fallbackMeshIndex;

		return -1;
	}
}
