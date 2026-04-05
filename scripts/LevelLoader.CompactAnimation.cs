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
		public required System.Numerics.Matrix4x4[] SourceMeshTransforms { get; init; }
	}

	private readonly record struct CompactVertexTarget( int VertexIndex, Vector3 BasePosition, Vector3 TargetPosition );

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
		public required System.Numerics.Matrix4x4[] SourceMeshTransforms { get; init; }
		public required int FrameDurationMs { get; init; }
		public required Node MetadataNode { get; init; }
		public MultiMeshInstance3D? DebugMarkers { get; init; }
		public double ElapsedMs { get; set; }
		public double RebuildElapsedMs { get; set; }
		public int CurrentFrame { get; set; }
		/// <summary>
		/// True when the morph animation was baked into a Godot blend shape.
		/// Per-frame update is then just <c>Instance.SetBlendShapeValue(0, w)</c>
		/// — no geometry rebuild, no GPU buffer upload.
		/// </summary>
		public bool UseBlendShape { get; init; }

		// ── RSE-controlled animation fields ──────────────────────────────────
		/// <summary>
		/// When true this animation is driven by an RSE obstacle script.
		/// It starts paused at frame 0 and only plays when <see cref="IsPlaying"/> is set.
		/// </summary>
		public bool IsRseControlled { get; set; }
		/// <summary>True while the animation is actively advancing.</summary>
		public bool IsPlaying { get; set; }
		/// <summary>True once the animation has played through all frames and frozen at the last.</summary>
		public bool HasCompleted { get; set; }

		// ── HMP-seek cache ────────────────────────────────────────────────────
		/// <summary>
		/// Last fraction passed to <see cref="SeekAnimationInternal"/>.
		/// Rebuild is skipped if the new fraction is identical.
		/// </summary>
		public float LastSeekFraction { get; set; } = -1f;
		/// <summary>Accumulated time since last seek-driven rebuild (shared throttle).</summary>
		public double SeekRebuildElapsedMs { get; set; }
	}

	private readonly List<CompactTerrainAnimationState> _compactTerrainAnimations = new();

	private static OpenTPW.ModelFile.CompactTransformPlaybackData? SanitizeTransformPlayback(
		string fileName,
		OpenTPW.ModelFile.CompactTransformPlaybackData playback,
		int meshCount )
	{
		var validTracks = new List<OpenTPW.ModelFile.CompactTransformTrack>( playback.Tracks.Length );
		int droppedTracks = 0;

		foreach ( var track in playback.Tracks )
		{
			int meshIndex = track.TargetMeshIndex;
			if ( meshIndex < 0 || meshIndex >= meshCount )
				meshIndex = track.FallbackTargetMeshIndex;
			if ( meshIndex < 0 || meshIndex >= meshCount )
			{
				droppedTracks++;
				continue;
			}

			validTracks.Add( track );
		}

		if ( droppedTracks > 0 )
			GD.Print( $"[LevelLoader] {fileName}: dropped {droppedTracks} transform track(s) with no matching base mesh" );

		if ( validTracks.Count == 0 )
			return null;

		return new OpenTPW.ModelFile.CompactTransformPlaybackData
		{
			Tracks = validTracks.ToArray(),
		};
	}

	public override void _Process( double delta )
	{
		AdvanceCompactTerrainAnimations( delta );
	}

	// Mesh rebuild is throttled to 30 fps regardless of Godot's frame rate to avoid
	// the cost of ClearSurfaces + AddSurfaceFromArrays on every rendered frame.
	private const double RebuildIntervalMs = 1000.0 / 30.0;

	private void AdvanceCompactTerrainAnimations( double delta )
	{
		if ( _compactTerrainAnimations.Count == 0 ) return;

		// Remove any entries whose MeshInstance3D was freed (e.g. level reload race).
		_compactTerrainAnimations.RemoveAll( a => !Godot.GodotObject.IsInstanceValid( a.Instance ) );

		foreach ( var anim in _compactTerrainAnimations )
		{
			// Skip animations that are done or not yet started.
			if ( anim.HasCompleted ) continue;
			if ( !anim.IsPlaying   ) continue;

			anim.ElapsedMs        += delta * 1000.0;
			anim.RebuildElapsedMs += delta * 1000.0;
			bool shouldRebuild = anim.RebuildElapsedMs >= RebuildIntervalMs;

			int frame0;

			if ( anim.TransformPlayback != null )
			{
				// Transform-track: elapsed real time → tick position in the clip.
				double tickRate  = System.Math.Max( 0.1, AnimationTickMs );
				double clipLen   = System.Math.Max( 1, anim.FrameDurationMs );
				double rawTicks  = anim.ElapsedMs / tickRate;
				double clipTicks;

				if ( rawTicks >= clipLen )
				{
					// Reached end — freeze at last tick and stop.
					clipTicks = clipLen - 0.001;
					anim.HasCompleted = true;
					anim.IsPlaying    = false;
				}
				else
				{
					clipTicks = rawTicks;
				}

				frame0 = (int)clipTicks;

				if ( shouldRebuild || frame0 != anim.CurrentFrame )
				{
					RebuildTransformAnimatedMesh( anim, (float)clipTicks );
					if ( shouldRebuild ) anim.RebuildElapsedMs = 0;
				}
			}
			else
			{
				if ( anim.FrameWeights.Length == 0 ) continue;

				// Morph: FrameDurationMs is in real milliseconds per frame.
				double frameDuration = System.Math.Max( 1, anim.FrameDurationMs );
				double framePos      = anim.ElapsedMs / frameDuration;
				int    lastFrame     = anim.FrameWeights.Length - 1;

				// Play once then freeze — same for RSE-controlled and auto-play.
				frame0 = System.Math.Min( (int)System.Math.Floor( framePos ), lastFrame );
				if ( frame0 >= lastFrame && !anim.HasCompleted )
				{
					anim.HasCompleted = true;
					anim.IsPlaying    = false;
				}

				int   frame1 = System.Math.Min( frame0 + 1, lastFrame );
				float blend  = anim.HasCompleted ? 0f : (float)( framePos - System.Math.Floor( framePos ) );
				float weight = Mathf.Lerp( anim.FrameWeights[frame0], anim.FrameWeights[frame1], blend );

				if ( anim.UseBlendShape )
				{
					if ( anim.Instance.GetBlendShapeCount() > 0 )
						anim.Instance.SetBlendShapeValue( 0, weight );
					UpdateCompactAnimationDebugMarkers( anim, weight );
				}
				else
				{
					RebuildAnimatedTerrainMesh( anim, weight );
					anim.RebuildElapsedMs = 0;
				}
			}

			if ( frame0 != anim.CurrentFrame )
			{
				anim.CurrentFrame = frame0;
				anim.MetadataNode.SetMeta( "dbg_anim_current_frame", frame0 );
			}
		}
	}

	/// <summary>
	/// Seeks a compact animation to a normalised position [0..1] of the clip.
	/// Used by <see cref="HmpAnimator"/> to apply per-part HMP frame values.
	/// 0 = animation start (typically closed), 1 = animation end (typically open).
	/// </summary>
	public void SeekAnimation( Node metadataNode, float fraction )
	{
		fraction = System.Math.Clamp( fraction, 0f, 1f );
		foreach ( var anim in _compactTerrainAnimations )
		{
			if ( anim.MetadataNode != metadataNode ) continue;
			SeekAnimationInternal( anim, fraction );
			return;
		}
	}

	private void SeekAnimationInternal( CompactTerrainAnimationState anim, float fraction )
	{
		// Skip entirely if fraction hasn't changed — most HMP idle steps are all-zero.
		if ( System.Math.Abs( fraction - anim.LastSeekFraction ) < 0.0001f ) return;
		anim.LastSeekFraction = fraction;

		if ( anim.TransformPlayback != null )
		{
			float timeTicks = fraction * anim.FrameDurationMs;
			RebuildTransformAnimatedMesh( anim, timeTicks );
			anim.CurrentFrame = (int)timeTicks;
		}
		else if ( anim.FrameWeights.Length > 0 )
		{
			int fi  = System.Math.Min( (int)( fraction * anim.FrameWeights.Length ), anim.FrameWeights.Length - 1 );
			float w = anim.FrameWeights[fi];
			if ( anim.UseBlendShape )
			{
				if ( anim.Instance.GetBlendShapeCount() > 0 )
					anim.Instance.SetBlendShapeValue( 0, w );
			}
			else
			{
				RebuildAnimatedTerrainMesh( anim, w );
			}
			anim.CurrentFrame = fi;
		}
		anim.MetadataNode.SetMeta( "dbg_anim_current_frame", anim.CurrentFrame );
	}

	private bool TryBindCompactTerrainAnimation( SpawnedModelInfo spawned, string fileName, OpenTPW.ModelFile.CompactAnimationData anim, Node metadataNode, bool rseControlled = false )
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
			transformPlayback = SanitizeTransformPlayback( fileName, transformPlayback, spawned.SourceMeshTransforms.Length );
			if ( transformPlayback == null )
			{
				GD.Print( $"[LevelLoader] {fileName}: all transform tracks resolved out-of-range for '{spawned.Instance.Name}'" );
				return false;
			}
		}

		// Log basic animation parameters
		if ( transformPlayback != null )
		{
			int meshCount = spawned.SourceMeshTransforms.Length;
			float totalMs = anim.FrameDurationMs * AnimationTickMs;
			GD.Print( $"[LevelLoader] {fileName}: transform-track  duration={anim.FrameDurationMs} ticks × {AnimationTickMs}ms = {totalMs:F0}ms  tracks={transformPlayback.Tracks.Length}  base-meshes={meshCount}" );
			foreach ( var trk in transformPlayback.Tracks )
			{
				bool primary  = trk.TargetMeshIndex >= 0 && trk.TargetMeshIndex < meshCount;
				bool fallback = trk.FallbackTargetMeshIndex >= 0 && trk.FallbackTargetMeshIndex < meshCount;
				string status = primary ? "OK" : ( fallback ? $"fallback→{trk.FallbackTargetMeshIndex}" : "OUT-OF-RANGE" );
				GD.Print( $"[LevelLoader]   track={trk.TrackIndex} target={trk.TargetMeshIndex} kf={trk.RotationKeyframes.Length} t=[{trk.StartTimeMs}..{trk.EndTimeMs}] [{status}]" );
			}
		}
		else if ( playback != null )
		{
			int cycleMs = anim.FrameCount * anim.FrameDurationMs;
			GD.Print( $"[LevelLoader] {fileName}: morph  frames={anim.FrameCount} × {anim.FrameDurationMs}ms = {cycleMs}ms/cycle  scale16.16=0x{anim.PlaybackScale16_16:X}  affected={playback.AffectedVertexIndices.Length}  base-bindings={spawned.SequentialBindings.Length}" );
		}

		var grouped = new Dictionary<int, List<CompactVertexTarget>>();
		if ( playback != null )
		{
			int outOfRange = 0, badSurface = 0, badVertex = 0;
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
		}

		if ( playback != null && grouped.Count == 0 )
		{
			GD.Print( $"[LevelLoader] {fileName}: morph bind failed — 0 vertices mapped (base mesh has {spawned.SequentialBindings.Length} sequential bindings, anim targets {playback.AffectedVertexIndices.Length} verts)" );
			return false;
		}

		var animatedSurfaces = grouped
			.Select( kv => new AnimatedSurfaceState
			{
				SurfaceIndex = kv.Key,
				Targets = kv.Value.ToArray(),
				WorkingVertices = (Vector3[])spawned.Surfaces[kv.Key].BaseVertices.Clone(),
			} )
			.OrderBy( x => x.SurfaceIndex )
			.ToArray();

		// For morph animations, bake the target delta into a Godot blend shape so
		// per-frame animation is just SetBlendShapeValue — no ClearSurfaces needed.
		bool useBlendShape = playback != null && TryBuildMorphBlendShape( spawned, animatedSurfaces, fileName );

		var state = new CompactTerrainAnimationState
		{
			AnimationFileName   = fileName,
			Instance            = spawned.Instance,
			Mesh                = spawned.Mesh,
			Surfaces            = spawned.Surfaces,
			AnimatedSurfaces    = animatedSurfaces,
			FrameWeights        = playback?.FrameWeights ?? System.Array.Empty<float>(),
			TransformPlayback   = transformPlayback,
			SourceMeshTransforms= spawned.SourceMeshTransforms,
			FrameDurationMs     = System.Math.Max( 1, anim.FrameDurationMs ),
			MetadataNode        = metadataNode,
			DebugMarkers        = CompactAnimationShowDebugMarkers
				? CreateCompactAnimationDebugMarkers( spawned.Instance, fileName, grouped.Count, playback?.TargetPositions.Length ?? 0 )
				: null,
			UseBlendShape       = useBlendShape,
			IsRseControlled     = rseControlled,
			IsPlaying           = !rseControlled, // auto-play unless RSE-controlled
			ElapsedMs           = 0,
			CurrentFrame        = 0,
		};

		// Store metadata on the companion child node only — the inspector walks children.
		string animKind = transformPlayback != null ? "transform" : "morph";
		metadataNode.SetMeta( "dbg_anim_file",              fileName );
		metadataNode.SetMeta( "dbg_anim_kind",              animKind );
		metadataNode.SetMeta( "dbg_anim_frames",            anim.FrameCount );
		metadataNode.SetMeta( "dbg_anim_frame_ms",          anim.FrameDurationMs );
		metadataNode.SetMeta( "dbg_anim_current_frame",     0 );
		metadataNode.SetMeta( "dbg_anim_playback_vertices", playback?.TargetPositions.Length ?? 0 );
		metadataNode.SetMeta( "dbg_anim_transform_tracks",  transformPlayback?.Tracks.Length ?? 0 );
		metadataNode.SetMeta( "dbg_anim_scale16_16",        anim.PlaybackScale16_16 );
		metadataNode.SetMeta( "dbg_anim_tick_ms",           AnimationTickMs );
		metadataNode.SetMeta( "dbg_anim_blend_shape",       useBlendShape );
		metadataNode.SetMeta( "dbg_anim_debug_scale",       CompactAnimationDebugDeformationScale );

		_compactTerrainAnimations.Add( state );
		if ( transformPlayback != null )
		{
			RebuildTransformAnimatedMesh( state, 0 );
			float clipMs = anim.FrameDurationMs * AnimationTickMs;
			GD.Print( $"[LevelLoader] BIND transform {fileName} → {spawned.Instance.Name}  clip={clipMs:F0}ms  tracks={transformPlayback.Tracks.Length}  tick={AnimationTickMs}ms" );
		}
		else if ( useBlendShape )
		{
			spawned.Instance.SetBlendShapeValue( 0, playback!.FrameWeights[0] );
			GD.Print( $"[LevelLoader] BIND morph(blend) {fileName} → {spawned.Instance.Name}  {playback.TargetPositions.Length} verts / {animatedSurfaces.Length} surfaces" );
		}
		else
		{
			RebuildAnimatedTerrainMesh( state, playback!.FrameWeights[0] );
			GD.Print( $"[LevelLoader] BIND morph(cpu) {fileName} → {spawned.Instance.Name}  {playback.TargetPositions.Length} verts / {animatedSurfaces.Length} surfaces" );
		}
		return true;
	}

	/// <summary>
	/// Bakes the morph animation delta into a Godot blend shape on the mesh.
	/// On success the mesh is replaced on the instance; returns true.
	/// </summary>
	private bool TryBuildMorphBlendShape( SpawnedModelInfo spawned, AnimatedSurfaceState[] animatedSurfaces, string fileName )
	{
		try
		{
			var animatedBySurface = animatedSurfaces.ToDictionary( x => x.SurfaceIndex );
			var blendMesh = new ArrayMesh();
			blendMesh.BlendShapeMode = Mesh.BlendShapeMode.Normalized;
			blendMesh.AddBlendShape( "compact_anim" );

			for ( int si = 0; si < spawned.Surfaces.Length; si++ )
			{
				var surface = spawned.Surfaces[si];

				// Compute the target delta for this surface (0 for non-animated verts).
				var delta = new Vector3[surface.BaseVertices.Length];
				if ( animatedBySurface.TryGetValue( si, out var animSurf ) )
				{
					foreach ( var target in animSurf.Targets )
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
				if ( blendMesh.GetSurfaceCount() <= si )
					throw new System.InvalidOperationException( $"blend shape surface {si} was not created" );

				blendMesh.SurfaceSetMaterial( si, surface.Material );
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

	private void RebuildAnimatedTerrainMesh( CompactTerrainAnimationState anim, float weight )
	{
		anim.Mesh.ClearSurfaces();
		var animatedBySurface = anim.AnimatedSurfaces.ToDictionary( x => x.SurfaceIndex );

		for ( int surfaceIndex = 0; surfaceIndex < anim.Surfaces.Length; surfaceIndex++ )
		{
			var surface = anim.Surfaces[surfaceIndex];
			Vector3[] vertices;
			Vector3[] normals;

			if ( animatedBySurface.TryGetValue( surfaceIndex, out var animatedSurface ) )
			{
				System.Array.Copy( surface.BaseVertices, animatedSurface.WorkingVertices, surface.BaseVertices.Length );
				foreach ( var target in animatedSurface.Targets )
				{
					var scaledTarget = target.BasePosition + ( ( target.TargetPosition - target.BasePosition ) * CompactAnimationDebugDeformationScale );
					animatedSurface.WorkingVertices[target.VertexIndex] = target.BasePosition.Lerp( scaledTarget, weight );
				}

				vertices = animatedSurface.WorkingVertices;
				normals = CalculateSurfaceNormals( vertices, surface.Indices );
			}
			else
			{
				vertices = surface.BaseVertices;
				normals = surface.BaseNormals;
			}

			anim.Mesh.AddSurfaceFromArrays( Mesh.PrimitiveType.Triangles,
				BuildSurfaceArrays( vertices, surface.Uvs, normals, surface.Indices ) );
			anim.Instance.SetSurfaceOverrideMaterial( surfaceIndex, surface.Material );
		}

		UpdateCompactAnimationDebugMarkers( anim, weight );
	}

	private void RebuildTransformAnimatedMesh( CompactTerrainAnimationState anim, float timeMs )
	{
		anim.Mesh.ClearSurfaces();
		var activeRotations = BuildTransformRotationMap( anim.TransformPlayback!, timeMs, anim.SourceMeshTransforms.Length );

		for ( int surfaceIndex = 0; surfaceIndex < anim.Surfaces.Length; surfaceIndex++ )
		{
			var surface = anim.Surfaces[surfaceIndex];
			var vertices = new Vector3[surface.BaseVertices.Length];

			for ( int i = 0; i < vertices.Length; i++ )
			{
				int meshIndex = surface.SourceMeshIndices[i];
				if ( meshIndex >= 0 && meshIndex < activeRotations.Length && activeRotations[meshIndex].HasValue )
				{
					var local = System.Numerics.Vector3.Transform( surface.BaseLocalVertices[i], activeRotations[meshIndex]!.Value );
					vertices[i] = TransformModelPoint( local, anim.SourceMeshTransforms[meshIndex] );
				}
				else
				{
					vertices[i] = surface.BaseVertices[i];
				}
			}

			var normals = CalculateSurfaceNormals( vertices, surface.Indices );
			anim.Mesh.AddSurfaceFromArrays( Mesh.PrimitiveType.Triangles,
				BuildSurfaceArrays( vertices, surface.Uvs, normals, surface.Indices ) );
			anim.Instance.SetSurfaceOverrideMaterial( surfaceIndex, surface.Material );
		}
	}

	private static Godot.Collections.Array BuildSurfaceArrays( Vector3[] vertices, Vector2[] uvs, Vector3[] normals, int[] indices )
	{
		var arrays = new Godot.Collections.Array();
		arrays.Resize( (int)Mesh.ArrayType.Max );
		arrays[(int)Mesh.ArrayType.Vertex] = vertices;
		arrays[(int)Mesh.ArrayType.TexUV] = uvs;
		arrays[(int)Mesh.ArrayType.Normal] = normals;
		arrays[(int)Mesh.ArrayType.Index] = indices;
		return arrays;
	}

	private static Vector3[] CalculateSurfaceNormals( Vector3[] vertices, int[] indices )
	{
		var normals = new Vector3[vertices.Length];
		for ( int i = 0; i + 2 < indices.Length; i += 3 )
		{
			int ia = indices[i];
			int ib = indices[i + 1];
			int ic = indices[i + 2];
			var faceNormal = (vertices[ib] - vertices[ia]).Cross( vertices[ic] - vertices[ia] );
			if ( faceNormal.LengthSquared() > 0.000001f )
				faceNormal = faceNormal.Normalized();
			normals[ia] += faceNormal;
			normals[ib] += faceNormal;
			normals[ic] += faceNormal;
		}

		for ( int i = 0; i < normals.Length; i++ )
			normals[i] = normals[i].LengthSquared() > 0.000001f ? normals[i].Normalized() : Vector3.Up;
		return normals;
	}

	private static System.Numerics.Quaternion?[] BuildTransformRotationMap(
		OpenTPW.ModelFile.CompactTransformPlaybackData playback, float timeTicks, int meshCount )
	{
		var rotations = new System.Numerics.Quaternion?[meshCount];
		foreach ( var track in playback.Tracks )
		{
			int meshIndex = track.TargetMeshIndex;
			if ( meshIndex < 0 || meshIndex >= meshCount )
				meshIndex = track.FallbackTargetMeshIndex;
			if ( meshIndex < 0 || meshIndex >= meshCount )
				continue; // out-of-range — logged at bind time

			var rotation = SampleRotationTrack( track, timeTicks );
			if ( rotation.HasValue )
				rotations[meshIndex] = rotation.Value;
		}
		return rotations;
	}

	// timeTicks is the current clip position in game ticks (same unit as keyframe TimeMs values).
	private static System.Numerics.Quaternion? SampleRotationTrack( OpenTPW.ModelFile.CompactTransformTrack track, float timeTicks )
	{
		if ( track.RotationKeyframes.Length == 0 )
			return null;
		if ( track.RotationKeyframes.Length == 1 )
			return track.RotationKeyframes[0].Rotation;

		if ( timeTicks <= track.RotationKeyframes[0].TimeMs )
			return track.RotationKeyframes[0].Rotation;

		for ( int i = 0; i < track.RotationKeyframes.Length - 1; i++ )
		{
			var current = track.RotationKeyframes[i];
			var next    = track.RotationKeyframes[i + 1];
			if ( timeTicks > next.TimeMs )
				continue;

			float span = System.Math.Max( 0.0001f, next.TimeMs - current.TimeMs );
			float t    = (timeTicks - current.TimeMs) / span;
			return System.Numerics.Quaternion.Slerp( current.Rotation, next.Rotation, t );
		}

		return track.RotationKeyframes[^1].Rotation;
	}

	private static Vector3 TransformModelPoint( System.Numerics.Vector3 point, System.Numerics.Matrix4x4 transform )
	{
		var wp = System.Numerics.Vector3.Transform( point, transform );
		return new Vector3( wp.X, wp.Y, -wp.Z );
	}

	private MultiMeshInstance3D CreateCompactAnimationDebugMarkers( MeshInstance3D parent, string fileName, int surfaceCount, int markerCount )
	{
		var markerMesh = new SphereMesh
		{
			Radius = CompactAnimationDebugMarkerSize,
			Height = CompactAnimationDebugMarkerSize * 2.0f,
			RadialSegments = 6,
			Rings = 4,
		};

		var material = new StandardMaterial3D
		{
			AlbedoColor = new Color( 1.0f, 0.1f, 0.1f, 1.0f ),
			ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
			NoDepthTest = false,
		};
		markerMesh.Material = material;

		var multimesh = new MultiMesh
		{
			TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
			InstanceCount = markerCount,
			VisibleInstanceCount = markerCount,
			Mesh = markerMesh,
		};

		var instance = new MultiMeshInstance3D
		{
			Name = $"{System.IO.Path.GetFileNameWithoutExtension( fileName )}_debug_markers",
			Multimesh = multimesh,
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
		};
		instance.SetMeta( "dbg_anim_marker_count", markerCount );
		instance.SetMeta( "dbg_anim_marker_surfaces", surfaceCount );
		parent.AddChild( instance );
		return instance;
	}

	private void UpdateCompactAnimationDebugMarkers( CompactTerrainAnimationState anim, float weight )
	{
		if ( anim.DebugMarkers?.Multimesh == null )
			return;

		int markerIndex = 0;
		foreach ( var animatedSurface in anim.AnimatedSurfaces )
		{
			foreach ( var target in animatedSurface.Targets )
			{
				var scaledTarget = target.BasePosition + ( ( target.TargetPosition - target.BasePosition ) * CompactAnimationDebugDeformationScale );
				var currentPosition = target.BasePosition.Lerp( scaledTarget, weight );
				anim.DebugMarkers.Multimesh.SetInstanceTransform( markerIndex,
					new Transform3D( Basis.Identity, currentPosition + Vector3.Up * CompactAnimationDebugMarkerSize ) );
				markerIndex++;
			}
		}
	}
}
