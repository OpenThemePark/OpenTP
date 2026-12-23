namespace OpenTP;

/// <summary>Resolves a compact transform's native mesh selector against a base model.</summary>
public static class CompactTransformTargetResolver
{
	/// <summary>
	/// Prefer the native record target when it addresses a base mesh. The sequential
	/// track index is only a fallback for targets that the managed base-mesh table
	/// cannot represent.
	/// </summary>
	public static int ResolveBaseMeshIndex( int nativeTargetMeshIndex, int fallbackTrackIndex, int meshCount )
	{
		// FUN_004c2080 reads the native +0x14 selector as a ushort before table lookup.
		int nativeMeshIndex = unchecked( (ushort)nativeTargetMeshIndex );
		if ( nativeMeshIndex >= 0 && nativeMeshIndex < meshCount )
			return nativeMeshIndex;

		if ( fallbackTrackIndex >= 0 && fallbackTrackIndex < meshCount )
			return fallbackTrackIndex;

		return -1;
	}
}
