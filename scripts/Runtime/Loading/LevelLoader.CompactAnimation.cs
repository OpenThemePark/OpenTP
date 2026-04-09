using Godot;
using System.Collections.Generic;
using System.Linq;

public partial class LevelLoader
{
	private bool TryBindCompactTerrainAnimation(
		SpawnedModelInfo spawned,
		string fileName,
		OpenTPW.ModelFile.CompactAnimationData anim,
		Node metadataNode,
		bool rseControlled = false )
	{
		var playback = anim.Playback;
		var transformPlayback = anim.TransformPlayback;
		if ( playback == null && transformPlayback == null )
		{
			GD.Print( $"[LevelLoader] {fileName}: no playback decoded (neither morph nor transform)" );
			return false;
		}

		if ( playback != null && playback.AffectedVertexIndices.Length != playback.TargetPositions.Length )
		{
			GD.Print( $"[LevelLoader] {fileName}: morph index/target count mismatch ({playback.AffectedVertexIndices.Length} vs {playback.TargetPositions.Length})" );
			return false;
		}

		if ( transformPlayback != null )
		{
			transformPlayback = SanitizeTransformPlayback( fileName, transformPlayback, spawned.SourceMeshTransforms.Length, spawned.MeshParentIndices );
			if ( transformPlayback == null )
			{
				GD.Print( $"[LevelLoader] {fileName}: all transform tracks resolved out-of-range for '{spawned.Instance.Name}'" );
				return false;
			}
		}

		LogCompactAnimationSummary( spawned, fileName, anim, playback, transformPlayback, AnimationTickMs );
		LogTransformPlaybackBasisDifferences( spawned, fileName, transformPlayback );

		var groupedTargets = playback != null
			? BuildCompactVertexTargetGroups( spawned, fileName, playback )
			: new Dictionary<int, List<CompactVertexTarget>>();

		if ( playback != null && groupedTargets.Count == 0 )
		{
			GD.Print( $"[LevelLoader] {fileName}: morph bind failed — 0 vertices mapped (base mesh has {spawned.SequentialBindings.Length} sequential bindings, anim targets {playback.AffectedVertexIndices.Length} verts)" );
			return false;
		}

		var animatedSurfaces = groupedTargets
			.Select( pair => new AnimatedSurfaceState
			{
				SurfaceIndex = pair.Key,
				Targets = pair.Value.ToArray(),
				WorkingVertices = (Vector3[])spawned.Surfaces[pair.Key].BaseVertices.Clone(),
			} )
			.OrderBy( pair => pair.SurfaceIndex )
			.ToArray();

		bool useBlendShape = playback != null && TryBuildMorphBlendShape( spawned, animatedSurfaces, fileName );
		var state = CreateCompactAnimationState( spawned, fileName, anim, metadataNode, groupedTargets, animatedSurfaces, transformPlayback, useBlendShape, rseControlled );
		ApplyCompactAnimationMetadata( metadataNode, fileName, anim, playback, transformPlayback, useBlendShape );

		_compactTerrainAnimations.Add( state );
		InitializeBoundAnimationState( spawned, state, playback, transformPlayback );
		return true;
	}

	private static void LogCompactAnimationSummary(
		SpawnedModelInfo spawned,
		string fileName,
		OpenTPW.ModelFile.CompactAnimationData anim,
		OpenTPW.ModelFile.CompactPlaybackData? playback,
		OpenTPW.ModelFile.CompactTransformPlaybackData? transformPlayback,
		float animationTickMs )
	{
		if ( transformPlayback != null )
		{
			int meshCount = spawned.SourceMeshTransforms.Length;
			float totalMs = anim.FrameDurationMs * animationTickMs;
			GD.Print( $"[LevelLoader] {fileName}: transform-track  duration={anim.FrameDurationMs} ticks × {animationTickMs}ms = {totalMs:F0}ms  tracks={transformPlayback.Tracks.Length}  base-meshes={meshCount}" );
			foreach ( var track in transformPlayback.Tracks )
			{
				bool primary = track.TargetMeshIndex >= 0 && track.TargetMeshIndex < meshCount;
				bool remapped = track.SourceTargetMeshIndex != track.TargetMeshIndex;
				string meshName = primary && track.TargetMeshIndex < spawned.SourceMeshNames.Length
					? spawned.SourceMeshNames[track.TargetMeshIndex]
					: "?";
				string status = primary
					? (remapped ? $"remapped {track.SourceTargetMeshIndex}→{track.TargetMeshIndex}" : "OK")
					: "OUT-OF-RANGE";
				GD.Print( $"[LevelLoader]   track={track.TrackIndex} target={track.SourceTargetMeshIndex} resolved={track.TargetMeshIndex} mesh='{meshName}' kf={track.RotationKeyframes.Length} t=[{track.StartTimeMs}..{track.EndTimeMs}] [{status}]" );
			}
		}
		else if ( playback != null )
		{
			int cycleMs = anim.FrameCount * anim.FrameDurationMs;
			GD.Print( $"[LevelLoader] {fileName}: morph  frames={anim.FrameCount} × {anim.FrameDurationMs}ms = {cycleMs}ms/cycle  scale16.16=0x{anim.PlaybackScale16_16:X}  affected={playback.AffectedVertexIndices.Length}  base-bindings={spawned.SequentialBindings.Length}" );
		}
	}

	private static void LogTransformPlaybackBasisDifferences(
		SpawnedModelInfo spawned,
		string fileName,
		OpenTPW.ModelFile.CompactTransformPlaybackData? transformPlayback )
	{
		if ( transformPlayback == null )
			return;

		var adjustedMeshes = transformPlayback.Tracks
			.Select( track => track.TargetMeshIndex )
			.Distinct()
			.Where( meshIndex =>
				meshIndex >= 0 &&
				meshIndex < spawned.LocalMeshTransforms.Length &&
				meshIndex < spawned.PlaybackLocalMeshTransforms.Length &&
				DidBasisChange( spawned.LocalMeshTransforms[meshIndex], spawned.PlaybackLocalMeshTransforms[meshIndex] ) )
			.Select( meshIndex =>
				meshIndex < spawned.SourceMeshNames.Length
					? spawned.SourceMeshNames[meshIndex]
					: meshIndex.ToString() )
			.ToArray();

		if ( adjustedMeshes.Length > 0 )
			GD.Print( $"[LevelLoader] {fileName}: playback keeps raw local basis for {string.Join( ", ", adjustedMeshes )}" );
	}

	private Dictionary<int, List<CompactVertexTarget>> BuildCompactVertexTargetGroups(
		SpawnedModelInfo spawned,
		string fileName,
		OpenTPW.ModelFile.CompactPlaybackData playback )
	{
		var grouped = new Dictionary<int, List<CompactVertexTarget>>();
		int outOfRange = 0;
		int badSurface = 0;
		int badVertex = 0;

		for ( int i = 0; i < playback.AffectedVertexIndices.Length; i++ )
		{
			int compactIndex = playback.AffectedVertexIndices[i];
			if ( compactIndex < 0 || compactIndex >= spawned.SequentialBindings.Length )
			{
				outOfRange++;
				continue;
			}

			var binding = spawned.SequentialBindings[compactIndex];
			if ( binding.SurfaceIndex < 0 || binding.SurfaceIndex >= spawned.Surfaces.Length )
			{
				badSurface++;
				continue;
			}

			var surface = spawned.Surfaces[binding.SurfaceIndex];
			if ( binding.VertexIndex < 0 || binding.VertexIndex >= surface.BaseVertices.Length )
			{
				badVertex++;
				continue;
			}

			var transformedTarget = TransformModelPoint( playback.TargetPositions[i], binding.TransformMatrix );
			var target = new CompactVertexTarget(
				binding.VertexIndex,
				surface.BaseVertices[binding.VertexIndex],
				transformedTarget );

			if ( !grouped.TryGetValue( binding.SurfaceIndex, out var list ) )
			{
				list = new();
				grouped[binding.SurfaceIndex] = list;
			}

			list.Add( target );
		}

		if ( outOfRange > 0 || badSurface > 0 || badVertex > 0 )
			GD.Print( $"[LevelLoader] {fileName}: binding failures — out-of-range={outOfRange} bad-surface={badSurface} bad-vertex={badVertex}" );

		return grouped;
	}

	private CompactTerrainAnimationState CreateCompactAnimationState(
		SpawnedModelInfo spawned,
		string fileName,
		OpenTPW.ModelFile.CompactAnimationData anim,
		Node metadataNode,
		Dictionary<int, List<CompactVertexTarget>> groupedTargets,
		AnimatedSurfaceState[] animatedSurfaces,
		OpenTPW.ModelFile.CompactTransformPlaybackData? transformPlayback,
		bool useBlendShape,
		bool rseControlled )
	{
		bool idleCompactLoop = IsIdleCompactAnimationFile( fileName );
		float transformDurationTicks = transformPlayback != null
			? GetTransformPlaybackDurationTicks( transformPlayback )
			: 0f;
		return new CompactTerrainAnimationState
		{
			AnimationFileName = fileName,
			Instance = spawned.Instance,
			Mesh = spawned.Mesh,
			Surfaces = spawned.Surfaces,
			AnimatedSurfaces = animatedSurfaces,
			FrameWeights = anim.Playback?.FrameWeights ?? System.Array.Empty<float>(),
			TransformPlayback = transformPlayback,
			SourceMeshes = spawned.SourceMeshes,
			LocalMeshTransforms = spawned.LocalMeshTransforms,
			PlaybackLocalMeshTransforms = spawned.PlaybackLocalMeshTransforms,
			InheritParentBasis = spawned.InheritParentBasis,
			MeshParentIndices = spawned.MeshParentIndices,
			SourceMeshTransforms = spawned.SourceMeshTransforms,
			FrameDurationMs = System.Math.Max( 1, anim.FrameDurationMs ),
			TransformDurationTicks = transformDurationTicks,
			MetadataNode = metadataNode,
			DebugMarkers = CompactAnimationShowDebugMarkers
				? CreateCompactAnimationDebugMarkers( spawned.Instance, fileName, groupedTargets.Count, anim.Playback?.TargetPositions.Length ?? 0 )
				: null,
			UseBlendShape = useBlendShape,
			IsRseControlled = rseControlled,
			IsPlaying = EnableAnimations && !rseControlled,
			ShouldLoop = !rseControlled || idleCompactLoop,
			ElapsedMs = 0,
			CurrentFrame = 0,
		};
	}

	private void ApplyCompactAnimationMetadata(
		Node metadataNode,
		string fileName,
		OpenTPW.ModelFile.CompactAnimationData anim,
		OpenTPW.ModelFile.CompactPlaybackData? playback,
		OpenTPW.ModelFile.CompactTransformPlaybackData? transformPlayback,
		bool useBlendShape )
	{
		string animKind = transformPlayback != null ? "transform" : "morph";
		metadataNode.SetMeta( "dbg_anim_file", fileName );
		metadataNode.SetMeta( "dbg_anim_kind", animKind );
		metadataNode.SetMeta( "dbg_anim_frames", anim.FrameCount );
		metadataNode.SetMeta( "dbg_anim_frame_ms", anim.FrameDurationMs );
		metadataNode.SetMeta( "dbg_anim_current_frame", 0 );
		metadataNode.SetMeta( "dbg_anim_status", "bound" );
		metadataNode.SetMeta( "dbg_anim_playback_vertices", playback?.TargetPositions.Length ?? 0 );
		metadataNode.SetMeta( "dbg_anim_transform_tracks", transformPlayback?.Tracks.Length ?? 0 );
		metadataNode.SetMeta( "dbg_anim_scale16_16", anim.PlaybackScale16_16 );
		metadataNode.SetMeta( "dbg_anim_tick_ms", AnimationTickMs );
		metadataNode.SetMeta( "dbg_anim_blend_shape", useBlendShape );
		metadataNode.SetMeta( "dbg_anim_debug_scale", CompactAnimationDebugDeformationScale );
	}

	private void InitializeBoundAnimationState(
		SpawnedModelInfo spawned,
		CompactTerrainAnimationState state,
		OpenTPW.ModelFile.CompactPlaybackData? playback,
		OpenTPW.ModelFile.CompactTransformPlaybackData? transformPlayback )
	{
		if ( transformPlayback != null )
		{
			RebuildTransformAnimatedMesh( state, 0 );
			float clipMs = state.TransformDurationTicks * AnimationTickMs;
			GD.Print( $"[LevelLoader] BIND transform {state.AnimationFileName} → {spawned.Instance.Name}  clip={clipMs:F0}ms ({state.TransformDurationTicks:F0} ticks)  tracks={transformPlayback.Tracks.Length}  tick={AnimationTickMs}ms" );
		}
		else if ( state.UseBlendShape )
		{
			spawned.Instance.SetBlendShapeValue( 0, playback!.FrameWeights[0] );
			GD.Print( $"[LevelLoader] BIND morph(blend) {state.AnimationFileName} → {spawned.Instance.Name}  {playback.TargetPositions.Length} verts / {state.AnimatedSurfaces.Length} surfaces" );
		}
		else
		{
			RebuildAnimatedTerrainMesh( state, playback!.FrameWeights[0] );
			GD.Print( $"[LevelLoader] BIND morph(cpu) {state.AnimationFileName} → {spawned.Instance.Name}  {playback.TargetPositions.Length} verts / {state.AnimatedSurfaces.Length} surfaces" );
		}
	}

	private bool TryBuildMorphBlendShape( SpawnedModelInfo spawned, AnimatedSurfaceState[] animatedSurfaces, string fileName )
	{
		try
		{
			var animatedBySurface = animatedSurfaces.ToDictionary( surface => surface.SurfaceIndex );
			var blendMesh = new ArrayMesh();
			blendMesh.BlendShapeMode = Mesh.BlendShapeMode.Normalized;
			blendMesh.AddBlendShape( "compact_anim" );

			for ( int surfaceIndex = 0; surfaceIndex < spawned.Surfaces.Length; surfaceIndex++ )
			{
				var surface = spawned.Surfaces[surfaceIndex];
				var delta = new Vector3[surface.BaseVertices.Length];
				if ( animatedBySurface.TryGetValue( surfaceIndex, out var animatedSurface ) )
				{
					foreach ( var target in animatedSurface.Targets )
					{
						var scaled = target.BasePosition + ( ( target.TargetPosition - target.BasePosition ) * CompactAnimationDebugDeformationScale );
						delta[target.VertexIndex] = scaled - target.BasePosition;
					}
				}

				var baseArrays = BuildSurfaceArrays( surface.BaseVertices, surface.Uvs, surface.BaseNormals, surface.Indices );
				var normalDelta = new Vector3[surface.BaseNormals.Length];
				var blendArrays = BuildMorphBlendShapeArrays( delta, normalDelta );
				var blendShapeList = new Godot.Collections.Array<Godot.Collections.Array>();
				blendShapeList.Add( blendArrays );

				blendMesh.AddSurfaceFromArrays( Mesh.PrimitiveType.Triangles, baseArrays, blendShapeList );
				if ( blendMesh.GetSurfaceCount() <= surfaceIndex )
					throw new System.InvalidOperationException( $"blend shape surface {surfaceIndex} was not created" );

				blendMesh.SurfaceSetMaterial( surfaceIndex, surface.Material );
			}

			spawned.Instance.Mesh = blendMesh;
			return true;
		}
		catch ( System.Exception ex )
		{
			GD.Print( $"[LevelLoader] {fileName}: blend shape setup failed ({ex.Message}), falling back to CPU rebuild" );
			return false;
		}
	}

	private static Godot.Collections.Array BuildMorphBlendShapeArrays( Vector3[] vertexDelta, Vector3[] normalDelta )
	{
		var arrays = new Godot.Collections.Array();
		arrays.Resize( (int)Mesh.ArrayType.Max );
		arrays[(int)Mesh.ArrayType.Vertex] = vertexDelta;
		arrays[(int)Mesh.ArrayType.Normal] = normalDelta;
		return arrays;
	}
}
