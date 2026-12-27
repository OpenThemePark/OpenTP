using Godot;
using System.Collections.Generic;
using System.Linq;

public partial class LevelLoader
{
	private bool TryBindCompactTerrainAnimation(
		SpawnedModelInfo spawned,
		string fileName,
		OpenTP.ModelFile.CompactAnimationData anim,
		Node metadataNode,
		bool rseControlled = false,
		bool autoPlayCompactAnimations = false )
	{
		var playback = anim.Playback;
		var transformPlayback = anim.TransformPlayback;
		bool obstacle = spawned.Instance.GetParent() is Node owner && owner.HasMeta( "dbg_is_obstacle" )
			&& owner.GetMeta( "dbg_is_obstacle" ).AsBool();
		bool cameraObject = spawned.Instance.GetParent()?.GetMeta( "dbg_is_camera_path", false ).AsBool() == true;
		var cameraPath = obstacle || cameraObject ? CompactCameraPath.Find( spawned.Hierarchy, anim, spawned.HelperRoutes, spawned.SourceMeshTransforms ) : null;
		bool catalogClips = spawned.Instance.GetParent()?.GetMeta( "dbg_uses_catalog_clips", false ).AsBool() == true;
		bool authoredPose = obstacle || cameraObject || catalogClips || rseControlled;
		var textures = anim.TextureTracks.Where( track => spawned.Textures.ContainsKey( track.Slot ) )
			.Select( track => new TextureBinding( track, spawned.Textures[track.Slot] ) ).ToArray();
		bool hasMotion = cameraPath != null || anim.IsHold || anim.UvTracks.Length > 0 || textures.Length > 0 || anim.PositionTracks.Length > 0 || BindRouteTracks( spawned, anim ).Length > 0 || anim.VisibilityTracks.Length > 0 || (authoredPose && anim.VertexAnimationTracks.Length > 0);
		if ( playback == null && transformPlayback == null && hasMotion )
			transformPlayback = new OpenTP.ModelFile.CompactTransformPlaybackData();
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
			transformPlayback = SanitizeTransformPlayback( fileName, transformPlayback, spawned.SourceMeshTransforms.Length, spawned.MeshParentIndices, spawned.Hierarchy );
			if ( transformPlayback == null && hasMotion )
				transformPlayback = new OpenTP.ModelFile.CompactTransformPlaybackData();
			if ( transformPlayback == null )
			{
				GD.Print( $"[LevelLoader] {fileName}: all transform tracks resolved out-of-range for '{spawned.Instance.Name}'" );
				return false;
			}
		}

		LogCompactAnimationSummary( spawned, fileName, anim, playback, transformPlayback );
		var bindingSummary = playback != null
			? BuildCompactBindingSummary( spawned, playback )
			: null;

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

		// Script-driven and catalog objects alternate morphs and transform rebuilds
		// on one mesh. Godot requires a fixed blend shape count per surface.
		bool useBlendShape = playback != null && !catalogClips && !rseControlled &&
			!_terrainModels.Contains( spawned ) &&
			TryBuildMorphBlendShape( spawned, animatedSurfaces, fileName );
		var state = CreateCompactAnimationState( spawned, fileName, anim, metadataNode, groupedTargets, animatedSurfaces, transformPlayback, useBlendShape, rseControlled, autoPlayCompactAnimations, authoredPose, textures, cameraObject && cameraPath != null );
		ApplyCompactAnimationMetadata( metadataNode, fileName, anim, playback, transformPlayback, useBlendShape, bindingSummary, state.TransformDurationTicks );

		state.CameraPath = cameraPath;
		_compactTerrainAnimations.Add( state );
		InitializeBoundAnimationState( spawned, state, playback, transformPlayback, bindingSummary );
		return true;
	}

	private static void LogCompactAnimationSummary(
		SpawnedModelInfo spawned,
		string fileName,
		OpenTP.ModelFile.CompactAnimationData anim,
		OpenTP.ModelFile.CompactPlaybackData? playback,
		OpenTP.ModelFile.CompactTransformPlaybackData? transformPlayback )
	{
		if ( transformPlayback != null )
		{
			int meshCount = spawned.SourceMeshTransforms.Length;
			bool verbose = OS.IsStdOutVerbose();
			foreach ( var track in transformPlayback.Tracks )
			{
				bool primary = track.TargetMeshIndex >= 0 && track.TargetMeshIndex < meshCount;
				if ( primary && !verbose )
					continue;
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
		else if ( playback != null && OS.IsStdOutVerbose() )
		{
			int cycleMs = anim.FrameCount * anim.FrameDurationMs;
			GD.Print( $"[LevelLoader] {fileName}: morph  frames={anim.FrameCount} × {anim.FrameDurationMs}ms = {cycleMs}ms/cycle  scale16.16=0x{anim.PlaybackScale16_16:X}  affected={playback.AffectedVertexIndices.Length}  base-bindings={spawned.SequentialBindings.Length}" );
		}
	}

	private Dictionary<int, List<CompactVertexTarget>> BuildCompactVertexTargetGroups(
		SpawnedModelInfo spawned,
		string fileName,
		OpenTP.ModelFile.CompactPlaybackData playback )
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

	private CompactBindingSummary BuildCompactBindingSummary(
		SpawnedModelInfo spawned,
		OpenTP.ModelFile.CompactPlaybackData playback )
	{
		var surfaceCounts = new Dictionary<int, int>();
		var meshCounts = new Dictionary<int, int>();
		int unmappedCompactIndices = 0;

		foreach ( int compactIndex in playback.AffectedVertexIndices )
		{
			if ( compactIndex < 0 || compactIndex >= spawned.SequentialBindings.Length )
			{
				unmappedCompactIndices++;
				continue;
			}

			var binding = spawned.SequentialBindings[compactIndex];
			if ( binding.SurfaceIndex >= 0 && binding.SurfaceIndex < spawned.Surfaces.Length )
			{
				surfaceCounts.TryGetValue( binding.SurfaceIndex, out int surfaceCount );
				surfaceCounts[binding.SurfaceIndex] = surfaceCount + 1;
			}
			else
			{
				unmappedCompactIndices++;
			}

			if ( binding.MeshIndex >= 0 && binding.MeshIndex < spawned.SourceMeshNames.Length )
			{
				meshCounts.TryGetValue( binding.MeshIndex, out int meshCount );
				meshCounts[binding.MeshIndex] = meshCount + 1;
			}
		}

		return new CompactBindingSummary
		{
			SurfaceEntries = surfaceCounts
				.Select( pair => new CompactBindingSummaryEntry(
					pair.Key,
					ResolveCompactSurfaceName( spawned, pair.Key ),
					pair.Value ) )
				.OrderByDescending( entry => entry.VertexCount )
				.ThenBy( entry => entry.Name, System.StringComparer.OrdinalIgnoreCase )
				.ToArray(),
			SourceMeshEntries = meshCounts
				.Select( pair => new CompactBindingSummaryEntry(
					pair.Key,
					ResolveCompactSourceMeshName( spawned, pair.Key ),
					pair.Value ) )
				.OrderByDescending( entry => entry.VertexCount )
				.ThenBy( entry => entry.Name, System.StringComparer.OrdinalIgnoreCase )
				.ToArray(),
			UnmappedCompactIndices = unmappedCompactIndices,
		};
	}

	private static string ResolveCompactSurfaceName( SpawnedModelInfo spawned, int surfaceIndex )
	{
		if ( surfaceIndex >= 0 && surfaceIndex < spawned.Mesh.GetSurfaceCount() )
		{
			string name = spawned.Mesh.SurfaceGetName( surfaceIndex );
			if ( !string.IsNullOrWhiteSpace( name ) )
				return name;
		}

		return $"surface#{surfaceIndex}";
	}

	private static string ResolveCompactSourceMeshName( SpawnedModelInfo spawned, int meshIndex )
	{
		if ( meshIndex >= 0 && meshIndex < spawned.SourceMeshNames.Length )
		{
			string name = spawned.SourceMeshNames[meshIndex];
			if ( !string.IsNullOrWhiteSpace( name ) )
				return name;
		}

		return $"mesh#{meshIndex}";
	}

	private static string FormatCompactBindingSummary( CompactBindingSummaryEntry[] entries )
		=> entries.Length == 0
			? ""
			: string.Join( ", ", entries.Select( entry => $"{entry.Name}({entry.VertexCount})" ) );

	private CompactTerrainAnimationState CreateCompactAnimationState(
		SpawnedModelInfo spawned,
		string fileName,
		OpenTP.ModelFile.CompactAnimationData anim,
		Node metadataNode,
		Dictionary<int, List<CompactVertexTarget>> groupedTargets,
		AnimatedSurfaceState[] animatedSurfaces,
		OpenTP.ModelFile.CompactTransformPlaybackData? transformPlayback,
		bool useBlendShape,
		bool rseControlled,
		bool autoPlayCompactAnimations,
		bool authoredPose, TextureBinding[] textures, bool cameraClip )
	{
		bool idleCompactLoop = IsIdleCompactAnimationFile( fileName );
		bool constructCompact = IsConstructCompactAnimationFile( fileName );
		bool defaultIsPlaying = autoPlayCompactAnimations && !rseControlled && !constructCompact;
		bool defaultShouldLoop = autoPlayCompactAnimations && !constructCompact && ( !rseControlled || idleCompactLoop );
		float transformDurationTicks = 0f;
		if ( transformPlayback != null )
		{
			transformDurationTicks = GetTransformPlaybackDurationTicks( transformPlayback );
			if ( (anim.IsHold || textures.Length > 0) && transformPlayback.Tracks.Length == 0 && anim.PositionTracks.Length == 0 && anim.VertexAnimationTracks.Length == 0 )
				transformDurationTicks = anim.DurationTicks;
			foreach ( var (_, route) in BindRouteTracks( spawned, anim ) )
				transformDurationTicks = System.Math.Max( transformDurationTicks, route.Start + route.Percent.Length - 1 );
			foreach ( var position in anim.PositionTracks )
				transformDurationTicks = System.Math.Max( transformDurationTicks, position.Times[^1] );
			foreach ( var track in anim.VertexAnimationTracks )
				foreach ( var block in track.DeformingBlocks )
					transformDurationTicks = System.Math.Max( transformDurationTicks, block.FrameTimes[^1] );
			foreach ( var uv in anim.UvTracks )
				foreach ( var keys in uv.Ticks )
					transformDurationTicks = System.Math.Max( transformDurationTicks, keys[^1] );
			foreach ( var shown in anim.VisibilityTracks )
				foreach ( var key in shown.Keys )
					transformDurationTicks = System.Math.Max( transformDurationTicks, System.Math.Abs( (int)key ) );
		}
		// The camera node is invisible; the clip still lasts its whole duration.
		if ( cameraClip )
			transformDurationTicks = anim.DurationTicks;
		// A script plays the clip's section [0, duration] (+0x210). Some tracks hold
		// keys beyond it, such as the Hallow gate rotations at 422 and 600.
		if ( rseControlled && anim.DurationTicks > 0 )
			transformDurationTicks = System.Math.Min( transformDurationTicks, anim.DurationTicks );

		var rotationBases = spawned.PlaybackLocalMeshTransforms;
		if ( authoredPose && transformPlayback != null )
		{
			// These clips supply an absolute local orientation. Multiplying it
			// by the folded bind pose would rotate the moving parts twice.
			rotationBases = (System.Numerics.Matrix4x4[])rotationBases.Clone();
			foreach ( var track in transformPlayback.Tracks )
			{
				int index = track.TargetMeshIndex;
				var basis = rotationBases[index];
				if ( !System.Numerics.Matrix4x4.Decompose( basis, out var scale, out _, out var position ) ) continue;
				// Keys are relative to the invisible ancestors folded into the mesh: keep
				// their turn (water road sign -90 degrees, ice cream cornet 180).
				var frame = spawned.Hierarchy.FirstOrDefault( n => n.VisibleMeshIndex == index )?.HelperFrame ?? System.Numerics.Matrix4x4.Identity;
				if ( !System.Numerics.Matrix4x4.Decompose( frame, out _, out var turn, out _ ) ) turn = System.Numerics.Quaternion.Identity;
				rotationBases[index] = System.Numerics.Matrix4x4.CreateFromQuaternion( turn ) *
					System.Numerics.Matrix4x4.CreateScale( scale ) * System.Numerics.Matrix4x4.CreateTranslation( position );
			}
		}
		return new CompactTerrainAnimationState
		{
			AnimationFileName = fileName,
			UnkeyedMeshes = anim.UnkeyedNodes.Where( n => n < spawned.Hierarchy.Count && spawned.Hierarchy[n].IsRenderable )
				.Select( n => spawned.Hierarchy[n].VisibleMeshIndex ).ToArray(),
			Deformations = CompactDeformations.Bind( spawned, anim ),
			TextureOnly = (anim.IsHold || textures.Length > 0) && anim.Playback == null && transformPlayback?.Tracks.Length == 0 &&
				anim.PositionTracks.Length == 0 && anim.VertexAnimationTracks.Length == 0 && anim.VisibilityTracks.Length == 0 && anim.UvTracks.Length == 0,
			Textures = textures,
			Advisor = anim.TransformPlayback != null && spawned.Instance.GetParent()?.HasMeta( "advisor_dialogue" ) == true
				? new AdvisorPose( spawned, anim ) : null,
			Translations = new CompactTranslations( spawned.Hierarchy, anim, authoredPose ),
			RouteTracks = BindRouteTracks( spawned, anim ),
			VisibilityTracks = BindVisibilityTracks( spawned, anim, System.IO.Path.GetFileName( fileName ) ),
			// The advisor's costume pieces are enabled by its cue, after the clip hid them.
			ClipHidden = BindNodes( spawned, anim.HiddenNodes.Where( node =>
				spawned.Instance.GetParent()?.HasMeta( "advisor_dialogue" ) != true ||
				node >= spawned.Hierarchy.Count || !AdvisorDialogue.Worn( spawned.Hierarchy[node].Name ) ) ),
			ClipTargets = BindNodes( spawned, anim.TargetNodes ),
			Instance = spawned.Instance,
			Mesh = spawned.Mesh,
			Surfaces = spawned.Surfaces,
			AnimatedSurfaces = animatedSurfaces,
			FrameWeights = anim.Playback?.FrameWeights ?? System.Array.Empty<float>(),
			TransformPlayback = transformPlayback,
			SourceMeshes = spawned.SourceMeshes,
			// Animated geometry must retain its authored local axes, even for
			// tracks that deform vertices without any rotation keys.
			LocalMeshTransforms = authoredPose ? spawned.PlaybackLocalMeshTransforms : spawned.LocalMeshTransforms,
			PlaybackLocalMeshTransforms = rotationBases,
			InheritParentBasis = spawned.InheritParentBasis,
			MeshParentIndices = spawned.MeshParentIndices,
			SourceMeshTransforms = spawned.SourceMeshTransforms,
			FrameDurationMs = System.Math.Max( 1, anim.FrameDurationMs ),
			TransformDurationTicks = transformDurationTicks,
			MetadataNode = metadataNode,
			DefaultIsPlaying = defaultIsPlaying,
			DefaultShouldLoop = defaultShouldLoop,
			UseBlendShape = useBlendShape,
			IsRseControlled = rseControlled,
			IsPlaying = EnableAnimations && defaultIsPlaying,
			HasCompleted = constructCompact,
			ShouldLoop = defaultShouldLoop,
			ElapsedMs = 0,
			CurrentFrame = 0,
		};
	}

	private void ApplyCompactAnimationMetadata(
		Node metadataNode,
		string fileName,
		OpenTP.ModelFile.CompactAnimationData anim,
		OpenTP.ModelFile.CompactPlaybackData? playback,
		OpenTP.ModelFile.CompactTransformPlaybackData? transformPlayback,
		bool useBlendShape,
		CompactBindingSummary? bindingSummary, float durationTicks )
	{
		string animKind = transformPlayback != null ? "transform" : "morph";
		metadataNode.SetMeta( "dbg_anim_file", fileName );
		metadataNode.SetMeta( "dbg_anim_kind", animKind );
		metadataNode.SetMeta( "section_ticks", anim.DurationTicks );
		metadataNode.SetMeta( "dbg_anim_frames", anim.FrameCount );
		metadataNode.SetMeta(
			"dbg_anim_display_frames",
			transformPlayback != null
				? System.Math.Max( 1, (int)System.Math.Ceiling( System.Math.Max( 1f, durationTicks ) ) )
				: System.Math.Max( 1, anim.FrameCount ) );
		metadataNode.SetMeta( "dbg_anim_frame_ms", anim.FrameDurationMs );
		metadataNode.SetMeta( "dbg_anim_current_frame", 0 );
		metadataNode.SetMeta( "dbg_anim_status", "bound" );
		metadataNode.SetMeta( "dbg_anim_playback_vertices", playback?.TargetPositions.Length ?? 0 );
		metadataNode.SetMeta( "dbg_anim_transform_tracks", transformPlayback?.Tracks.Length ?? 0 );
		metadataNode.SetMeta( "dbg_anim_scale16_16", anim.PlaybackScale16_16 );
		metadataNode.SetMeta( "dbg_anim_tick_ms", AnimationTickMs );
		metadataNode.SetMeta( "dbg_anim_blend_shape", useBlendShape );
		metadataNode.SetMeta( "dbg_anim_hold", anim.IsHold );
		metadataNode.SetMeta( "dbg_anim_surface_count", bindingSummary?.SurfaceEntries.Length ?? 0 );
		metadataNode.SetMeta( "dbg_anim_surface_summary", bindingSummary != null ? FormatCompactBindingSummary( bindingSummary.SurfaceEntries ) : "" );
		metadataNode.SetMeta( "dbg_anim_mesh_summary", bindingSummary != null ? FormatCompactBindingSummary( bindingSummary.SourceMeshEntries ) : "" );
		metadataNode.SetMeta( "dbg_anim_unmapped_vertices", bindingSummary?.UnmappedCompactIndices ?? 0 );
	}

	private void InitializeBoundAnimationState(
		SpawnedModelInfo spawned,
		CompactTerrainAnimationState state,
		OpenTP.ModelFile.CompactPlaybackData? playback,
		OpenTP.ModelFile.CompactTransformPlaybackData? transformPlayback,
		CompactBindingSummary? bindingSummary )
	{
		state.MetadataNode.SetMeta( "dbg_anim_init_playing", state.IsPlaying );
		if ( transformPlayback != null )
		{
			if ( state.IsPlaying )
			{
				RebuildTransformAnimatedMesh( state, 0 );
			}

			float clipMs = state.TransformDurationTicks * state.FrameDurationMs;
		}
		else if ( state.UseBlendShape )
		{
			spawned.Instance.SetBlendShapeValue( 0, playback!.FrameWeights[0] );
		}
		else
		{
			RebuildAnimatedTerrainMesh( state, playback!.FrameWeights[0] );
		}

		if ( bindingSummary != null && OS.IsStdOutVerbose() )
		{
			string surfaceSummary = FormatCompactBindingSummary( bindingSummary.SurfaceEntries );
			if ( !string.IsNullOrWhiteSpace( surfaceSummary ) )
				GD.Print( $"[LevelLoader]   affected surfaces: {surfaceSummary}" );

			string meshSummary = FormatCompactBindingSummary( bindingSummary.SourceMeshEntries );
			if ( !string.IsNullOrWhiteSpace( meshSummary ) )
				GD.Print( $"[LevelLoader]   affected source meshes: {meshSummary}" );
		}
		if ( bindingSummary is { UnmappedCompactIndices: > 0 } )
			GD.Print( $"[LevelLoader] {state.AnimationFileName}: unmapped compact vertices: {bindingSummary.UnmappedCompactIndices}" );

		if ( IsConstructCompactAnimationFile( state.AnimationFileName ) )
			PrimeConstructAnimationToFinishedPose( state );
	}

	private void PrimeConstructAnimationToFinishedPose( CompactTerrainAnimationState state )
	{
		// Construction companions should render as fully built by default; placement rewinds and plays them once.
		float finalFraction = state.TransformPlayback != null ? 0.9999f : 1.0f;
		state.LastSeekFraction = -1f;
		SeekAnimationInternal( state, finalFraction );
		state.IsPlaying = false;
		state.HasCompleted = true;
		state.ShouldLoop = false;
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
						var scaled = target.BasePosition + ( ( target.TargetPosition - target.BasePosition ));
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
