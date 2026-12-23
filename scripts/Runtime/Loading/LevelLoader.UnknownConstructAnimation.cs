using Godot;
using System.Collections.Generic;
using System.Linq;

public partial class LevelLoader
{
	private const float UnknownConstructRiseDistance = 6.0f;
	private const float UnknownConstructMinScale = 0.15f;
	private const float UnknownConstructMeshStagger = 0.18f;

	private bool TryBindUnknownConstructAnimation(
		SpawnedModelInfo spawned,
		string fileName,
		OpenTP.ModelFile.UnknownAnimationTiming timing,
		OpenTP.ModelFile.UnknownConstructAnimationData? parsedConstruct,
		string? baseStem )
	{
		var rawPositionKeyframesByMeshIndex = new Dictionary<int, System.Numerics.Vector3[]>();
		var buildStepTicksByMeshIndex = new Dictionary<int, int[]>();
		var timingByMeshIndex = new Dictionary<int, (int StartTimeMs, int EndTimeMs)>();
		if ( parsedConstruct != null )
		{
			foreach ( var track in parsedConstruct.Tracks )
			{
				if ( track.TargetMeshIndex < 0 || track.TargetMeshIndex >= spawned.SourceMeshes.Length )
					continue;
				timingByMeshIndex[track.TargetMeshIndex] = (track.StartTimeMs, track.EndTimeMs);
				if ( track.BuildStepTicks != null && track.BuildStepTicks.Length > 1 )
					buildStepTicksByMeshIndex[track.TargetMeshIndex] = track.BuildStepTicks;
				if ( track.RawPositionKeyframes == null || track.RawPositionKeyframes.Length == 0 )
					continue;
				rawPositionKeyframesByMeshIndex[track.TargetMeshIndex] = track.RawPositionKeyframes;
			}
		}

		int totalTimingTicks = timingByMeshIndex.Count > 0
			? timingByMeshIndex.Values.Max( entry => System.Math.Max( entry.StartTimeMs, entry.EndTimeMs ) )
			: System.Math.Max( 1, timing.FrameCount );

		var animatedMeshIndices = spawned.SourceMeshes
			.Select( (mesh, index) => new { mesh, index } )
			.Where( entry => entry.index > 0 || entry.mesh.ParentIndex >= 0 )
			.Select( entry => entry.index )
			.ToArray();
		if ( animatedMeshIndices.Length == 0 )
			return false;

		var metadataNode = new Node
		{
			Name = $"{System.IO.Path.GetFileNameWithoutExtension( fileName )}_construct_fallback"
		};
		metadataNode.SetMeta( "dbg_anim_file", fileName );
		metadataNode.SetMeta( "dbg_anim_kind", "construct-fallback" );
		metadataNode.SetMeta( "dbg_anim_frames", timing.FrameCount );
		metadataNode.SetMeta( "dbg_anim_frame_ms", timing.FrameDurationMs );
		metadataNode.SetMeta( "dbg_anim_current_frame", timing.FrameCount > 0 ? timing.FrameCount - 1 : 0 );
		metadataNode.SetMeta( "dbg_anim_status", "bound" );
		metadataNode.SetMeta( "dbg_anim_base_stem", baseStem ?? "" );
		metadataNode.SetMeta( "dbg_anim_mesh_summary", string.Join( ", ", animatedMeshIndices.Select( meshIndex => spawned.SourceMeshNames[meshIndex] ) ) );
		spawned.Instance.AddChild( metadataNode );

		var state = new UnknownConstructAnimationState
		{
			AnimationFileName = fileName,
			Instance = spawned.Instance,
			Mesh = spawned.Mesh,
			Surfaces = spawned.Surfaces,
			SourceMeshes = spawned.SourceMeshes,
			LocalMeshTransforms = spawned.LocalMeshTransforms,
			InheritParentBasis = spawned.InheritParentBasis,
			MeshParentIndices = spawned.MeshParentIndices,
			AnimatedMeshIndices = animatedMeshIndices,
			RawPositionKeyframesByMeshIndex = rawPositionKeyframesByMeshIndex,
			BuildStepTicksByMeshIndex = buildStepTicksByMeshIndex,
			TimingByMeshIndex = timingByMeshIndex,
			TotalTimingTicks = System.Math.Max( 1, totalTimingTicks ),
			FrameDurationMs = System.Math.Max( 1, timing.FrameDurationMs ),
			FrameCount = System.Math.Max( 1, timing.FrameCount ),
			RiseDistance = UnknownConstructRiseDistance,
			MetadataNode = metadataNode,
			IsPlaying = false,
			HasCompleted = true,
			ShouldLoop = false,
			CurrentFrame = System.Math.Max( 0, timing.FrameCount - 1 ),
		};

		_unknownConstructAnimations.Add( state );
		GD.Print(
			$"[LevelLoader] bound construct fallback '{fileName}' on '{spawned.Instance.Name}': " +
			$"animatedMeshes={string.Join( ",", animatedMeshIndices )} " +
			$"rawTracks={rawPositionKeyframesByMeshIndex.Count} " +
			$"stepTracks={buildStepTicksByMeshIndex.Count} " +
			$"totalTicks={state.TotalTimingTicks} frames={state.FrameCount} frameMs={state.FrameDurationMs}" );
		foreach ( var meshIndex in animatedMeshIndices )
		{
			string meshName = meshIndex >= 0 && meshIndex < spawned.SourceMeshNames.Length
				? spawned.SourceMeshNames[meshIndex]
				: meshIndex.ToString();
			int rawCount = rawPositionKeyframesByMeshIndex.TryGetValue( meshIndex, out var rawPositions ) ? rawPositions.Length : 0;
			int stepCount = buildStepTicksByMeshIndex.TryGetValue( meshIndex, out var stepTicks ) ? stepTicks.Length : 0;
			if ( timingByMeshIndex.TryGetValue( meshIndex, out var meshTiming ) )
			{
				GD.Print(
					$"[LevelLoader]   construct mesh={meshIndex} '{meshName}' " +
					$"timing=[{meshTiming.StartTimeMs}..{meshTiming.EndTimeMs}] rawKeys={rawCount} steps={stepCount}" );
			}
			else
			{
				GD.Print(
					$"[LevelLoader]   construct mesh={meshIndex} '{meshName}' " +
					$"timing=[n/a] rawKeys={rawCount} steps={stepCount}" );
			}
		}
		RebuildUnknownConstructAnimatedMesh( state, 1.0f );
		return true;
	}

	private void RebuildUnknownConstructAnimatedMesh( UnknownConstructAnimationState anim, float fraction )
	{
		fraction = Mathf.Clamp( fraction, 0f, 1f );
		ForgetMeshUpload( anim.Mesh );
		anim.Mesh.ClearSurfaces();

		var localTransforms = (System.Numerics.Matrix4x4[])anim.LocalMeshTransforms.Clone();
		for ( int animatedIndex = 0; animatedIndex < anim.AnimatedMeshIndices.Length; animatedIndex++ )
		{
			int meshIndex = anim.AnimatedMeshIndices[animatedIndex];
			float localFraction = ResolveUnknownConstructMeshFraction( anim, meshIndex, animatedIndex, fraction );
			float eased = 1f - Mathf.Pow( 1f - localFraction, 3f );

			var transform = localTransforms[meshIndex];
			if ( anim.RawPositionKeyframesByMeshIndex.TryGetValue( meshIndex, out var rawPositions ) && rawPositions.Length > 0 )
			{
				var sampledPosition = SampleUnknownConstructPosition( rawPositions, localFraction );
				transform.M41 = sampledPosition.X;
				transform.M42 = sampledPosition.Y;
				transform.M43 = sampledPosition.Z;
			}
			else
			{
				transform.M42 -= anim.RiseDistance * ( 1f - eased );
			}
			localTransforms[meshIndex] = transform;
		}

		var animatedMeshTransforms = ComposeModelMeshTransforms(
			localTransforms,
			anim.MeshParentIndices,
			anim.InheritParentBasis,
			meshes: anim.SourceMeshes );

		for ( int surfaceIndex = 0; surfaceIndex < anim.Surfaces.Length; surfaceIndex++ )
		{
			var surface = anim.Surfaces[surfaceIndex];
			var vertices = new Vector3[surface.BaseVertices.Length];

			for ( int i = 0; i < vertices.Length; i++ )
			{
				int meshIndex = surface.SourceMeshIndices[i];
				if ( meshIndex >= 0 && meshIndex < animatedMeshTransforms.Length )
					vertices[i] = TransformModelPoint( surface.BaseLocalVertices[i], animatedMeshTransforms[meshIndex] );
				else
					vertices[i] = surface.BaseVertices[i];
			}

			KeepGrounded( anim.Instance, surfaceIndex, vertices );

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

	private static System.Numerics.Vector3 SampleUnknownConstructPosition( System.Numerics.Vector3[] keyframes, float fraction )
	{
		if ( keyframes.Length == 1 )
			return keyframes[0];

		float framePos = Mathf.Clamp( fraction, 0f, 1f ) * ( keyframes.Length - 1 );
		int frame0 = Mathf.Clamp( (int)System.MathF.Floor( framePos ), 0, keyframes.Length - 1 );
		int frame1 = Mathf.Clamp( frame0 + 1, 0, keyframes.Length - 1 );
		float blend = framePos - frame0;
		return System.Numerics.Vector3.Lerp( keyframes[frame0], keyframes[frame1], blend );
	}

	private static float ResolveUnknownConstructMeshFraction(
		UnknownConstructAnimationState anim,
		int meshIndex,
		int animatedIndex,
		float fraction )
	{
		float localFraction;
		if ( anim.TimingByMeshIndex.TryGetValue( meshIndex, out var timing ) && timing.EndTimeMs > timing.StartTimeMs )
		{
			float totalUnits = System.Math.Max( 1f, anim.TotalTimingTicks );
			float startFraction = Mathf.Clamp( timing.StartTimeMs / totalUnits, 0f, 1f );
			float endFraction = Mathf.Clamp( timing.EndTimeMs / totalUnits, startFraction + 0.0001f, 1f );
			localFraction = Mathf.Clamp( ( fraction - startFraction ) / ( endFraction - startFraction ), 0f, 1f );
		}
		else
		{
			float startDelay = animatedIndex * UnknownConstructMeshStagger;
			localFraction = Mathf.Clamp( ( fraction - startDelay ) / Mathf.Max( 0.0001f, 1f - startDelay ), 0f, 1f );
		}

		if ( anim.BuildStepTicksByMeshIndex.TryGetValue( meshIndex, out var stepTicks ) && stepTicks.Length > 1 )
		{
			int finalTick = System.Math.Max( 1, stepTicks[^1] );
			float currentTick = localFraction * finalTick;
			int reached = 0;
			while ( reached < stepTicks.Length && currentTick >= stepTicks[reached] )
				reached++;

			if ( reached <= 0 )
				return 0f;
			return ( reached - 1 ) / (float)( stepTicks.Length - 1 );
		}

		return localFraction;
	}
}
