using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace OpenTP;

public static class ModelTransformComposer
{
	public readonly record struct ScenePlacement(
		string Stem,
		IReadOnlyList<string> MeshNames,
		IReadOnlyList<Matrix4x4> MeshTransforms );

	/// <summary>
	/// Each mesh's authored local matrix, as the native hierarchy walker composes it
	/// (004dbfc0, 00499ab0). Only the footprint meshes are moved, never turned.
	/// </summary>
	public static Matrix4x4[] NormalizeLocalTransforms( IReadOnlyList<ModelFile.Mesh> meshes )
	{
		var local = new Matrix4x4[meshes.Count];
		for ( int i = 0; i < meshes.Count; i++ )
			local[i] = meshes[i].TransformMatrix;

		ApplyFootprintRecentering( meshes, local );
		return local;
	}

	private static void ApplyFootprintRecentering(
		IReadOnlyList<ModelFile.Mesh> meshes,
		Matrix4x4[] localTransforms )
	{
		if ( !TryGetFootprintRootRecentering( meshes, out int footprintRootIndex, out var recenterOffset ) )
			return;

		for ( int meshIndex = 0; meshIndex < meshes.Count && meshIndex < localTransforms.Length; meshIndex++ )
		{
			if ( !ShouldReceiveFootprintRecentering( meshes, meshIndex, footprintRootIndex ) )
				continue;

			localTransforms[meshIndex] = Matrix4x4.CreateTranslation( recenterOffset ) * localTransforms[meshIndex];
		}
	}

	/// <summary>How far normalization moves the footprint meshes from the origin they were authored at.</summary>
	public static System.Numerics.Vector3 FootprintRecentering( IReadOnlyList<ModelFile.Mesh> meshes )
		=> TryGetFootprintRootRecentering( meshes, out _, out var offset ) ? offset : default;

	public static Matrix4x4[] ComposeMeshTransforms(
		IReadOnlyList<Matrix4x4> localTransforms,
		IReadOnlyList<int> parentIndices,
		IReadOnlyList<bool>? inheritParentBasis = null,
		Quaternion?[]? localRotations = null,
		IReadOnlyList<ModelFile.Mesh>? meshes = null )
	{
		var worldTransforms = new Matrix4x4[localTransforms.Count];
		var resolveState = new byte[localTransforms.Count];
		_ = inheritParentBasis; // Retained for call-site compatibility; native parent links define transform inheritance.

		void ResolveMeshTransform( int meshIndex )
		{
			if ( resolveState[meshIndex] == 2 )
				return;
			if ( resolveState[meshIndex] == 1 )
				throw new InvalidOperationException( $"Model mesh hierarchy contains a parent cycle at mesh {meshIndex}." );

			resolveState[meshIndex] = 1;
			var localTransform = localTransforms[meshIndex];
			if ( localRotations != null && meshIndex < localRotations.Length && localRotations[meshIndex].HasValue )
				localTransform = Matrix4x4.CreateFromQuaternion( localRotations[meshIndex]!.Value ) * localTransform;

			int parentIndex = meshIndex < parentIndices.Count ? parentIndices[meshIndex] : -1;
			bool hasParent = parentIndex >= 0 && parentIndex < localTransforms.Count && parentIndex != meshIndex;
			if ( hasParent )
			{
				ResolveMeshTransform( parentIndex );
				worldTransforms[meshIndex] = localTransform * worldTransforms[parentIndex];
			}
			else
				worldTransforms[meshIndex] = localTransform;

			resolveState[meshIndex] = 2;
		}

		for ( int meshIndex = 0; meshIndex < localTransforms.Count; meshIndex++ )
			ResolveMeshTransform( meshIndex );

		if ( meshes != null )
			ApplyDetachedMicroRootAnchoring( meshes, parentIndices, worldTransforms );

		return worldTransforms;
	}

	public static bool[] ComputeParentBasisInheritance( IReadOnlyList<ModelFile.Mesh> meshes )
	{
		var flags = new bool[meshes.Count];
		for ( int meshIndex = 0; meshIndex < meshes.Count; meshIndex++ )
		{
			int parentIndex = meshes[meshIndex].ParentIndex;
			flags[meshIndex] = parentIndex >= 0 && parentIndex < meshes.Count && parentIndex != meshIndex;
		}
		return flags;
	}

	public static string[] GetMeshNames( IReadOnlyList<ModelFile.Mesh> meshes )
		=> meshes.Select( mesh => (mesh.Name ?? string.Empty).TrimEnd( '\0' ) ).ToArray();

	public static bool TryFindSupplementalAnchor(
		IEnumerable<ScenePlacement> placements,
		string supplementalStem,
		out Matrix4x4 anchorTransform,
		out string anchorModelName,
		out string anchorMeshName )
	{
		anchorTransform = Matrix4x4.Identity;
		anchorModelName = string.Empty;
		anchorMeshName = string.Empty;
		int bestScore = int.MaxValue;
		string normalizedStem = NormalizeIdentifier( supplementalStem );

		foreach ( var placement in placements )
		{
			if ( placement.Stem.Equals( supplementalStem, StringComparison.OrdinalIgnoreCase ) )
				continue;

			for ( int meshIndex = 0; meshIndex < placement.MeshNames.Count && meshIndex < placement.MeshTransforms.Count; meshIndex++ )
			{
				var meshName = placement.MeshNames[meshIndex];
				if ( string.IsNullOrWhiteSpace( meshName ) )
					continue;

				int score = GetSupplementalAnchorScore( NormalizeIdentifier( meshName ), normalizedStem );
				if ( score >= bestScore )
					continue;

				bestScore = score;
				anchorTransform = placement.MeshTransforms[meshIndex];
				anchorModelName = placement.Stem;
				anchorMeshName = meshName;
			}
		}

		return bestScore != int.MaxValue;
	}

	public static bool TryResolveSupplementalPlacement(
		IEnumerable<ScenePlacement> placements,
		string supplementalStem,
		IReadOnlyList<string> supplementalMeshNames,
		IReadOnlyList<Matrix4x4> supplementalMeshTransforms,
		IReadOnlyList<int> supplementalParentIndices,
		out Matrix4x4 instanceTransform,
		out string anchorModelName,
		out string anchorMeshName,
		out string attachmentMeshName )
	{
		instanceTransform = Matrix4x4.Identity;
		attachmentMeshName = string.Empty;

		if ( !TryFindSupplementalAnchor( placements, supplementalStem, out var anchorTransform, out anchorModelName, out anchorMeshName ) )
			return false;

		var attachmentTransform = GetSupplementalAttachmentTransform(
			supplementalStem,
			supplementalMeshNames,
			supplementalMeshTransforms,
			supplementalParentIndices,
			out attachmentMeshName );
		if ( !Matrix4x4.Invert( attachmentTransform, out var inverseAttachmentTransform ) )
			inverseAttachmentTransform = Matrix4x4.Identity;

		instanceTransform = inverseAttachmentTransform * anchorTransform;
		return true;
	}

	private static string NormalizeIdentifier( string value )
		=> value.Replace( "_", string.Empty ).Replace( "-", string.Empty );

	private static int GetSupplementalAnchorScore( string meshName, string supplementalStem )
	{
		if ( meshName.Equals( supplementalStem, StringComparison.OrdinalIgnoreCase ) )
			return 0;
		if ( meshName.StartsWith( supplementalStem, StringComparison.OrdinalIgnoreCase ) )
			return meshName.Length - supplementalStem.Length + 10;
		if ( meshName.Contains( supplementalStem, StringComparison.OrdinalIgnoreCase ) )
			return meshName.Length - supplementalStem.Length + 100;
		return int.MaxValue;
	}

	private static bool TryGetFootprintRootRecentering(
		IReadOnlyList<ModelFile.Mesh> meshes,
		out int footprintRootIndex,
		out System.Numerics.Vector3 recenterOffset )
	{
		footprintRootIndex = -1;
		recenterOffset = default;
		const float Epsilon = 0.001f;
		const float FootprintTolerance = 0.05f;

		for ( int meshIndex = 0; meshIndex < meshes.Count; meshIndex++ )
		{
			var mesh = meshes[meshIndex];
			if ( mesh.ParentIndex >= 0 || mesh.Vertices == null || mesh.Vertices.Length == 0 )
				continue;
			if ( !LooksLikeFootprintBaseRoot( mesh ) )
				continue;

			var bounds = GetMeshBounds( mesh );
			float spanX = bounds.MaxX - bounds.MinX;
			float spanZ = bounds.MaxZ - bounds.MinZ;
			float maxHeightVariance = MathF.Max( FootprintTolerance, MathF.Min( 4f, MathF.Max( spanX, spanZ ) * 0.08f ) );
			bool flatBase = Math.Abs( bounds.MaxY - bounds.MinY ) <= maxHeightVariance;
			// A local footprint must actually touch the origin on both axes.
			// A distant world-space rectangle is also in a single quadrant.
			float cornerTolerance = CornerTolerance( spanX, spanZ, FootprintTolerance );
			bool cornerAnchored = IsSingleQuadrantFootprint( bounds, FootprintTolerance )
				&& MathF.Min( MathF.Abs( bounds.MinX ), MathF.Abs( bounds.MaxX ) ) <= cornerTolerance
				&& MathF.Min( MathF.Abs( bounds.MinZ ), MathF.Abs( bounds.MaxZ ) ) <= cornerTolerance;
			bool namedGroundOrFloor = IsNamedGroundOrFloorRoot( mesh );
			if ( !cornerAnchored || ( !flatBase && !namedGroundOrFloor ) )
				continue;

			bool hasCenteredSiblingRoot = false;
			for ( int otherIndex = 0; otherIndex < meshes.Count; otherIndex++ )
			{
				if ( otherIndex == meshIndex )
					continue;

				var other = meshes[otherIndex];
				if ( other.ParentIndex >= 0 || other.Vertices == null || other.Vertices.Length == 0 )
					continue;

				var otherBounds = GetMeshBounds( other );
				bool crossesOriginX = otherBounds.MinX < -Epsilon && otherBounds.MaxX > Epsilon;
				bool crossesOriginZ = otherBounds.MinZ < -Epsilon && otherBounds.MaxZ > Epsilon;
				if ( crossesOriginX || crossesOriginZ )
				{
					hasCenteredSiblingRoot = true;
					break;
				}
			}

			bool hasCenteredDescendantBody = HasCenteredDescendantBody( meshes, meshIndex );

			if ( !hasCenteredSiblingRoot && !hasCenteredDescendantBody )
				continue;

			footprintRootIndex = meshIndex;
				recenterOffset = new System.Numerics.Vector3(
				-( bounds.MinX + bounds.MaxX ) * 0.5f,
				0f,
				-( bounds.MinZ + bounds.MaxZ ) * 0.5f );
				return System.Numerics.Vector3.Dot( recenterOffset, recenterOffset ) > ( Epsilon * Epsilon );
		}

		return false;
	}

	private static bool HasCenteredDescendantBody( IReadOnlyList<ModelFile.Mesh> meshes, int rootIndex )
	{
		const float Epsilon = 0.001f;

		for ( int meshIndex = 0; meshIndex < meshes.Count; meshIndex++ )
		{
			if ( meshIndex == rootIndex || !IsDescendantOf( meshes, meshIndex, rootIndex ) )
				continue;

			var mesh = meshes[meshIndex];
			if ( mesh.Vertices == null || mesh.Vertices.Length == 0 )
				continue;

			var bounds = GetMeshBounds( mesh );
			bool crossesOriginX = bounds.MinX < -Epsilon && bounds.MaxX > Epsilon;
			bool crossesOriginZ = bounds.MinZ < -Epsilon && bounds.MaxZ > Epsilon;
			if ( !crossesOriginX && !crossesOriginZ )
				continue;

			float spanX = bounds.MaxX - bounds.MinX;
			float spanY = bounds.MaxY - bounds.MinY;
			float spanZ = bounds.MaxZ - bounds.MinZ;
			if ( MathF.Max( spanX, MathF.Max( spanY, spanZ ) ) <= 4f )
				continue;

			return true;
		}

		return false;
	}

	private static bool IsDescendantOf( IReadOnlyList<ModelFile.Mesh> meshes, int meshIndex, int ancestorIndex )
	{
		int current = meshIndex;
		while ( current >= 0 && current < meshes.Count )
		{
			int parentIndex = meshes[current].ParentIndex;
			if ( parentIndex == ancestorIndex )
				return true;
			current = parentIndex;
		}

		return false;
	}

	private static Matrix4x4 GetSupplementalAttachmentTransform(
		string supplementalStem,
		IReadOnlyList<string> supplementalMeshNames,
		IReadOnlyList<Matrix4x4> supplementalMeshTransforms,
		IReadOnlyList<int> supplementalParentIndices,
		out string attachmentMeshName )
	{
		attachmentMeshName = string.Empty;
		string normalizedStem = NormalizeIdentifier( supplementalStem );
		int bestIndex = -1;
		int bestScore = int.MaxValue;

		for ( int meshIndex = 0; meshIndex < supplementalMeshTransforms.Count; meshIndex++ )
		{
			int parentIndex = meshIndex < supplementalParentIndices.Count ? supplementalParentIndices[meshIndex] : -1;
			if ( parentIndex >= 0 )
				continue;

			string meshName = meshIndex < supplementalMeshNames.Count ? supplementalMeshNames[meshIndex] : string.Empty;
			int score = GetSupplementalAttachmentScore( NormalizeIdentifier( meshName ), normalizedStem );
			if ( score >= bestScore )
				continue;

			bestScore = score;
			bestIndex = meshIndex;
		}

		if ( bestIndex < 0 && supplementalMeshTransforms.Count > 0 )
		{
			bestIndex = 0;
		}

		if ( bestIndex >= 0 && bestIndex < supplementalMeshTransforms.Count )
		{
			attachmentMeshName = bestIndex < supplementalMeshNames.Count ? supplementalMeshNames[bestIndex] : string.Empty;
			return supplementalMeshTransforms[bestIndex];
		}

		return Matrix4x4.Identity;
	}

	private static int GetSupplementalAttachmentScore( string meshName, string supplementalStem )
	{
		int nameScore = GetSupplementalAnchorScore( meshName, supplementalStem );
		if ( nameScore != int.MaxValue )
			return nameScore;
		if ( string.IsNullOrWhiteSpace( meshName ) )
			return 9000;
		return 5000 + meshName.Length;
	}

	private static bool LooksLikeFlatFloorSurface( ModelFile.Mesh mesh )
	{
		var bounds = GetMeshBounds( mesh );
		float spanX = bounds.MaxX - bounds.MinX;
		float spanY = bounds.MaxY - bounds.MinY;
		float spanZ = bounds.MaxZ - bounds.MinZ;
		float horizontal = MathF.Max( spanX, spanZ );
		return horizontal > 4f && spanY <= MathF.Max( 1f, horizontal * 0.18f );
	}

	private static bool LooksLikeFootprintBaseRoot( ModelFile.Mesh mesh )
	{
		var name = mesh.Name ?? string.Empty;
		return name.Contains( "base", StringComparison.OrdinalIgnoreCase ) ||
			   name.Contains( "floor", StringComparison.OrdinalIgnoreCase ) ||
			   name.Contains( "ground", StringComparison.OrdinalIgnoreCase );
	}

	private static bool IsNamedGroundOrFloorRoot( ModelFile.Mesh mesh )
	{
		var name = mesh.Name ?? string.Empty;
		return name.Contains( "floor", StringComparison.OrdinalIgnoreCase ) ||
			   name.Contains( "ground", StringComparison.OrdinalIgnoreCase );
	}

	private static float CornerTolerance( float spanX, float spanZ, float tolerance )
		=> MathF.Max( tolerance, MathF.Min( 1f, MathF.Max( spanX, spanZ ) * 0.03f ) );

	private static bool IsSingleQuadrantFootprint(
		(float MinX, float MaxX, float MinY, float MaxY, float MinZ, float MaxZ) bounds,
		float tolerance )
	{
		float spanX = bounds.MaxX - bounds.MinX;
		float spanZ = bounds.MaxZ - bounds.MinZ;
		float overshootTolerance = CornerTolerance( spanX, spanZ, tolerance );
		bool oneSidedX = bounds.MinX >= -overshootTolerance || bounds.MaxX <= overshootTolerance;
		bool oneSidedZ = bounds.MinZ >= -overshootTolerance || bounds.MaxZ <= overshootTolerance;
		return oneSidedX &&
			   oneSidedZ &&
			   MathF.Max( MathF.Abs( bounds.MinX ), MathF.Abs( bounds.MaxX ) ) > overshootTolerance &&
			   MathF.Max( MathF.Abs( bounds.MinZ ), MathF.Abs( bounds.MaxZ ) ) > overshootTolerance;
	}

	private static bool ShouldReceiveFootprintRecentering(
		IReadOnlyList<ModelFile.Mesh> meshes,
		int meshIndex,
		int footprintRootIndex )
	{
		if ( meshIndex < 0 || meshIndex >= meshes.Count )
			return false;

		var mesh = meshes[meshIndex];
		if ( mesh.ParentIndex >= 0 || mesh.Vertices == null || mesh.Vertices.Length == 0 )
			return false;
		if ( meshIndex == footprintRootIndex )
			return true;

		return IsPositiveQuadrantRoot( mesh );
	}

	private static bool IsPositiveQuadrantStructure( ModelFile.Mesh mesh )
	{
		const float Epsilon = 0.001f;
		var bounds = GetMeshBounds( mesh );
		float spanX = bounds.MaxX - bounds.MinX;
		float spanY = bounds.MaxY - bounds.MinY;
		float spanZ = bounds.MaxZ - bounds.MinZ;
		return IsSingleQuadrantFootprint( bounds, Epsilon ) &&
			   spanX > 4f &&
			   spanY > 4f &&
			   spanZ > 4f;
	}

	private static bool IsPositiveQuadrantRoot( ModelFile.Mesh mesh )
	{
		const float Epsilon = 0.001f;
		var bounds = GetMeshBounds( mesh );
		return IsSingleQuadrantFootprint( bounds, Epsilon );
	}

	private static void ApplyDetachedMicroRootAnchoring(
		IReadOnlyList<ModelFile.Mesh> meshes,
		IReadOnlyList<int> parentIndices,
		Matrix4x4[] worldTransforms )
	{
		var rootIndices = new List<int>();
		for ( int meshIndex = 0; meshIndex < meshes.Count && meshIndex < worldTransforms.Length; meshIndex++ )
		{
			if ( meshes[meshIndex].Vertices == null || meshes[meshIndex].Vertices.Length == 0 )
				continue;
			if ( meshIndex < parentIndices.Count && parentIndices[meshIndex] >= 0 )
				continue;

			rootIndices.Add( meshIndex );
		}

		if ( rootIndices.Count < 3 )
			return;

		var clusters = BuildRootTranslationClusters( rootIndices, worldTransforms );
		if ( clusters.Count == 0 )
			return;

		var dominantCluster = clusters
			.OrderByDescending( cluster => cluster.Count )
			.ThenByDescending( cluster => cluster.AverageMagnitudeSquared )
			.First();
		if ( dominantCluster.Count < 3 || dominantCluster.AverageMagnitudeSquared < ( 128f * 128f ) )
			return;

		for ( int rootIndex = 0; rootIndex < rootIndices.Count; rootIndex++ )
		{
			int meshIndex = rootIndices[rootIndex];
			if ( !ShouldAnchorDetachedMicroRoot( meshes, parentIndices, worldTransforms, meshIndex ) )
				continue;

			OffsetSubtree( parentIndices, worldTransforms, meshIndex, dominantCluster.AnchorTranslation );
		}
	}

	private sealed class RootCluster
	{
		public required List<int> RootIndices { get; init; }
		public required Vector3 AverageTranslation { get; init; }
		public required Vector3 AnchorTranslation { get; init; }
		public required float AverageMagnitudeSquared { get; init; }
		public int Count => RootIndices.Count;
	}

	private static List<RootCluster> BuildRootTranslationClusters(
		IReadOnlyList<int> rootIndices,
		IReadOnlyList<Matrix4x4> worldTransforms )
	{
		const float ClusterDistance = 1024f;
		var visited = new bool[rootIndices.Count];
		var clusters = new List<RootCluster>();

		for ( int i = 0; i < rootIndices.Count; i++ )
		{
			if ( visited[i] )
				continue;

			var clusterMembers = new List<int>();
			var queue = new Queue<int>();
			queue.Enqueue( i );
			visited[i] = true;

			while ( queue.Count > 0 )
			{
				int currentListIndex = queue.Dequeue();
				int currentMeshIndex = rootIndices[currentListIndex];
				clusterMembers.Add( currentMeshIndex );
				var currentTranslation = GetTranslation( worldTransforms[currentMeshIndex] );

				for ( int other = 0; other < rootIndices.Count; other++ )
				{
					if ( visited[other] )
						continue;

					int otherMeshIndex = rootIndices[other];
					var otherTranslation = GetTranslation( worldTransforms[otherMeshIndex] );
						if ( ( currentTranslation - otherTranslation ).Length > ClusterDistance )
							continue;

					visited[other] = true;
					queue.Enqueue( other );
				}
			}

			var sum = Vector3.Zero;
			var translatedSum = Vector3.Zero;
			float magnitudeSum = 0f;
			int translatedCount = 0;
			foreach ( int meshIndex in clusterMembers )
			{
				var translation = GetTranslation( worldTransforms[meshIndex] );
				sum += translation;
				float magnitudeSquared = Vector3.Dot( translation, translation );
				magnitudeSum += magnitudeSquared;
				if ( magnitudeSquared >= ( 128f * 128f ) )
				{
					translatedSum += translation;
					translatedCount++;
				}
			}

			float invCount = 1f / clusterMembers.Count;
			clusters.Add( new RootCluster
			{
				RootIndices = clusterMembers,
				AverageTranslation = sum * invCount,
				AnchorTranslation = translatedCount > 0
					? translatedSum / translatedCount
					: sum * invCount,
				AverageMagnitudeSquared = magnitudeSum * invCount,
			} );
		}

		return clusters;
	}

	private static bool ShouldAnchorDetachedMicroRoot(
		IReadOnlyList<ModelFile.Mesh> meshes,
		IReadOnlyList<int> parentIndices,
		IReadOnlyList<Matrix4x4> worldTransforms,
		int rootIndex )
	{
		var rootMesh = meshes[rootIndex];
		if ( LooksLikeFlatFloorSurface( rootMesh ) || IsPositiveQuadrantStructure( rootMesh ) )
			return false;

		var translation = GetTranslation( worldTransforms[rootIndex] );
		float translationMagnitudeSquared = Vector3.Dot( translation, translation );
		if ( translationMagnitudeSquared > ( 128f * 128f ) )
			return false;

		var subtreeBounds = GetSubtreeWorldBounds( meshes, parentIndices, worldTransforms, rootIndex );
		float spanX = subtreeBounds.MaxX - subtreeBounds.MinX;
		float spanY = subtreeBounds.MaxY - subtreeBounds.MinY;
		float spanZ = subtreeBounds.MaxZ - subtreeBounds.MinZ;
		float maxSpan = MathF.Max( spanX, MathF.Max( spanY, spanZ ) );
		if ( maxSpan < 16f || maxSpan > 256f )
			return false;

		return translationMagnitudeSquared >= ( 4f * 4f );
	}

	private static void OffsetSubtree(
		IReadOnlyList<int> parentIndices,
		Matrix4x4[] worldTransforms,
		int rootIndex,
		Vector3 offset )
	{
		for ( int meshIndex = 0; meshIndex < worldTransforms.Length; meshIndex++ )
		{
			if ( !IsDescendantOrSelf( meshIndex, rootIndex, parentIndices ) )
				continue;

			worldTransforms[meshIndex].M41 += offset.X;
			worldTransforms[meshIndex].M42 += offset.Y;
			worldTransforms[meshIndex].M43 += offset.Z;
		}
	}

	private static bool IsDescendantOrSelf( int meshIndex, int rootIndex, IReadOnlyList<int> parentIndices )
	{
		int current = meshIndex;
		while ( current >= 0 && current < parentIndices.Count )
		{
			if ( current == rootIndex )
				return true;
			current = parentIndices[current];
		}

		return false;
	}

	private static (float MinX, float MaxX, float MinY, float MaxY, float MinZ, float MaxZ) GetSubtreeWorldBounds(
		IReadOnlyList<ModelFile.Mesh> meshes,
		IReadOnlyList<int> parentIndices,
		IReadOnlyList<Matrix4x4> worldTransforms,
		int rootIndex )
	{
		float minX = float.MaxValue;
		float maxX = float.MinValue;
		float minY = float.MaxValue;
		float maxY = float.MinValue;
		float minZ = float.MaxValue;
		float maxZ = float.MinValue;
		bool foundAny = false;

		for ( int meshIndex = 0; meshIndex < meshes.Count && meshIndex < worldTransforms.Count; meshIndex++ )
		{
			if ( !IsDescendantOrSelf( meshIndex, rootIndex, parentIndices ) )
				continue;
			var mesh = meshes[meshIndex];
			if ( mesh.Vertices == null || mesh.Vertices.Length == 0 )
				continue;

			var bounds = GetTransformedMeshBounds( mesh, worldTransforms[meshIndex] );
			minX = MathF.Min( minX, bounds.MinX );
			maxX = MathF.Max( maxX, bounds.MaxX );
			minY = MathF.Min( minY, bounds.MinY );
			maxY = MathF.Max( maxY, bounds.MaxY );
			minZ = MathF.Min( minZ, bounds.MinZ );
			maxZ = MathF.Max( maxZ, bounds.MaxZ );
			foundAny = true;
		}

		if ( !foundAny )
			return (0f, 0f, 0f, 0f, 0f, 0f);

		return ( minX, maxX, minY, maxY, minZ, maxZ );
	}

	private static Vector3 GetTranslation( Matrix4x4 transform )
		=> new( transform.M41, transform.M42, transform.M43 );

	private static (float MinX, float MaxX, float MinY, float MaxY, float MinZ, float MaxZ) GetTransformedMeshBounds( ModelFile.Mesh mesh, Matrix4x4 transform )
	{
		float minX = float.MaxValue;
		float maxX = float.MinValue;
		float minY = float.MaxValue;
		float maxY = float.MinValue;
		float minZ = float.MaxValue;
		float maxZ = float.MinValue;

		foreach ( var vertex in mesh.Vertices )
		{
			var position = System.Numerics.Vector3.Transform(
				new System.Numerics.Vector3( vertex.Position.X, vertex.Position.Y, vertex.Position.Z ),
				transform );
			minX = MathF.Min( minX, position.X );
			maxX = MathF.Max( maxX, position.X );
			minY = MathF.Min( minY, position.Y );
			maxY = MathF.Max( maxY, position.Y );
			minZ = MathF.Min( minZ, position.Z );
			maxZ = MathF.Max( maxZ, position.Z );
		}

		return (minX, maxX, minY, maxY, minZ, maxZ);
	}

	private static (float MinX, float MaxX, float MinY, float MaxY, float MinZ, float MaxZ) GetMeshBounds( ModelFile.Mesh mesh )
	{
		float minX = float.MaxValue;
		float maxX = float.MinValue;
		float minY = float.MaxValue;
		float maxY = float.MinValue;
		float minZ = float.MaxValue;
		float maxZ = float.MinValue;

		foreach ( var vertex in mesh.Vertices )
		{
			minX = MathF.Min( minX, vertex.Position.X );
			maxX = MathF.Max( maxX, vertex.Position.X );
			minY = MathF.Min( minY, vertex.Position.Y );
			maxY = MathF.Max( maxY, vertex.Position.Y );
			minZ = MathF.Min( minZ, vertex.Position.Z );
			maxZ = MathF.Max( maxZ, vertex.Position.Z );
		}

		return (minX, maxX, minY, maxY, minZ, maxZ);
	}
}
