using Godot;
using System.Collections.Generic;

public partial class LevelLoader
{
	private Node3D? InstantiateTemplateClone( Node3D template, bool cloneAnimations )
	{
		var duplicate = template.Duplicate() as Node3D;
		if ( duplicate == null )
			return null;

		duplicate.ProcessMode = ProcessModeEnum.Inherit;
		if ( cloneAnimations )
			RebindDuplicatedRuntimeState( template, duplicate );
		return duplicate;
	}

	private void RebindDuplicatedRuntimeState( Node3D templateRoot, Node3D duplicateRoot )
	{
		// Redrawing an animated World queue frees the replaced models at frame end.
		// Remove their clips before traversing the shared animation lists for the next clone.
		PruneInvalidCatalogPreviewAnimationStates();
		var uniqueMeshInstances = new Dictionary<MeshInstance3D, MeshInstance3D>();
		var originalCompactStates = new List<CompactTerrainAnimationState>();
		foreach ( var state in _compactTerrainAnimations )
		{
			if ( state.MetadataNode == templateRoot || IsDescendantOf( state.MetadataNode, templateRoot ) || IsDescendantOf( state.Instance, templateRoot ) )
				originalCompactStates.Add( state );
		}
		var originalUnknownStates = new List<UnknownConstructAnimationState>();
		foreach ( var state in _unknownConstructAnimations )
		{
			if ( state.MetadataNode == templateRoot || IsDescendantOf( state.MetadataNode, templateRoot ) || IsDescendantOf( state.Instance, templateRoot ) )
				originalUnknownStates.Add( state );
		}

		foreach ( var originalState in originalCompactStates )
		{
			var mappedInstance = ResolveDuplicatedNode( templateRoot, duplicateRoot, originalState.Instance );
			var mappedMetadata = ResolveDuplicatedNode( templateRoot, duplicateRoot, originalState.MetadataNode );
			if ( mappedInstance == null || mappedMetadata == null )
				continue;

			mappedInstance = EnsureUniqueMeshInstance( uniqueMeshInstances, mappedInstance );
			var clonedSurfaces = CloneSurfaceBuffersForInstance( originalState.Surfaces, mappedInstance );
			var clonedState = new CompactTerrainAnimationState
			{
				AnimationFileName = originalState.AnimationFileName,
				Instance = mappedInstance,
				Mesh = mappedInstance.Mesh as ArrayMesh ?? originalState.Mesh,
				Surfaces = clonedSurfaces,
				AnimatedSurfaces = CloneAnimatedSurfaceStates( originalState.AnimatedSurfaces ),
				FrameWeights = originalState.FrameWeights,
				TransformPlayback = originalState.TransformPlayback,
				Deformations = originalState.Deformations,
				TextureOnly = originalState.TextureOnly,
				Textures = originalState.Textures,
				Translations = originalState.Translations,
				RouteTracks = originalState.RouteTracks,
				UnkeyedMeshes = originalState.UnkeyedMeshes,
				VisibilityTracks = originalState.VisibilityTracks,
				ClipHidden = originalState.ClipHidden,
				ClipTargets = originalState.ClipTargets,
				CameraPath = originalState.CameraPath,
				SourceMeshes = originalState.SourceMeshes,
				LocalMeshTransforms = originalState.LocalMeshTransforms,
				PlaybackLocalMeshTransforms = originalState.PlaybackLocalMeshTransforms,
				InheritParentBasis = originalState.InheritParentBasis,
				MeshParentIndices = originalState.MeshParentIndices,
				SourceMeshTransforms = originalState.SourceMeshTransforms,
				FrameDurationMs = originalState.FrameDurationMs,
				TransformDurationTicks = originalState.TransformDurationTicks,
				MetadataNode = mappedMetadata,
				DefaultIsPlaying = originalState.DefaultIsPlaying,
				DefaultShouldLoop = originalState.DefaultShouldLoop,
				UseBlendShape = originalState.UseBlendShape,
				IsRseControlled = originalState.IsRseControlled,
				IsPlaying = false,
				HasCompleted = originalState.HasCompleted,
				ShouldLoop = originalState.DefaultShouldLoop,
				ElapsedMs = 0,
				CurrentTimeTicks = originalState.CurrentTimeTicks,
				RebuildElapsedMs = 0,
				CurrentFrame = originalState.CurrentFrame,
				LastSeekFraction = originalState.LastSeekFraction,
				SeekRebuildElapsedMs = 0,
			};
			_compactTerrainAnimations.Add( clonedState );

			if ( clonedState.DefaultIsPlaying && EnableAnimations )
			{
				clonedState.IsPlaying = true;
				clonedState.HasCompleted = false;
				clonedState.ShouldLoop = clonedState.DefaultShouldLoop;
				clonedState.ElapsedMs = 0;
				clonedState.CurrentTimeTicks = 0;
				clonedState.CurrentFrame = 0;
				clonedState.LastSeekFraction = -1f;
				SeekAnimationInternal( clonedState, 0f );
			}
		}

		foreach ( var originalState in originalUnknownStates )
		{
			var mappedInstance = ResolveDuplicatedNode( templateRoot, duplicateRoot, originalState.Instance );
			var mappedMetadata = ResolveDuplicatedNode( templateRoot, duplicateRoot, originalState.MetadataNode );
			if ( mappedInstance == null || mappedMetadata == null )
				continue;

			mappedInstance = EnsureUniqueMeshInstance( uniqueMeshInstances, mappedInstance );
			_unknownConstructAnimations.Add( new UnknownConstructAnimationState
			{
				AnimationFileName = originalState.AnimationFileName,
				Instance = mappedInstance,
				Mesh = mappedInstance.Mesh as ArrayMesh ?? originalState.Mesh,
				Surfaces = CloneSurfaceBuffersForInstance( originalState.Surfaces, mappedInstance ),
				SourceMeshes = originalState.SourceMeshes,
				LocalMeshTransforms = originalState.LocalMeshTransforms,
				InheritParentBasis = originalState.InheritParentBasis,
				MeshParentIndices = originalState.MeshParentIndices,
				AnimatedMeshIndices = originalState.AnimatedMeshIndices,
				RawPositionKeyframesByMeshIndex = originalState.RawPositionKeyframesByMeshIndex,
				BuildStepTicksByMeshIndex = originalState.BuildStepTicksByMeshIndex,
				TimingByMeshIndex = originalState.TimingByMeshIndex,
				TotalTimingTicks = originalState.TotalTimingTicks,
				FrameDurationMs = originalState.FrameDurationMs,
				FrameCount = originalState.FrameCount,
				RiseDistance = originalState.RiseDistance,
				MetadataNode = mappedMetadata,
				ElapsedMs = 0,
				CurrentFrame = originalState.CurrentFrame,
				IsPlaying = false,
				HasCompleted = originalState.HasCompleted,
				ShouldLoop = false,
				LastSeekFraction = originalState.LastSeekFraction,
				DebugAdvanceLogCount = 0,
			} );
		}

		foreach ( var originalAnimator in EnumerateDescendants<TextureSwapAnimator>( templateRoot ) )
		{
			var mappedAnimator = ResolveDuplicatedNode( templateRoot, duplicateRoot, originalAnimator );
			if ( mappedAnimator == null )
				continue;

			var mappedTarget = originalAnimator.Target != null
				? ResolveDuplicatedNode( templateRoot, duplicateRoot, originalAnimator.Target )
				: null;
			if ( mappedTarget != null )
				mappedTarget = EnsureUniqueMeshInstance( uniqueMeshInstances, mappedTarget );

			mappedAnimator.Target = mappedTarget;
			mappedAnimator.PlaybackSpeedMultiplier = AnimationSpeedMultiplier;
			mappedAnimator.IsPlaying = AnimatingTextures;
			if ( mappedAnimator.HasMeta( "dbg_anim_current_frame" ) )
				mappedAnimator.SetMeta( "dbg_anim_current_frame", 0 );
		}

		foreach ( var originalAnimator in EnumerateDescendants<HmpAnimator>( templateRoot ) )
		{
			var mappedAnimator = ResolveDuplicatedNode( templateRoot, duplicateRoot, originalAnimator );
			if ( mappedAnimator == null )
				continue;

			var originalBindings = new List<(Node MetadataNode, int PartIndex)>( originalAnimator.PartBindings );
			mappedAnimator.AnimationsEnabled = EnableAnimations;
			mappedAnimator.PlaybackSpeedMultiplier = AnimationSpeedMultiplier;
			mappedAnimator.PartBindings.Clear();
			foreach ( var (metadataNode, partIndex) in originalBindings )
			{
				var mappedMetadata = ResolveDuplicatedNode( templateRoot, duplicateRoot, metadataNode );
				if ( mappedMetadata != null )
					mappedAnimator.PartBindings.Add( (mappedMetadata, partIndex) );
			}
		}
	}

	private static AnimatedSurfaceState[] CloneAnimatedSurfaceStates( AnimatedSurfaceState[] source )
	{
		var cloned = new AnimatedSurfaceState[source.Length];
		for ( int i = 0; i < source.Length; i++ )
		{
			cloned[i] = new AnimatedSurfaceState
			{
				SurfaceIndex = source[i].SurfaceIndex,
				Targets = source[i].Targets,
				WorkingVertices = (Vector3[])source[i].WorkingVertices.Clone(),
			};
		}

		return cloned;
	}

	private static SurfaceAnimationBuffer[] CloneSurfaceBuffersForInstance( SurfaceAnimationBuffer[] source, MeshInstance3D instance )
	{
		var cloned = new SurfaceAnimationBuffer[source.Length];
		for ( int i = 0; i < source.Length; i++ )
		{
			var material = instance.GetSurfaceOverrideMaterial( i ) as ShaderMaterial ?? source[i].Material;
			cloned[i] = new SurfaceAnimationBuffer
			{
				BaseVertices = source[i].BaseVertices,
				BaseLocalVertices = source[i].BaseLocalVertices,
				SourceMeshIndices = source[i].SourceMeshIndices,
				Uvs = source[i].Uvs,
				Indices = source[i].Indices,
				BaseNormals = source[i].BaseNormals,
				Material = material,
			};
		}

		return cloned;
	}

	private static T? ResolveDuplicatedNode<T>( Node templateRoot, Node duplicateRoot, T originalNode )
		where T : Node
	{
		if ( originalNode == templateRoot )
			return duplicateRoot as T;

		var childIndices = new List<int>();
		Node? current = originalNode;
		while ( current != null && current != templateRoot )
		{
			var parent = current.GetParent();
			if ( parent == null )
				return null;

			childIndices.Add( current.GetIndex() );
			current = parent;
		}

		if ( current != templateRoot )
			return null;

		Node resolved = duplicateRoot;
		for ( int i = childIndices.Count - 1; i >= 0; i-- )
		{
			int childIndex = childIndices[i];
			if ( childIndex < 0 || childIndex >= resolved.GetChildCount() )
				return null;
			resolved = resolved.GetChild( childIndex );
		}

		return resolved as T;
	}

	private static MeshInstance3D EnsureUniqueMeshInstance(
		IDictionary<MeshInstance3D, MeshInstance3D> cache,
		MeshInstance3D instance )
	{
		if ( cache.TryGetValue( instance, out var cached ) )
			return cached;

		if ( instance.Mesh != null )
			instance.Mesh = instance.Mesh.Duplicate() as Mesh ?? instance.Mesh;

		int surfaceCount = instance.Mesh?.GetSurfaceCount() ?? 0;
		for ( int surfaceIndex = 0; surfaceIndex < surfaceCount; surfaceIndex++ )
		{
			if ( instance.GetSurfaceOverrideMaterial( surfaceIndex ) is not Material material )
				continue;

			instance.SetSurfaceOverrideMaterial( surfaceIndex, material.Duplicate() as Material ?? material );
		}

		cache[instance] = instance;
		return instance;
	}
}
