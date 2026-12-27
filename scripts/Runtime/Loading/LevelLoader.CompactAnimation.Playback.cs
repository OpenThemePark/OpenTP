using Godot;
using N = System.Numerics;
using OpenTP.Simulation.Animation;
using System.Collections.Generic;
using System.Linq;

public partial class LevelLoader
{
	internal void BindRseParticles( IReadOnlyList<Node> nodes, RseParticles particles )
	{
		foreach ( var anim in _compactTerrainAnimations )
			if ( nodes.Contains( anim.MetadataNode ) )
				anim.RseEffects = particles;
	}

	/// <summary>Groups the clips that play on separate channels so they pose one mesh together.</summary>
	internal void SetAnimationChannels( IEnumerable<Node> clips, Node? released )
	{
		var nodes = clips.ToHashSet();
		var states = _compactTerrainAnimations.Where( state => nodes.Contains( state.MetadataNode ) && state.TransformPlayback != null ).ToList();
		foreach ( var state in _compactTerrainAnimations )
			if ( state.MetadataNode == released )
				state.Channels = null;
		foreach ( var state in states )
			state.Channels = states.Where( other => other.Instance == state.Instance ).ToList();
	}

	// A restored RSE, its animation and its calendar all resume on the same
	// frame. GameClockModule discards the frame used to load a park.
	private ulong? _heldPresentationFrame;
	internal bool HoldingRestoredFrame => _heldPresentationFrame == Engine.GetProcessFrames();

	public override void _Process( double delta )
	{
		if ( Finance != null && _clockModule.LoadingCheckpoint )
			_heldPresentationFrame = Engine.GetProcessFrames();
		else
			_animationModule.Process( delta );
		LowerBuiltSpecials();
		// Time only passes in a playable park.
		if ( Finance != null )
			_clockModule.Advance( delta );
	}

	private void SampleTextures( CompactTerrainAnimationState anim, int tick )
	{
		if ( !AnimatingTextures ) return;
		foreach ( var binding in anim.Textures )
		{
			var sequence = binding.Sequence;
			int index = binding.Track.Sample( tick );
			if ( index >= sequence.Frames.Length || sequence.Frames[index] is not {} texture ) continue;
			// Material ownership belongs to the instance, including placed copies.
			var material = anim.Surfaces[sequence.Surface].Material;
			if ( material.GetShaderParameter( "Color" ).AsGodotObject() != texture )
				SurfaceMaterials.SetTexture( material, texture );
		}
	}

	private int AdvanceTransformAnimationFrame( CompactTerrainAnimationState anim, bool shouldRebuild )
	{
		double tickRate = System.Math.Max( 0.1, AnimationTickMs );
		double clipLen = System.Math.Max( 1, anim.TransformDurationTicks );
		double rawTicks = CompactTransformTimebase.ElapsedMillisecondsToTicks( anim.ElapsedMs, tickRate );
		double clipDurationMs = CompactTransformTimebase.TicksToMilliseconds( clipLen, tickRate );
		double clipTicks;

		if ( rawTicks >= clipLen )
		{
			if ( anim.ShouldLoop )
			{
				anim.ElapsedMs %= clipDurationMs;
				clipTicks = CompactTransformTimebase.ElapsedMillisecondsToTicks( anim.ElapsedMs, tickRate );
			}
			else
			{
				clipTicks = clipLen;
				anim.HasCompleted = true;
				anim.IsPlaying = false;
			}
		}
		else
		{
			clipTicks = rawTicks;
		}

		bool poseChanged = System.Math.Abs( clipTicks - anim.CurrentTimeTicks ) > 0.0001;
		bool finalPose = anim.HasCompleted && !anim.IsPlaying;
		int frame0 = (int)clipTicks;
		if ( !anim.ExternalPoseClock && anim.Tabletop == null && poseChanged && ( shouldRebuild || finalPose ) )
		{
			RebuildTransformAnimatedMesh( anim, (float)clipTicks );
			anim.CurrentTimeTicks = clipTicks;
			anim.LastSeekFraction = -1f;
			if ( shouldRebuild )
				anim.RebuildElapsedMs = 0;
		}

		return frame0;
	}

	private int AdvanceMorphAnimationFrame( CompactTerrainAnimationState anim )
	{
		if ( anim.FrameWeights.Length == 0 )
			return anim.CurrentFrame;

		double frameDuration = System.Math.Max( 1, anim.FrameDurationMs );
		double framePos = anim.ElapsedMs / frameDuration;
		int lastFrame = anim.FrameWeights.Length - 1;
		double cycleDurationMs = System.Math.Max( frameDuration, anim.FrameWeights.Length * frameDuration );

		int frame0 = System.Math.Min( (int)System.Math.Floor( framePos ), lastFrame );
		if ( frame0 >= lastFrame )
		{
			if ( anim.ShouldLoop )
			{
				anim.ElapsedMs %= cycleDurationMs;
				framePos = anim.ElapsedMs / frameDuration;
				frame0 = System.Math.Min( (int)System.Math.Floor( framePos ), lastFrame );
			}
			else if ( !anim.HasCompleted )
			{
				anim.HasCompleted = true;
				anim.IsPlaying = false;
			}
		}

		int frame1 = System.Math.Min( frame0 + 1, lastFrame );
		float blend = anim.HasCompleted ? 0f : (float)( framePos - System.Math.Floor( framePos ) );
		float weight = Mathf.Lerp( anim.FrameWeights[frame0], anim.FrameWeights[frame1], blend );

		if ( anim.UseBlendShape )
		{
			if ( anim.Instance.GetBlendShapeCount() > 0 )
				anim.Instance.SetBlendShapeValue( 0, weight );
		}
		else
		{
			RebuildAnimatedTerrainMesh( anim, weight );
			anim.RebuildElapsedMs = 0;
		}

		return frame0;
	}

	// Presentation only. The room stays open while the miniature rides repeat.
	private sealed record TabletopLoop( float Start, float End, int Lift, N.Quaternion?[] Corrections )
	{
		public double Phase;
		// The miniature also turns on the table. No track of cameram.MD2 turns node
		// 155 and the native turn was not traced: the rate is the one OpenTPI had
		// chosen for its camera orbit, one turn in 20 s after a 1 s ease-in.
		public double Seconds;
		public HashSet<int> Meshes = new();
		public N.Vector3? Centre;
		// A turn to a given heading, asked for on the way to a park.
		public double Angle, From, Since, Duration;
		public double? Heading;

		public N.Matrix4x4[] Turn( N.Matrix4x4[] transforms, OpenTP.ModelFile.Mesh[] meshes )
		{
			if ( Centre is null )
			{
				N.Vector3 low = new( float.MaxValue ), high = new( float.MinValue );
				foreach ( int i in Meshes )
					foreach ( var vertex in meshes[i].Vertices )
					{
						var point = N.Vector3.Transform( new N.Vector3( vertex.Position.X, vertex.Position.Y, vertex.Position.Z ), transforms[i] );
						low = N.Vector3.Min( low, point );
						high = N.Vector3.Max( high, point );
					}
				Centre = (low + high) / 2;
			}
			double eased = Seconds < 1 ? Seconds * Seconds / 2 : Seconds - 0.5;
			if ( Heading is {} heading )
			{
				double done = System.Math.Clamp( (Seconds - Since) / Duration, 0, 1 );
				double way = System.Math.IEEERemainder( heading - From, System.Math.Tau );
				Angle = From + way * done * done * (3 - 2 * done);
			}
			else
				Angle = eased * System.Math.Tau / 20;
			var turn = N.Matrix4x4.CreateRotationY( (float)Angle, Centre.Value );
			var turned = (N.Matrix4x4[])transforms.Clone();
			foreach ( int i in Meshes )
				turned[i] *= turn;
			return turned;
		}
	}

	internal void LoopTabletop( Node metadataNode, float start, int lift )
	{
		var anim = _compactTerrainAnimations.FirstOrDefault( a => a.MetadataNode == metadataNode );
		if ( anim?.TransformPlayback == null || start >= anim.TransformDurationTicks ) return;
		var end = anim.TransformDurationTicks;
		var first = BuildTransformRotationMap( anim.TransformPlayback, start, anim.SourceMeshes.Length );
		var last = BuildTransformRotationMap( anim.TransformPlayback, end, anim.SourceMeshes.Length );
		// Some rotating parts stop short of a full revolution. Spread the
		// residual angle over the cycle instead of snapping at the seam.
		var corrections = new N.Quaternion?[first.Length];
		for ( int i = 0; i < first.Length; i++ )
			if ( first[i] is {} a && last[i] is {} b )
				corrections[i] = N.Quaternion.Normalize( b * N.Quaternion.Inverse( a ) );
		var loop = new TabletopLoop( start, end, lift, corrections );
		var nodes = anim.Translations.Nodes;
		foreach ( var node in nodes.Where( n => n.IsRenderable && n.VisibleMeshIndex < anim.SourceMeshes.Length ) )
			for ( int at = node.ParentIndex; at >= 0; at = nodes[at].ParentIndex )
				if ( at == lift )
				{
					loop.Meshes.Add( node.VisibleMeshIndex );
					break;
				}
		anim.Tabletop = loop;
	}

	// The VM still advances its section and completion flags. During a cinematic
	// only the camera timeline may write the pose, including between VM ticks.
	internal void SetExternalPoseClock( Node metadataNode, bool enabled )
	{
		foreach ( var anim in _compactTerrainAnimations )
		{
			if ( anim.MetadataNode != metadataNode || anim.TransformPlayback == null ) continue;
			anim.ExternalPoseClock = enabled;
			anim.LastSeekFraction = -1f;
			return;
		}
	}

	public void SeekAnimation( Node metadataNode, float fraction )
		=> _animationModule.SeekAnimation( metadataNode, fraction );

	/// <summary>
	/// Seeks multiple animation parts simultaneously.  When all parts share the same mesh
	/// and are transform-track animations, combines their rotation maps into a single mesh
	/// rebuild so that each part animates its own sub-meshes concurrently (e.g. a bridge
	/// obstacle with bridgem1/2/3 each targeting different deck mesh indices).
	/// Falls back to sequential individual seeks for morph or mixed cases.
	/// </summary>
	public void SeekAnimationBatch( List<(Node MetadataNode, float Fraction)> parts )
		=> _animationModule.SeekAnimationBatch( parts );

	/// <summary>
	/// Rebuilds the shared mesh once, merging rotation maps and playback-local transforms
	/// from all supplied companion animation states.  Each companion is expected to target
	/// a disjoint subset of sub-mesh indices (e.g. bridge deck sections).
	/// </summary>
	private void RebuildCombinedTransformAnimatedMesh(
		IReadOnlyList<(CompactTerrainAnimationState State, float TimeTicks)> parts )
	{
		var baseState = parts[0].State;
		int meshCount  = baseState.SourceMeshTransforms.Length;

		// Merge rotation maps: each companion contributes its own track-targeted indices.
		var combinedRotations = new System.Numerics.Quaternion?[meshCount];
		foreach ( var (state, timeTicks) in parts )
		{
			var rotations = BuildTransformRotationMap( state.TransformPlayback!, timeTicks, meshCount );
			for ( int i = 0; i < rotations.Length; i++ )
			{
				if ( rotations[i].HasValue )
					combinedRotations[i] = rotations[i];
			}
		}

		// Merge playback-local transforms: start from base static locals, override each
		// track-targeted index with the companion's playback-adjusted local transform.
		var mergedLocalTransforms = BuildPlaybackLocalTransforms( baseState );
		foreach ( var (state, _) in parts )
		{
			foreach ( var track in state.TransformPlayback!.Tracks )
			{
				int meshIndex = track.TargetMeshIndex;
				if ( meshIndex >= 0 && meshIndex < mergedLocalTransforms.Length
					 && meshIndex < state.PlaybackLocalMeshTransforms.Length )
					mergedLocalTransforms[meshIndex] = state.PlaybackLocalMeshTransforms[meshIndex];
			}
		}

		StartClips( baseState.Instance, parts.Select( part => (part.State, part.TimeTicks) ).ToList() );
		foreach ( var (state, tick) in parts )
			ApplyVisibility( state, tick );
		foreach ( var (state, tick) in parts )
		{
			state.Translations.Apply( mergedLocalTransforms, tick );
			ApplyRoutePoses( state, tick, mergedLocalTransforms, combinedRotations );
		}

		var animatedMeshTransforms = ComposeModelMeshTransforms(
			mergedLocalTransforms,
			baseState.MeshParentIndices,
			baseState.InheritParentBasis,
			combinedRotations,
			parts.Any( part => part.State.Deformations?.HasPlacedRoot == true ) ? null : baseState.SourceMeshes );
		baseState.RseEffects?.UpdateAnchors( animatedMeshTransforms );

		UploadPose( baseState.Instance, baseState.Mesh, baseState.Surfaces, animatedMeshTransforms,
			surface => parts.Any( part => part.State.Deformations?.Affects( surface ) == true ),
			(surface, vertices) =>
			{
				var uvs = baseState.Surfaces[surface].Uvs;
				foreach ( var (state, tick) in parts )
				{
					state.Deformations?.Apply( surface, tick, animatedMeshTransforms, vertices );
					uvs = state.Deformations?.ApplyUvs( surface, tick, uvs ) ?? uvs;
				}
				return uvs;
			} );

		foreach ( var (state, timeTicks) in parts )
		{
			state.CurrentTimeTicks = timeTicks;
			state.CurrentFrame = (int)timeTicks;
			SampleTextures( state, state.CurrentFrame );
		}
	}

	private void SeekAnimationInternal( CompactTerrainAnimationState anim, float fraction )
	{
		if ( anim.ExternalPoseClock ? fraction == anim.LastSeekFraction
			: System.Math.Abs( fraction - anim.LastSeekFraction ) < 0.0001f )
			return;

		anim.LastSeekFraction = fraction;

		if ( anim.TransformPlayback != null )
		{
			float timeTicks = fraction * anim.TransformDurationTicks;
			RebuildTransformAnimatedMesh( anim, timeTicks );
			anim.CurrentTimeTicks = timeTicks;
			anim.CurrentFrame = (int)timeTicks;
		}
		else if ( anim.FrameWeights.Length > 0 )
		{
			int frameIndex = System.Math.Min( (int)( fraction * anim.FrameWeights.Length ), anim.FrameWeights.Length - 1 );
			float weight = anim.FrameWeights[frameIndex];
			if ( anim.UseBlendShape )
			{
				if ( anim.Instance.GetBlendShapeCount() > 0 )
					anim.Instance.SetBlendShapeValue( 0, weight );
			}
			else
			{
				RebuildAnimatedTerrainMesh( anim, weight );
			}

			anim.CurrentFrame = frameIndex;
		}

		SampleTextures( anim, anim.CurrentFrame );
		anim.MetadataNode.SetMeta( "dbg_anim_current_frame", anim.CurrentFrame );
	}

	private void SeekUnknownConstructAnimation( UnknownConstructAnimationState anim, float fraction )
	{
		fraction = System.Math.Clamp( fraction, 0f, 1f );
		if ( System.Math.Abs( fraction - anim.LastSeekFraction ) < 0.0001f )
			return;

		anim.LastSeekFraction = fraction;
		RebuildUnknownConstructAnimatedMesh( anim, fraction );
		anim.CurrentFrame = System.Math.Min( (int)( fraction * anim.FrameCount ), System.Math.Max( 0, anim.FrameCount - 1 ) );
		anim.MetadataNode.SetMeta( "dbg_anim_current_frame", anim.CurrentFrame );
	}

	private void RebuildAnimatedTerrainMesh( CompactTerrainAnimationState anim, float weight )
	{
		ForgetMeshUpload( anim.Mesh );
		anim.Mesh.ClearSurfaces();
		var animatedBySurface = anim.AnimatedSurfaces.ToDictionary( surface => surface.SurfaceIndex );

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
					var scaledTarget = target.BasePosition + ( ( target.TargetPosition - target.BasePosition ));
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
			vertices = (Vector3[])vertices.Clone();
			KeepGrounded( anim.Instance, surfaceIndex, vertices );

			anim.Mesh.AddSurfaceFromArrays( Mesh.PrimitiveType.Triangles,
				BuildSurfaceArrays(
					vertices,
					surface.Uvs,
					normals,
					surface.Indices,
					BuildTerrainVertexBrightnessColors( anim.Instance, vertices ) ) );
			anim.Instance.SetSurfaceOverrideMaterial( surfaceIndex, surface.Material );
		}
	}

	private void RebuildTransformAnimatedMesh( CompactTerrainAnimationState anim, float timeMs, TabletopLoop? loop = null )
	{
		// A material-only clip must preserve the pose left by the preceding movement.
		if ( anim.TextureOnly ) return;
		if ( anim.Channels is { Count: > 1 } channels )
		{
			RebuildCombinedTransformAnimatedMesh( channels
				.Select( state => ( state, state == anim ? timeMs : (float)System.Math.Max( 0, state.CurrentTimeTicks ) ) )
				.ToList() );
			return;
		}
		anim.MetadataNode.SetMeta( "dbg_anim_rebuild_time_ticks", timeMs );
		var activeRotations = BuildTransformRotationMap( anim.TransformPlayback!, timeMs, anim.SourceMeshTransforms.Length );
		var playbackLocalTransforms = BuildPlaybackLocalTransforms( anim );
		anim.Translations.Apply( playbackLocalTransforms, timeMs, loop );
		if ( loop != null )
		{
			float progress = ( timeMs - loop.Start ) / ( loop.End - loop.Start );
			for ( int i = 0; i < activeRotations.Length; i++ )
				if ( loop.Corrections[i] is {} correction && activeRotations[i] is {} rotation )
					activeRotations[i] = N.Quaternion.Slerp( correction, N.Quaternion.Identity, progress ) * rotation;
		}
		anim.Advisor?.Apply( playbackLocalTransforms, activeRotations, timeMs );
		ApplyRoutePoses( anim, timeMs, playbackLocalTransforms, activeRotations );
		StartClips( anim.Instance, new[] { (anim, timeMs) } );
		ApplyVisibility( anim, timeMs );
		// The park ground's idle clip only moves UVs. Keep the loaded pose: composing
		// it again loses the boundary hoarding placement (ApplyTerrainBoundaryMeshCorrections).
		var animatedMeshTransforms = _groundInstances.Contains( anim.Instance )
			? anim.SourceMeshTransforms
			: ComposeModelMeshTransforms(
				playbackLocalTransforms,
				anim.MeshParentIndices,
				anim.InheritParentBasis,
				activeRotations,
				anim.Deformations?.HasPlacedRoot == true ? null : anim.SourceMeshes );
		if ( loop is { Meshes.Count: > 0 } )
			animatedMeshTransforms = loop.Turn( animatedMeshTransforms, anim.SourceMeshes );
		anim.RseEffects?.UpdateAnchors( animatedMeshTransforms );

		UploadPose( anim.Instance, anim.Mesh, anim.Surfaces, animatedMeshTransforms,
			surface => anim.Deformations?.Affects( surface ) == true || HeldPose( anim )?.Deformations?.Affects( surface ) == true,
			(surface, vertices) =>
			{
				// What an earlier movement raised stays up where this one says nothing.
				if ( HeldPose( anim ) is {} held )
					held.Deformations?.Apply( surface, held.TransformDurationTicks, animatedMeshTransforms, vertices );
				anim.Deformations?.Apply( surface, timeMs, animatedMeshTransforms, vertices );
				return anim.Deformations?.ApplyUvs( surface, timeMs, anim.Surfaces[surface].Uvs ) ?? anim.Surfaces[surface].Uvs;
			} );
	}

	private static System.Numerics.Matrix4x4[] BuildPlaybackLocalTransforms( CompactTerrainAnimationState anim )
	{
		var merged = (System.Numerics.Matrix4x4[])anim.LocalMeshTransforms.Clone();
		if ( anim.InheritedPositions != null )
			foreach ( var (mesh, position) in anim.InheritedPositions )
				merged[mesh].Translation = position;
		if ( anim.TransformPlayback == null )
			return merged;

		foreach ( var track in anim.TransformPlayback.Tracks )
		{
			int meshIndex = track.TargetMeshIndex;
			if ( meshIndex < 0 || meshIndex >= merged.Length || meshIndex >= anim.PlaybackLocalMeshTransforms.Length )
				continue;

			merged[meshIndex] = anim.PlaybackLocalMeshTransforms[meshIndex];
		}

		return merged;
	}
}
