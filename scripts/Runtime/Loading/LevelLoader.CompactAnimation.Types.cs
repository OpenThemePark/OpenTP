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
		public bool UpdateNormals { get; set; }
	}

	private readonly record struct CompactVertexBinding(
		int SurfaceIndex,
		int VertexIndex,
		int MeshIndex,
		System.Numerics.Vector3 LocalPosition,
		System.Numerics.Matrix4x4 TransformMatrix );

	private sealed record TextureSequence( int Surface, ImageTexture?[] Frames );
	private sealed record TextureBinding( OpenTP.ModelFile.CompactTextureTrack Track, TextureSequence Sequence );

	private sealed class SpawnedModelInfo
	{
		public Dictionary<int, TextureSequence> Textures { get; } = new();
		public required MeshInstance3D Instance { get; init; }
		public required ArrayMesh Mesh { get; init; }
		public required SurfaceAnimationBuffer[] Surfaces { get; init; }
		public required IReadOnlyList<OpenTP.ModelFile.HierarchyNodeInfo> Hierarchy { get; init; }
		public required CompactVertexBinding[] SequentialBindings { get; init; }
		public Dictionary<int, (OpenTP.ModelFile.PathSpline Route, System.Numerics.Matrix4x4 Frame)> HelperRoutes { get; init; } = new();
		public required OpenTP.ModelFile.Mesh[] SourceMeshes { get; init; }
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
		public RseParticles? RseEffects { get; set; }
		/// <summary>Clips on other animation channels that share this mesh.</summary>
		public List<CompactTerrainAnimationState>? Channels { get; set; }
		public int[] UnkeyedMeshes { get; init; } = System.Array.Empty<int>();
		public Dictionary<int, System.Numerics.Vector3>? InheritedPositions { get; set; }
		public CompactCameraPath? CameraPath { get; set; }
		public CompactDeformations? Deformations { get; init; }
		public bool TextureOnly { get; init; }
		public required TextureBinding[] Textures { get; init; }
		public AdvisorPose? Advisor { get; init; }
		public required CompactTranslations Translations { get; init; }
		public (int Mesh, OpenTP.ModelFile.CompactVisibilityTrack Track)[] VisibilityTracks { get; init; } = System.Array.Empty<(int, OpenTP.ModelFile.CompactVisibilityTrack)>();
		/// <summary>Meshes this clip hides when it starts, and those its tracks name.</summary>
		public int[] ClipHidden { get; init; } = System.Array.Empty<int>();
		public int[] ClipTargets { get; init; } = System.Array.Empty<int>();
		public (int Mesh, OpenTP.ModelFile.CompactPathTrack Track)[] RouteTracks { get; init; } = System.Array.Empty<(int, OpenTP.ModelFile.CompactPathTrack)>();
		public required string AnimationFileName { get; init; }
		public required MeshInstance3D Instance { get; init; }
		public required ArrayMesh Mesh { get; init; }
		public required SurfaceAnimationBuffer[] Surfaces { get; init; }
		public required AnimatedSurfaceState[] AnimatedSurfaces { get; init; }
		public required float[] FrameWeights { get; init; }
		public OpenTP.ModelFile.CompactTransformPlaybackData? TransformPlayback { get; init; }
		public required OpenTP.ModelFile.Mesh[] SourceMeshes { get; init; }
		public required System.Numerics.Matrix4x4[] LocalMeshTransforms { get; init; }
		public required System.Numerics.Matrix4x4[] PlaybackLocalMeshTransforms { get; init; }
		public required bool[] InheritParentBasis { get; init; }
		public required int[] MeshParentIndices { get; init; }
		public required System.Numerics.Matrix4x4[] SourceMeshTransforms { get; init; }
		public required int FrameDurationMs { get; init; }
		public required float TransformDurationTicks { get; init; }
		public required Node MetadataNode { get; init; }
		public required bool DefaultIsPlaying { get; init; }
		public required bool DefaultShouldLoop { get; init; }
		public double ElapsedMs { get; set; }
		public double CurrentTimeTicks { get; set; }
		public bool ExternalPoseClock { get; set; }
		public bool RideClock { get; set; }
		public TabletopLoop? Tabletop { get; set; }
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

	private sealed class UnknownConstructAnimationState
	{
		public required string AnimationFileName { get; init; }
		public required MeshInstance3D Instance { get; init; }
		public required ArrayMesh Mesh { get; init; }
		public required SurfaceAnimationBuffer[] Surfaces { get; init; }
		public required OpenTP.ModelFile.Mesh[] SourceMeshes { get; init; }
		public required System.Numerics.Matrix4x4[] LocalMeshTransforms { get; init; }
		public required bool[] InheritParentBasis { get; init; }
		public required int[] MeshParentIndices { get; init; }
		public required int[] AnimatedMeshIndices { get; init; }
		public required Dictionary<int, System.Numerics.Vector3[]> RawPositionKeyframesByMeshIndex { get; init; }
		public required Dictionary<int, int[]> BuildStepTicksByMeshIndex { get; init; }
		public required Dictionary<int, (int StartTimeMs, int EndTimeMs)> TimingByMeshIndex { get; init; }
		public required int TotalTimingTicks { get; init; }
		public required int FrameDurationMs { get; init; }
		public required int FrameCount { get; init; }
		public required float RiseDistance { get; init; }
		public required Node MetadataNode { get; init; }
		public double ElapsedMs { get; set; }
		public int CurrentFrame { get; set; }
		public bool IsPlaying { get; set; }
		public bool HasCompleted { get; set; }
		public bool ShouldLoop { get; set; }
		public float LastSeekFraction { get; set; } = -1f;
		public int DebugAdvanceLogCount { get; set; }
	}

	private readonly List<CompactTerrainAnimationState> _compactTerrainAnimations = new();
	private readonly List<UnknownConstructAnimationState> _unknownConstructAnimations = new();
	private readonly List<SpawnedModelInfo> _terrainModels = new();
	// Only the park ground itself. _terrainModels also holds hoardings, gates, obstacles and features.
	private readonly HashSet<MeshInstance3D> _groundInstances = new();
	private readonly Dictionary<Vector2I, float> _terrainBrightnessByMapCoord = new();
	private readonly HashSet<Vector2I> _parkLockManagedBrightnessTiles = new();
	private float _terrainGlobalBrightnessFactor = 1.0f;

	private static OpenTP.ModelFile.CompactTransformPlaybackData? SanitizeTransformPlayback(
		string fileName,
		OpenTP.ModelFile.CompactTransformPlaybackData playback,
		int meshCount,
		int[] meshParentIndices, IReadOnlyList<OpenTP.ModelFile.HierarchyNodeInfo> hierarchy )
	{
		var validTracks = new List<OpenTP.ModelFile.CompactTransformTrack>( playback.Tracks.Length );
		int droppedTracks = 0;
		int remappedTracks = 0;

		foreach ( var track in playback.Tracks )
		{
			int node = track.SourceTargetMeshIndex & 0xffff;
			// A known invisible helper must never rotate a mesh at the track ordinal.
			int meshIndex = node < hierarchy.Count ? hierarchy[node].VisibleMeshIndex : ResolveTransformTrackTargetMeshIndex( track, meshCount, meshParentIndices );
			if ( meshIndex < 0 || meshIndex >= meshCount )
			{
				droppedTracks++;
				continue;
			}

			if ( meshIndex != track.TargetMeshIndex )
				remappedTracks++;

			validTracks.Add( new OpenTP.ModelFile.CompactTransformTrack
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

		if ( validTracks.Count == 0 )
			return null;

		return new OpenTP.ModelFile.CompactTransformPlaybackData
		{
			Tracks = validTracks.ToArray(),
		};
	}

	private static int ResolveTransformTrackTargetMeshIndex(
		OpenTP.ModelFile.CompactTransformTrack track,
		int meshCount,
		int[] meshParentIndices )
	{
		return OpenTP.CompactTransformTargetResolver.ResolveBaseMeshIndex(
			track.TargetMeshIndex,
			track.FallbackTargetMeshIndex,
			meshCount );
	}
}
