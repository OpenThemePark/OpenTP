using System.Collections.Generic;

namespace OpenTP.Files.Tests;

public sealed class TerrainHeightFieldTests
{
	[Theory]
	[InlineData( "science" )]
	[InlineData( "water" )]
	[InlineData( "arabian" )]
	public void BaseMd2_parser_reads_expected_layout( string levelName )
	{
		string path = GetTerrainAssetPath( levelName, "base.MD2" );
		Assert.True( File.Exists( path ), $"Missing test asset: {path}" );

		var heightField = OpenTP.TerrainHeightField.FromBytes( File.ReadAllBytes( path ) );

		Assert.Equal( 0xddu, heightField.Version );
		Assert.True( heightField.TerrainOffset > 0 );
		Assert.Equal( heightField.Width * heightField.Depth, heightField.TotalCellCount );
		Assert.Equal( 96, heightField.Width );
		Assert.Equal( 85, heightField.Depth );
		Assert.Equal( ( heightField.Width + 1 ) * ( heightField.Depth + 1 ), heightField.CornerHeights.Count );
		Assert.Equal( heightField.Width * heightField.Depth, heightField.CellFlags.Count );
		Assert.Equal(
			( heightField.Width + 1 ) * ( heightField.Depth + 1 ) * sizeof( float ),
			heightField.CellFlagsOffset - heightField.HeightDataOffset );
	}

	[Fact]
	public void Science_and_arabian_boundary_rect_match_rotated_heightfield_dimensions()
	{
		AssertBoundaryRectMatchesHeightfield( "science", expectedWidthTx: 85, expectedHeightTy: 96 );
		AssertBoundaryRectMatchesHeightfield( "arabian", expectedWidthTx: 85, expectedHeightTy: 96 );
	}

	[Fact]
	public void Science_heightfield_contains_non_flat_tile_centers()
	{
		var heightField = OpenTP.TerrainHeightField.FromBytes( File.ReadAllBytes( GetTerrainAssetPath( "science", "base.MD2" ) ) );
		var uniqueFlags = new HashSet<uint>( heightField.CellFlags );
		float minHeight = heightField.CornerHeights.Min();
		float maxHeight = heightField.CornerHeights.Max();

		Assert.True( minHeight < -0.5f, $"Expected at least one negative corner height, got {minHeight}." );
		Assert.True( maxHeight > 0.5f, $"Expected at least one positive corner height, got {maxHeight}." );
		Assert.Contains( 0x1u, uniqueFlags );
		Assert.InRange( heightField.GetTileCenterHeight( 3, 1 ), 1.2f, 1.3f );
	}

	private static void AssertBoundaryRectMatchesHeightfield( string levelName, int expectedWidthTx, int expectedHeightTy )
	{
		byte[] data = File.ReadAllBytes( GetTerrainAssetPath( levelName, "base.map" ) );
		Assert.True( data.Length >= 0x44 + ( 128 * 128 ), $"base.map is truncated for '{levelName}'." );

		ReadOnlySpan<byte> tiles = data.AsSpan( 0x44, 128 * 128 );
		var boundaryXs = new List<int>();
		var boundaryYs = new List<int>();
		for ( int y = 0; y < 128; y++ )
		for ( int x = 0; x < 128; x++ )
		{
			if ( tiles[( y * 128 ) + x] != 0x01 )
				continue;

			boundaryXs.Add( x );
			boundaryYs.Add( y );
		}

		Assert.NotEmpty( boundaryXs );
		Assert.Equal( 4, boundaryXs.Min() );
		Assert.Equal( 88, boundaryXs.Max() );
		Assert.Equal( 0, boundaryYs.Min() );
		Assert.Equal( 95, boundaryYs.Max() );
		Assert.Equal( expectedWidthTx, boundaryXs.Max() - boundaryXs.Min() + 1 );
		Assert.Equal( expectedHeightTy, boundaryYs.Max() - boundaryYs.Min() + 1 );
	}

	private static string GetTerrainAssetPath( string levelName, string fileName )
	{
		string root = Path.GetFullPath( Path.Combine( AppContext.BaseDirectory, "..", "..", "..", "..", ".." ) );
		return Path.Combine( root, "extracted", "Data", "levels", levelName, "terrain", fileName );
	}
}
