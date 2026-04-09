using Godot;
using System.Collections.Generic;
using System.Linq;

public partial class LevelLoader
{
	private const double RebuildIntervalMs = 1000.0 / 30.0;
	private string _deferredMusicLevel = "";
	private bool _musicLoaded = false;

	public override void _Process( double delta )
	{
		// Load music on first frame after Level Load completes
		if ( !string.IsNullOrEmpty( _deferredMusicLevel ) && !_musicLoaded )
		{
			_musicLoaded = true;
			var levelName = _deferredMusicLevel;
			_deferredMusicLevel = "";

			var musicPlayer = new MusicPlayer();
			AddChild( musicPlayer );
			musicPlayer.LoadLevelMusic( levelName );
			GD.Print( $"[LevelLoader] Music initialized for {levelName}" );
		}

		SyncTextureAnimationToggle();
		AdvanceCompactTerrainAnimations( delta );
	}

	private void SyncTextureAnimationToggle()
	{
		if ( _lastAnimatingTextures == AnimatingTextures )
			return;

		_lastAnimatingTextures = AnimatingTextures;
		foreach ( var textureAnimator in EnumerateDescendants<TextureSwapAnimator>( this ) )
			textureAnimator.IsPlaying = AnimatingTextures;
	}

	private void AdvanceCompactTerrainAnimations( double delta )
	{
		if ( !EnableAnimations )
			return;

		if ( _compactTerrainAnimations.Count == 0 )
			return;

		_compactTerrainAnimations.RemoveAll( anim => !GodotObject.IsInstanceValid( anim.Instance ) );

		foreach ( var anim in _compactTerrainAnimations )
		{
			if ( anim.HasCompleted || !anim.IsPlaying )
				continue;

			anim.ElapsedMs += delta * 1000.0;
			anim.RebuildElapsedMs += delta * 1000.0;
			bool shouldRebuild = anim.RebuildElapsedMs >= RebuildIntervalMs;

			int frame0;
			if ( anim.TransformPlayback != null )
			{
				frame0 = AdvanceTransformAnimationFrame( anim, shouldRebuild );
			}
			else
			{
				frame0 = AdvanceMorphAnimationFrame( anim );
			}

			if ( frame0 != anim.CurrentFrame )
			{
				anim.CurrentFrame = frame0;
				anim.MetadataNode.SetMeta( "dbg_anim_current_frame", frame0 );
			}
		}
	}

	private int AdvanceTransformAnimationFrame( CompactTerrainAnimationState anim, bool shouldRebuild )
	{
		double tickRate = System.Math.Max( 0.1, AnimationTickMs );
		double clipLen = System.Math.Max( 1, anim.TransformDurationTicks );
		double rawTicks = anim.ElapsedMs / tickRate;
		double clipTicks;

		if ( rawTicks >= clipLen )
		{
			if ( anim.ShouldLoop )
			{
				anim.ElapsedMs = 0;
				clipTicks = 0;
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

		int frame0 = System.Math.Min( (int)System.Math.Floor( framePos ), lastFrame );
		if ( frame0 >= lastFrame )
		{
			if ( anim.ShouldLoop )
			{
				anim.ElapsedMs = 0;
				framePos = 0;
				frame0 = 0;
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
	{
		fraction = System.Math.Clamp( fraction, 0f, 1f );
		foreach ( var anim in _compactTerrainAnimations )
		{
			if ( anim.MetadataNode != metadataNode )
				continue;

			SeekAnimationInternal( anim, fraction );
			return;
		}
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
				BuildSurfaceArrays( vertices, surface.Uvs, normals, surface.Indices ) );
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
				BuildSurfaceArrays( vertices, surface.Uvs, normals, surface.Indices ) );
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
