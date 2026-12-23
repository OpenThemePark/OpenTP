namespace OpenTP.Files.Tests;

public sealed class CompactTransformTargetResolverTests
{
	[Fact]
	public void Native_mesh_target_takes_precedence_over_track_order_fallback()
	{
		Assert.Equal( 5, OpenTP.CompactTransformTargetResolver.ResolveBaseMeshIndex(
			 nativeTargetMeshIndex: 5,
			 fallbackTrackIndex: 1,
			 meshCount: 6 ) );
	}

	[Fact]
	public void Native_target_uses_the_low_ushort_of_its_record_field()
	{
		Assert.Equal( 5, OpenTP.CompactTransformTargetResolver.ResolveBaseMeshIndex(
			 nativeTargetMeshIndex: 0x20005,
			 fallbackTrackIndex: 1,
			 meshCount: 6 ) );
	}

	[Fact]
	public void Track_order_is_used_only_when_native_target_is_not_a_base_mesh()
	{
		Assert.Equal( 1, OpenTP.CompactTransformTargetResolver.ResolveBaseMeshIndex(
			 nativeTargetMeshIndex: 131073,
			 fallbackTrackIndex: 1,
			 meshCount: 6 ) );
	}

	[Fact]
	public void Unresolvable_native_and_fallback_indices_are_rejected()
	{
		Assert.Equal( -1, OpenTP.CompactTransformTargetResolver.ResolveBaseMeshIndex(
			 nativeTargetMeshIndex: 0x20008,
			 fallbackTrackIndex: 8,
			 meshCount: 6 ) );
	}
}
