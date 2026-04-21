using Godot;
using System.Collections.Generic;
using System.Linq;

public partial class LevelLoader
{
	public override void _Process( double delta )
	{
		_animationModule.Process( delta );
		_clockModule.Advance( delta );
	}

	private int AdvanceTransformAnimationFrame( CompactTerrainAnimationState anim, bool shouldRebuild )
	{
		double tickRate = System.Math.Max( 0.1, AnimationTickMs );
		double clipLen = System.Math.Max( 1, anim.TransformDurationTicks );
		double rawTicks = anim.ElapsedMs / tickRate;
		double clipDurationMs = clipLen * tickRate;
		double clipTicks;

		if ( rawTicks >= clipLen )
		{
			if ( anim.ShouldLoop )
			{
				anim.ElapsedMs %= clipDurationMs;
				clipTicks = anim.ElapsedMs / tickRate;
			}
			else
			{
				clipTicks = clipLen - 0.001;
				anim.HasCompleted = true;
				anim.IsPlaying = false;
			}
		}
		else
		{
			clipTicks = rawTicks;
		}

		int frame0 = (int)clipTicks;
		if ( shouldRebuild || frame0 != anim.CurrentFrame )
		{
			RebuildTransformAnimatedMesh( anim, (float)clipTicks );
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
			UpdateCompactAnimationDebugMarkers( anim, weight );
		}
		else
		{
			RebuildAnimatedTerrainMesh( anim, weight );
			anim.RebuildElapsedMs = 0;
		}

		return frame0;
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
		var mergedLocalTransforms = (System.Numerics.Matrix4x4[])baseState.LocalMeshTransforms.Clone();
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

		var animatedMeshTransforms = ComposeModelMeshTransforms(
			mergedLocalTransforms,
			baseState.MeshParentIndices,
			baseState.InheritParentBasis,
			combinedRotations,
			baseState.SourceMeshes );

		baseState.Mesh.ClearSurfaces();
		for ( int surfaceIndex = 0; surfaceIndex < baseState.Surfaces.Length; surfaceIndex++ )
		{
			var surface  = baseState.Surfaces[surfaceIndex];
			var vertices = new Vector3[surface.BaseVertices.Length];

			for ( int i = 0; i < vertices.Length; i++ )
			{
				int meshIndex = surface.SourceMeshIndices[i];
				vertices[i] = ( meshIndex >= 0 && meshIndex < animatedMeshTransforms.Length )
					? TransformModelPoint( surface.BaseLocalVertices[i], animatedMeshTransforms[meshIndex] )
					: surface.BaseVertices[i];
			}

			var normals = CalculateSurfaceNormals( vertices, surface.Indices );
			baseState.Mesh.AddSurfaceFromArrays( Mesh.PrimitiveType.Triangles,
				BuildSurfaceArrays(
					vertices,
					surface.Uvs,
					normals,
					surface.Indices,
					BuildTerrainVertexBrightnessColors( baseState.Instance, vertices ) ) );
			baseState.Instance.SetSurfaceOverrideMaterial( surfaceIndex, surface.Material );
		}

		foreach ( var (state, timeTicks) in parts )
			state.CurrentFrame = (int)timeTicks;
	}

	private void SeekAnimationInternal( CompactTerrainAnimationState anim, float fraction )
	{
		if ( System.Math.Abs( fraction - anim.LastSeekFraction ) < 0.0001f )
			return;

		anim.LastSeekFraction = fraction;

		if ( anim.TransformPlayback != null )
		{
			float timeTicks = fraction * anim.TransformDurationTicks;
			RebuildTransformAnimatedMesh( anim, timeTicks );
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
				BuildSurfaceArrays(
					vertices,
					surface.Uvs,
					normals,
					surface.Indices,
					BuildTerrainVertexBrightnessColors( anim.Instance, vertices ) ) );
			anim.Instance.SetSurfaceOverrideMaterial( surfaceIndex, surface.Material );
		}

		UpdateCompactAnimationDebugMarkers( anim, weight );
	}

	private void RebuildTransformAnimatedMesh( CompactTerrainAnimationState anim, float timeMs )
	{
		anim.Mesh.ClearSurfaces();
		var activeRotations = BuildTransformRotationMap( anim.TransformPlayback!, timeMs, anim.SourceMeshTransforms.Length );
		var playbackLocalTransforms = BuildPlaybackLocalTransforms( anim );
		var animatedMeshTransforms = ComposeModelMeshTransforms(
			playbackLocalTransforms,
			anim.MeshParentIndices,
			anim.InheritParentBasis,
			activeRotations,
			anim.SourceMeshes );

		for ( int surfaceIndex = 0; surfaceIndex < anim.Surfaces.Length; surfaceIndex++ )
		{
			var surface = anim.Surfaces[surfaceIndex];
			var vertices = new Vector3[surface.BaseVertices.Length];

			for ( int i = 0; i < vertices.Length; i++ )
			{
				int meshIndex = surface.SourceMeshIndices[i];
				if ( meshIndex >= 0 && meshIndex < animatedMeshTransforms.Length )
				{
					vertices[i] = TransformModelPoint( surface.BaseLocalVertices[i], animatedMeshTransforms[meshIndex] );
				}
				else
				{
					vertices[i] = surface.BaseVertices[i];
				}
			}

			var normals = CalculateSurfaceNormals( vertices, surface.Indices );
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

	private static System.Numerics.Matrix4x4[] BuildPlaybackLocalTransforms( CompactTerrainAnimationState anim )
	{
		var merged = (System.Numerics.Matrix4x4[])anim.LocalMeshTransforms.Clone();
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
				anim.DebugMarkers.Multimesh.SetInstanceTransform(
					markerIndex,
					new Transform3D( Basis.Identity, currentPosition + Vector3.Up * CompactAnimationDebugMarkerSize ) );
				markerIndex++;
			}
		}
	}
}
