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

	public static Matrix4x4[] NormalizeLocalTransforms( IReadOnlyList<ModelFile.Mesh> meshes )
		=> BuildLocalTransforms( meshes, sanitizeStaticBasis: true );

	public static Matrix4x4[] BuildAnimationLocalTransforms( IReadOnlyList<ModelFile.Mesh> meshes )
		=> BuildLocalTransforms( meshes, sanitizeStaticBasis: false );

	private static Matrix4x4[] BuildLocalTransforms( IReadOnlyList<ModelFile.Mesh> meshes, bool sanitizeStaticBasis )
	{
		var normalized = new Matrix4x4[meshes.Count];
		for ( int i = 0; i < meshes.Count; i++ )
			normalized[i] = sanitizeStaticBasis
				? SanitizeStaticMeshBasis( meshes, i, meshes[i].TransformMatrix )
				: meshes[i].TransformMatrix;

		ApplyFootprintRecentering( meshes, normalized );
		return normalized;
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

	public static Matrix4x4[] ComposeMeshTransforms(
		IReadOnlyList<Matrix4x4> localTransforms,
		IReadOnlyList<int> parentIndices,
		IReadOnlyList<bool>? inheritParentBasis = null,
		Quaternion?[]? localRotations = null,
		IReadOnlyList<ModelFile.Mesh>? meshes = null )
	{
		var worldTransforms = new Matrix4x4[localTransforms.Count];
		for ( int meshIndex = 0; meshIndex < localTransforms.Count; meshIndex++ )
		{
			var localTransform = localTransforms[meshIndex];
			if ( localRotations != null && meshIndex < localRotations.Length && localRotations[meshIndex].HasValue )
				localTransform = Matrix4x4.CreateFromQuaternion( localRotations[meshIndex]!.Value ) * localTransform;

			int parentIndex = meshIndex < parentIndices.Count ? parentIndices[meshIndex] : -1;
			bool useParentBasis = parentIndex >= 0 &&
				parentIndex < meshIndex &&
				inheritParentBasis != null &&
				meshIndex < inheritParentBasis.Count &&
				inheritParentBasis[meshIndex];

			if ( useParentBasis )
			{
				worldTransforms[meshIndex] = localTransform * worldTransforms[parentIndex];
				continue;
			}

			var localTranslation = new System.Numerics.Vector3(
				localTransform.M41,
				localTransform.M42,
				localTransform.M43 );

			// Many ride/shop assets keep child translations in a shared object-space even when the
			// parent mesh has a rotated basis. Those links inherit translation only and keep each mesh's basis.
			if ( parentIndex >= 0 && parentIndex < meshIndex )
			{
				localTransform.M41 += worldTransforms[parentIndex].M41;
				localTransform.M42 += worldTransforms[parentIndex].M42;
				localTransform.M43 += worldTransforms[parentIndex].M43;
			}
			else
			{
				localTransform.M41 = localTranslation.X;
				localTransform.M42 = localTranslation.Y;
				localTransform.M43 = localTranslation.Z;
			}

			worldTransforms[meshIndex] = localTransform;
		}

		if ( meshes != null )
			ApplyDetachedMicroRootAnchoring( meshes, parentIndices, worldTransforms );

		return worldTransforms;
	}

	public static bool[] ComputeParentBasisInheritance( IReadOnlyList<ModelFile.Mesh> meshes )
	{
		var flags = new bool[meshes.Count];
		for ( int meshIndex = 0; meshIndex < meshes.Count; meshIndex++ )
			flags[meshIndex] = ShouldInheritParentBasis( meshes, meshIndex );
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
			bool cornerAnchored = IsSingleQuadrantFootprint( bounds, FootprintTolerance );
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

	private static Matrix4x4 SanitizeStaticMeshBasis(
		IReadOnlyList<ModelFile.Mesh> meshes,
		int meshIndex,
		Matrix4x4 transform )
	{
		var mesh = meshes[meshIndex];
		if ( mesh.Vertices == null || mesh.Vertices.Length == 0 )
			return transform;
		if ( !HasMeaningfulBasis( transform ) )
			return transform;

		bool hasChildren = false;
		for ( int i = 0; i < meshes.Count; i++ )
		{
			if ( meshes[i].ParentIndex == meshIndex )
			{
				hasChildren = true;
				break;
			}
		}

		if ( HasBasisDependentChildren( meshes, meshIndex ) )
			return transform;
		if ( RootBasisKeepsSiblingClusterCoherent( meshes, meshIndex, transform ) )
			return transform;

		bool allowShapeSanitizer = mesh.ParentIndex < 0 || mesh.HasCollapsedHelperParent;
		bool strongLocalShapeEvidence =
			(mesh.HasCollapsedHelperParent && LooksLikeAlreadyUprightGeometry( mesh, transform )) ||
			(allowShapeSanitizer && LooksLikeFlatFloorTurnedVertical( mesh, transform )) ||
			(allowShapeSanitizer && LooksLikeHorizontalPropTurnedVertical( mesh, transform )) ||
			(allowShapeSanitizer && LooksLikeUprightStructureTurnedSideways( mesh, transform ));
		bool structuralRootMismatch =
			mesh.ParentIndex < 0 &&
			hasChildren &&
			PreservesVerticalAxis( transform ) &&
			HasCornerAnchoredBaseSibling( meshes, meshIndex ) &&
			(CrossesOriginInLocalSpace( mesh ) || IsPositiveQuadrantStructure( mesh ));
		bool keepTranslationOnly = strongLocalShapeEvidence || structuralRootMismatch;
		if ( !keepTranslationOnly )
			return transform;

		return Matrix4x4.CreateTranslation( transform.M41, transform.M42, transform.M43 );
	}

	private static bool RootBasisKeepsSiblingClusterCoherent(
		IReadOnlyList<ModelFile.Mesh> meshes,
		int meshIndex,
		Matrix4x4 transform )
	{
		if ( meshIndex < 0 || meshIndex >= meshes.Count )
			return false;

		var mesh = meshes[meshIndex];
		if ( mesh.ParentIndex >= 0 || mesh.Vertices == null || mesh.Vertices.Length == 0 )
			return false;

		if ( RootSharesCoherentPeerBasisFamily( meshes, meshIndex, transform ) )
			return true;

		var siblingCenters = new List<Vector3>();
		for ( int otherIndex = 0; otherIndex < meshes.Count; otherIndex++ )
		{
			if ( otherIndex == meshIndex )
				continue;

			var other = meshes[otherIndex];
			if ( other.ParentIndex >= 0 || other.Vertices == null || other.Vertices.Length == 0 )
				continue;

			var otherBounds = GetTransformedMeshBounds( other, other.TransformMatrix );
			siblingCenters.Add( GetBoundsCenter( otherBounds ) );
		}

		if ( siblingCenters.Count < 2 )
			return false;

		var siblingClusterCenter = Vector3.Zero;
		foreach ( var center in siblingCenters )
			siblingClusterCenter += center;
		siblingClusterCenter /= siblingCenters.Count;

		var rawCenter = GetBoundsCenter( GetTransformedMeshBounds( mesh, transform ) );
		var translationOnly = Matrix4x4.CreateTranslation( transform.M41, transform.M42, transform.M43 );
		var translationCenter = GetBoundsCenter( GetTransformedMeshBounds( mesh, translationOnly ) );

		float rawDistance = ( rawCenter - siblingClusterCenter ).Length;
		float translationDistance = ( translationCenter - siblingClusterCenter ).Length;
		return rawDistance + 16f < translationDistance;
	}

	private static bool RootSharesCoherentPeerBasisFamily(
		IReadOnlyList<ModelFile.Mesh> meshes,
		int meshIndex,
		Matrix4x4 transform )
	{
		if ( meshIndex < 0 || meshIndex >= meshes.Count )
			return false;

		var mesh = meshes[meshIndex];
		if ( mesh.ParentIndex >= 0 || mesh.Vertices == null || mesh.Vertices.Length == 0 )
			return false;
		if ( PreservesVerticalAxis( transform ) )
			return false;

		bool currentHasChildren = RootHasChildren( meshes, meshIndex );
		int peerCount = 0;
		bool hasStructuredPeerFamily = currentHasChildren;

		for ( int otherIndex = 0; otherIndex < meshes.Count; otherIndex++ )
		{
			if ( otherIndex == meshIndex )
				continue;

			var other = meshes[otherIndex];
			if ( other.ParentIndex >= 0 || other.Vertices == null || other.Vertices.Length == 0 )
				continue;
			if ( !HasMeaningfulBasis( other.TransformMatrix ) )
				continue;
			if ( !HaveSimilarBasis( transform, other.TransformMatrix ) )
				continue;

			peerCount++;
			hasStructuredPeerFamily |= RootHasChildren( meshes, otherIndex );
		}

		return peerCount > 0 && hasStructuredPeerFamily;
	}

	private static bool RootHasChildren( IReadOnlyList<ModelFile.Mesh> meshes, int meshIndex )
	{
		for ( int i = 0; i < meshes.Count; i++ )
		{
			if ( meshes[i].ParentIndex == meshIndex )
				return true;
		}

		return false;
	}

	private static bool HaveSimilarBasis( Matrix4x4 left, Matrix4x4 right )
	{
		const float Tolerance = 0.05f;
		return MathF.Abs( left.M11 - right.M11 ) <= Tolerance &&
			   MathF.Abs( left.M12 - right.M12 ) <= Tolerance &&
			   MathF.Abs( left.M13 - right.M13 ) <= Tolerance &&
			   MathF.Abs( left.M21 - right.M21 ) <= Tolerance &&
			   MathF.Abs( left.M22 - right.M22 ) <= Tolerance &&
			   MathF.Abs( left.M23 - right.M23 ) <= Tolerance &&
			   MathF.Abs( left.M31 - right.M31 ) <= Tolerance &&
			   MathF.Abs( left.M32 - right.M32 ) <= Tolerance &&
			   MathF.Abs( left.M33 - right.M33 ) <= Tolerance;
	}

	private static bool HasMeaningfulBasis( Matrix4x4 transform )
	{
		const float Epsilon = 0.001f;
		return MathF.Abs( transform.M11 - 1f ) > Epsilon || MathF.Abs( transform.M12 ) > Epsilon || MathF.Abs( transform.M13 ) > Epsilon ||
			   MathF.Abs( transform.M21 ) > Epsilon || MathF.Abs( transform.M22 - 1f ) > Epsilon || MathF.Abs( transform.M23 ) > Epsilon ||
			   MathF.Abs( transform.M31 ) > Epsilon || MathF.Abs( transform.M32 ) > Epsilon || MathF.Abs( transform.M33 - 1f ) > Epsilon;
	}

	private static bool PreservesVerticalAxis( Matrix4x4 transform )
	{
		const float AxisTolerance = 0.15f;
		return MathF.Abs( transform.M21 ) <= AxisTolerance &&
			   MathF.Abs( transform.M23 ) <= AxisTolerance &&
			   MathF.Abs( MathF.Abs( transform.M22 ) - 1f ) <= AxisTolerance;
	}

	private static bool LooksLikeAlreadyUprightGeometry( ModelFile.Mesh mesh, Matrix4x4 transform )
	{
		var localBounds = GetMeshBounds( mesh );
		float localX = localBounds.MaxX - localBounds.MinX;
		float localY = localBounds.MaxY - localBounds.MinY;
		float localZ = localBounds.MaxZ - localBounds.MinZ;
		if ( localY <= (localZ * 1.25f) || localY <= (localX * 0.75f) )
			return false;
		if ( MathF.Abs( transform.M22 ) >= 0.35f )
			return false;

		var basisOnly = transform;
		basisOnly.M41 = 0f;
		basisOnly.M42 = 0f;
		basisOnly.M43 = 0f;
		var transformedBounds = GetTransformedMeshBounds( mesh, basisOnly );
		float transformedY = transformedBounds.MaxY - transformedBounds.MinY;
		float transformedZ = transformedBounds.MaxZ - transformedBounds.MinZ;
		return transformedY < (transformedZ * 0.75f);
	}

	private static bool LooksLikeFlatFloorTurnedVertical( ModelFile.Mesh mesh, Matrix4x4 transform )
	{
		var localBounds = GetMeshBounds( mesh );
		float localX = localBounds.MaxX - localBounds.MinX;
		float localY = localBounds.MaxY - localBounds.MinY;
		float localZ = localBounds.MaxZ - localBounds.MinZ;
		float horizontalSpan = MathF.Max( localX, localZ );
		if ( horizontalSpan < 4f )
			return false;
		if ( localY > MathF.Max( 1f, horizontalSpan * 0.18f ) )
			return false;
		if ( MathF.Abs( transform.M22 ) >= 0.35f )
			return false;

		var basisOnly = transform;
		basisOnly.M41 = 0f;
		basisOnly.M42 = 0f;
		basisOnly.M43 = 0f;
		var transformedBounds = GetTransformedMeshBounds( mesh, basisOnly );
		float transformedY = transformedBounds.MaxY - transformedBounds.MinY;
		float transformedX = transformedBounds.MaxX - transformedBounds.MinX;
		float transformedZ = transformedBounds.MaxZ - transformedBounds.MinZ;
		float transformedHorizontal = MathF.Max( transformedX, transformedZ );
		return transformedY > MathF.Max( localY * 4f, 4f ) &&
			   transformedY > transformedHorizontal * 0.6f;
	}

	private static bool LooksLikeHorizontalPropTurnedVertical( ModelFile.Mesh mesh, Matrix4x4 transform )
	{
		var localBounds = GetMeshBounds( mesh );
		float localX = localBounds.MaxX - localBounds.MinX;
		float localY = localBounds.MaxY - localBounds.MinY;
		float localZ = localBounds.MaxZ - localBounds.MinZ;
		float localHorizontal = MathF.Max( localX, localZ );
		if ( localHorizontal < 24f )
			return false;
		if ( localY > MathF.Max( 64f, localHorizontal * 0.45f ) )
			return false;
		if ( MathF.Abs( transform.M22 ) >= 0.35f )
			return false;

		var basisOnly = transform;
		basisOnly.M41 = 0f;
		basisOnly.M42 = 0f;
		basisOnly.M43 = 0f;
		var transformedBounds = GetTransformedMeshBounds( mesh, basisOnly );
		float transformedY = transformedBounds.MaxY - transformedBounds.MinY;
		float transformedX = transformedBounds.MaxX - transformedBounds.MinX;
		float transformedZ = transformedBounds.MaxZ - transformedBounds.MinZ;
		float transformedHorizontal = MathF.Max( transformedX, transformedZ );
		return transformedY > MathF.Max( localY * 2f, 32f ) &&
			   transformedY > transformedHorizontal * 0.9f;
	}

	private static bool LooksLikeUprightStructureTurnedSideways( ModelFile.Mesh mesh, Matrix4x4 transform )
	{
		var localBounds = GetMeshBounds( mesh );
		float localX = localBounds.MaxX - localBounds.MinX;
		float localY = localBounds.MaxY - localBounds.MinY;
		float localZ = localBounds.MaxZ - localBounds.MinZ;
		float localHorizontal = MathF.Max( localX, localZ );
		if ( localHorizontal < 16f )
			return false;
		if ( localY < 8f )
			return false;
		if ( localZ > localY * 0.6f )
			return false;
		if ( MathF.Abs( transform.M22 ) >= 0.35f )
			return false;

		var basisOnly = transform;
		basisOnly.M41 = 0f;
		basisOnly.M42 = 0f;
		basisOnly.M43 = 0f;
		var transformedBounds = GetTransformedMeshBounds( mesh, basisOnly );
		float transformedY = transformedBounds.MaxY - transformedBounds.MinY;
		float transformedZ = transformedBounds.MaxZ - transformedBounds.MinZ;

		return transformedY <= localY * 0.5f &&
			   transformedZ >= localY * 0.75f;
	}

	private static bool HasBasisDependentChildren( IReadOnlyList<ModelFile.Mesh> meshes, int meshIndex )
	{
		for ( int childIndex = 0; childIndex < meshes.Count; childIndex++ )
		{
			if ( meshes[childIndex].ParentIndex != meshIndex )
				continue;
			if ( ShouldInheritParentBasis( meshes, childIndex ) )
				return true;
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

	private static bool HasCornerAnchoredBaseSibling( IReadOnlyList<ModelFile.Mesh> meshes, int meshIndex )
	{
		const float Epsilon = 0.001f;

		for ( int otherIndex = 0; otherIndex < meshes.Count; otherIndex++ )
		{
			if ( otherIndex == meshIndex )
				continue;

			var other = meshes[otherIndex];
			if ( other.ParentIndex >= 0 || other.Vertices == null || other.Vertices.Length == 0 )
				continue;
			if ( !LooksLikeFootprintBaseRoot( other ) )
				continue;

			var bounds = GetMeshBounds( other );
			bool flatBase = Math.Abs( bounds.MaxY - bounds.MinY ) <= Epsilon;
			bool cornerAnchored = IsSingleQuadrantFootprint( bounds, Epsilon );
			if ( flatBase && cornerAnchored )
				return true;
		}

		return false;
	}

	private static bool CrossesOriginInLocalSpace( ModelFile.Mesh mesh )
	{
		const float Epsilon = 0.001f;
		var bounds = GetMeshBounds( mesh );
		bool crossesOriginX = bounds.MinX < -Epsilon && bounds.MaxX > Epsilon;
		bool crossesOriginZ = bounds.MinZ < -Epsilon && bounds.MaxZ > Epsilon;
		return crossesOriginX || crossesOriginZ;
	}

	private static bool ShouldInheritParentBasis( IReadOnlyList<ModelFile.Mesh> meshes, int meshIndex )
	{
		if ( meshIndex < 0 || meshIndex >= meshes.Count )
			return false;

		var mesh = meshes[meshIndex];
		int parentIndex = mesh.ParentIndex;
		if ( parentIndex < 0 || parentIndex >= meshes.Count )
			return false;
		if ( mesh.Vertices == null || mesh.Vertices.Length == 0 )
			return false;

		var parent = meshes[parentIndex];
		if ( parent.Vertices == null || parent.Vertices.Length == 0 )
			return false;
		if ( IsCornerAnchoredRootLike( parent ) || LooksLikeFlatFloorSurface( parent ) )
			return false;

		var childBounds = GetMeshBounds( mesh );
		var parentBounds = GetMeshBounds( parent );
		bool childCentered = CrossesOriginInAxis( childBounds.MinX, childBounds.MaxX ) || CrossesOriginInAxis( childBounds.MinZ, childBounds.MaxZ );
		bool parentCentered = CrossesOriginInAxis( parentBounds.MinX, parentBounds.MaxX ) || CrossesOriginInAxis( parentBounds.MinZ, parentBounds.MaxZ );
		float childHorizontalSpan = MathF.Max( childBounds.MaxX - childBounds.MinX, childBounds.MaxZ - childBounds.MinZ );
		float parentHorizontalSpan = MathF.Max( parentBounds.MaxX - parentBounds.MinX, parentBounds.MaxZ - parentBounds.MinZ );
		var translation = new Vector3( mesh.TransformMatrix.M41, mesh.TransformMatrix.M42, mesh.TransformMatrix.M43 );
		float translationMagnitude = translation.Length;
		float requiredTranslation = MathF.Max( 2f, MathF.Max( childHorizontalSpan * 0.6f, parentHorizontalSpan * 0.6f ) );
		bool centeredHorizontalMesh =
			childCentered &&
			parentCentered &&
			IsLocallyCenteredHorizontalMesh( childBounds, childHorizontalSpan );
		if ( centeredHorizontalMesh && translationMagnitude > requiredTranslation )
			return true;

		bool bulkyMountedBody =
			!IsLocallyCenteredHorizontalMesh( parentBounds, parentHorizontalSpan ) &&
			HasMeaningfulBasis( parent.TransformMatrix ) &&
			!PreservesVerticalAxis( parent.TransformMatrix ) &&
			LooksLikeMountedBodyMesh( childBounds, childHorizontalSpan ) &&
			translationMagnitude >= MathF.Max( 2f, childHorizontalSpan * 0.2f ) &&
			translationMagnitude <= MathF.Max( 48f, parentHorizontalSpan * 1.5f );
		if ( bulkyMountedBody )
			return true;

		bool wheelLikeAttachedProp =
			HasMeaningfulBasis( parent.TransformMatrix ) &&
			LooksLikeWheelLikeAttachedProp( mesh, childBounds, childHorizontalSpan, parentHorizontalSpan, translationMagnitude );
		if ( wheelLikeAttachedProp )
			return true;

		return LooksLikeThinAttachedProp( childBounds, childHorizontalSpan, parentHorizontalSpan, translationMagnitude );
	}

	private static bool LooksLikeWheelLikeAttachedProp(
		ModelFile.Mesh mesh,
		(float MinX, float MaxX, float MinY, float MaxY, float MinZ, float MaxZ) bounds,
		float childHorizontalSpan,
		float parentHorizontalSpan,
		float translationMagnitude )
	{
		string name = mesh.Name ?? string.Empty;
		bool wheelName =
			name.Contains( "wheel", StringComparison.OrdinalIgnoreCase ) ||
			name.Contains( "tyre", StringComparison.OrdinalIgnoreCase ) ||
			name.Contains( "tire", StringComparison.OrdinalIgnoreCase );
		if ( !wheelName )
			return false;

		float spanX = bounds.MaxX - bounds.MinX;
		float spanY = bounds.MaxY - bounds.MinY;
		float spanZ = bounds.MaxZ - bounds.MinZ;
		float broadAxis = MathF.Max( spanX, spanZ );
		if ( broadAxis < 1.5f || broadAxis > 8f )
			return false;
		if ( spanY < broadAxis * 2f )
			return false;
		if ( !IsLocallyCenteredHorizontalMesh( bounds, childHorizontalSpan ) )
			return false;

		float minUsefulTranslation = MathF.Max( 1f, broadAxis );
		float maxUsefulTranslation = MathF.Max( 32f, parentHorizontalSpan * 1.25f );
		return translationMagnitude >= minUsefulTranslation &&
			   translationMagnitude <= maxUsefulTranslation;
	}

	private static bool LooksLikeMountedBodyMesh(
		(float MinX, float MaxX, float MinY, float MaxY, float MinZ, float MaxZ) bounds,
		float childHorizontalSpan )
	{
		float spanX = bounds.MaxX - bounds.MinX;
		float spanY = bounds.MaxY - bounds.MinY;
		float spanZ = bounds.MaxZ - bounds.MinZ;
		float thinAxis = MathF.Min( spanX, spanZ );
		float broadAxis = MathF.Max( spanX, spanZ );
		if ( broadAxis < 12f || spanY < 4f )
			return false;

		bool centeredEnough =
			IsLocallyCenteredHorizontalMesh( bounds, childHorizontalSpan ) ||
			CrossesOriginInAxis( bounds.MinX, bounds.MaxX ) ||
			CrossesOriginInAxis( bounds.MinZ, bounds.MaxZ );
		bool notThinPlanar = thinAxis >= MathF.Max( 2f, broadAxis * 0.3f );
		return centeredEnough && notThinPlanar;
	}

	private static bool LooksLikeThinAttachedProp(
		(float MinX, float MaxX, float MinY, float MaxY, float MinZ, float MaxZ) bounds,
		float childHorizontalSpan,
		float parentHorizontalSpan,
		float translationMagnitude )
	{
		float spanX = bounds.MaxX - bounds.MinX;
		float spanY = bounds.MaxY - bounds.MinY;
		float spanZ = bounds.MaxZ - bounds.MinZ;
		float thinAxis = MathF.Min( spanX, spanZ );
		float broadAxis = MathF.Max( spanX, spanZ );
		if ( broadAxis < 1f )
			return false;

		bool thinPlanarMesh = thinAxis <= MathF.Max( 1.5f, broadAxis * 0.2f );
		if ( !thinPlanarMesh )
			return false;

		float maxUsefulTranslation = MathF.Max( 64f, parentHorizontalSpan * 1.25f );
		float minUsefulTranslation = MathF.Max( 0.5f, childHorizontalSpan * 0.25f );
		return translationMagnitude >= minUsefulTranslation &&
			   translationMagnitude <= maxUsefulTranslation;
	}

	private static bool IsLocallyCenteredHorizontalMesh(
		(float MinX, float MaxX, float MinY, float MaxY, float MinZ, float MaxZ) bounds,
		float horizontalSpan )
	{
		float centerX = (bounds.MinX + bounds.MaxX) * 0.5f;
		float centerZ = (bounds.MinZ + bounds.MaxZ) * 0.5f;
		float allowedOffset = MathF.Max( 1f, horizontalSpan * 0.2f );
		return MathF.Abs( centerX ) <= allowedOffset &&
			   MathF.Abs( centerZ ) <= allowedOffset;
	}

	private static bool CrossesOriginInAxis( float min, float max )
	{
		const float Epsilon = 0.001f;
		return min < -Epsilon && max > Epsilon;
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

	private static bool IsSingleQuadrantFootprint(
		(float MinX, float MaxX, float MinY, float MaxY, float MinZ, float MaxZ) bounds,
		float tolerance )
	{
		float spanX = bounds.MaxX - bounds.MinX;
		float spanZ = bounds.MaxZ - bounds.MinZ;
		float overshootTolerance = MathF.Max( tolerance, MathF.Min( 1f, MathF.Max( spanX, spanZ ) * 0.03f ) );
		bool oneSidedX = bounds.MinX >= -overshootTolerance || bounds.MaxX <= overshootTolerance;
		bool oneSidedZ = bounds.MinZ >= -overshootTolerance || bounds.MaxZ <= overshootTolerance;
		return oneSidedX &&
			   oneSidedZ &&
			   MathF.Max( MathF.Abs( bounds.MinX ), MathF.Abs( bounds.MaxX ) ) > overshootTolerance &&
			   MathF.Max( MathF.Abs( bounds.MinZ ), MathF.Abs( bounds.MaxZ ) ) > overshootTolerance;
	}

	private static bool IsCornerAnchoredRootLike( ModelFile.Mesh mesh )
	{
		const float Epsilon = 0.001f;
		var bounds = GetMeshBounds( mesh );
		return IsSingleQuadrantFootprint( bounds, Epsilon );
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

	private static Vector3 GetBoundsCenter( (float MinX, float MaxX, float MinY, float MaxY, float MinZ, float MaxZ) bounds )
		=> new(
			(bounds.MinX + bounds.MaxX) * 0.5f,
			(bounds.MinY + bounds.MaxY) * 0.5f,
			(bounds.MinZ + bounds.MaxZ) * 0.5f );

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
