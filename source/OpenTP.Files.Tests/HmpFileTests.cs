namespace OpenTP.Files.Tests;

public sealed class HmpFileTests
{
	[Fact]
	public void Native_terrain_cache_signature_is_classified_separately_from_animation_tables()
	{
		var file = Read( BuildTerrainCache( 3, 3 ) );

		Assert.True( file.IsNativeTerrainCacheFormat );
		Assert.Equal( 3, file.NumMovingParts );
		Assert.Equal( 75, file.IdleStepCount );
		Assert.Equal( 3, file.TransitionStepCount );
		Assert.Equal( 3, file.HeldStepCount );
	}

	[Fact]
	public void Native_terrain_cache_signature_requires_valid_grid_offsets_and_size()
	{
		var bytes = BuildTerrainCache( 3, 3 );
		BitConverter.GetBytes( 0x110u ).CopyTo( bytes, 16 );

		Assert.False( Read( bytes ).IsNativeTerrainCacheFormat );
	}

	private static OpenTP.HmpFile Read( byte[] bytes )
		=> new( new MemoryStream( bytes, writable: false ) );

	private static byte[] BuildTerrainCache( int width, int height )
	{
		int points = width * height;
		var bytes = new byte[0x30 + points * 27];
		BitConverter.GetBytes( 0xab1e0003u ).CopyTo( bytes, 0 );
		BitConverter.GetBytes( 0x00640005u ).CopyTo( bytes, 4 );
		BitConverter.GetBytes( (ushort)width ).CopyTo( bytes, 8 );
		BitConverter.GetBytes( (ushort)height ).CopyTo( bytes, 10 );
		BitConverter.GetBytes( 0x30u ).CopyTo( bytes, 12 );
		BitConverter.GetBytes( (uint)( 0x30 + points * 25 ) ).CopyTo( bytes, 16 );
		BitConverter.GetBytes( (uint)( 0x30 + points * 26 ) ).CopyTo( bytes, 20 );
		return bytes;
	}
}
